// Takvim sekmesi: haftalık (07:00–21:00 saat çizgileri) ve aylık görünüm.
import { apiGet } from "/shared/api.js";
import { h, clear } from "/shared/dom.js";
import { addDays, addMonths, isoDateOf, minutesOfDay, monthGrid, monthOf, startOfWeek, timeOf, todayIso } from "/shared/dates.js";
import { formatDayTitle, formatShortDay, formatTimeRange, monthName, statusLabel, weekdayShort } from "/shared/format.js";
import { openAppointmentDetail, openAppointmentForm, openDialog } from "./appointment-dialog.js";
import { agendaList } from "./today.js";

const DAY_START = 7 * 60;
const DAY_END = 21 * 60;
const PX_PER_MIN = 0.9;
const pad = (n) => String(n).padStart(2, "0");

// Sekmeler arasında geçince görünüm ve tarih korunur.
const state = { view: "week", anchor: todayIso() };
let root;

export async function render(container) {
  root = container;
  await draw();
}

function range() {
  if (state.view === "week") {
    const from = startOfWeek(state.anchor);
    return { from, to: addDays(from, 6) };
  }
  const { year, month } = monthOf(state.anchor);
  const grid = monthGrid(year, month);
  return { from: grid[0], to: grid[41], grid, year, month };
}

function title(r) {
  if (state.view === "month") return `${monthName(r.month)} ${r.year}`;
  const [fy] = r.from.split("-");
  return `${formatShortDay(r.from)} – ${formatShortDay(r.to)} ${fy}`;
}

function move(step) {
  state.anchor = state.view === "week" ? addDays(state.anchor, 7 * step) : addMonths(state.anchor, step);
  draw();
}

async function draw() {
  const r = range();
  const appointments = await apiGet(`/api/appointments?from=${r.from}&to=${r.to}`);
  const byDay = new Map();
  for (const a of appointments) {
    const day = isoDateOf(a.start);
    if (!byDay.has(day)) byDay.set(day, []);
    byDay.get(day).push(a);
  }

  const viewButton = (view, label) => h("button", {
    class: `button button--small ${state.view === view ? "" : "button--ghost"}`,
    type: "button",
    "aria-pressed": String(state.view === view),
    onclick: () => { state.view = view; draw(); },
  }, label);

  clear(root).append(
    h("div", { class: "panel__header calendar__toolbar" },
      h("h1", { class: "panel__title", id: "calendar-title", "aria-live": "polite" }, title(r)),
      h("div", { class: "calendar__controls" },
        h("div", { class: "calendar__group", role: "group", "aria-label": "Görünüm" }, viewButton("week", "Haftalık"), viewButton("month", "Aylık")),
        h("div", { class: "calendar__group", role: "group", "aria-label": "Dönem" },
          h("button", { class: "button button--ghost button--small", type: "button", onclick: () => move(-1), "aria-label": "Önceki dönem" }, "‹"),
          h("button", { class: "button button--ghost button--small", type: "button", onclick: () => { state.anchor = todayIso(); draw(); } }, "Bugün"),
          h("button", { class: "button button--ghost button--small", type: "button", onclick: () => move(1), "aria-label": "Sonraki dönem" }, "›"),
        ),
      ),
    ),
    state.view === "week" ? weekView(r.from, byDay) : monthView(r, byDay),
  );
}

