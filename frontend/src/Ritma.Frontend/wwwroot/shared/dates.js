// Tarih yardımcıları. Bütün hesaplar İstanbul saatine göre (Türkiye 2016'dan beri sabit UTC+3) yapılır;
// tarayıcının kendi saat dilimi sonucu etkilemez. Tarihler "YYYY-AA-GG" metni olarak dolaşır.

const ISTANBUL_OFFSET_MS = 3 * 60 * 60 * 1000;
const DAY_MS = 24 * 60 * 60 * 1000;

const pad = (n) => String(n).padStart(2, "0");

/** UTC tabanlı Date nesnesini "YYYY-AA-GG" metnine çevirir. */
const fromUtcDate = (d) => `${d.getUTCFullYear()}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}`;

/** "YYYY-AA-GG" → gece yarısı UTC Date (yalnızca takvim hesapları için). */
const toUtcDate = (iso) => {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d));
};

/** Bir anın İstanbul'daki duvar saatini UTC alanlarında taşıyan Date. */
const istanbulWall = (instant) => new Date(new Date(instant).getTime() + ISTANBUL_OFFSET_MS);

export function todayIso(now = new Date()) {
  return fromUtcDate(istanbulWall(now));
}

export function isoDateOf(isoDateTime) {
  return fromUtcDate(istanbulWall(isoDateTime));
}

export function timeOf(isoDateTime) {
  const wall = istanbulWall(isoDateTime);
  return `${pad(wall.getUTCHours())}:${pad(wall.getUTCMinutes())}`;
}

/** Gün içindeki dakika (İstanbul saatine göre). */
export function minutesOfDay(isoDateTime) {
  const wall = istanbulWall(isoDateTime);
  return wall.getUTCHours() * 60 + wall.getUTCMinutes();
}

export function toApiDateTime(dateIso, time) {
  return `${dateIso}T${time}:00+03:00`;
}

export function addDays(dateIso, n) {
  return fromUtcDate(new Date(toUtcDate(dateIso).getTime() + n * DAY_MS));
}

/** 0 = Pazartesi … 6 = Pazar */
export function weekdayIndex(dateIso) {
  return (toUtcDate(dateIso).getUTCDay() + 6) % 7;
}

export function startOfWeek(dateIso) {
  return addDays(dateIso, -weekdayIndex(dateIso));
}

/** İstanbul gününe göre o haftanın Pazartesi–Pazar aralığı. */
export function weekRangeOf(dateIso) {
  const from = startOfWeek(dateIso);
  return { from, to: addDays(from, 6) };
}

/** Randevuları başlangıç tarih ve saatine göre yeni dizide sıralar (varsayılan: yeniden eskiye). */
export function sortAppointmentsByStart(appointments, direction = "desc") {
  const factor = direction === "asc" ? 1 : -1;
  return [...appointments].sort((a, b) => (Date.parse(a.start) - Date.parse(b.start)) * factor);
}

/** Ayın takvim ızgarası: Pazartesi başlangıçlı 6 hafta × 7 gün = 42 tarih. */
export function monthGrid(year, month) {
  const first = `${year}-${pad(month)}-01`;
  const start = startOfWeek(first);
  return Array.from({ length: 42 }, (_, i) => addDays(start, i));
}

export function monthOf(dateIso) {
  const [y, m] = dateIso.split("-").map(Number);
  return { year: y, month: m };
}

/** Bir ay ileri/geri giden ayın ilk günü. */
export function addMonths(dateIso, n) {
  const { year, month } = monthOf(dateIso);
  const d = new Date(Date.UTC(year, month - 1 + n, 1));
  return fromUtcDate(d);
}
