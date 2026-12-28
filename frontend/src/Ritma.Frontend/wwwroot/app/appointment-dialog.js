// Randevu ayrıntısı ve randevu ekle/düzenle iletişim kutuları.
// Bugün, Takvim ve Müşteri ayrıntısı aynı fonksiyonları kullanır.
import { apiGet, apiPost, apiPut, ApiError } from "/shared/api.js";
import { h, clear, showFieldErrors } from "/shared/dom.js";
import { isoDateOf, timeOf, todayIso, toApiDateTime } from "/shared/dates.js";
import { formatDayTitle, formatPhone, formatTimeRange, statusLabel, GENDER_OPTIONS } from "/shared/format.js";
import { sessionLength } from "./session.js";

/** Kapanınca DOM'dan silinen modal iletişim kutusu açar. */
export function openDialog(title, build) {
  const titleId = `dialog-title-${Math.random().toString(36).slice(2)}`;
  const dialog = h("dialog", { class: "dialog", "aria-labelledby": titleId });
  // Hemen DOM'dan sil: art arda açılan kutularda aynı id'li alanlar bir an bile iki kez bulunmasın.
  const close = () => {
    dialog.close();
    dialog.remove();
  };
  dialog.append(
    h("button", { class: "button button--ghost button--small dialog__close", type: "button", onclick: close }, "Kapat"),
    h("h2", { class: "dialog__title", id: titleId }, title),
  );
  build(dialog, close);
  dialog.addEventListener("close", () => dialog.remove());
  document.body.append(dialog);
  dialog.showModal();
  return dialog;
}

export const errorBox = () => h("p", { class: "message message--error", role: "alert" });

export function showError(box, err) {
  box.textContent = err instanceof ApiError ? err.title : "Bir sorun oldu, lütfen tekrar deneyin.";
}

/** Randevunun durumu ve işlemleri. onChange: veri değişince çağrılır. */
export function openAppointmentDetail(appointment, { onChange } = {}) {
  const a = appointment;
  const isPast = new Date(a.start) <= new Date();

  openDialog("Randevu", (dialog, close) => {
    const message = errorBox();
    const setStatus = async (status, confirmText) => {
      if (confirmText && !confirm(confirmText)) return;
      try {
        await apiPost(`/api/appointments/${a.id}/status`, { status });
        close();
        onChange?.();
      } catch (err) {
        showError(message, err);
      }
    };

    const actions = h("div", { class: "form__actions" });
    if (isPast && a.status !== "Cancelled") {
      if (a.status !== "Attended") {
        actions.append(h("button", { class: "button button--small", type: "button", onclick: () => setStatus("Attended") }, "Geldi"));
      }
      if (a.status !== "NoShow") {
        actions.append(h("button", { class: "button button--ghost button--small", type: "button", onclick: () => setStatus("NoShow") }, "Gelmedi"));
      }
    }
    if (!isPast && a.status === "Scheduled") {
      actions.append(
        h("button", {
          class: "button button--ghost button--small",
          type: "button",
          onclick: () => {
            close();
            openAppointmentForm({ appointment: a, onSaved: onChange });
          },
        }, "Düzenle"),
        h("button", {
          class: "button button--danger button--small",
          type: "button",
          onclick: () => setStatus("Cancelled", "Bu randevu iptal edilsin mi? Saat yeniden boşalacak."),
        }, "İptal et"),
      );
    }

    dialog.append(
      h("dl", { class: "detail-list" },
        h("dt", {}, "Müşteri"), h("dd", {}, a.clientName),
        h("dt", {}, "Tarih"), h("dd", {}, formatDayTitle(isoDateOf(a.start))),
        h("dt", {}, "Saat"), h("dd", {}, formatTimeRange(a.start, a.end)),
        h("dt", {}, "Durum"), h("dd", {}, h("span", { class: `status status--${a.status}` }, statusLabel(a.status))),
        a.source === "BookingLink" ? [h("dt", {}, "Kaynak"), h("dd", {}, "Rezervasyon linki")] : null,
        // Formda yazılan bilgiler: müşterinin kayıtlı adı ya da e-postası farklı olsa da kimin randevu aldığı görünür.
        a.source === "BookingLink" && a.bookedName
          ? [h("dt", {}, "Rezervasyonda yazılan"), h("dd", {}, a.bookedName, a.bookedEmail ? ` · ${a.bookedEmail}` : null)]
          : null,
      ),
      message,
      actions,
    );
  });
}

