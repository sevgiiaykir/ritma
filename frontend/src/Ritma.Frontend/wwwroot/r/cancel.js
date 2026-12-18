// Danışanın iptal sayfası: /r/iptal/{token}.
import { apiGet, apiPost, ApiError } from "/shared/api.js";
import { h, clear, fill } from "/shared/dom.js";
import { isoDateOf, timeOf } from "/shared/dates.js";
import { formatDayTitle } from "/shared/format.js";
import { showLoadError } from "/r/page-error.js";

const root = document.getElementById("cancel");
const token = decodeURIComponent(location.pathname.replace(/^\/r\/iptal\//, "").replace(/\/$/, ""));
const NO_REDIRECT = { redirectOn401: false };

async function start() {
  let booking;
  try {
    booking = await apiGet(`/api/public/bookings/${encodeURIComponent(token)}`, NO_REDIRECT);
  } catch (err) {
    showLoadError(root, err, {
      title: "Randevu bulunamadı.",
      hint: "İptal linkini eksiksiz kopyaladığınızdan emin olun.",
    }, start);
    return;
  }
  draw(booking);
}

function draw(b, notice) {
  const message = h("p", { class: "message", role: "status" }, notice ?? "");
  const error = h("p", { class: "message message--error", role: "alert" });
  const statusText = b.status === "Cancelled"
    ? "Bu randevu iptal edilmiş."
    : !b.canCancel
      ? "Bu randevu artık iptal edilemiyor."
      : null;

  fill(root,
    h("p", { class: "booking__eyebrow" }, "Randevu"),
    h("h1", { class: "booking__title" }, `${formatDayTitle(isoDateOf(b.start))}, ${timeOf(b.start)}`),
    h("p", {}, `${b.providerName} ile ${timeOf(b.start)}–${timeOf(b.end)} arası görüşme.`),
    message,
    error,
    statusText ? h("p", { class: "muted" }, statusText) : null,
    b.canCancel
      ? h("button", {
        class: "button button--danger",
        type: "button",
        onclick: async (event) => {
          if (!confirm("Randevunuz iptal edilsin mi?")) return;
          event.currentTarget.disabled = true;
          try {
            await apiPost(`/api/public/bookings/${encodeURIComponent(token)}/cancel`, {}, NO_REDIRECT);
            const updated = await apiGet(`/api/public/bookings/${encodeURIComponent(token)}`, NO_REDIRECT);
            draw(updated, "Randevunuz iptal edildi. Bu saat başka danışanlara açıldı.");
          } catch (err) {
            error.textContent = err instanceof ApiError ? err.title : "Bir sorun oldu, lütfen tekrar deneyin.";
            event.currentTarget.disabled = false;
          }
        },
      }, "Randevuyu iptal et")
      : null,
  );
}

start();
