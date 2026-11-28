// Erken erişim formu: formu sayfadan ayrılmadan gönderir ve sonucu aynı yerde gösterir.
// Form servisi adresi index.html içinde .signup__form öğesinin action değerine yazılır.
(function () {
  "use strict";

  var MESSAGES = {
    sending: "Gönderiliyor…",
    success: "Teşekkürler, listedesin! Ritma hazır olduğunda ilk sana haber vereceğiz.",
    notConfigured: "Kayıt henüz açık değil. Çok yakında burada olacak.",
    error: "Bir sorun oldu, kaydın alınamadı. Lütfen biraz sonra tekrar dene."
  };

  function isEndpointConfigured(action) {
    return typeof action === "string" && action.indexOf("https://") === 0;
  }

  async function submitSignup(form, fetchFn) {
    var action = form.getAttribute("action");
    if (!isEndpointConfigured(action)) {
      return "not-configured";
    }
    try {
      var response = await fetchFn(action, {
        method: "POST",
        body: new FormData(form),
        headers: { Accept: "application/json" }
      });
      return response.ok ? "success" : "error";
    } catch (err) {
      return "error";
    }
  }

  function initSignupForm(form, fetchFn) {
    fetchFn = fetchFn || window.fetch.bind(window);
    var button = form.querySelector(".signup__submit");
    var status = form.querySelector(".signup__status");
    var sending = false;

    form.addEventListener("submit", async function (event) {
      event.preventDefault();
      if (sending) {
        return;
      }
      sending = true;
      button.disabled = true;
      status.classList.remove("signup__status--error");
      status.textContent = MESSAGES.sending;

      var result = await submitSignup(form, fetchFn);

      if (result === "success") {
        var success = document.createElement("p");
        success.className = "signup__success";
        success.tabIndex = -1;
        success.textContent = MESSAGES.success;
        form.replaceWith(success);
        success.focus();
        return;
      }

      status.textContent = result === "not-configured" ? MESSAGES.notConfigured : MESSAGES.error;
      status.classList.add("signup__status--error");
      button.disabled = false;
      sending = false;
    });
  }

  window.RitmaSignup = {
    isEndpointConfigured: isEndpointConfigured,
    submitSignup: submitSignup,
    initSignupForm: initSignupForm
  };

  var pageForm = document.querySelector(".signup__form");
  if (pageForm) {
    initSignupForm(pageForm);
  }
})();
