// Yazarak randevu: cümleden hazırlanan taslakla "Randevu ekle" formunu açar. Kendisi hiçbir şey kaydetmez.
import { apiPost, ApiError } from "/shared/api.js";
import { h } from "/shared/dom.js";
import { errorBox, openAppointmentForm, showError } from "./appointment-dialog.js";

export function textAppointmentBox({ onSaved, post = apiPost, openForm = openAppointmentForm }) {
  let pending = false;
  const message = errorBox();
  const status = h("p", { class: "text-appointment__note", role: "status" });
  const text = h("input", {
    class: "field__input",
    id: "text-appointment",
    name: "text",
    type: "text",
    maxlength: "300",
    autocomplete: "off",
    placeholder: "Ayşe'yi yarın 15.00'e al",
    "aria-describedby": "text-appointment-note",
  });
  const submit = h("button", { class: "button", type: "submit" }, "Hazırla");

  const root = h("form", {
    class: "text-appointment",
    novalidate: true,
    onsubmit: async (event) => {
      event.preventDefault();
      if (pending) return;
      const sentence = text.value.trim();
      if (!sentence) {
        text.focus();
        return;
      }

      pending = true;
      message.textContent = "";
      status.textContent = "Hazırlanıyor…";
      const hadFocus = document.activeElement === submit;
      submit.disabled = true;
      let draft = null;
      try {
        draft = await post("/api/appointments/draft", { text: sentence });
      } catch (err) {
        showError(message, err);
        if (err instanceof ApiError && err.errors.text) message.textContent = err.errors.text;
      } finally {
        pending = false;
        submit.disabled = false;
        status.textContent = "";
      }

      // Beklerken sekme değiştiyse ya da başka bir kutu açıldıysa kullanıcının önüne form çıkarılmaz.
      if (!root.isConnected || document.querySelector("dialog[open]")) return;
      // Kapanan buton odağı kaybeder; form kapanınca da odak buraya dönsün diye önceden geri verilir.
      if (hadFocus && document.activeElement === document.body) submit.focus();
      if (draft) openForm({ draft: { ...draft, text: sentence }, onSaved });
    },
  },
    h("label", { class: "field__label", for: text.id }, "Yazarak randevu ekle"),
    h("div", { class: "text-appointment__row" }, text, submit),
    h("p", { class: "text-appointment__note", id: "text-appointment-note" }, "Deneme özelliği: gerçek danışan bilgisi yazmayın."),
    status,
    message,
  );
  return root;
}
