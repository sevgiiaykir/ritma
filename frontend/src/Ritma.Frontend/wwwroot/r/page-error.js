// Danışan sayfaları ilk açılışta veri alamazsa: yalnızca 404 "bulunamadı" demektir.
// Diğer hatalar (sunucuya ulaşılamadı, 502/503/504, istek sınırı) geçici sayılır ve tekrar denenebilir.
import { h, fill } from "/shared/dom.js";

export function showLoadError(root, err, notFound, retry) {
  if (err?.status === 404) {
    fill(root,
      h("h1", { class: "booking__title" }, notFound.title),
      h("p", { class: "muted" }, notFound.hint),
    );
    return;
  }

  fill(root,
    h("h1", { class: "booking__title" }, "Sayfa şu anda açılamadı."),
    h("p", { class: "message message--error", role: "alert" }, err?.title ?? "Bir sorun oldu, lütfen tekrar deneyin."),
    h("p", { class: "muted" }, "Linkiniz geçerli olabilir; birkaç dakika sonra tekrar deneyin."),
    h("button", { class: "button", type: "button", onclick: retry }, "Tekrar dene"),
  );
}
