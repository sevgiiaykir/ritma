// Bugün sekmesi: günün randevuları ve "Randevu ekle".
import { apiGet } from "/shared/api.js";
import { h } from "/shared/dom.js";
import { todayIso } from "/shared/dates.js";
import { formatDayTitle, formatTimeRange, statusLabel } from "/shared/format.js";
import { openAppointmentDetail, openAppointmentForm } from "./appointment-dialog.js";

/** Randevu satırları; Bugün ve müşteri ayrıntısı kullanır. */
export function agendaList(appointments, { onChange, showDate = null } = {}) {
  return h("ul", { class: "agenda" },
    appointments.map((a) => h("li", {},
      h("button", {
        class: `agenda__item agenda__item--${a.status}`,
        type: "button",
        onclick: () => openAppointmentDetail(a, { onChange }),
      },
      h("span", { class: "agenda__time" }, showDate ? `${showDate(a)} ${formatTimeRange(a.start, a.end)}` : formatTimeRange(a.start, a.end)),
      h("span", { class: "agenda__name" }, a.clientName),
      h("span", { class: `status status--${a.status}` }, statusLabel(a.status))),
    )),
  );
}

export async function render(container) {
  const today = todayIso();
  const list = await apiGet(`/api/appointments?from=${today}&to=${today}`);
  const rerender = () => {
    container.replaceChildren();
    render(container);
  };

  container.append(
    h("div", { class: "panel__header" },
      h("h1", { class: "panel__title" }, formatDayTitle(today)),
      h("button", { class: "button", type: "button", onclick: () => openAppointmentForm({ date: today, onSaved: rerender }) }, "Randevu ekle"),
    ),
    list.length === 0
      ? h("p", { class: "panel__empty" }, "Bugün için randevu yok.")
      : agendaList(list, { onChange: rerender }),
  );
}
