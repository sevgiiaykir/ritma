// Randevular sekmesi: bu haftanın randevuları (yeniden eskiye) ve "Randevu ekle".
import { apiGet } from "/shared/api.js";
import { h } from "/shared/dom.js";
import { isoDateOf, sortAppointmentsByStart, todayIso, weekRangeOf } from "/shared/dates.js";
import { formatShortDay, formatTimeRange, statusLabel } from "/shared/format.js";
import { openAppointmentDetail, openAppointmentForm } from "./appointment-dialog.js";
import { session } from "./session.js";
import { textAppointmentBox } from "./text-appointment.js";

/** Randevu satırları; Randevular ve müşteri ayrıntısı kullanır. */
export function agendaList(appointments, { onChange, showDate = null, sort = "desc" } = {}) {
  const today = todayIso();
  const ordered = sort === "none" ? appointments : sortAppointmentsByStart(appointments, sort);
  return h("ul", { class: "agenda" },
    ordered.map((a) => {
      const date = isoDateOf(a.start);
      const isCancelled = a.status === "Cancelled";
      const isToday = date === today && !isCancelled;
      const isPast = date < today && !isCancelled;
      const classes = ["agenda__item", `agenda__item--${a.status}`];
      if (isToday) classes.push("agenda__item--today");
      if (isPast) classes.push("agenda__item--past");

      return h("li", {},
        h("button", {
          class: classes.join(" "),
          type: "button",
          dataset: { date, start: a.start },
          onclick: () => openAppointmentDetail(a, { onChange }),
        },
        h("span", { class: "agenda__time" },
          showDate ? `${showDate(a)} ${formatTimeRange(a.start, a.end)}` : formatTimeRange(a.start, a.end),
          isToday ? h("span", { class: "agenda__today" }, "Bugün") : null),
        h("span", { class: "agenda__name" }, a.clientName),
        h("span", { class: `status status--${a.status}` }, statusLabel(a.status))),
      );
    }),
  );
}

export async function render(container) {
  const today = todayIso();
  const { from, to } = weekRangeOf(today);
  const list = await apiGet(`/api/appointments?from=${from}&to=${to}`);
  const withDate = (a) => formatShortDay(isoDateOf(a.start));
  const rerender = () => {
    container.replaceChildren();
    render(container);
  };

  container.append(
    h("div", { class: "panel__header" },
      h("h1", { class: "panel__title" }, "Randevular"),
      h("button", { class: "button", type: "button", onclick: () => openAppointmentForm({ date: today, onSaved: rerender }) }, "Randevu ekle"),
    ),
    // İzinli hesaplarda görünür; append() null yazdığı için yoksa hiç verilmez.
    ...(session.me.textAppointments ? [textAppointmentBox({ onSaved: rerender })] : []),
    list.length === 0
      ? h("p", { class: "panel__empty" }, "Bu hafta için randevu yok.")
      : agendaList(list, { onChange: rerender, showDate: withDate, sort: "desc" }),
  );
}
