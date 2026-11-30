// API istemcisi: her zaman JSON gönderir (sunucu JSON olmayan yazma isteklerini reddeder),
// çerez aynı adresten otomatik gider. Hata durumunda ApiError fırlatır.

export class ApiError extends Error {
  constructor(status, body) {
    super(body?.title ?? "Bir sorun oldu, lütfen tekrar deneyin.");
    this.status = status;
    this.title = this.message;
    this.errors = body?.errors ?? {};
    this.detail = body?.detail ?? null;
  }
}

const LOGIN_PAGE = "/app/login.html";

async function request(method, path, body, { redirectOn401 = true } = {}) {
  let response;
  try {
    response = await fetch(path, {
      method,
      credentials: "same-origin",
      headers: body === undefined ? { Accept: "application/json" } : { "Content-Type": "application/json", Accept: "application/json" },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError(0, { title: "Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edin." });
  }

  if (response.status === 401 && redirectOn401) {
    location.assign(LOGIN_PAGE);
    throw new ApiError(401, { title: "Oturum açmanız gerekiyor." });
  }

  const text = await response.text();
  const data = text ? JSON.parse(text) : null;
  if (!response.ok) {
    throw new ApiError(response.status, data);
  }
  return data;
}

export const apiGet = (path, options) => request("GET", path, undefined, options);
export const apiPost = (path, body = {}, options) => request("POST", path, body, options);
export const apiPut = (path, body, options) => request("PUT", path, body, options);
