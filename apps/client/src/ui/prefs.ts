import { AVATARS, HAIRS, OUTFIT_COLORS, SKINS } from '@sokak/shared';
import { APP_UI } from './app/mode';

/** The app keeps the nickname between launches; the web page only per tab (no accounts, no personal data). */
export function prefsStore(app: boolean): 'localStorage' | 'sessionStorage' {
  return app ? 'localStorage' : 'sessionStorage';
}
const store = (): Storage => globalThis[prefsStore(APP_UI)];

const randomLook = () => ({
  hat: 0,
  hair: Math.floor(Math.random() * HAIRS.length),
  skin: Math.floor(Math.random() * SKINS.length),
  avatar: Math.floor(Math.random() * AVATARS.length),
});

/** Nickname + chosen character, stored on this device only (see prefsStore). */
export interface Prefs {
  name: string;
  color: string;
  hat: number;
  hair: number;
  skin: number;
  /** index into AVATARS */
  avatar: number;
  /** worn accessories (bitmask over ACCESSORIES); unset = what the wallet remembers */
  acc?: number;
}

export function loadPrefs(): Prefs {
  try {
    const p = JSON.parse(store().getItem('sokak.prefs') ?? 'null') as Prefs | null;
    if (p && typeof p.name === 'string' && typeof p.color === 'string') {
      const merged = { ...randomLook(), ...p };
      if (!(merged.avatar >= 0 && merged.avatar < AVATARS.length)) merged.avatar = 0;
      return merged;
    }
  } catch {
    /* ignore */
  }
  return { name: '', color: OUTFIT_COLORS[Math.floor(Math.random() * OUTFIT_COLORS.length)]!, ...randomLook() };
}

export function savePrefs(p: Prefs): void {
  try {
    store().setItem('sokak.prefs', JSON.stringify(p));
  } catch {
    /* ignore */
  }
}
