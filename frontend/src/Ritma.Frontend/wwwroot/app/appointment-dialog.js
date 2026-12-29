// Randevu ayrıntısı ve randevu ekle/düzenle iletişim kutuları.
// Bugün, Takvim ve Müşteri ayrıntısı aynı fonksiyonları kullanır.
import { apiGet, apiPost, apiPut, ApiError } from "/shared/api.js";
import { h, clear, fill, showFieldErrors } from "/shared/dom.js";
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

/**
 * Müşteri arama ve satır içi yeni müşteri formu. Seçilen müşteri getSelected() ile okunur.
 * suggestion ({ query, clients }): aramada hazır duran ad ve eşleşenler; bir müşteri seçilince unutulur.
 */
function clientPicker(initial, suggestion = null) {
  let selected = initial ?? null;
  let timer;
  const root = h("div", { class: "field" });

  /** Yalnızca kullanıcının seçimi: basılan buton silindiği için odak "Değiştir"e verilir. */
  const select = (client) => {
    selected = client;
    suggestion = null;
    render();
    root.querySelector(".client-picker__selected button").focus();
  };

  const render = () => {
    clear(root);
    if (selected) {
      fill(root,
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
    const showOptions = (list) => fill(results, list.map((c) => h("li", {}, h("button", {
      class: "client-picker__option",
      type: "button",
      onclick: () => select(c),
    }, `${c.fullName} · ${formatPhone(c.phone)}`))));
    const search = h("input", {
      class: "field__input",
      id: "appt-client-search",
      name: "clientId",
      type: "search",
      autocomplete: "off",
      placeholder: "Ad ya da telefon yazın",
      value: suggestion?.query ?? "",
      oninput: () => {
        clearTimeout(timer);
        const q = search.value.trim();
        if (q.length < 2) {
          clear(results);
          return;
        }
        timer = setTimeout(async () => {
          const list = await apiGet(`/api/clients?query=${encodeURIComponent(q)}`).catch(() => []);
          showOptions(list);
          if (list.length === 0) {
            results.append(h("li", { class: "muted" }, "Eşleşen müşteri yok."));
          }
        }, 250);
      },
    });

    showOptions(suggestion?.clients ?? []);
    root.append(
      h("label", { class: "field__label", for: search.id }, "Müşteri ara"),
      search,
      results,
      h("button", { class: "button button--ghost button--small", type: "button", onclick: () => {
        const name = search.value.trim();
        clear(root);
        // Rakam varsa telefon aranmıştır, ad sayılmaz.
        root.append(newClientForm(/\d/.test(name) ? "" : name));
      } }, "+ Yeni müşteri"),
    );
  };

  const newClientForm = (fullName) => {
    const message = errorBox();
    const sub = h("div", { class: "subform", role: "group", "aria-labelledby": "new-client-title" },
      h("h3", { class: "subform__title", id: "new-client-title" }, "Yeni müşteri"),
      field("Ad soyad", h("input", { class: "field__input", id: "nc-fullName", name: "fullName", value: fullName, autocomplete: "off" })),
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
              select(await apiPost("/api/clients", body));
            } catch (err) {
              showError(message, err);
              showFieldErrors(sub, err.errors);
              if (err.status === 409 && err.detail?.existingClientId) {
                const existingId = err.detail.existingClientId;
                message.append(" ", h("button", {
                  class: "button button--ghost button--small",
                  type: "button",
                  onclick: async () => {
                    select((await apiGet(`/api/clients/${existingId}`)).client);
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

/** Yazılan cümle ve uyarılar. Uyarılar cümledeki tarih ve saate aittir; bunlar değişince silinir. */
function draftNote({ text, warnings }) {
  const list = warnings.length > 0
    ? h("ul", { class: "message draft__warnings" }, warnings.map((warning) => h("li", {}, warning)))
    : null;
  const element = h("div", { class: "draft", id: "appt-draft" },
    h("p", { class: "draft__text" }, h("span", { class: "muted" }, "Yazdığınız: "), text),
    list,
  );
  return { element, clearWarnings: () => list?.remove() };
}

/**
 * Randevu ekle ya da düzenle. Takvimden açıldıysa date/start dolu gelir.
 * appointment verilirse düzenleme modudur.
 * draft (yazılan cümleden hazırlanan taslak) verilirse bulunamayan alanlar boş kalır, varsayılan yazılmaz;
 * müşteri yalnızca adı tam eşleşen tek kişiyse seçili gelir, benzer adlar seçenek olarak listelenir.
 */
export function openAppointmentForm({ date, start, end, appointment, draft, onSaved } = {}) {
  const editing = Boolean(appointment);
  const startTime = appointment ? timeOf(appointment.start) : start ?? "09:00";
  const values = draft ? { date: draft.date ?? "", start: draft.start ?? "", end: draft.end ?? "" } : {
    date: appointment ? isoDateOf(appointment.start) : date ?? todayIso(),
    start: startTime,
    end: appointment ? timeOf(appointment.end) : end ?? addMinutes(startTime, sessionLength()),
  };
  const draftClients = draft?.clients ?? [];
  const initialClient = appointment
    ? { id: appointment.clientId, fullName: appointment.clientName }
    : draft?.clientIsExact && draftClients.length === 1 ? draftClients[0] : null;

  openDialog(editing ? "Randevuyu düzenle" : "Randevu ekle", (dialog, close) => {
    const picker = clientPicker(initialClient, draft && !initialClient ? { query: draft.clientName, clients: draftClients } : null);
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

    if (draft) {
      const note = draftNote(draft);
      for (const el of [dateInput, startInput, endInput]) el.addEventListener("input", note.clearWarnings);
      dialog.setAttribute("aria-describedby", note.element.id);
      dialog.append(note.element);
    }
    dialog.append(form);
    setTimeout(() => (editing || (draft && picker.getSelected()) ? startInput : dialog.querySelector("#appt-client-search"))?.focus());
  });
}
