// Ayarlar sekmesi: haftalık çalışma saatleri, seans süresi ve rezervasyon linki.
import { apiGet, apiPut, ApiError } from "/shared/api.js";
import { h, showFieldErrors } from "/shared/dom.js";
import { session } from "./session.js";

const DAYS = [
  ["monday", "Pazartesi"],
  ["tuesday", "Salı"],
  ["wednesday", "Çarşamba"],
  ["thursday", "Perşembe"],
  ["friday", "Cuma"],
  ["saturday", "Cumartesi"],
  ["sunday", "Pazar"],
];

export async function render(container) {
  const settings = await apiGet("/api/settings");
  const message = h("p", { class: "message message--error", role: "alert" });
  const saved = h("p", { class: "message", role: "status" });

  const rows = DAYS.map(([key, label]) => {
    const range = settings.workingHours[key];
    const open = h("input", { type: "checkbox", id: `day-${key}-open`, checked: Boolean(range) });
    const start = h("input", { class: "field__input", type: "time", step: 300, id: `day-${key}-start`, value: range?.start ?? "09:00", "aria-label": `${label} başlangıç` });
    const end = h("input", { class: "field__input", type: "time", step: 300, id: `day-${key}-end`, value: range?.end ?? "17:00", "aria-label": `${label} bitiş` });
    const sync = () => {
      start.disabled = !open.checked;
      end.disabled = !open.checked;
    };
    open.addEventListener("change", sync);
    sync();
    return {
      key,
      read: () => (open.checked ? { start: start.value, end: end.value } : null),
      element: h("div", { class: "hours__row" },
        h("label", { class: "hours__day", for: open.id }, open, " ", label),
        start,
        h("span", { class: "hours__dash", "aria-hidden": "true" }, "–"),
        end),
    };
  });

  const sessionInput = h("input", {
    class: "field__input",
    id: "session-length",
    name: "sessionLengthMinutes",
    type: "number",
    min: 10,
    max: 240,
    step: 5,
    value: settings.sessionLengthMinutes,
  });

  const form = h("form", {
    class: "form settings",
    novalidate: true,
    onsubmit: async (event) => {
      event.preventDefault();
      message.textContent = "";
      saved.textContent = "";
      showFieldErrors(form, {});
      const workingHours = Object.fromEntries(rows.map((r) => [r.key, r.read()]));
      try {
        session.settings = await apiPut("/api/settings", {
          sessionLengthMinutes: Number(sessionInput.value),
          workingHours,
        });
        saved.textContent = "Ayarlar kaydedildi.";
      } catch (err) {
        message.textContent = err instanceof ApiError ? err.title : "Bir sorun oldu, lütfen tekrar deneyin.";
        if (err.errors?.workingHours) message.textContent += ` ${err.errors.workingHours}`;
        showFieldErrors(form, err.errors);
      }
    },
  },
    h("fieldset", { class: "hours" },
      h("legend", { class: "settings__legend" }, "Haftalık çalışma saatleri"),
      h("p", { class: "muted settings__hint" }, "Rezervasyon linkinde yalnızca bu saatler içindeki boş zamanlar gösterilir."),
      rows.map((r) => r.element)),
    h("div", { class: "field settings__session" },
      h("label", { class: "field__label", for: sessionInput.id }, "Seans süresi (dakika)"),
      sessionInput),
    message,
    saved,
    h("div", { class: "form__actions" }, h("button", { class: "button", type: "submit" }, "Ayarları kaydet")),
  );

  const linkStatus = h("p", { class: "muted", role: "status" });
  const link = h("input", { class: "field__input", id: "booking-url", readonly: true, value: settings.bookingUrl });

  container.append(
    h("div", { class: "panel__header" }, h("h1", { class: "panel__title" }, "Ayarlar")),
    h("section", { class: "settings__link" },
      h("h2", { class: "client-detail__heading" }, "Rezervasyon linkin"),
      h("p", { class: "muted" }, "Bu linki danışanlarınla paylaş; uygun saatlerinden birini kendileri seçsinler."),
      h("div", { class: "settings__copy" },
        h("label", { class: "visually-hidden", for: link.id }, "Rezervasyon linki"),
        link,
        h("button", {
          class: "button button--small",
          type: "button",
          onclick: async () => {
            try {
              await navigator.clipboard.writeText(link.value);
              linkStatus.textContent = "Link kopyalandı.";
            } catch {
              link.select();
              linkStatus.textContent = "Kopyalanamadı; link seçildi, Ctrl+C ile kopyalayın.";
            }
          },
        }, "Kopyala"),
        h("a", { class: "button button--ghost button--small", href: settings.bookingUrl, target: "_blank", rel: "noopener" }, "Aç"),
      ),
      linkStatus,
    ),
    form,
  );
}
