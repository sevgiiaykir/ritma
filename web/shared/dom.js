// Küçük DOM yardımcısı: metinler her zaman textContent ile eklenir (HTML enjeksiyonu olmaz).
//   h("button", { class: "button", onclick: fn, "aria-label": "Kapat" }, "Kapat")

export function h(tag, attrs = {}, ...children) {
  const el = document.createElement(tag);
  for (const [key, value] of Object.entries(attrs ?? {})) {
    if (value === undefined || value === null || value === false) continue;
    if (key.startsWith("on") && typeof value === "function") {
      el.addEventListener(key.slice(2), value);
    } else if (key === "class") {
      el.className = value;
    } else if (key === "dataset") {
      Object.assign(el.dataset, value);
    } else if (key in el && typeof value !== "string") {
      el[key] = value;
    } else {
      el.setAttribute(key, value === true ? "" : value);
    }
  }
  append(el, children);
  return el;
}

function append(el, children) {
  for (const child of children.flat()) {
    if (child === null || child === undefined || child === false) continue;
    el.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
}

export function clear(el) {
  el.replaceChildren();
  return el;
}

/**
 * Kabın içeriğini verilen çocuklarla değiştirir. null/undefined/false atlanır;
 * yerleşik append() bunları "null" metnine çevirdiği için doğrudan kullanılmamalı.
 */
export function fill(el, ...children) {
  el.replaceChildren();
  append(el, children);
  return el;
}

/** Alan hatalarını ilgili `.field` içinde gösterir; anahtar alanın `name` değeridir. */
export function showFieldErrors(form, errors = {}) {
  form.querySelectorAll(".field__error").forEach((e) => e.remove());
  form.querySelectorAll("[aria-invalid]").forEach((e) => e.removeAttribute("aria-invalid"));
  for (const [name, message] of Object.entries(errors)) {
    const input = form.querySelector(`[name="${name}"]`);
    const field = input?.closest(".field");
    if (!input || !field) continue;
    const id = `${input.id || name}-error`;
    input.setAttribute("aria-invalid", "true");
    input.setAttribute("aria-describedby", id);
    field.append(h("p", { class: "field__error", id }, message));
  }
}
