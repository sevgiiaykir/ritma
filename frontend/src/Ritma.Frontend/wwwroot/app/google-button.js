// "Google ile devam et" butonu. Özellik API'de kapalıysa gizli kalır; parola formu hiçbir durumda etkilenmez.
import { apiGet, apiPost, ApiError } from "/shared/api.js";
import { fill, h } from "/shared/dom.js";

// Canlıda uyuyan API ilk isteğe geç cevap verir; durum birkaç kez sorulur.
const ATTEMPTS = 4;
const RETRY_DELAY_MS = 3000;

const browser = {
  get: (path) => apiGet(path, { redirectOn401: false }),
  post: (path, body) => apiPost(path, body, { redirectOn401: false }),
  go: (url) => location.assign(url),
  wait: (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
};

/** `deps` yalnızca testlerde verilir. */
export async function initGoogleButton(container, deps = browser) {
  const enabled = await readStatus(deps);
  if (enabled === null) {
    // Google ile açılan hesabın parolası yoktur; buton sessizce kaybolursa o kişi giremez.
    fill(container,
      h("p", { class: "message", role: "status" }, "Google ile giriş şu anda yüklenemedi."),
      h("button", {
        class: "button button--ghost",
        type: "button",
        onclick: (event) => {
          event.currentTarget.disabled = true;
          initGoogleButton(container, deps);
        },
      }, "Tekrar dene"),
      divider());
  } else if (enabled) {
    showButton(container, deps);
  }
  container.hidden = enabled === false;
}

/** Özellik açıksa true, kapalıysa false, öğrenilemezse null. */
async function readStatus({ get, wait }) {
  for (let attempt = 1; ; attempt++) {
    try {
      return (await get("/api/auth/google")).enabled;
    } catch (err) {
      // 404: API'nin bu özelliği henüz tanımayan eski sürümü çalışıyor.
      if (err instanceof ApiError && err.status === 404) return false;
      if (attempt === ATTEMPTS) return null;
    }
    await wait(RETRY_DELAY_MS);
  }
}

function showButton(container, { post, go }) {
  const message = h("p", { class: "message message--error", role: "alert" });
  const button = h("button", { class: "button button--ghost", type: "button", onclick: start }, "Google ile devam et");

  async function start() {
    button.disabled = true;
    message.textContent = "";
    try {
      const { url } = await post("/api/auth/google/start");
      go(url);
    } catch (err) {
      message.textContent = err instanceof ApiError ? err.title : "Bir sorun oldu, lütfen tekrar deneyin.";
      button.disabled = false;
    }
  }

  // Google'dan geri tuşuyla dönülünce tarayıcı sayfayı eski hâliyle gösterebilir; buton yeniden kullanılabilsin.
  window.addEventListener("pageshow", (event) => {
    if (event.persisted) button.disabled = false;
  });

  fill(container, button, message, divider());
}

const divider = () => h("p", { class: "auth__divider" }, "ya da");
