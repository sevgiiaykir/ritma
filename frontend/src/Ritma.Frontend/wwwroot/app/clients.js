// Müşteriler sekmesi: arama, liste, müşteri ekleme ve müşteri ayrıntısı (bilgiler + randevular).
import { apiGet, apiPost, apiPut } from "/shared/api.js";
import { h, clear, fill, showFieldErrors } from "/shared/dom.js";
import { isoDateOf, todayIso } from "/shared/dates.js";
import { formatPhone, formatShortDay, GENDER_OPTIONS } from "/shared/format.js";
import { openDialog, errorBox, showError, sharedPhoneNote } from "./appointment-dialog.js";
import { agendaList } from "./today.js";

let root;

export async function render(container) {
  root = container;
  await showList();
}

/** Müşteri bilgileri formunun alanları (ekleme ve düzenleme ortak). */
function clientFields(prefix, client = {}) {
  const field = (label, input) => h("div", { class: "field" }, h("label", { class: "field__label", for: input.id }, label), input);
  return [
    field("Ad soyad", h("input", { class: "field__input", id: `${prefix}-fullName`, name: "fullName", value: client.fullName ?? "", autocomplete: "off" })),
    h("div", { class: "form__row" },
      field("Doğum tarihi (isteğe bağlı)", h("input", { class: "field__input", id: `${prefix}-birthDate`, name: "birthDate", type: "date", max: todayIso(), value: client.birthDate ?? "" })),
      field("Cinsiyet (isteğe bağlı)", h("select", { class: "field__input", id: `${prefix}-gender`, name: "gender" },
        h("option", { value: "" }, "Seçin"),
        GENDER_OPTIONS.map((g) => h("option", { value: g.value, selected: g.value === client.gender }, g.label)))),
    ),
    h("div", { class: "form__row" },
      field("Telefon", h("input", { class: "field__input", id: `${prefix}-phone`, name: "phone", type: "tel", value: client.phone ? formatPhone(client.phone) : "", autocomplete: "off" })),
      field("E-posta (isteğe bağlı)", h("input", { class: "field__input", id: `${prefix}-email`, name: "email", type: "email", value: client.email ?? "", autocomplete: "off" })),
    ),
  ];
}

const formValues = (form) => Object.fromEntries([...form.querySelectorAll("[name]")].map((el) => [el.name, el.value]));

/** 409 (aynı telefon) yanıtında mevcut müşteriyi açan bağlantı. */
function duplicateLink(err, message, beforeOpen) {
  const id = err?.detail?.existingClientId;
  if (err?.status !== 409 || !id) return;
  message.append(" ", h("button", {
    class: "button button--ghost button--small",
    type: "button",
    onclick: () => {
      beforeOpen?.();
      showDetail(id);
    },
  }, "Müşteriyi aç"));
}

async function showList(initialQuery = "") {
  let timer;
  const list = h("ul", { class: "client-list", "aria-live": "polite" });
  const search = h("input", {
    class: "field__input",
    id: "client-search",
    type: "search",
    autocomplete: "off",
    placeholder: "Ad ya da telefon ile ara",
    value: initialQuery,
    oninput: () => {
      clearTimeout(timer);
      timer = setTimeout(() => load(search.value.trim()), 300);
    },
  });

  const load = async (query) => {
    const clients = await apiGet(`/api/clients?query=${encodeURIComponent(query)}`);
    clear(list);
    if (clients.length === 0) {
      list.append(h("li", { class: "panel__empty" }, query ? "Aramanızla eşleşen müşteri yok." : "Henüz müşteri yok."));
      return;
    }
    for (const c of clients) {
      list.append(h("li", {}, h("button", { class: "client-list__item", type: "button", onclick: () => showDetail(c.id) },
        h("span", { class: "client-list__name" }, c.fullName),
        h("span", { class: "client-list__phone" }, formatPhone(c.phone)),
      )));
    }
  };

  fill(root,
    h("div", { class: "panel__header" },
      h("h1", { class: "panel__title" }, "Müşteriler"),
      h("button", { class: "button", type: "button", onclick: openNewClient }, "Müşteri ekle"),
    ),
    h("div", { class: "field client-search" }, h("label", { class: "visually-hidden", for: search.id }, "Müşteri ara"), search),
    list,
  );
  await load(initialQuery);
}

function openNewClient() {
  openDialog("Müşteri ekle", (dialog, close) => {
    const message = errorBox();
    const form = h("form", {
      class: "form",
      novalidate: true,
      onsubmit: async (event) => {
        event.preventDefault();
        message.textContent = "";
        showFieldErrors(form, {});
        try {
          const created = await apiPost("/api/clients", formValues(form));
          close();
          showDetail(created.id);
        } catch (err) {
          showError(message, err);
          showFieldErrors(form, err.errors);
          duplicateLink(err, message, close);
        }
      },
    },
      clientFields("new"),
      message,
      h("div", { class: "form__actions" },
        h("button", { class: "button button--ghost", type: "button", onclick: close }, "Vazgeç"),
        h("button", { class: "button", type: "submit" }, "Kaydet"),
      ),
    );
    dialog.append(form);
    setTimeout(() => form.querySelector("input")?.focus());
  });
}

async function showDetail(id) {
  const { client, appointments } = await apiGet(`/api/clients/${id}`);
  const now = new Date();
  const rows = appointments.map((a) => ({ ...a, clientId: client.id, clientName: client.fullName }));
  const upcoming = rows.filter((a) => new Date(a.start) >= now);
  const past = rows.filter((a) => new Date(a.start) < now).reverse();
  const refresh = () => showDetail(id);
  const withDate = (a) => formatShortDay(isoDateOf(a.start));

  const message = errorBox();
  const saved = h("p", { class: "message", role: "status" });
  const shared = h("div", {}, client.sharesPhone ? sharedPhoneNote() : null);
  const form = h("form", {
    class: "form",
    novalidate: true,
    onsubmit: async (event) => {
      event.preventDefault();
      message.textContent = "";
      saved.textContent = "";
      showFieldErrors(form, {});
      try {
        const updated = await apiPut(`/api/clients/${id}`, formValues(form));
        fill(shared, updated.sharesPhone ? sharedPhoneNote() : null);
        saved.textContent = "Bilgiler kaydedildi.";
      } catch (err) {
        showError(message, err);
        showFieldErrors(form, err.errors);
        duplicateLink(err, message);
      }
    },
  },
    shared,
    clientFields("edit", client),
    message,
    saved,
    h("div", { class: "form__actions" }, h("button", { class: "button", type: "submit" }, "Bilgileri kaydet")),
  );

  const section = (title, items, empty) => h("section", { class: "client-detail__section" },
    h("h2", { class: "client-detail__heading" }, title),
    items.length ? agendaList(items, { onChange: refresh, showDate: withDate }) : h("p", { class: "muted" }, empty),
  );

  fill(root,
    h("button", { class: "button button--ghost button--small", type: "button", onclick: () => showList() }, "← Müşteri listesi"),
    h("div", { class: "panel__header client-detail__header" },
      h("h1", { class: "panel__title" }, client.fullName),
    ),
    h("div", { class: "client-detail" },
      h("section", { class: "client-detail__section" }, h("h2", { class: "client-detail__heading" }, "Bilgiler"), form),
      h("div", {},
        section("Gelecek randevular", upcoming, "Gelecek randevu yok."),
        section("Geçmiş randevular", past, "Geçmiş randevu yok."),
      ),
    ),
  );
  root.querySelector(".panel__title")?.setAttribute("tabindex", "-1");
  root.querySelector(".panel__title")?.focus();
}