const addMinutes = (time, minutes) => {
  const [hh, mm] = time.split(":").map(Number);
  const total = Math.min(hh * 60 + mm + minutes, 23 * 60 + 55);
  return `${String(Math.floor(total / 60)).padStart(2, "0")}:${String(total % 60).padStart(2, "0")}`;
};

const field = (label, input) => h("div", { class: "field" }, h("label", { class: "field__label", for: input.id }, label), input);

/** Aynı telefonla başka müşteri varken gösterilen bilgi; kaydı engellemez. */
export const sharedPhoneNote = () =>
  h("p", { class: "message", role: "status" }, "Bu telefon numarası başka bir müşteride de kayıtlı.");

const input =(name, attrs = {}) => h("input", { class: "field__input", id: `appt-${name}`, name, ...attrs });

/** Müşteri arama ve satır içi yeni müşteri formu. Seçilen müşteri getSelected() ile okunur. */
function clientPicker(initial) {
  let selected = initial ?? null;
  let timer;
  const root = h("div", { class: "field" });

  const render = () => {
    clear(root);
    if (selected) {
      root.append(
        h("span", { class: "field__label" }, "Müşteri"),
        h("div", { class: "client-picker__selected" },
          h("span", {}, selected.fullName, selected.phone ? h("span", { class: "muted" }, ` · ${formatPhone(selected.phone)}`) : null),
          h("button", { class: "button button--ghost button--small", type: "button", onclick: () => { selected = null; render(); root.querySelector("input")?.focus(); } }, "Değiştir"),
        ),
        selected.sharesPhone ? sharedPhoneNote() : null,
      );
      return;
    }

    const results = h("ul", { class: "client-picker__results", "aria-live": "polite" });
    const search = h("input", {
      class: "field__input",
      id: "appt-client-search",
      name: "clientId",
      type: "search",
      autocomplete: "off",
      placeholder: "Ad ya da telefon yazın",
      oninput: () => {
        clearTimeout(timer);
        const q = search.value.trim();
        if (q.length < 2) {
          clear(results);
          return;
        }
        timer = setTimeout(async () => {
          const list = await apiGet(`/api/clients?query=${encodeURIComponent(q)}`).catch(() => []);
          clear(results);
          if (list.length === 0) {
            results.append(h("li", { class: "muted" }, "Eşleşen müşteri yok."));
          }
          for (const c of list) {
            results.append(h("li", {}, h("button", {
              class: "client-picker__option",
              type: "button",
              onclick: () => { selected = c; render(); },
            }, `${c.fullName} · ${formatPhone(c.phone)}`)));
          }
        }, 250);
      },
    });

    root.append(
      h("label", { class: "field__label", for: search.id }, "Müşteri ara"),
      search,
      results,
      h("button", { class: "button button--ghost button--small", type: "button", onclick: () => { clear(root); root.append(newClientForm()); } }, "+ Yeni müşteri"),
    );
  };

  const newClientForm = () => {
    const message = errorBox();
    const sub = h("div", { class: "subform", role: "group", "aria-labelledby": "new-client-title" },
      h("h3", { class: "subform__title", id: "new-client-title" }, "Yeni müşteri"),
      field("Ad soyad", h("input", { class: "field__input", id: "nc-fullName", name: "fullName", autocomplete: "off" })),
      h("div", { class: "form__row" },
        field("Doğum tarihi (isteğe bağlı)", h("input", { class: "field__input", id: "nc-birthDate", name: "birthDate", type: "date", max: todayIso() })),
        field("Cinsiyet (isteğe bağlı)", h("select", { class: "field__input", id: "nc-gender", name: "gender" },
          h("option", { value: "" }, "Seçin"),
          GENDER_OPTIONS.map((g) => h("option", { value: g.value }, g.label)))),
      ),
      h("div", { class: "form__row" },
        field("Telefon", h("input", { class: "field__input", id: "nc-phone", name: "phone", type: "tel", autocomplete: "off", placeholder: "05xx xxx xx xx" })),
        field("E-posta (isteğe bağlı)", h("input", { class: "field__input", id: "nc-email", name: "email", type: "email", autocomplete: "off" })),
      ),
      message,
      h("div", { class: "form__actions" },
        h("button", { class: "button button--ghost button--small", type: "button", onclick: render }, "Vazgeç"),
        h("button", {
          class: "button button--small",
          type: "button",
          onclick: async () => {
            const body = Object.fromEntries([...sub.querySelectorAll("[name]")].map((el) => [el.name, el.value]));
            message.textContent = "";
            try {
              selected = await apiPost("/api/clients", body);
              render();
            } catch (err) {
              showError(message, err);
              showFieldErrors(sub, err.errors);
              if (err.status === 409 && err.detail?.existingClientId) {
                const existingId = err.detail.existingClientId;
                message.append(" ", h("button", {
                  class: "button button--ghost button--small",
                  type: "button",
                  onclick: async () => {
                    selected = (await apiGet(`/api/clients/${existingId}`)).client;
                    render();
                  },
                }, "Bu müşteriyi seç"));
              }
            }
          },
        }, "Müşteriyi kaydet"),
      ),
    );
    setTimeout(() => sub.querySelector("input")?.focus());
    return sub;
  };

  render();
  return { element: root, getSelected: () => selected };
}

