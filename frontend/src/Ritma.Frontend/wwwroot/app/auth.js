// Giriş ve kayıt sayfaları. Başarılı olunca panele (/app/) geçer.
import { apiGet, apiPost, ApiError } from "/shared/api.js";
import { showFieldErrors } from "/shared/dom.js";
import { initGoogleButton } from "./google-button.js";

const form = document.getElementById("auth-form");
const message = document.getElementById("form-message");
const mode = form.dataset.mode;

initGoogleButton(document.getElementById("google-sign-in"));

// Zaten oturum açıksa doğrudan panele geç.
apiGet("/api/auth/me", { redirectOn401: false })
  .then(() => location.replace("/app/"))
  .catch(() => {});

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  const button = form.querySelector("button[type=submit]");
  const data = Object.fromEntries(new FormData(form));
  message.textContent = "";
  showFieldErrors(form, {});
  button.disabled = true;

  try {
    await apiPost(`/api/auth/${mode}`, data, { redirectOn401: false });
    location.assign("/app/");
  } catch (err) {
    if (err instanceof ApiError) {
      message.textContent = err.title;
      showFieldErrors(form, err.errors);
    } else {
      message.textContent = "Bir sorun oldu, lütfen tekrar deneyin.";
    }
    button.disabled = false;
  }
});
