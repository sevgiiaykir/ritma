// Kullanıcıya gösterilen Türkçe biçimler.
import { timeOf, weekdayIndex } from "./dates.js";

const MONTHS = ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];
const WEEKDAYS = ["Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar"];
const WEEKDAYS_SHORT = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"];

const STATUS = { Scheduled: "Planlandı", Attended: "Geldi", NoShow: "Gelmedi", Cancelled: "İptal" };
const GENDER = { Female: "Kadın", Male: "Erkek", Unspecified: "Belirtmek istemiyorum" };

export const monthName = (month) => MONTHS[month - 1];
export const weekdayName = (dateIso) => WEEKDAYS[weekdayIndex(dateIso)];
export const weekdayShort = (dateIso) => WEEKDAYS_SHORT[weekdayIndex(dateIso)];

export function formatTimeRange(startIso, endIso) {
  return `${timeOf(startIso)}–${timeOf(endIso)}`;
}

export function formatDayTitle(dateIso) {
  const [y, m, d] = dateIso.split("-").map(Number);
  return `${d} ${MONTHS[m - 1]} ${y}, ${weekdayName(dateIso)}`;
}

export function formatShortDay(dateIso) {
  const [, m, d] = dateIso.split("-").map(Number);
  return `${d} ${MONTHS[m - 1]}`;
}

export function formatPhone(phone) {
  const match = /^\+90(\d{3})(\d{3})(\d{2})(\d{2})$/.exec(phone ?? "");
  return match ? `0${match[1]} ${match[2]} ${match[3]} ${match[4]}` : (phone ?? "");
}

export const statusLabel = (status) => STATUS[status] ?? status;

export const genderLabel = (gender) => (gender ? GENDER[gender] ?? gender : "—");

export const GENDER_OPTIONS = Object.entries(GENDER).map(([value, label]) => ({ value, label }));
