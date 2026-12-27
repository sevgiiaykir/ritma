// Google'dan dönülen sayfa. İş google-return.js içindedir; burada yalnızca gerçek tarayıcıya bağlanır.
import { apiGet, apiPost } from "/shared/api.js";
import { runGoogleReturn } from "./google-return.js";

runGoogleReturn(document.getElementById("google-return"), location.search, {
  get: (path) => apiGet(path, { redirectOn401: false }),
  post: (path, body) => apiPost(path, body, { redirectOn401: false }),
  // replace: geri tuşu kullanılmış dönüş adresine götürmesin.
  go: (url) => location.replace(url),
  cleanUrl: () => history.replaceState(null, "", location.pathname),
});
