// Danışanın rezervasyon sayfası: /r/{slug}. Gün → saat → bilgiler → onay ve iptal linki.
import { apiGet, apiPost, ApiError } from "/shared/api.js";
import { h, clear, fill, showFieldErrors } from "/shared/dom.js";
import { isoDateOf, timeOf } from "/shared/dates.js";
import { formatDayTitle, formatShortDay, weekdayShort } from "/shared/format.js";
import { showLoadError } from "/r/page-error.js";

const root = document.getElementById("booking");
const slug = decodeURIComponent(location.pathname.replace(/^\/r\//, "").replace(/\/$/, ""));
const NO_REDIRECT = { redirectOn401: false };

const state = { provider: null, days: [], date: null, start: null };

async function start() {
  try {
    state.provider = await apiGet(`/api/public/providers/${encodeURIComponent(slug)}`, NO_REDIRECT);
    document.title = `${state.provider.displayName} için randevu al — Ritma`;
    await loadSlots();
  } catch (err) {
    showLoadError(root, err, {
      title: "Bu rezervasyon linki bulunamadı.",
      hint: "Linki size gönderen kişiden kontrol etmesini isteyin.",
    }, start);
  }
}

async function loadSlots(notice) {
  state.days = await apiGet(`/api/public/providers/${encodeURIComponent(slug)}/slots`, NO_REDIRECT);
  if (!state.days.some((d) => d.date === state.date && d.starts.length)) {
    state.date = state.days.find((d) => d.starts.length)?.date ?? null;
  }
  state.start = null;
  draw(notice);
}

function draw(notice) {
  const day = state.days.find((d) => d.date === state.date);
  const noticeBox = h("p", { class: "message message--error", role: "alert" }, notice ?? "");

  const dayButtons = h("div", { class: "booking__days", role: "group", "aria-label": "Gün seçin" },
    state.days.map((d) => h("button", {
      class: "booking__day",
      type: "button",
      disabled: d.starts.length === 0,
      "aria-pressed": String(d.date === state.date),
      "aria-label": `${formatDayTitle(d.date)}${d.starts.length ? `, ${d.starts.length} boş saat` : ", boş saat yok"}`,
      dataset: { date: d.date },
      onclick: () => { state.date = d.date; state.start = null; draw(); },
    },
    h("span", { class: "booking__weekday" }, weekdayShort(d.date)),
    h("span", { class: "booking__date" }, formatShortDay(d.date)))));

  const times = day
    ? h("div", { class: "booking__times", role: "group", "aria-label": `${formatDayTitle(day.date)} boş saatler` },
      day.starts.map((s) => h("button", {
        class: "booking__time",
        type: "button",
        "aria-pressed": String(s === state.start),
        onclick: () => {
          state.start = s;
          draw();
          root.querySelector("#b-fullName")?.focus();
        },
      }, timeOf(s))))
    : h("p", { class: "panel__empty" }, "Önümüzdeki iki hafta için boş saat kalmadı.");

  fill(root,
    h("p", { class: "booking__eyebrow" }, "Randevu al"),
    h("h1", { class: "booking__title" }, state.provider.displayName),
    h("p", { class: "muted" }, `Seans süresi ${state.provider.sessionLengthMinutes} dakika.`),
    noticeBox,
    h("h2", { class: "booking__step" }, "1. Gün seçin"),
    dayButtons,
    h("h2", { class: "booking__step" }, "2. Saat seçin"),
    times,
    state.start ? detailsForm() : null,
  );
}

function detailsForm() {
  const message = h("p", { class: "message message--error", role: "alert" });
  const field = (label, attrs) => h("div", { class: "field" },
    h("label", { class: "field__label", for: attrs.id }, label),
    h("input", { class: "field__input", ...attrs }));

  const form = h("form", {
    class: "form booking__form",
    novalidate: true,
    onsubmit: async (event) => {
      event.preventDefault();
      message.textContent = "";
      showFieldErrors(form, {});
      const body = Object.fromEntries(new FormData(form));
      const button = form.querySelector("button[type=submit]");
      button.disabled = true;
      try {
        const booked = await apiPost(`/api/public/providers/${encodeURIComponent(slug)}/bookings`, { start: state.start, ...body }, NO_REDIRECT);
        confirmation(booked);
      } catch (err) {
        button.disabled = false;
        if (err instanceof ApiError && err.status === 409) {
          await loadSlots(err.title);
          return;
        }
        message.textContent = err instanceof ApiError ? err.title : "Bir sorun oldu, lütfen tekrar deneyin.";
        showFieldErrors(form, err.errors);
      }
    },
  },
    h("h2", { class: "booking__step" }, `3. Bilgileriniz · ${formatDayTitle(state.date)}, ${timeOf(state.start)}`),
    field("Ad soyad", { id: "b-fullName", name: "fullName", autocomplete: "name", required: true }),
    field("Cep telefonu", { id: "b-phone", name: "phone", type: "tel", autocomplete: "tel", placeholder: "05xx xxx xx xx", required: true }),
    field("E-posta (isteğe bağlı)", { id: "b-email", name: "email", type: "email", autocomplete: "email" }),
    message,
    h("button", { class: "button", type: "submit" }, "Randevu al"),
  );
  return form;
}

function confirmation(booked) {
  const status = h("p", { class: "muted", role: "status" });
  const link = h("input", { class: "field__input", id: "cancel-url", readonly: true, value: booked.cancelUrl });
  fill(root,
    h("p", { class: "booking__eyebrow" }, "Randevunuz alındı"),
    h("h1", { class: "booking__title", tabindex: "-1" }, `${formatDayTitle(isoDateOf(booked.start))}, ${timeOf(booked.start)}`),
    h("p", {}, `${state.provider.displayName} ile ${timeOf(booked.start)}–${timeOf(booked.end)} arası görüşmeniz planlandı.`),
    h("div", { class: "booking__cancel" },
      h("label", { class: "field__label", for: link.id }, "Gelemeyecek olursanız bu linkten iptal edebilirsiniz. Linki saklayın:"),
      h("div", { class: "settings__copy" },
        link,
        h("button", {
          class: "button button--small",
          type: "button",
          onclick: async () => {
            try {
              await navigator.clipboard.writeText(link.value);
              status.textContent = "Link kopyalandı.";
            } catch {
              link.select();
              status.textContent = "Kopyalanamadı; link seçildi, Ctrl+C ile kopyalayın.";
            }
          },
        }, "Kopyala")),
      status),
  );
  root.querySelector(".booking__title").focus();
}

start();
