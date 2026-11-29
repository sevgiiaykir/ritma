// Panel iskeleti: oturum kontrolü, sekmeler (WAI-ARIA tabs) ve adres çubuğundaki #sekme ile yönlendirme.
import { apiPost } from "/shared/api.js";
import { h, clear } from "/shared/dom.js";
import { loadSession, session } from "./session.js";

const TABS = [
  { id: "today", label: "Bugün" },
  { id: "clients", label: "Müşteriler" },
  { id: "calendar", label: "Takvim" },
  { id: "settings", label: "Ayarlar" },
];

const tablist = document.getElementById("tabs");
const panel = document.getElementById("panel");
const buttons = new Map();

function buildTabs() {
  for (const tab of TABS) {
    const button = h("button", {
      class: "tabs__tab",
      type: "button",
      role: "tab",
      id: `tab-${tab.id}`,
      "aria-controls": "panel",
      "aria-selected": "false",
      tabindex: "-1",
      onclick: () => (location.hash = tab.id),
    }, tab.label);
    buttons.set(tab.id, button);
    tablist.append(button);
  }

  // Ok tuşları, Home ve End ile sekmeler arasında gezinme.
  tablist.addEventListener("keydown", (event) => {
    const ids = TABS.map((t) => t.id);
    const current = ids.indexOf(currentTab());
    const next = {
      ArrowRight: (current + 1) % ids.length,
      ArrowLeft: (current - 1 + ids.length) % ids.length,
      Home: 0,
      End: ids.length - 1,
    }[event.key];
    if (next === undefined) return;
    event.preventDefault();
    markSelected(ids[next]);
    buttons.get(ids[next]).focus();
    location.hash = ids[next];
  });

  panel.setAttribute("role", "tabpanel");
  panel.setAttribute("tabindex", "0");
}

const currentTab = () => {
  const id = location.hash.slice(1);
  return TABS.some((t) => t.id === id) ? id : "today";
};

function markSelected(id) {
  for (const [tabId, button] of buttons) {
    const selected = tabId === id;
    button.setAttribute("aria-selected", String(selected));
    button.tabIndex = selected ? 0 : -1;
  }
  panel.setAttribute("aria-labelledby", `tab-${id}`);
}

let renderToken = 0;

async function showTab() {
  const id = currentTab();
  const token = ++renderToken;
  markSelected(id);
  clear(panel).append(h("p", { class: "panel__loading" }, "Yükleniyor…"));

  try {
    const module = await import(`./${id}.js`);
    if (token !== renderToken) return;
    clear(panel);
    await module.render(panel);
  } catch (err) {
    if (token !== renderToken) return;
    clear(panel).append(h("p", { class: "message message--error", role: "alert" }, err?.title ?? "Bu bölüm yüklenemedi."));
  }
}

async function start() {
  await loadSession();
  document.getElementById("provider-name").textContent = session.me.displayName;
  document.getElementById("logout").addEventListener("click", async () => {
    await apiPost("/api/auth/logout", {}, { redirectOn401: false }).catch(() => {});
    location.assign("/app/login.html");
  });

  buildTabs();
  window.addEventListener("hashchange", showTab);
  await showTab();
}

start().catch(() => {
  // api.js 401'de giriş sayfasına yönlendirir; diğer hatalarda kısa bir mesaj göster.
  clear(panel).append(h("p", { class: "message message--error", role: "alert" }, "Panel açılamadı. Sayfayı yenileyin."));
});

/** Sekmeler veri değiştiğinde görünen sekmeyi yeniden çizmek için çağırır. */
export const refresh = () => showTab();
