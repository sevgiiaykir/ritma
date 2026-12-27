// Google'dan dönüş: kodu API'ye verir, gerekirse hesabı bağlamak için parolayı bir kez sorar.
import { ApiError } from "/shared/api.js";
import { fill, h } from "/shared/dom.js";

const PANEL = "/app/";
const LOGIN = "/app/login.html";
const FAILED = "Google ile giriş tamamlanamadı, lütfen tekrar deneyin.";

const titleOf = (err) => (err instanceof ApiError ? err.title : "Bir sorun oldu, lütfen tekrar deneyin.");

/**
 * root: içeriğin yazılacağı kap. search: adresin sorgu kısmı. cleanUrl: tek kullanımlık kodu adres çubuğundan siler.
 */
export async function runGoogleReturn(root, search, { get, post, go, cleanUrl }) {
  const params = new URLSearchParams(search);
  const code = params.get("code");
  const error = params.get("error");

  // Sayfa yenilendi ya da doğrudan açıldı: işlenecek bir dönüş yok.
  if (!code && !error) {
    try {
      await get("/api/auth/me");
      go(PANEL);
    } catch {
      go(LOGIN);
    }
    return;
  }

  cleanUrl();
  if (error) {
    showError(root, error === "access_denied" ? "Google ile giriş iptal edildi." : FAILED);
    return;
  }

  try {
    const result = await post("/api/auth/google/callback", { code, state: params.get("state") ?? "" });
    if (result.status === "passwordRequired") {
      showPasswordForm(root, result.email, { post, go });
    } else {
      go(PANEL);
    }
  } catch (err) {
    showError(root, titleOf(err));
  }
}

function showError(root, text) {
  fill(root,
    h("h1", { class: "auth__title" }, "Giriş yapılamadı"),
    h("p", { class: "message message--error", role: "alert" }, text),
    h("p", { class: "auth__switch" }, h("a", { href: LOGIN }, "Giriş sayfasına dön")));
}

function showPasswordForm(root, email, { post, go }) {
  const message = h("p", { class: "message message--error", role: "alert" });
  const password = h("input", {
    class: "field__input", id: "password", name: "password", type: "password", autocomplete: "current-password", required: true,
  });
  const button = h("button", { class: "button", type: "submit" }, "Hesabımı bağla");

  async function submit(event) {
    event.preventDefault();
    message.textContent = "";
    button.disabled = true;
    try {
      await post("/api/auth/google/link", { password: password.value });
      go(PANEL);
    } catch (err) {
      // Bağlama süresi (10 dakika) doldu: bu formla artık bağlanamaz, baştan başlanmalı.
      if (err instanceof ApiError && err.status === 400) {
        showError(root, err.title);
        return;
      }
      message.textContent = titleOf(err);
      button.disabled = false;
      password.select();
    }
  }

  fill(root,
    h("h1", { class: "auth__title" }, "Hesabını bağla"),
    h("p", { class: "auth__intro" },
      h("strong", {}, email), " adresiyle açılmış bir Ritma hesabın var. Google'a bağlamak için parolanı bir kez gir; sonraki girişlerde Google yeterli olacak."),
    h("form", { class: "form", novalidate: true, onsubmit: submit },
      // Parola yöneticileri doğru kaydı bulabilsin diye.
      h("input", { type: "text", name: "username", autocomplete: "username", value: email, hidden: true }),
      h("div", { class: "field" }, h("label", { class: "field__label", for: "password" }, "Parola"), password),
      message,
      button),
    h("p", { class: "auth__switch" }, h("a", { href: LOGIN }, "Vazgeç ve giriş sayfasına dön")));
  password.focus();
}
