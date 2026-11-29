// Panel genelinde paylaşılan bilgiler: oturumdaki sağlayıcı ve ayarları.
import { apiGet } from "/shared/api.js";

export const session = { me: null, settings: null };

export async function loadSession() {
  session.me = await apiGet("/api/auth/me");
  session.settings = await apiGet("/api/settings");
  return session;
}

export const sessionLength = () => session.settings?.sessionLengthMinutes ?? 50;