/**
 * Randevu ekle ya da düzenle. Takvimden açıldıysa date/start dolu gelir.
 * appointment verilirse düzenleme modudur.
 */
export function openAppointmentForm({ date, start, end, appointment, onSaved } = {}) {
  const editing = Boolean(appointment);
  const startTime = appointment ? timeOf(appointment.start) : start ?? "09:00";
  const values = {
    date: appointment ? isoDateOf(appointment.start) : date ?? todayIso(),
    start: startTime,
    end: appointment ? timeOf(appointment.end) : end ?? addMinutes(startTime, sessionLength()),
  };
  const initialClient = appointment ? { id: appointment.clientId, fullName: appointment.clientName } : null;

  openDialog(editing ? "Randevuyu düzenle" : "Randevu ekle", (dialog, close) => {
    const picker = clientPicker(initialClient);
    const message = errorBox();
    const dateInput = input("date", { type: "date", value: values.date, required: true });
    const startInput = input("start", { type: "time", step: 300, value: values.start, required: true });
    const endInput = input("end", { type: "time", step: 300, value: values.end, required: true });
    startInput.addEventListener("change", () => {
      if (!editing && startInput.value) endInput.value = addMinutes(startInput.value, sessionLength());
    });

    const form = h("form", {
      class: "form",
      novalidate: true,
      onsubmit: async (event) => {
        event.preventDefault();
        message.textContent = "";
        showFieldErrors(form, {});
        const client = picker.getSelected();
        if (!client) {
          message.textContent = "Önce bir müşteri seçin ya da yeni müşteri ekleyin.";
          return;
        }
        if (!dateInput.value || !startInput.value || !endInput.value) {
          message.textContent = "Tarih, başlangıç ve bitiş saatini girin.";
          return;
        }

        const body = {
          clientId: client.id,
          start: toApiDateTime(dateInput.value, startInput.value),
          end: toApiDateTime(dateInput.value, endInput.value),
        };
        const submit = form.querySelector("button[type=submit]");
        submit.disabled = true;
        try {
          if (editing) {
            await apiPut(`/api/appointments/${appointment.id}`, body);
          } else {
            await apiPost("/api/appointments", body);
          }
          close();
          onSaved?.();
        } catch (err) {
          showError(message, err);
          if (err.status === 409 && err.detail?.clientName) {
            message.textContent = `${err.title} (${formatTimeRange(err.detail.start, err.detail.end)} · ${err.detail.clientName})`;
          }
          showFieldErrors(form, err.errors);
          submit.disabled = false;
        }
      },
    },
      picker.element,
      h("div", { class: "form__row" },
        field("Tarih", dateInput),
        field("Başlangıç", startInput),
        field("Bitiş", endInput),
      ),
      message,
      h("div", { class: "form__actions" },
        h("button", { class: "button button--ghost", type: "button", onclick: close }, "Vazgeç"),
        h("button", { class: "button", type: "submit" }, editing ? "Kaydet" : "Randevu ekle"),
      ),
    );

    dialog.append(form);
    setTimeout(() => (editing ? startInput : dialog.querySelector("#appt-client-search"))?.focus());
  });
}