function weekView(from, byDay) {
  const today = todayIso();
  const height = (DAY_END - DAY_START) * PX_PER_MIN;
  const hours = [];
  for (let m = DAY_START; m <= DAY_END; m += 60) hours.push(m);

  const gutter = h("div", { class: "week__gutter", style: `height:${height}px`, "aria-hidden": "true" },
    hours.map((m) => h("span", { class: "week__hour", style: `top:${(m - DAY_START) * PX_PER_MIN}px` }, `${pad(m / 60)}:00`)));

  const columns = Array.from({ length: 7 }, (_, i) => {
    const date = addDays(from, i);
    const list = byDay.get(date) ?? [];
    const early = list.filter((a) => minutesOfDay(a.end) <= DAY_START);
    const late = list.filter((a) => minutesOfDay(a.start) >= DAY_END);
    const visible = list.filter((a) => !early.includes(a) && !late.includes(a));

    const outside = (items, label, where) => items.length
      ? h("button", {
        class: `week__outside week__outside--${where}`,
        type: "button",
        onclick: () => openDialog(`${formatDayTitle(date)} · ${label}`, (dialog, close) =>
          dialog.append(agendaList(items, { onChange: () => { close(); draw(); } }))),
      }, `+${items.length} ${label}`)
      : null;

    const body = h("div", {
      class: "week__body",
      style: `height:${height}px`,
      dataset: { date },
      onclick: (event) => {
        if (event.target !== body) return;
        const y = event.clientY - body.getBoundingClientRect().top;
        const minutes = Math.min(DAY_END - 30, Math.max(DAY_START, DAY_START + Math.floor(y / PX_PER_MIN / 30) * 30));
        openAppointmentForm({ date, start: `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`, onSaved: draw });
      },
    },
    outside(early, "erken", "early"),
    outside(late, "geç", "late"),
    hours.map((m) => h("span", { class: "week__line", style: `top:${(m - DAY_START) * PX_PER_MIN}px`, "aria-hidden": "true" })),
    visible.map((a) => {
      const start = Math.max(DAY_START, minutesOfDay(a.start));
      const end = Math.min(DAY_END, minutesOfDay(a.end));
      return h("button", {
        class: `week__event week__event--${a.status}`,
        type: "button",
        style: `top:${(start - DAY_START) * PX_PER_MIN}px;height:${Math.max(18, (end - start) * PX_PER_MIN)}px`,
        "aria-label": `${formatTimeRange(a.start, a.end)} ${a.clientName}, ${statusLabel(a.status)}`,
        onclick: () => openAppointmentDetail(a, { onChange: draw }),
      }, h("span", { class: "week__event-time" }, timeOf(a.start)), " ", a.clientName);
    }));

    return h("div", { class: `week__day ${date === today ? "week__day--today" : ""}` },
      h("div", { class: "week__head" },
        h("span", { class: "week__weekday" }, weekdayShort(date)),
        h("span", { class: "week__date" }, formatShortDay(date)),
        h("button", {
          class: "week__add",
          type: "button",
          "aria-label": `${formatDayTitle(date)} için randevu ekle`,
          onclick: () => openAppointmentForm({ date, onSaved: draw }),
        }, "+"),
      ),
      body,
    );
  });

  return h("div", { class: "calendar week", role: "region", "aria-label": "Haftalık takvim", tabindex: "0" },
    h("div", { class: "week__grid" }, h("div", { class: "week__corner" }, gutter), columns));
}

function monthView(r, byDay) {
  const today = todayIso();
  return h("div", { class: "calendar month", role: "region", "aria-label": "Aylık takvim" },
    h("div", { class: "month__grid" },
      r.grid.slice(0, 7).map((d) => h("div", { class: "month__weekday", "aria-hidden": "true" }, weekdayShort(d))),
      r.grid.map((date) => {
        const list = (byDay.get(date) ?? []).filter((a) => a.status !== "Cancelled");
        const inMonth = monthOf(date).month === r.month;
        return h("button", {
          class: `month__day ${inMonth ? "" : "month__day--outside"} ${date === today ? "month__day--today" : ""}`,
          type: "button",
          dataset: { date },
          "aria-label": `${formatDayTitle(date)}, ${list.length} randevu. Randevu ekle`,
          onclick: () => openAppointmentForm({ date, onSaved: draw }),
        },
        h("span", { class: "month__number" }, String(Number(date.slice(8)))),
        list.length ? h("span", { class: "month__count" }, `${list.length} randevu`) : null,
        list.slice(0, 2).map((a) => h("span", { class: "month__time" }, timeOf(a.start))));
      }),
    ));
}
