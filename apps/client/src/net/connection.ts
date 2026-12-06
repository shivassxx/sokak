import { Client, type Room } from 'colyseus.js';
import { KAHVE_ROOM, SERVER_PORT, type AchState, type FriendsView, type JoinOptions, type LeaderInfo, type SalonInfo, type WeeklyBoard } from '@sokak/shared';

export function serverEndpoint(): string {
  const env = import.meta.env.VITE_SERVER_URL as string | undefined;
  if (env) return env;
  const proto = location.protocol === 'https:' ? 'wss' : 'ws';
  if (import.meta.env.DEV) return `${proto}://${location.hostname}:${SERVER_PORT}`;
  return `${proto}://${location.host}`;
}

const client = new Client(serverEndpoint());
const RECONNECT_KEY = 'sokak.reconnect';

function remember(room: Room): void {
  try {
    sessionStorage.setItem(RECONNECT_KEY, JSON.stringify({ roomId: room.roomId, token: room.reconnectionToken }));
  } catch {
    /* storage unavailable */
  }
}

export function forgetRoom(): void {
  try {
    sessionStorage.removeItem(RECONNECT_KEY);
  } catch {
    /* ignore */
  }
}

/** Try to resume a previous seat (page reload / network drop). */
export async function tryReconnect(roomId?: string): Promise<Room | null> {
  let saved: { roomId: string; token: string } | null = null;
  try {
    saved = JSON.parse(sessionStorage.getItem(RECONNECT_KEY) ?? 'null');
  } catch {
    saved = null;
  }
  if (!saved || (roomId && saved.roomId !== roomId)) return null;
  try {
    const room = await client.reconnect(saved.token);
    remember(room);
    return room;
  } catch {
    forgetRoom();
    return null;
  }
}

/** Anonymous random token that keeps this device's play money between visits. */
export function deviceToken(): string {
  const KEY = 'sokak.device';
  try {
    let t = localStorage.getItem(KEY);
    if (!t || !/^[a-f0-9]{32}$/.test(t)) {
      const b = new Uint8Array(16);
      crypto.getRandomValues(b);
      t = [...b].map((x) => x.toString(16).padStart(2, '0')).join('');
      localStorage.setItem(KEY, t);
    }
    return t;
  } catch {
    return '';
  }
}

export function httpEndpoint(): string {
  return serverEndpoint().replace(/^ws/, 'http');
}

/** Lobby: public salons with player counts. */
export async function listSalons(): Promise<SalonInfo[]> {
  const r = await fetch(`${httpEndpoint()}/api/salons`, { cache: 'no-store' });
  if (!r.ok) throw new Error('salons');
  return (await r.json()) as SalonInfo[];
}

/** This device's play-money wallet and match record (null on a first visit). */
export async function getWallet(): Promise<{ money: number; played: number; won: number } | null> {
  const t = deviceToken();
  if (!t) return null;
  const r = await fetch(`${httpEndpoint()}/api/wallet?device=${t}`, { cache: 'no-store' });
  if (!r.ok) throw new Error('wallet');
  return (await r.json()) as { money: number; played: number; won: number } | null;
}

export async function listLeaders(): Promise<LeaderInfo[]> {
  const r = await fetch(`${httpEndpoint()}/api/leaders`, { cache: 'no-store' });
  if (!r.ok) throw new Error('leaders');
  return (await r.json()) as LeaderInfo[];
}

/** "Haftanın en iyileri": this week's top 10 (+ this device's rank and last week's champion). */
export async function getWeeklyLeaders(week: 'current' | 'last' = 'current'): Promise<WeeklyBoard> {
  const q = new URLSearchParams();
  if (week === 'last') q.set('week', 'last');
  const t = deviceToken();
  if (t) q.set('device', t);
  const r = await fetch(`${httpEndpoint()}/api/leaders/weekly?${q}`, { cache: 'no-store' });
  if (!r.ok) throw new Error('weekly');
  return (await r.json()) as WeeklyBoard;
}

/** Başarımlar: this device's counters and unlocked ids. */
export async function getAchievements(): Promise<AchState> {
  const t = deviceToken();
  if (!t) return { c: {}, got: [] };
  const r = await fetch(`${httpEndpoint()}/api/achievements?device=${t}`, { cache: 'no-store' });
  if (!r.ok) throw new Error('achievements');
  return (await r.json()) as AchState;
}

/** Arkadaşlar: this device's friend code, mutual friends (with where they are) and requests. */
export async function getFriends(): Promise<FriendsView | null> {
  const t = deviceToken();
  if (!t) return null;
  const r = await fetch(`${httpEndpoint()}/api/friends?device=${t}`, { cache: 'no-store' });
  if (!r.ok) throw new Error('friends');
  return (await r.json()) as FriendsView | null;
}

/** End a friendship (both sides) or turn down a request. */
export async function removeFriend(code: string): Promise<boolean> {
  const r = await fetch(`${httpEndpoint()}/api/friends/remove`, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ device: deviceToken(), code }),
  });
  return r.ok && ((await r.json()) as { ok: boolean }).ok;
}

/** Aksesuarlar: what this device owns and wears (bitmasks over ACCESSORIES) and its balance. */
export async function getAccessories(): Promise<{ owned: number; wear: number; money: number }> {
  const t = deviceToken();
  if (!t) return { owned: 0, wear: 0, money: 0 };
  const r = await fetch(`${httpEndpoint()}/api/accessories?device=${t}`, { cache: 'no-store' });
  if (!r.ok) throw new Error('accessories');
  return (await r.json()) as { owned: number; wear: number; money: number };
}

export interface KahveJoin {
  /** a specific salon (lobby list / invite link) */
  roomId?: string;
  /** sit me at a table right away */
  quick?: boolean;
  /** open a new salon (optionally private: link only) */
  create?: boolean;
  private?: boolean;
  /** opened from a friend's invite link */
  invited?: boolean;
}

/** Kahvehane salon: join by id, quick-join any, or create a new (private) one. */
export async function joinKahve(opts: JoinOptions, how: KahveJoin = {}): Promise<Room> {
  const o: JoinOptions = { ...opts, device: deviceToken(), quick: how.quick, private: how.private, invited: how.invited || undefined };
  const room = how.roomId ? await client.joinById(how.roomId, o) : how.create ? await client.create(KAHVE_ROOM, o) : await client.joinOrCreate(KAHVE_ROOM, o);
  remember(room);
  return room;
}

export function roomLink(roomId: string): string {
  // inside the iOS app the page origin is capacitor://localhost: invites point to the public site
  const pub = import.meta.env.VITE_PUBLIC_URL as string | undefined;
  const base = pub ? pub.replace(/\/?$/, '/') : `${location.origin}${location.pathname}`;
  return `${base}?kahve=${encodeURIComponent(roomId)}`;
}
