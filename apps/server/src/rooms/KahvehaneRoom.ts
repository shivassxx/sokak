import { Room, type Client } from '@colyseus/core';
import {
  AVATARS,
  BET_OPTIONS,
  BOARD_REACH,
  BOARD_SPOT,
  CREDIT_AMOUNT,
  CREDIT_COOLDOWN_MS,
  DAILY_MISSIONS,
  EMOTES,
  FISH,
  FALSE_ACCUSE_FINE,
  HAIRS,
  HAND_OPTIONS,
  HATS,
  KAHVE_SPAWN,
  KAHVE_WORLD,
  KMSG,
  STAFF_CLOSE_CODE,
  STAFF_KICK_CODE,
  type StaffSalonInfo,
  MAX_KAHVE_PLAYERS,
  MENU,
  TEA_CHAIN_MS,
  MSG,
  OUTFIT_COLORS,
  QUICK_CHAT_OKEY,
  RECONNECT_SECONDS,
  SIM_DT,
  SHOPS,
  SHOP_ITEMS,
  SHOP_REACH,
  bySea,
  missionDay,
  type MissionId,
  type MissionState,
  SIT_REACH,
  SIT_SPOTS,
  SKINS,
  SPECTATOR_LIMIT,
  SPOT_REACH,
  START_MONEY,
  STEAL_FINE,
  TABLES,
  TABLE_COUNT,
  TAVLA_COUNT,
  TAVLA_REACH,
  TAVLA_TABLES,
  TICK_MS,
  TURN_OPTIONS,
  TURN_SECONDS,
  cleanNickname,
  createBody,
  deckSpot,
  deckToWorld,
  stepDeck,
  vapurState,
  isOffensive,
  isValidNicknameLength,
  randomNickname,
  sanitizeColor,
  sanitizeLook,
  seatPosition,
  stepBody,
  tavlaSeatPosition,
  type Body,
  type ChatMsg,
  type EmoteMsg,
  type HandReplayMsg,
  type InputMsg,
  type JoinOptions,
  type MoveInput,
  type OkeyAction,
  type OkeyEventMsg,
  type OrderMsg,
  type PlayerSnap,
  type ReplayMove,
  type ServedMsg,
  type SnapshotMsg,
  type SalonMeta,
  type SignalMsg,
  type TableConfigMsg,
  type TavlaAction,
  type TavlaEventMsg,
  type TavlaGameResultView,
  type TavlaMatchResultView,
  type TeleportMsg,
  type TvBroadcast,
  type UsedMsg,
} from '@sokak/shared';
import { ACC_ALL, accMask, accIndex, accessoryById, accessoryForAch, sanitizeWear, wearToggle, type AccBuyMsg, type AccWearMsg } from '@sokak/shared';
import { festivalById, festivalKey, type FestivalId, type FriendReqMsg } from '@sokak/shared';
import { TOUR_BREAK_MS, TOUR_FEES, TOUR_HANDS, TOUR_SIZE, tourPrizes, tourRanking, type TourEntrant, type TourPhase, type TourView } from '@sokak/shared';
import { ACH_MSG, inHall, isTvStream, tvMatchAt, type AchCounter, type AchUnlockMsg } from '@sokak/shared';
import { OkeyGame, botAction, type Variant, partnerOf, potShares, teamOf, teamTotals, type OkeyEvent, type Result } from '@sokak/okey';
import { MATCH_LENGTHS, TavlaMatch, autoTurn, botStep, type Result as TavlaResult, type Side, type TavlaEvent } from '@sokak/tavla';
import { KPlayer, KTable, KahveState, TTable } from './kahveSchema';
import { generateRoomId } from '../roomId';
import type { TvChannel } from '../tv';
import type { FestivalControl } from '../festival';
import type { FriendPresence } from '../presence';
import { WalletStore } from '../wallets';

/** accessory sets bots wear, in turn */
const BOT_ACC = [accMask(['kasket', 'biyik']), accMask(['gozluk', 'tespih']), 0, accMask(['fotr', 'kostek']), accMask(['atki']), accMask(['gunes', 'tespih'])];

/** daily play-money bonus for returning devices */
export const DAILY_BONUS = 250;
const DAY_MS = 20 * 3600 * 1000;

interface Avatar {
  id: string;
  body: Body;
  yaw: number;
  queue: MoveInput[];
  queueSeq: number[];
  lastSeq: number;
  client: Client | null;
  lastChatAt: number;
  lastEmoteAt: number;
  lastOrderAt: number;
  lastCreditAt: number;
  lastShopAt: number;
  lastUseAt: number;
  /** fishing: id of the current cast (stale timers compare it) and where it was cast from */
  cast: number;
  castX: number;
  castZ: number;
  /** anonymous wallet token, '' = no persistence */
  device: string;
  /** what this session last wrote to the wallet: saves add the difference, so two tabs
      on one device can't overwrite each other's losses */
  saved: { money: number; played: number; won: number };
  /** mission progress for players without a device wallet */
  missions: MissionState;
  /** riding the vapur: deck-local position (yaw is then deck-local too) */
  deck: { x: number; z: number } | null;
  /** joined through a friend's invite link */
  invited: boolean;
  /** accessories bought this session by a player without a device wallet */
  owned: number;
  lastAccAt: number;
  lastFriendAt: number;
}

interface TableRuntime {
  game: OkeyGame | null;
  /** a turnuva match: no host needed, it goes on with bots only, and its end feeds the bracket */
  tour?: boolean;
  /** next time a bot may act */
  botAt: number;
  /** dealer of the next hand */
  dealer: number;
  /** wake-up time for between-hands / result phases */
  until: number;
  /** bots that noticed a theft: seat → time they shout "Hile var!" */
  botAccuse: Map<number, number>;
  /** the turn (its deadline) a bot already hurried the slow human on */
  nagged: number;
  /** public moves of the current hand (for the end-of-hand replay), capped */
  log: ReplayMove[];
}

interface TavlaRuntime {
  match: TavlaMatch | null;
  /** next time a bot (or an absent player) may act */
  botAt: number;
  /** wake-up time for between-games / result phases */
  until: number;
  /** a player who can play nothing more: the turn passes by itself at this time (0 = off) */
  autoEndAt: number;
}

const MAX_QUEUED = 8;
/** public moves kept per hand / sent with the end-of-hand replay */
const REPLAY_KEEP = 40;
const REPLAY_SEND = 12;
/** a spectator who ends up this much further than the sit reach stops watching */
const WATCH_SLACK = 1.4;

function finite(n: unknown, lo: number, hi: number): number {
  return typeof n === 'number' && Number.isFinite(n) ? Math.max(lo, Math.min(hi, n)) : 0;
}

/**
 * Public kahvehane: everybody walks around as their kid, sits at one of the
 * six okey tables and plays 101 with friends (or bots). Hands are private and
 * sent only to their owner; the table view in the schema hides them.
 * Money is play money that only exists for this session.
 */
export class KahvehaneRoom extends Room<KahveState> {
  override maxClients = MAX_KAHVE_PLAYERS;
  override state = new KahveState();
  private avatars = new Map<string, Avatar>();
  private runtime: TableRuntime[] = [];
  private tavlaRt: TavlaRuntime[] = [];
  private botCounter = 0;
  static rng: () => number = Math.random;
  /** override for tests (ms) */
  static timing = { botMin: 700, botMax: 1600, between: 6000, result: 9000, turn: TURN_SECONDS * 1000, biteMin: 3000, biteMax: 9000, biteWindow: 1700 };
  static wallets: WalletStore | null = null;
  /** clock of the shared vapur timeline (epoch ms); tests override it */
  static vapurNow: () => number = () => Date.now();
  /** the shared TV channel (staff put derbies on); null in rooms without one */
  static tv: TvChannel | null = null;
  /** the festival (mevsimlik olay) on: calendar or the owner's choice; null in tests without one */
  static festival: FestivalControl | null = null;
  /** where friend codes are online (all salons) */
  static presence: FriendPresence | null = null;
  static analyticsSink: { tableStarted?(players: number, bet: number): void; handPlayed?(): void; tavlaStarted?(players: number, bet: number): void; tavlaGamePlayed?(): void } | null = null;

  private get cls(): typeof KahvehaneRoom {
    return this.constructor as typeof KahvehaneRoom;
  }

  /** Üsküdar neighbourhoods as salon names */
  static salonNames = ['Salacak', 'Kuzguncuk', 'Çengelköy', 'Doğancılar', 'Ahmediye', 'Bağlarbaşı', 'Validebağ', 'Altunizade', 'Beylerbeyi', 'Kandilli'];
  static salonCounter = 0;
  private meta: SalonMeta = { name: '', private: false, playing: 0, waiting: 0, humans: 0 };
  /** devices kicked by staff: they cannot come back to this salon */
  private staffBanned = new Set<string>();
  private tvUnsub: (() => void) | null = null;
  /** başarımlar: last TV goal handed out ("broadcast:time") and the next check */
  private tvGoalSeen = '';
  private tvCheckAt = 0;
  /** çay zinciri: the last round for the whole salon */
  private teaChain: { n: number; by: string; at: number } | null = null;
  /** the salon's turnuva (mirrored into state.tour as a TourView) */
  private tour: {
    phase: TourPhase;
    fee: number;
    host: string;
    /** humans who paid (before the start) */
    entrants: string[];
    pool: number;
    semis: { table: number; ids: string[]; names: string[]; totals: number[] | null }[];
    final: { table: number; ids: string[]; names: string[]; totals: number[] | null } | null;
    podium: { name: string; bot: boolean; prize: number }[];
    /** when the final starts (after the semis) */
    nextAt: number;
  } = { phase: 'idle', fee: 0, host: '', entrants: [], pool: 0, semis: [], final: null, podium: [], nextAt: 0 };
  private festivalCheckAt = 0;

  override onCreate(options: JoinOptions = {}): void {
    this.roomId = generateRoomId();
    const n = KahvehaneRoom.salonCounter++;
    const names = KahvehaneRoom.salonNames;
    this.meta.name = `${names[n % names.length]}${n >= names.length ? ` ${Math.floor(n / names.length) + 1}` : ''}`;
    this.meta.private = !!options.private;
    this.state.name = this.meta.name;
    if (this.meta.private) void this.setPrivate(true);
    void this.setMetadata({ ...this.meta });
    this.clock.setInterval(() => this.updateMeta(), 2000);
    for (let i = 0; i < TABLE_COUNT; i++) {
      const t = new KTable();
      t.id = i;
      this.state.tables.push(t);
      this.runtime.push({ game: null, botAt: 0, dealer: 0, until: 0, botAccuse: new Map(), nagged: 0, log: [] });
    }
    for (let i = 0; i < TAVLA_COUNT; i++) {
      const t = new TTable();
      t.id = i;
      this.state.tavla.push(t);
      this.tavlaRt.push({ match: null, botAt: 0, until: 0, autoEndAt: 0 });
    }
    this.onMessage(KMSG.tavlaSit, (c, m: { table?: unknown; seat?: unknown }) => this.tavlaSit(c.sessionId, m?.table, m?.seat));
    this.onMessage(KMSG.tavla, (c, a: TavlaAction) => this.tavlaAction(c.sessionId, a));
    this.onMessage(MSG.input, (c, m: InputMsg) => this.handleInput(c, m));
    this.onMessage(KMSG.sit, (c, m: { table?: unknown; seat?: unknown }) => this.sit(c.sessionId, m?.table, m?.seat));
    this.onMessage(KMSG.stand, (c) => this.stand(c.sessionId));
    this.onMessage(KMSG.tableConfig, (c, m: TableConfigMsg) => this.configure(c.sessionId, m));
    this.onMessage(KMSG.tableStart, (c) => this.startMatch(c.sessionId));
    this.onMessage(KMSG.tableBot, (c, m: { seat?: unknown; remove?: boolean }) => this.tableBot(c.sessionId, m));
    this.onMessage(KMSG.okey, (c, a: OkeyAction) => this.okeyAction(c.sessionId, a));
    this.onMessage(KMSG.order, (c, m: OrderMsg) => this.order(c.sessionId, m));
    this.onMessage(KMSG.tourOpen, (c, m: { fee?: unknown }) => this.tourOpen(c.sessionId, m?.fee));
    this.onMessage(KMSG.tourJoin, (c) => this.tourJoin(c.sessionId));
    this.onMessage(KMSG.tourLeave, (c) => this.tourLeave(c.sessionId));
    this.onMessage(KMSG.tourStart, (c) => this.tourStartCmd(c.sessionId));
    this.onMessage(KMSG.friendAdd, (c, m: { id?: unknown }) => this.friendAdd(c.sessionId, m?.id));
    this.onMessage(KMSG.credit, (c) => this.credit(c.sessionId));
    this.onMessage(KMSG.buy, (c, m: { shop?: unknown; item?: unknown }) => this.buy(c.sessionId, m));
    this.onMessage(KMSG.use, (c) => this.useItem(c.sessionId));
    this.onMessage(KMSG.accBuy, (c, m: AccBuyMsg) => this.accBuy(c.sessionId, m?.id));
    this.onMessage(KMSG.accWear, (c, m: AccWearMsg) => this.accWear(c.sessionId, m?.id, m?.on === true));
    this.onMessage(KMSG.resync, (c) => {
      const p = this.state.players.get(c.sessionId);
      if (p) this.sendHand(p.table, p.seat);
    });
    this.onMessage(KMSG.drop, (c) => {
      const p = this.state.players.get(c.sessionId);
      if (p) (p.holding = ''), (p.uses = 0), (p.fish = 0);
    });
    this.onMessage(KMSG.sitSpot, (c, m: { spot?: unknown }) => this.sitSpot(c.sessionId, m?.spot));
    this.onMessage(KMSG.quickSeat, (c, m: { table?: unknown }) => this.quickSeat(c.sessionId, m?.table));
    this.onMessage(KMSG.fillBots, (c) => this.fillBotsAndStart(c.sessionId));
    this.onMessage(KMSG.board, (c) => this.board(c.sessionId));
    this.onMessage(KMSG.alight, (c) => this.alight(c.sessionId));
    this.onMessage(KMSG.watch, (c, m: { kind?: unknown; table?: unknown }) => this.watchTable(c.sessionId, m?.kind, m?.table));
    this.onMessage(KMSG.unwatch, (c) => this.unwatch(c.sessionId));
    // local screenshot / browser testing only (opt-in env var, never set in production)
    if (process.env.SOKAK_DEV_TELEPORT === '1')
      this.onMessage('devTeleport', (c, m: { x?: unknown; z?: unknown }) => {
        const a = this.avatars.get(c.sessionId);
        const x = Number(m?.x);
        const z = Number(m?.z);
        if (!a || a.deck || !Number.isFinite(x) || !Number.isFinite(z)) return;
        a.body = createBody(x, z);
        a.client?.send(MSG.teleport, { x, y: 0, z, yaw: a.yaw } satisfies TeleportMsg);
      });
    // voice chat: opt-in flag + relaying WebRTC signalling between two opted-in players
    this.onMessage(KMSG.voice, (c, on: unknown) => {
      const p = this.state.players.get(c.sessionId);
      if (p) p.voice = on === true;
    });
    this.onMessage(KMSG.signal, (c, m: SignalMsg) => {
      const from = this.state.players.get(c.sessionId);
      const to = typeof m?.peer === 'string' ? this.state.players.get(m.peer) : undefined;
      if (!from?.voice || !to?.voice || !m.data || JSON.stringify(m.data).length > 16000) return;
      this.avatars.get(to.id)?.client?.send(KMSG.signal, { peer: c.sessionId, data: m.data } satisfies SignalMsg);
    });
    this.onMessage(MSG.emote, (c, e: unknown) => {
      const a = this.avatars.get(c.sessionId);
      if (!a || typeof e !== 'string' || !(EMOTES as readonly string[]).includes(e)) return;
      const now = Date.now();
      if (now - a.lastEmoteAt < 700) return;
      a.lastEmoteAt = now;
      this.broadcast(MSG.emote, { id: c.sessionId, e } as EmoteMsg);
    });
    this.onMessage(MSG.chat, (c, q: unknown) => {
      const a = this.avatars.get(c.sessionId);
      if (!a || typeof q !== 'number' || !Number.isInteger(q) || q < 0 || q >= QUICK_CHAT_OKEY.length) return;
      const now = Date.now();
      if (now - a.lastChatAt < 1200) return;
      a.lastChatAt = now;
      this.broadcast(MSG.chat, { id: c.sessionId, q } as ChatMsg);
      this.ach(c.sessionId, 'chat');
    });
    // the shared TV: mirror the current broadcast so late joiners get it; clients simulate the rest
    const tv = this.cls.tv;
    if (tv) {
      const mirror = (b: TvBroadcast | null) => {
        this.state.tv = b ? JSON.stringify(b) : '';
      };
      mirror(tv.current());
      this.tvUnsub = tv.subscribe(mirror);
    }
    this.setPatchRate(TICK_MS);
    this.setSimulationInterval(() => this.tick(), TICK_MS);
  }

  override onDispose(): void {
    this.tvUnsub?.();
    this.tvUnsub = null;
  }

  /**
   * Server restart (a deploy): running matches cannot survive it, so they are called off and
   * every player still at the table gets their bet back before the wallets are saved.
   */
  override onBeforeShutdown(): void {
    this.refundRunningMatches('🔧 Sunucu yeniden başlıyor: süren maç iptal edildi, bahsin iade edildi. Birazdan tekrar gel!');
    for (const id of this.avatars.keys()) this.saveWallet(id);
    this.disconnect();
  }

  /** Give every human at a table with money in the pot their bet back (bots' bets just vanish). */
  private refundRunningMatches(notice: string): void {
    const refund = (t: { pot: number; bet: number; seats: Iterable<string> }) => {
      if (t.pot <= 0) return;
      for (const sid of t.seats) {
        const p = sid ? this.state.players.get(sid) : undefined;
        if (!p || p.isBot) continue;
        p.money += t.bet;
        this.avatars.get(sid)?.client?.send(KMSG.notice, notice);
      }
      t.pot = 0;
    };
    for (const t of this.state.tables) refund(t);
    for (const t of this.state.tavla) refund(t);
  }

  // ------------------------------------------------------------ players
  override onJoin(client: Client, options: JoinOptions = {}): void {
    if (typeof options.device === 'string' && this.staffBanned.has(options.device)) throw new Error('kicked');
    let name = cleanNickname(options.name);
    if (!isValidNicknameLength(name) || isOffensive(name)) name = randomNickname();
    const p = new KPlayer();
    p.id = client.sessionId;
    p.name = this.uniqueName(name);
    p.color = sanitizeColor(options.color);
    Object.assign(p, sanitizeLook(options));
    p.money = START_MONEY;
    // returning device: restore the wallet (+ daily bonus)
    const device = WalletStore.validToken(options.device) ? options.device : '';
    let bonus = 0;
    const store = this.cls.wallets;
    if (device && store) {
      const w = store.get(device);
      const now = Date.now();
      if (w) {
        p.money = Math.max(0, w.money);
        p.played = Math.min(65535, w.played ?? 0);
        p.won = Math.min(65535, w.won ?? 0);
      }
      if (!w || now - w.lastBonus > DAY_MS) {
        if (w) bonus = DAILY_BONUS;
        p.money += bonus;
        store.set(device, { ...(w ?? {}), money: p.money, lastBonus: now, seen: now, played: p.played, won: p.won });
      }
    }
    const lastCredit = (device && store?.get(device)?.lastCredit) || -1e12;
    this.state.players.set(p.id, p);
    const n = this.avatars.size;
    this.avatars.set(p.id, {
      id: p.id,
      // spread new arrivals inside the hall, in line with the door
      body: createBody(KAHVE_SPAWN.x + ((n % 3) - 1) * 0.7, KAHVE_SPAWN.z - (Math.floor(n / 3) % 4) * 0.8),
      yaw: 0,
      queue: [],
      queueSeq: [],
      lastSeq: 0,
      client,
      lastChatAt: 0,
      lastEmoteAt: 0,
      lastOrderAt: 0,
      lastCreditAt: lastCredit,
      lastShopAt: 0,
      lastUseAt: 0,
      cast: 0,
      castX: 0,
      castZ: 0,
      device,
      saved: { money: p.money, played: p.played, won: p.won },
      missions: { day: missionDay(), progress: {} },
      deck: null,
      invited: options.invited === true,
      owned: 0,
      lastAccAt: 0,
      lastFriendAt: 0,
    });
    // aksesuarlar: what the device owns; wear what the join look asks for (or what it wore last)
    if (device && store) {
      p.accOwned = store.accOwned(device);
      p.acc = store.setWear(device, typeof options.acc === 'number' ? options.acc : (store.get(device)?.wear ?? 0));
    }
    p.missions = JSON.stringify(this.missionState(p.id));
    p.trophy = this.trophyOf(device);
    if (bonus) this.clock.setTimeout(() => this.avatars.get(p.id)?.client?.send(KMSG.notice, `🎁 Günlük bonus: +${bonus} ₺. Hoş geldin!`), 1500);
    this.festivalWelcome(p.id);
    // arkadaşlar: friends can see this salon while the player is here
    if (device && store) {
      store.setFriendName(device, p.name);
      this.cls.presence?.set(store.friendCode(device), this.roomId, this.state.name);
    }
    if (options.quick) this.quickSeat(p.id, undefined);
  }

  override async onLeave(client: Client, consented: boolean): Promise<void> {
    const p = this.state.players.get(client.sessionId);
    if (!p) return;
    // a dropped rider is put back on the pier (they come back there if they reconnect)
    if (p.aboard) this.leaveVapur(p.id, false);
    if (!consented) {
      p.connected = false;
      const a = this.avatars.get(p.id);
      if (a) a.client = null;
      try {
        const c = await this.allowReconnection(client, RECONNECT_SECONDS);
        p.connected = true;
        if (a) {
          a.client = c;
          a.queue = [];
          a.queueSeq = [];
        }
        this.sendHand(p.table, p.seat);
        return;
      } catch {
        // window expired
      }
    }
    this.removePlayer(p.id);
  }

  /** Today's missions of a player: kept in the device wallet (one state for all its tabs). */
  private missionState(id: string): MissionState {
    const a = this.avatars.get(id);
    const store = this.cls.wallets;
    const today = missionDay();
    const w = a?.device && store ? store.get(a.device) : null;
    const m = w ? w.missions : a?.missions;
    return m && m.day === today ? { day: m.day, progress: { ...m.progress } } : { day: today, progress: {} };
  }

  /** Count towards a daily mission; completing one pays its reward right away. */
  private mission(id: string, kind: MissionId, n = 1): void {
    const a = this.avatars.get(id);
    const p = this.state.players.get(id);
    const def = DAILY_MISSIONS.find((d) => d.id === kind);
    // missions belong to a device wallet (nothing to keep them in otherwise)
    if (!a || !p || p.isBot || !def || !a.device || !this.cls.wallets) return;
    const m = this.missionState(id);
    const before = m.progress[kind] ?? 0;
    if (before >= def.goal) return;
    m.progress[kind] = Math.min(def.goal, before + n);
    a.missions = m;
    const store = this.cls.wallets;
    const w = a.device && store ? store.get(a.device) : null;
    if (w && a.device && store) store.set(a.device, { ...w, missions: m });
    if (m.progress[kind] === def.goal) {
      p.money += def.reward;
      a.client?.send(KMSG.notice, `📋 Görev tamam: ${def.text} (+${def.reward} ₺)`);
      this.saveWallet(id);
    }
    // every tab of the device sees the new progress
    for (const [oid, oa] of this.avatars) if (oid === id || (a.device && oa.device === a.device)) {
      const op = this.state.players.get(oid);
      if (op) op.missions = JSON.stringify(m);
    }
  }

  /** Add this session's change since its last save to the device wallet (only when something changed). */
  private saveWallet(id: string): void {
    const a = this.avatars.get(id);
    const p = this.state.players.get(id);
    const store = this.cls.wallets;
    if (!a?.device || !p || !store) return;
    const dm = p.money - a.saved.money;
    const dp = p.played - a.saved.played;
    const dw = p.won - a.saved.won;
    const w = store.get(a.device);
    const credit = a.lastCreditAt > (w?.lastCredit ?? -1e12) ? a.lastCreditAt : w?.lastCredit;
    if (!dm && !dp && !dw && credit === w?.lastCredit && w) return;
    store.set(a.device, {
      ...(w ?? {}),
      money: Math.max(0, (w?.money ?? a.saved.money) + dm),
      lastBonus: w?.lastBonus ?? Date.now(),
      seen: Date.now(),
      played: Math.min(65535, (w?.played ?? a.saved.played) + dp),
      won: Math.min(65535, (w?.won ?? a.saved.won) + dw),
      lastCredit: credit && credit > 0 ? credit : undefined,
    });
    a.saved = { money: p.money, played: p.played, won: p.won };
  }

  // ------------------------------------------------------------ turnuva
  private syncTour(): void {
    const T = this.tour;
    const who = (id: string): TourEntrant => {
      const p = this.state.players.get(id);
      return { id, name: p?.name ?? '?', bot: !!p?.isBot };
    };
    const table = (x: { table: number; ids: string[]; names: string[]; totals: number[] | null }) => ({
      table: x.table,
      players: x.ids.map((id, i) => ({ id, name: this.state.players.get(id)?.name ?? x.names[i] ?? '?', bot: this.state.players.get(id)?.isBot ?? true })),
      totals: x.totals,
    });
    const view: TourView = {
      phase: T.phase,
      fee: T.fee,
      host: T.host,
      entrants: T.entrants.map(who),
      pool: T.pool,
      semis: T.semis.map(table),
      final: T.final ? table(T.final) : null,
      podium: T.podium,
    };
    this.state.tour = JSON.stringify(view);
  }

  /** a player can enter only when not in a running match (or out on the vapur) */
  private tourBusy(p: KPlayer): boolean {
    if (p.aboard) return true;
    if (p.table >= 0 && this.state.tables[p.table]!.status !== 'open') return true;
    if (p.tavla >= 0 && this.state.tavla[p.tavla]!.status !== 'open') return true;
    return false;
  }

  private tourOpen(id: string, feeRaw: unknown): void {
    const p = this.state.players.get(id);
    const fee = Number(feeRaw);
    if (!p || p.isBot || !(TOUR_FEES as readonly number[]).includes(fee)) return;
    if (this.tour.phase !== 'idle' && this.tour.phase !== 'done') return this.error(id, 'Salonda zaten bir turnuva var.');
    if (this.tourBusy(p)) return this.error(id, 'Önce maçını bitir.');
    if (p.money < fee) return this.error(id, 'Giriş ücretine paran yetmiyor.');
    p.money -= fee;
    this.tour = { phase: 'open', fee, host: id, entrants: [id], pool: fee, semis: [], final: null, podium: [], nextAt: 0 };
    this.syncTour();
    this.broadcast(KMSG.notice, `🎯 ${p.name} bir okey turnuvası açtı (giriş ${fee} ₺). Katılmak için 🎯 Turnuva'ya dokun!`);
  }

  private tourJoin(id: string): void {
    const p = this.state.players.get(id);
    const T = this.tour;
    if (!p || p.isBot || T.phase !== 'open' || T.entrants.includes(id)) return;
    if (T.entrants.length >= TOUR_SIZE) return this.error(id, 'Turnuva dolu.');
    if (this.tourBusy(p)) return this.error(id, 'Önce maçını bitir.');
    if (p.money < T.fee) return this.error(id, 'Giriş ücretine paran yetmiyor.');
    p.money -= T.fee;
    T.entrants.push(id);
    T.pool += T.fee;
    this.syncTour();
  }

  private tourLeave(id: string): void {
    const T = this.tour;
    if (T.phase !== 'open' || !T.entrants.includes(id)) return;
    const p = this.state.players.get(id);
    if (p) p.money += T.fee;
    T.pool -= T.fee;
    T.entrants = T.entrants.filter((x) => x !== id);
    if (T.host === id) T.host = T.entrants[0] ?? '';
    if (!T.entrants.length) T.phase = 'idle';
    this.syncTour();
  }

  /** put a player (human or bot) on a seat without the walking / reach checks */
  private tourSeat(id: string, ti: number, s: number): void {
    const p = this.state.players.get(id);
    const t = this.state.tables[ti]!;
    if (!p) return;
    t.seats[s] = id;
    p.table = ti;
    p.seat = s;
    const a = this.avatars.get(id);
    if (a) {
      this.unwatch(id);
      const sp = seatPosition(ti, s);
      a.body = createBody(sp.x, sp.z);
      a.yaw = sp.yaw;
      a.queue = [];
      a.queueSeq = [];
      a.client?.send(MSG.teleport, { x: sp.x, y: 0, z: sp.z, yaw: sp.yaw } satisfies TeleportMsg);
    }
  }

  /** start a turnuva match at a table (no bets: the fees are the pool) */
  private tourBegin(ti: number, hands: number): void {
    const t = this.state.tables[ti]!;
    const rt = this.runtime[ti]!;
    t.bet = 0;
    t.hands = hands;
    t.partners = false;
    t.variant = '101';
    t.hostId = [...t.seats].find((x) => x && this.isHuman(x)) ?? '';
    rt.tour = true;
    t.pot = 0;
    for (let s = 0; s < 4; s++) t.totals[s] = 0;
    t.handNo = 0;
    t.lastMatch = '';
    rt.dealer = Math.floor(this.cls.rng() * 4);
    this.dealHand(ti);
  }

  /** a table for the turnuva: open and nobody on it */
  private tourFreeTables(n: number): number[] {
    const free: number[] = [];
    for (let ti = 0; ti < TABLE_COUNT && free.length < n; ti++) {
      const t = this.state.tables[ti]!;
      if (t.status === 'open' && [...t.seats].every((x) => !x)) free.push(ti);
    }
    return free;
  }

  private tourStartCmd(id: string): void {
    const T = this.tour;
    if (T.phase !== 'open' || T.host !== id) return;
    const tables = this.tourFreeTables(2);
    if (tables.length < 2) return this.error(id, 'Turnuva için iki boş masa lazım.');
    // entrants busy elsewhere by now (a match, the vapur) drop out with their fee back
    for (const e of [...T.entrants]) {
      const p = this.state.players.get(e);
      if (!p || this.tourBusy(p)) {
        if (p) {
          p.money += T.fee;
          this.avatars.get(e)?.client?.send(KMSG.notice, '🎯 Turnuva başladı ama sen meşguldün: giriş ücretin iade edildi.');
        }
        T.pool -= T.fee;
        T.entrants = T.entrants.filter((x) => x !== e);
        continue;
      }
      if (p.table >= 0 || p.tavla >= 0 || p.spot >= 0) this.stand(e);
    }
    if (!T.entrants.length) {
      T.phase = 'idle';
      return this.syncTour();
    }
    const order = [...T.entrants].sort(() => this.cls.rng() - 0.5);
    T.semis = tables.map((ti, k) => {
      const ids: string[] = [];
      for (let s = 0; s < 4; s++) {
        const human = order[k * 4 + s];
        const id = human ?? this.createBot(ti, s).id;
        this.tourSeat(id, ti, s);
        ids.push(id);
      }
      return { table: ti, ids, names: ids.map((x) => this.state.players.get(x)?.name ?? '?'), totals: null };
    });
    T.phase = 'semis';
    for (const ti of tables) this.tourBegin(ti, TOUR_HANDS.semi);
    this.syncTour();
    this.broadcast(KMSG.notice, `🎯 Turnuva başladı! Yarı finaller ${tables.map((x) => x + 1).join(' ve ')}. masalarda.`);
  }

  /** a turnuva table finished its match */
  private tourMatchDone(ti: number, totals: number[]): void {
    const T = this.tour;
    const t = this.state.tables[ti]!;
    const ids = [...t.seats];
    if (T.phase === 'semis') {
      const semi = T.semis.find((x) => x.table === ti);
      if (!semi || semi.totals) return;
      semi.totals = totals;
      semi.ids = ids;
      semi.names = ids.map((x) => this.state.players.get(x)?.name ?? '?');
      this.runtime[ti]!.tour = false;
      if (T.semis.every((x) => x.totals)) {
        T.nextAt = Date.now() + TOUR_BREAK_MS;
        this.broadcast(KMSG.notice, '🎯 Yarı finaller bitti! Final birazdan başlıyor.');
      }
    } else if (T.phase === 'final' && T.final?.table === ti) {
      T.final.totals = totals;
      T.final.ids = ids;
      T.final.names = ids.map((x) => this.state.players.get(x)?.name ?? '?');
      this.runtime[ti]!.tour = false;
      this.tourFinish();
    }
    this.syncTour();
  }

  /** best two of each semi meet at the first semi's table */
  private tourFinal(): void {
    const T = this.tour;
    if (T.phase !== 'semis') return;
    const finalists: { id: string; name: string }[] = [];
    for (const semi of T.semis) for (const s of tourRanking(semi.totals ?? [0, 0, 0, 0]).slice(0, 2)) finalists.push({ id: semi.ids[s]!, name: semi.names[s]! });
    // clear both semi tables: people stand up, bots that did not make it go home
    for (const semi of T.semis) {
      const t = this.state.tables[semi.table]!;
      for (let s = 0; s < 4; s++) {
        const id = t.seats[s]!;
        const p = id ? this.state.players.get(id) : undefined;
        t.seats[s] = '';
        if (!p) continue;
        p.table = -1;
        p.seat = -1;
        if (p.isBot && !finalists.some((f) => f.id === id)) this.state.players.delete(id);
      }
      this.resetTable(semi.table, false);
      t.hostId = '';
    }
    const ft = T.semis[0]!.table;
    const ids = finalists.map((f, s) => {
      const p = this.state.players.get(f.id);
      if (p) return f.id;
      // a finalist who left the salon: a bot plays on in their place
      const b = this.createBot(ft, s);
      return b.id;
    });
    ids.forEach((id, s) => this.tourSeat(id, ft, s));
    T.final = { table: ft, ids, names: ids.map((x) => this.state.players.get(x)?.name ?? '?'), totals: null };
    T.phase = 'final';
    this.tourBegin(ft, TOUR_HANDS.final);
    this.syncTour();
    this.broadcast(KMSG.notice, `🎯 Final ${ft + 1}. masada başladı: ${T.final.names.join(', ')}`);
  }

  private tourFinish(): void {
    const T = this.tour;
    const f = T.final!;
    const prizes = tourPrizes(T.pool);
    T.podium = tourRanking(f.totals ?? [0, 0, 0, 0]).map((s, place) => {
      const id = f.ids[s]!;
      const p = this.state.players.get(id);
      const bot = !p || p.isBot;
      const prize = place < prizes.length && !bot ? prizes[place]! : 0;
      if (p && prize > 0) {
        p.money += prize;
        this.saveWallet(id);
        this.avatars.get(id)?.client?.send(KMSG.notice, `🏆 Turnuvada ${place + 1}. oldun! +${prize} ₺`);
      }
      if (p && !p.isBot && place === 0) this.ach(id, 'tourWon');
      return { name: f.names[s] ?? p?.name ?? '?', bot, prize };
    });
    T.phase = 'done';
    this.broadcast(KMSG.notice, `🏆 Turnuva şampiyonu: ${T.podium[0]?.name ?? '?'}!`);
  }

  /** Arkadaşlar: ask a player in this salon to be friends, or accept their request. */
  private friendAdd(id: string, targetRaw: unknown): void {
    const a = this.avatars.get(id);
    const p = this.state.players.get(id);
    const target = typeof targetRaw === 'string' ? targetRaw : '';
    const b = this.avatars.get(target);
    const q = this.state.players.get(target);
    const store = this.cls.wallets;
    if (!a || !p || !b || !q || q.isBot || target === id || !store) return;
    const now = Date.now();
    if (now - a.lastFriendAt < 1000) return;
    a.lastFriendAt = now;
    if (!a.device || !b.device) return this.error(id, 'Arkadaşlık için ikinizin de bu cihazda kayıtlı cüzdanı olmalı.');
    if (a.device === b.device) return;
    const r = store.requestFriend(a.device, b.device);
    if (r === 'friends') {
      for (const [x, other] of [[a, q.name], [b, p.name]] as const) {
        x.client?.send(KMSG.notice, `👥 ${other} ile artık arkadaşsınız! Birbirinizin hangi salonda olduğunu görebilirsiniz.`);
        x.client?.send(KMSG.friendUpdate, {});
      }
    } else if (r === 'requested') {
      b.client?.send(KMSG.friendReq, { from: id, name: p.name } satisfies FriendReqMsg);
      a.client?.send(KMSG.notice, `👥 ${q.name} kişisine arkadaşlık isteği gönderildi.`);
    } else if (r === 'already') this.error(id, `${q.name} zaten arkadaşın.`);
    else if (r === 'full') this.error(id, 'Arkadaş listesi dolu (en fazla 50).');
  }

  /** Mevsimlik olay: the greeting, and on a bayram the harçlık (once per device and bayram). */
  private festivalWelcome(id: string): void {
    const fid = this.cls.festival?.current() ?? null;
    this.state.festival = fid ?? '';
    const f = fid ? festivalById(fid) : undefined;
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (!f || !p || !a) return;
    let gift = 0;
    const store = this.cls.wallets;
    if (f.gift > 0 && a.device && store) {
      this.saveWallet(id);
      if (store.giveGift(a.device, festivalKey(f.id as FestivalId, Date.now()), f.gift)) {
        gift = f.gift;
        p.money += gift;
        a.saved = { ...a.saved, money: p.money };
      }
    }
    this.clock.setTimeout(() => this.avatars.get(id)?.client?.send(KMSG.notice, gift ? `${f.greeting} +${gift} ₺` : f.greeting), 3000);
  }

  /** Weekly leaderboard: count a finished (or walked-out) match of a device player. */
  private recordWeekly(id: string, won: boolean, net: number): void {
    const a = this.avatars.get(id);
    const p = this.state.players.get(id);
    const store = this.cls.wallets;
    if (!a?.device || !p || p.isBot || !store) return;
    if (store.recordMatch(a.device, p.name, { won, net })) p.trophy = this.trophyOf(a.device);
  }

  /**
   * Başarımlar: count an event for a device player. The store unlocks and pays
   * (once per device, whatever tab); the money is mirrored into this session.
   */
  private ach(id: string, counter: AchCounter, n = 1): void {
    const a = this.avatars.get(id);
    const p = this.state.players.get(id);
    const store = this.cls.wallets;
    if (!a?.device || !p || p.isBot || !store) return;
    for (const d of store.bumpAch(a.device, counter, n)) {
      p.money += d.reward;
      a.saved.money += d.reward;
      a.client?.send(ACH_MSG, { id: d.id, reward: d.reward } satisfies AchUnlockMsg);
      const gift = accessoryForAch(d.id);
      if (gift) {
        this.syncAccOwned(id);
        a.client?.send(KMSG.notice, `🎁 Ödül: ${gift.emoji} ${gift.name} artık senin! Dolaptan takabilirsin.`);
      }
    }
  }

  // ------------------------------------------------------------ aksesuarlar
  /** Refresh the owned set of a player (and of every other tab of its device). */
  private syncAccOwned(id: string): void {
    const a = this.avatars.get(id);
    const p = this.state.players.get(id);
    const store = this.cls.wallets;
    if (!a || !p) return;
    if (!a.device || !store) {
      p.accOwned = a.owned;
      return;
    }
    const owned = store.accOwned(a.device);
    for (const [oid, oa] of this.avatars) if (oa.device === a.device) {
      const op = this.state.players.get(oid);
      if (op) op.accOwned = owned;
    }
  }

  /** Buy an accessory with play money; it is put on right away. */
  private accBuy(id: string, item: unknown): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const def = typeof item === 'string' ? accessoryById(item) : undefined;
    if (!p || !a || p.isBot || !def) return;
    const now = Date.now();
    if (now - a.lastAccAt < 400) return;
    a.lastAccAt = now;
    if (def.price <= 0) return this.error(id, `${def.name} satılmaz, başarımla kazanılır.`);
    if (p.accOwned & (1 << accIndex(def.id))) return this.error(id, 'Bu sende zaten var.');
    if (p.money < def.price) return this.error(id, 'Paran yetmiyor.');
    const store = this.cls.wallets;
    if (a.device && store) {
      // the purchase happens against the stored wallet (two tabs never pay twice)
      this.saveWallet(id);
      const r = store.buyAccessory(a.device, def.id);
      if (r === 'owned') {
        this.syncAccOwned(id);
        return this.error(id, 'Bu sende zaten var.');
      }
      if (r === 'poor') return this.error(id, 'Paran yetmiyor.');
      if (r !== 'ok') return;
      p.money -= def.price;
      a.saved.money -= def.price;
    } else {
      p.money -= def.price;
      a.owned |= 1 << accIndex(def.id);
    }
    this.syncAccOwned(id);
    a.client?.send(KMSG.notice, `🛍️ ${def.emoji} ${def.name} senin! Güle güle kullan.`);
    a.lastAccAt = 0;
    this.accWear(id, def.id, true);
  }

  /** Put an owned accessory on (replacing the one in its slot) or take it off. */
  private accWear(id: string, item: unknown, on: boolean): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const def = typeof item === 'string' ? accessoryById(item) : undefined;
    if (!p || !a || p.isBot || !def) return;
    const now = Date.now();
    if (now - a.lastAccAt < 150) return;
    a.lastAccAt = now;
    if (on && !(p.accOwned & (1 << accIndex(def.id)))) return this.error(id, `${def.name} sende yok.`);
    const next = sanitizeWear(wearToggle(p.acc, def.id, on), p.accOwned);
    p.acc = next;
    const store = this.cls.wallets;
    if (a.device && store) store.setWear(a.device, next);
  }

  /** Humans at a finished table; "friend" counts when one of them came by invite link. */
  private achTable(ids: string[]): void {
    const humans = ids.filter((x) => this.isHuman(x));
    if (humans.length >= 2 && humans.some((x) => this.avatars.get(x)?.invited)) for (const x of humans) this.ach(x, 'friend');
  }

  /** ⚽ a goal on the hall TV: everyone inside the hall saw it. */
  private checkTvGoal(now: number): void {
    const b = this.cls.tv?.current();
    // only simulated derbies have known goals; a real stream is opaque to the server
    const g = b && !isTvStream(b) ? tvMatchAt(b, now).goal : null;
    if (!b || !g) return;
    const key = `${b.id}:${g.t}`;
    if (key === this.tvGoalSeen) return;
    this.tvGoalSeen = key;
    for (const a of this.avatars.values()) if (!a.deck && inHall(a.body.x, a.body.z)) this.ach(a.id, 'tvGoal');
  }

  /** 🏆 on the name plate for this week's top 3. */
  private trophyOf(device: string): number {
    const r = device ? (this.cls.wallets?.weeklyRank(device) ?? 0) : 0;
    return r >= 1 && r <= 3 ? r : 0;
  }

  private removePlayer(id: string): void {
    const p = this.state.players.get(id);
    if (!p) return;
    // a turnuva entrant who leaves before the start gets the fee back
    if (this.tour.phase === 'open' && this.tour.entrants.includes(id)) this.tourLeave(id);
    this.saveWallet(id);
    const dev = this.avatars.get(id)?.device;
    if (dev && this.cls.wallets) this.cls.presence?.clear(this.cls.wallets.friendCode(dev), this.roomId);
    if (p.table >= 0 || p.tavla >= 0) this.stand(id, true);
    this.state.players.delete(id);
    this.avatars.delete(id);
  }

  private uniqueName(name: string): string {
    const names = new Set([...this.state.players.values()].map((p) => p.name));
    if (!names.has(name)) return name;
    for (let i = 2; ; i++) {
      const n = `${name.slice(0, 12)} ${i}`;
      if (!names.has(n)) return n;
    }
  }

  private handleInput(client: Client, msg: InputMsg): void {
    const a = this.avatars.get(client.sessionId);
    if (!a || !msg || typeof msg.s !== 'number') return;
    if (msg.s <= (a.queueSeq[a.queueSeq.length - 1] ?? a.lastSeq)) return;
    a.queue.push({ mx: finite(msg.mx, -1, 1), mz: finite(msg.mz, -1, 1), jump: msg.j === 1, crouch: msg.c === 1, sprint: msg.r === 1 });
    a.queueSeq.push(msg.s);
    a.yaw = finite(msg.y, -100, 100);
    if (a.queue.length > MAX_QUEUED) {
      a.queue.shift();
      a.queueSeq.shift();
    }
  }

  // ------------------------------------------------------------ seating
  private sit(id: string, tableRaw: unknown, seatRaw: unknown): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const ti = Number(tableRaw);
    if (!p || !a || !Number.isInteger(ti) || ti < 0 || ti >= TABLE_COUNT || p.table >= 0 || p.tavla >= 0) return;
    if (p.aboard) return this.error(id, 'Vapurdasın! Önce iskelede in.');
    const t = this.state.tables[ti]!;
    if (t.status !== 'open') return this.error(id, 'Bu masada oyun sürüyor.');
    this.unwatch(id);
    const tc = TABLES[ti]!;
    if (Math.hypot(a.body.x - tc.x, a.body.z - tc.z) > SIT_REACH + 0.6) return this.error(id, 'Masaya biraz daha yaklaş.');
    let seat = Number(seatRaw);
    if (!Number.isInteger(seat) || seat < 0 || seat > 3 || t.seats[seat] !== '') {
      // nearest free seat
      seat = -1;
      let best = Infinity;
      for (let s = 0; s < 4; s++) {
        if (t.seats[s] !== '') continue;
        const sp = seatPosition(ti, s);
        const d = Math.hypot(sp.x - a.body.x, sp.z - a.body.z);
        if (d < best) [seat, best] = [s, d];
      }
    }
    if (seat < 0) return this.error(id, 'Masa dolu.');
    t.seats[seat] = id;
    p.table = ti;
    p.seat = seat;
    if (!t.hostId || !this.isHuman(t.hostId)) t.hostId = id;
    const sp = seatPosition(ti, seat);
    a.body = createBody(sp.x, sp.z);
    a.yaw = sp.yaw;
    a.queue = [];
    a.queueSeq = [];
    a.client?.send(MSG.teleport, { x: sp.x, y: 0, z: sp.z, yaw: sp.yaw } satisfies TeleportMsg);
  }

  private isHuman(id: string): boolean {
    const p = this.state.players.get(id);
    return !!p && !p.isBot;
  }

  /** Leave the table; during a match a bot takes over the seat (the bet is lost). */
  private stand(id: string, leaving = false): void {
    const p = this.state.players.get(id);
    if (p && p.spot >= 0) return this.leaveSpot(id);
    if (p && p.tavla >= 0) return this.tavlaStand(id, leaving);
    if (p && p.table < 0 && (p.watch >= 0 || p.watchTavla >= 0)) return this.unwatch(id);
    if (!p || p.table < 0) return;
    const ti = p.table;
    const t = this.state.tables[ti]!;
    const seat = p.seat;
    const playing = t.status !== 'open';
    p.table = -1;
    p.seat = -1;
    // walking out of a running match counts as a lost match on the weekly board
    // (the bet is gone), so leaving when behind can't keep a clean record
    if (playing && t.status !== 'result' && !p.isBot) this.recordWeekly(id, false, -t.bet);
    if (playing) {
      const bot = this.createBot(ti, seat);
      t.seats[seat] = bot.id;
      this.tableEvent(ti, { type: 'botTookOver', seat, name: bot.name });
    } else t.seats[seat] = '';
    if (t.hostId === id) t.hostId = [...t.seats].find((s) => s && this.isHuman(s)) ?? '';
    if (!leaving) {
      const a = this.avatars.get(id);
      const sp = seatPosition(ti, seat);
      const tc = TABLES[ti]!;
      if (a) {
        const ox = (sp.x - tc.x) * 1.7;
        const oz = (sp.z - tc.z) * 1.7;
        a.body = createBody(tc.x + ox, tc.z + oz);
        a.client?.send(MSG.teleport, { x: tc.x + ox, y: 0, z: tc.z + oz, yaw: sp.yaw } satisfies TeleportMsg);
      }
    }
    // only bots left: close the table (a turnuva match plays on: the bracket needs its result)
    if (!this.runtime[ti]!.tour && ![...t.seats].some((s) => s && this.isHuman(s))) this.resetTable(ti, true);
  }

  private createBot(ti: number, seat: number, tavla = false): KPlayer {
    const p = new KPlayer();
    p.id = `kbot_${++this.botCounter}`;
    p.isBot = true;
    p.name = `🤖 ${randomNickname()}`;
    p.color = OUTFIT_COLORS[(this.botCounter * 3) % OUTFIT_COLORS.length]!;
    p.hat = this.botCounter % HATS.length;
    p.hair = (this.botCounter * 2) % HAIRS.length;
    p.skin = this.botCounter % SKINS.length;
    p.avatar = (this.botCounter * 4 + ti) % AVATARS.length;
    // the regulars like their kasket, bıyık and tespih
    p.acc = sanitizeWear(BOT_ACC[this.botCounter % BOT_ACC.length], ACC_ALL);
    p.money = START_MONEY;
    if (tavla) p.tavla = ti;
    else p.table = ti;
    p.seat = seat;
    this.state.players.set(p.id, p);
    return p;
  }

  private tableBot(id: string, m: { seat?: unknown; remove?: boolean }): void {
    const p = this.state.players.get(id);
    if (p && p.tavla >= 0) return this.tavlaBot(id, m);
    if (!p || p.table < 0) return;
    const t = this.state.tables[p.table]!;
    if (t.hostId !== id || t.status !== 'open') return;
    if (m?.remove) {
      for (let s = 3; s >= 0; s--) {
        const sid = t.seats[s]!;
        if (sid && this.state.players.get(sid)?.isBot) {
          t.seats[s] = '';
          this.state.players.delete(sid);
          return;
        }
      }
      return;
    }
    const seat = [0, 1, 2, 3].find((s) => t.seats[s] === '');
    if (seat === undefined) return;
    t.seats[seat] = this.createBot(p.table, seat).id;
  }

  /** "Masa ayarları": only the host of an open table; invalid values are ignored. */
  private configure(id: string, m: TableConfigMsg): void {
    const p = this.state.players.get(id);
    if (p && p.tavla >= 0) return this.tavlaConfigure(id, m);
    if (!p || p.table < 0) return;
    const t = this.state.tables[p.table]!;
    if (t.hostId !== id || t.status !== 'open') return;
    if ((BET_OPTIONS as readonly number[]).includes(Number(m?.bet))) t.bet = Number(m.bet);
    if ((HAND_OPTIONS as readonly number[]).includes(Number(m?.hands))) t.hands = Number(m.hands);
    if (m?.variant === '101' || m?.variant === 'okey') t.variant = m.variant;
    if (m?.mode === 'tekli' || m?.mode === 'esli') t.partners = m.mode === 'esli';
    // eşli is a 101 house rule
    if (t.variant === 'okey') t.partners = false;
    if (TURN_OPTIONS.some((o) => o.secs === Number(m?.turn))) t.turnSecs = Number(m.turn);
  }

  // ------------------------------------------------------------ match flow
  private startMatch(id: string): void {
    const p = this.state.players.get(id);
    if (p && p.tavla >= 0) return this.tavlaStart(id);
    if (!p || p.table < 0) return;
    const ti = p.table;
    const t = this.state.tables[ti]!;
    if (t.hostId !== id || t.status !== 'open') return;
    if ([...t.seats].some((s) => !s)) return this.error(id, '4 kişi gerekli (boş yerlere bot ekleyebilirsin).');
    const players = [...t.seats].map((s) => this.state.players.get(s)!);
    const poor = players.find((x) => x.money < t.bet);
    if (poor) return this.error(id, `${poor.name} masaya yetecek kadar para yok.`);
    for (const x of players) x.money -= t.bet;
    t.pot = t.bet * 4;
    for (let s = 0; s < 4; s++) t.totals[s] = 0;
    t.handNo = 0;
    t.lastMatch = '';
    this.runtime[ti]!.dealer = Math.floor(this.cls.rng() * 4);
    this.cls.analyticsSink?.tableStarted?.(players.filter((x) => !x.isBot).length, t.bet);
    this.dealHand(ti);
  }

  private dealHand(ti: number): void {
    const t = this.state.tables[ti]!;
    const rt = this.runtime[ti]!;
    rt.game = new OkeyGame(rt.dealer, this.cls.rng, { partners: t.partners, variant: t.variant as Variant });
    rt.dealer = (rt.dealer + 1) % 4;
    t.handNo++;
    t.status = 'playing';
    t.lastHand = '';
    rt.log = [];
    this.syncTable(ti, true);
    this.tableEvent(ti, { type: 'deal', handNo: t.handNo, dealer: rt.game.dealer });
    for (let s = 0; s < 4; s++) this.sendHand(ti, s);
  }

  private onHandEnd(ti: number, result: { scores: number[]; finisher: number | null }): void {
    const t = this.state.tables[ti]!;
    const rt = this.runtime[ti]!;
    for (let s = 0; s < 4; s++) t.totals[s] = t.totals[s]! + result.scores[s]!;
    t.lastHand = JSON.stringify(result);
    this.cls.analyticsSink?.handPlayed?.();
    if (t.handNo >= t.hands) {
      // match over: lowest total wins the pot (split on ties);
      // eşli: lowest team total, the two winners split the pot, both losers paid their bet
      const totals = [...t.totals];
      const teams = t.partners ? teamTotals(totals) : null;
      const min = teams ? Math.min(...teams) : Math.min(...totals);
      const winners = [0, 1, 2, 3].filter((s) => (teams ? teams[teamOf(s)] : totals[s]) === min);
      const shares = potShares(t.pot, winners);
      const payout = shares.map((x) => x - t.bet);
      for (const s of winners) {
        const pl = this.state.players.get(t.seats[s]!);
        if (pl) pl.money += shares[s]!;
      }
      // match statistics → level (people only)
      for (let s = 0; s < 4; s++) {
        const pl = this.state.players.get(t.seats[s]!);
        if (!pl || pl.isBot) continue;
        pl.played = Math.min(65535, pl.played + 1);
        if (winners.includes(s)) pl.won = Math.min(65535, pl.won + 1);
        this.saveWallet(pl.id);
        this.recordWeekly(pl.id, winners.includes(s), payout[s]!);
        this.mission(pl.id, 'match');
        this.ach(pl.id, 'okeyPlayed');
        if (winners.includes(s)) this.ach(pl.id, 'okeyWon');
        if (winners.includes(s) && t.partners) this.ach(pl.id, 'esliWon');
        if (t.hands >= 7) this.ach(pl.id, 'longMatch');
      }
      this.achTable([...t.seats]);
      const winnerTeams = teams ? [0, 1].filter((k) => teams[k] === min) : undefined;
      t.lastMatch = JSON.stringify({ totals, winners, pot: t.pot, payout, teams: teams ?? undefined, winnerTeams });
      if (rt.tour) this.clock.setTimeout(() => this.tourMatchDone(ti, totals), 0);
      if (this.cls.rng() < 0.6) this.clock.setTimeout(() => this.botSay(ti, 'Bir el daha!'), 1800);
      t.pot = 0;
      t.status = 'result';
      rt.until = Date.now() + this.cls.timing.result;
    } else {
      t.status = 'between';
      rt.until = Date.now() + this.cls.timing.between;
    }
    this.syncTable(ti, false);
  }

  private resetTable(ti: number, kickBots: boolean): void {
    const t = this.state.tables[ti]!;
    const rt = this.runtime[ti]!;
    rt.game = null;
    t.status = 'open';
    t.pot = 0;
    t.handNo = 0;
    t.view = '';
    t.turnEndsAt = 0;
    this.dropSpectators('okey', ti);
    if (kickBots) {
      for (let s = 0; s < 4; s++) {
        const sid = t.seats[s]!;
        if (sid && this.state.players.get(sid)?.isBot) {
          this.state.players.delete(sid);
          t.seats[s] = '';
        }
      }
    }
  }

  // ------------------------------------------------------------ okey actions
  private okeyAction(id: string, a: OkeyAction): void {
    const p = this.state.players.get(id);
    if (!p || p.table < 0 || !a || typeof a.t !== 'string') return;
    const ti = p.table;
    const g = this.runtime[ti]!.game;
    if (!g || this.state.tables[ti]!.status !== 'playing') return;
    const s = p.seat;
    const now = Date.now();
    const int = (v: unknown) => (typeof v === 'number' && Number.isInteger(v) ? v : -1);
    const tiles = (v: unknown) => (Array.isArray(v) && v.length <= 22 && v.every((x) => Number.isInteger(x)) ? (v as number[]) : []);
    let r: Result;
    switch (a.t) {
      case 'draw':
        r = g.drawFromDeck(s);
        break;
      case 'take':
        r = g.takeFromLeft(s);
        break;
      case 'putBack':
        r = g.putBack(s);
        break;
      case 'open':
        r = Array.isArray(a.groups) && a.groups.length <= 11 ? g.open(s, a.groups.map(tiles)) : { ok: false, error: 'Geçersiz.' };
        break;
      case 'lay':
        r = g.layMeld(s, tiles(a.tiles));
        break;
      case 'add':
        r = g.addToMeld(s, int(a.tile), int(a.meld));
        break;
      case 'swap':
        r = g.swapJoker(s, int(a.tile), int(a.meld));
        break;
      case 'discard':
        r = g.discard(s, int(a.tile));
        break;
      case 'deckEmpty':
        r = g.declareDeckEmpty(s);
        break;
      case 'steal':
        r = g.steal(s, int(a.tile), int(a.pile), now);
        break;
      case 'accuse':
        r = g.accuse(s, now);
        break;
      case 'show':
        r = g.showGosterge(s);
        break;
      case 'finish':
        r = g.finishHand(s, int(a.tile));
        break;
      default:
        return;
    }
    if (!r.ok) return this.error(id, r.error);
    this.applyEvents(ti, r.events);
  }

  private applyEvents(ti: number, events: OkeyEvent[]): void {
    const t = this.state.tables[ti]!;
    const g = this.runtime[ti]!.game!;
    let turnChanged = false;
    for (const e of events) {
      if (e.type === 'turn') turnChanged = true;
      this.logMove(ti, e);
      if (e.type === 'caught') {
        this.transfer(t.seats[e.thief]!, t.seats[e.by]!, STEAL_FINE);
        this.ach(t.seats[e.by]!, 'caught');
      } else if (e.type === 'falseAccusation') {
        const accused = e.accused ?? (g.turn !== e.by ? g.turn : null);
        if (accused !== null) this.transfer(t.seats[e.by]!, t.seats[accused]!, FALSE_ACCUSE_FINE);
      }
      if (e.type === 'stole') {
        // nobody is told directly: each opponent may notice "fishy hands" (55 %),
        // everyone can also spot the changed top tile of the pile
        for (let s = 0; s < 4; s++) {
          if (s === e.seat || (g.partners && s === partnerOf(e.seat))) continue;
          const pl = this.state.players.get(t.seats[s]!);
          if (!pl) continue;
          const noticed = this.cls.rng() < 0.55;
          if (pl.isBot) {
            if (noticed && this.cls.rng() < 0.6) this.runtime[ti]!.botAccuse.set(s, Date.now() + 1200 + this.cls.rng() * 3500);
          } else if (noticed) {
            this.avatars.get(pl.id)?.client?.send(KMSG.okeyEvent, { table: ti, e: { type: 'suspicious', seat: e.seat } } satisfies OkeyEventMsg);
          }
        }
        this.avatars.get(t.seats[e.seat]!)?.client?.send(KMSG.okeyEvent, { table: ti, e: { type: 'stoleOk', fromSeat: e.fromSeat } } satisfies OkeyEventMsg);
        continue;
      }
      if (e.type === 'caught' || e.type === 'falseAccusation') this.runtime[ti]!.botAccuse.clear();
      if (e.type === 'handEnd') {
        const f = e.result.finisher;
        if (f !== null) {
          const fid = t.seats[f]!;
          if (e.result.okeyFinish) this.ach(fid, 'okeyFinish');
          if (g.opened[f] === 'pairs') this.ach(fid, 'cifteFinish');
          if (g.openedThisTurn) this.ach(fid, 'eldenFinish');
        }
        // only the result goes to the room: the losers' racks stay hidden (the result screen shows scores only)
        this.tableEvent(ti, { type: 'handEnd', result: e.result });
        this.sendReplay(ti, e.result.finisher, e.result.okeyFinish);
        this.onHandEnd(ti, e.result);
        continue;
      }
      this.tableEvent(ti, e as unknown as OkeyEventMsg['e']);
    }
    if (t.status === 'playing') this.syncTable(ti, turnChanged);
    for (let s = 0; s < 4; s++) this.sendHand(ti, s);
  }

  private transfer(fromId: string, toId: string, amount: number): void {
    const from = this.state.players.get(fromId);
    const to = this.state.players.get(toId);
    if (!from || !to) return;
    const a = Math.min(amount, Math.max(0, from.money));
    from.money -= a;
    to.money += a;
  }

  private syncTable(ti: number, newTurn: boolean): void {
    const t = this.state.tables[ti]!;
    const g = this.runtime[ti]!.game;
    t.view = g ? JSON.stringify(g.publicView()) : '';
    if (g && newTurn && g.phase !== 'ended') {
      // the table's turn time scales the room's base timer (tests and SOKAK_TIMERS=fast shorten it)
      t.turnEndsAt = Date.now() + (this.cls.timing.turn * t.turnSecs) / TURN_SECONDS;
      this.runtime[ti]!.botAt = Date.now() + this.botDelay();
    }
  }

  private botDelay(): number {
    const { botMin, botMax } = this.cls.timing;
    return botMin + this.cls.rng() * (botMax - botMin);
  }

  /** A random bot at the table says one of the preset phrases (makes bot tables feel alive). */
  private botSay(ti: number, phrase: (typeof QUICK_CHAT_OKEY)[number]): void {
    const bots = [...(this.state.tables[ti]?.seats ?? [])].filter((id) => id && this.state.players.get(id)?.isBot);
    const q = QUICK_CHAT_OKEY.indexOf(phrase);
    if (!bots.length || q < 0) return;
    const id = bots[Math.floor(this.cls.rng() * bots.length)]!;
    this.broadcast(MSG.chat, { id, q } satisfies ChatMsg);
  }

  private sendHand(ti: number, seat: number): void {
    if (ti < 0 || seat < 0) return;
    const g = this.runtime[ti]!.game;
    const id = this.state.tables[ti]!.seats[seat];
    const c = id ? this.avatars.get(id)?.client : null;
    if (!g || !c) return;
    c.send(KMSG.hand, { table: ti, tiles: g.hands[seat], taken: g.turn === seat ? g.takenFromLeft : null });
  }

  private tableEvent(ti: number, e: OkeyEventMsg['e']): void {
    const msg: OkeyEventMsg = { table: ti, e };
    this.broadcast(KMSG.okeyEvent, msg);
  }

  private error(id: string, text: string): void {
    this.avatars.get(id)?.client?.send(KMSG.okeyError, text);
  }

  // ------------------------------------------------------------ orders & money
  private order(id: string, m: OrderMsg): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const item = MENU.find((x) => x.id === m?.item);
    if (!p || !a || !item || typeof m.to !== 'string') return;
    const now = Date.now();
    if (now - a.lastOrderAt < 1500) return;
    let to: string[];
    let chain = 0;
    if (m.to === 'all') {
      // herkese çay benden: everybody in the salon who is not out on the vapur
      to = [...this.state.players.values()].filter((x) => !x.aboard).map((x) => x.id);
    } else if (m.to === 'table') {
      if (p.tavla >= 0) to = [...this.state.tavla[p.tavla]!.seats].filter(Boolean);
      else if (p.table < 0) return this.error(id, 'Masaya ısmarlamak için bir masaya otur.');
      else to = [...this.state.tables[p.table]!.seats].filter(Boolean);
    } else {
      if (!this.state.players.has(m.to)) return;
      to = [m.to];
    }
    if (to.some((x) => this.state.players.get(x)?.aboard))
      return this.error(id, to.includes(id) ? 'Çaycı Rıza vapura yetişemez! Vapurdaki çaycıdan al.' : 'O vapurda, çaycı Rıza oraya yetişemez!');
    const cost = item.price * to.length;
    if (p.money < cost) return this.error(id, 'Paran yetmiyor. Veresiye isteyebilirsin.');
    a.lastOrderAt = now;
    p.money -= cost;
    if (m.to === 'all') {
      // çay zinciri: somebody else answering a round within TEA_CHAIN_MS adds a link
      const c = this.teaChain;
      chain = c && now - c.at < TEA_CHAIN_MS ? (c.by === id ? c.n : c.n + 1) : 1;
      this.teaChain = { n: chain, by: id, at: now };
    }
    const msg: ServedMsg = chain ? { from: id, to, item: item.id, chain } : { from: id, to, item: item.id };
    this.broadcast(KMSG.served, msg);
    if (item.id === 'cay') for (const x of to) this.ach(x, 'tea');
    // bots say thanks for a round on the house
    if (m.to === 'table' && (p.table >= 0 || p.tavla >= 0)) {
      const ti = p.table;
      if (ti >= 0) this.clock.setTimeout(() => this.botSay(ti, 'Eyvallah!'), 1500);
      this.mission(id, 'tea');
    }
  }

  // ------------------------------------------------------------ lobby helpers
  private updateMeta(): void {
    for (const a of this.avatars.values()) {
      if (!a.device) continue;
      this.saveWallet(a.id);
      // ranks move when people in other salons finish matches too
      const p = this.state.players.get(a.id);
      const tr = this.trophyOf(a.device);
      if (p && p.trophy !== tr) p.trophy = tr;
    }
    const humans = [...this.state.players.values()].filter((p) => !p.isBot).length;
    let playing = 0;
    let waiting = 0;
    for (const t of [...this.state.tables, ...this.state.tavla]) {
      if (t.status !== 'open') playing++;
      else if ([...t.seats].some((s) => s && this.isHuman(s))) waiting++;
    }
    const top = [...this.state.players.values()]
      .filter((p) => !p.isBot)
      .sort((a, b) => b.money - a.money)
      .slice(0, 5)
      .map((p) => ({ name: p.name, money: p.money }));
    const same = JSON.stringify(top) === JSON.stringify(this.meta.top ?? []);
    if (same && playing === this.meta.playing && waiting === this.meta.waiting && humans === this.meta.humans) return;
    Object.assign(this.meta, { playing, waiting, humans, top });
    void this.setMetadata({ ...this.meta });
  }

  /**
   * "Hızlı otur": go to a table without walking. With a table index it is that
   * table, otherwise the best one: people already waiting first, else an empty one.
   */
  private quickSeat(id: string, raw: unknown): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (!p || !a || p.table >= 0 || p.tavla >= 0) return;
    if (p.aboard) return this.error(id, 'Vapurdasın! Önce iskelede in.');
    if (p.spot >= 0) this.leaveSpot(id);
    this.unwatch(id);
    let ti = Number(raw);
    if (!Number.isInteger(ti) || ti < 0 || ti >= TABLE_COUNT) {
      const free = (i: number) => this.state.tables[i]!.status === 'open' && [...this.state.tables[i]!.seats].some((s) => !s);
      const waitingHumans = (i: number) => [...this.state.tables[i]!.seats].filter((s) => s && this.isHuman(s)).length;
      const order = [...Array(TABLE_COUNT).keys()].filter(free).sort((x, y) => waitingHumans(y) - waitingHumans(x));
      ti = order[0] ?? -1;
      if (ti < 0) return this.error(id, 'Şu an boş masa yok, biraz bekle.');
    }
    const t = this.state.tables[ti]!;
    if (t.status !== 'open' || ![...t.seats].some((s) => !s)) return this.error(id, 'Bu masada yer yok.');
    const tc = TABLES[ti]!;
    a.body = createBody(tc.x, tc.z + 1.8);
    this.sit(id, ti, undefined);
  }

  /** Host: fill the empty chairs with bots and deal right away. */
  private fillBotsAndStart(id: string): void {
    const p = this.state.players.get(id);
    if (p && p.tavla >= 0) {
      const t = this.state.tavla[p.tavla]!;
      if (t.hostId !== id || t.status !== 'open') return;
      for (let s = 0; s < 2; s++) if (t.seats[s] === '') t.seats[s] = this.createBot(p.tavla, s, true).id;
      return this.tavlaStart(id);
    }
    if (!p || p.table < 0) return;
    const t = this.state.tables[p.table]!;
    if (t.hostId !== id || t.status !== 'open') return;
    for (let s = 0; s < 4; s++) if (t.seats[s] === '') t.seats[s] = this.createBot(p.table, s).id;
    this.startMatch(id);
  }

  // ------------------------------------------------------------ market, simitçi, benches
  private buy(id: string, m: { shop?: unknown; item?: unknown }): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const shop = SHOPS.find((s) => s.id === m?.shop);
    const item = SHOP_ITEMS.find((i) => i.id === m?.item);
    if (!p || !a || !shop || !item || !shop.items.includes(item.id)) return;
    const now = Date.now();
    if (now - a.lastShopAt < 600) return;
    a.lastShopAt = now;
    // the vapur çaycısı stands on the deck: deck-local distance, only for riders
    const at = shop.deck ? a.deck : a.body;
    if (!at) return this.error(id, 'Vapur çaycısı sadece vapurda.');
    if (Math.hypot(at.x - shop.x, at.z - shop.z) > SHOP_REACH + 0.6) return this.error(id, `${shop.name}'e biraz daha yaklaş.`);
    if (p.money < item.price) return this.error(id, 'Paran yetmiyor.');
    p.money -= item.price;
    p.holding = item.id;
    p.uses = item.uses;
    p.fish = 0;
    if (shop.id === 'market') this.ach(id, 'market');
    if (item.id === 'cay') this.ach(id, 'tea');
  }

  private useItem(id: string): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (!p || !a || !p.holding || p.uses <= 0) return;
    if (p.holding === 'olta') return this.fishAction(id, p, a);
    const now = Date.now();
    if (now - a.lastUseAt < 1500) return;
    a.lastUseAt = now;
    const item = p.holding;
    p.uses--;
    if (p.uses <= 0) p.holding = '';
    this.broadcast(KMSG.used, { id, item } satisfies UsedMsg);
    // by the water a simit goes to the gulls (the client shows the dive)
    if (item === 'simit' && (bySea(a.body.x, a.body.z) || p.aboard)) {
      this.mission(id, 'gulls');
      this.ach(id, 'gulls');
    }
  }

  /** Q with a rod: cast → (a bite after a few seconds) → pull in time to land something. */
  private fishAction(id: string, p: KPlayer, a: Avatar): void {
    const now = Date.now();
    if (now - a.lastUseAt < 400) return;
    a.lastUseAt = now;
    const T = this.cls.timing;
    const spend = () => {
      p.fish = 0;
      a.cast++;
      p.uses--;
      if (p.uses <= 0) p.holding = '';
    };
    if (p.fish === 0) {
      if (p.aboard) return this.error(id, 'Vapurdan olta atılmaz, kaptan kızar!');
      if (!bySea(a.body.x, a.body.z)) return this.error(id, 'Olta atmak için sahile in, denize karşı dur.');
      const cast = ++a.cast;
      p.fish = 1;
      a.castX = a.body.x;
      a.castZ = a.body.z;
      this.broadcast(KMSG.used, { id, item: 'olta' } satisfies UsedMsg);
      const bite = T.biteMin + this.cls.rng() * (T.biteMax - T.biteMin);
      this.clock.setTimeout(() => {
        if (a.cast !== cast || p.fish !== 1) return;
        p.fish = 2;
        this.clock.setTimeout(() => {
          if (a.cast !== cast || p.fish !== 2) return;
          spend();
          this.error(id, 'Balık yemi kaptı, kaçtı! Vurunca hemen çekmelisin.');
        }, T.biteWindow);
      }, bite);
      return;
    }
    if (p.fish === 1) {
      spend();
      return this.error(id, 'Erken çektin, balık kaçtı!');
    }
    // a bite: land it
    let r = this.cls.rng() * FISH.reduce((s, f) => s + f.w, 0);
    const fish = FISH.find((f) => (r -= f.w) < 0) ?? FISH[0]!;
    spend();
    this.broadcast(KMSG.used, { id, item: 'olta', fish: fish.id } satisfies UsedMsg);
    if (fish.id !== 'ayakkabi') {
      this.mission(id, 'fish');
      this.ach(id, 'fish');
    }
  }

  private sitSpot(id: string, raw: unknown): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const i = Number(raw);
    const s = SIT_SPOTS[i];
    if (!p || !a || !s || p.table >= 0 || p.tavla >= 0 || p.spot >= 0 || p.aboard) return;
    if (Math.hypot(a.body.x - s.x, a.body.z - s.z) > SPOT_REACH + 0.6) return this.error(id, 'Biraz daha yaklaş.');
    if ([...this.state.players.values()].some((o) => o.spot === i)) return this.error(id, 'Orası dolu.');
    this.unwatch(id);
    p.spot = i;
    a.body = createBody(s.x, s.z);
    a.yaw = s.yaw;
    a.queue = [];
    a.queueSeq = [];
    a.client?.send(MSG.teleport, { x: s.x, y: 0, z: s.z, yaw: s.yaw } satisfies TeleportMsg);
    // the sahil ledge facing Kız Kulesi (no day cycle: any time is sunset here)
    if (s.label === 'Sahil duvarı') this.ach(id, 'ledge');
  }

  private leaveSpot(id: string): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (!p || p.spot < 0) return;
    const s = SIT_SPOTS[p.spot]!;
    p.spot = -1;
    if (!a) return;
    // step forward off the seat (seated people face away from the seat), or where the spot says
    const x = s.stand?.x ?? s.x - Math.sin(s.yaw) * 0.8;
    const z = s.stand?.z ?? s.z - Math.cos(s.yaw) * 0.8;
    a.body = createBody(x, z);
    a.queue = [];
    a.queueSeq = [];
    a.client?.send(MSG.teleport, { x, y: 0, z, yaw: s.yaw } satisfies TeleportMsg);
  }

  // ------------------------------------------------------------ the vapur
  /** "Vapura bin": at the pier's sea end while the vapur is docked. */
  private board(id: string): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (!p || !a || p.aboard || p.table >= 0 || p.tavla >= 0) return;
    const v = vapurState(this.cls.vapurNow());
    if (Math.hypot(a.body.x - BOARD_SPOT.x, a.body.z - BOARD_SPOT.z) > BOARD_REACH + 0.6) return this.error(id, 'Vapura binmek için iskeleye yaklaş.');
    if (!v.boardable) return this.error(id, 'Vapur seferde. İskeleye yanaşınca binebilirsin.');
    if (p.spot >= 0) this.leaveSpot(id);
    this.unwatch(id);
    // a free spot along the stern rail / the walkways
    const riders = [...this.avatars.values()].filter((o) => o.deck);
    let k = 0;
    while (k < 40 && riders.some((o) => Math.hypot(o.deck!.x - deckSpot(k).x, o.deck!.z - deckSpot(k).z) < 0.6)) k++;
    const s = deckSpot(k);
    a.deck = { x: s.x, z: s.z };
    a.yaw = s.yaw;
    a.queue = [];
    a.queueSeq = [];
    // the line comes in when you leave the shore
    p.fish = 0;
    a.cast++;
    p.aboard = true;
    this.placeOnDeck(a, v);
    this.ach(id, 'vapur');
  }

  /** "İn": only while the vapur lies at the pier. */
  private alight(id: string): void {
    const p = this.state.players.get(id);
    if (!p?.aboard) return;
    if (!vapurState(this.cls.vapurNow()).boardable) return this.error(id, 'Vapur iskeleye yanaşınca inebilirsin.');
    this.leaveVapur(id);
  }

  /** Off the boat, back on the pier (alighting, or dropped while riding). */
  private leaveVapur(id: string, notify = true): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (p) p.aboard = false;
    if (!a?.deck) return;
    a.deck = null;
    a.body = createBody(BOARD_SPOT.x, BOARD_SPOT.z);
    a.yaw = BOARD_SPOT.yaw;
    a.queue = [];
    a.queueSeq = [];
    if (notify) a.client?.send(MSG.teleport, { x: BOARD_SPOT.x, y: 0, z: BOARD_SPOT.z, yaw: BOARD_SPOT.yaw } satisfies TeleportMsg);
  }

  /** A rider's world body follows the vapur (others use it for distances, voice, gulls). */
  private placeOnDeck(a: Avatar, v: ReturnType<typeof vapurState>): void {
    const w = deckToWorld(v, a.deck!.x, a.deck!.z);
    a.body.x = w.x;
    a.body.y = w.y;
    a.body.z = w.z;
    a.body.vy = 0;
    a.body.onGround = true;
  }

  private credit(id: string): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    if (!p || !a) return;
    const now = Date.now();
    if (p.money >= 50) return this.error(id, 'Veresiye sadece parası bitene verilir.');
    if (now - a.lastCreditAt < CREDIT_COOLDOWN_MS) return this.error(id, 'Kahveci biraz bekle diyor…');
    a.lastCreditAt = now;
    p.money += CREDIT_AMOUNT;
    this.saveWallet(id);
  }

  // ------------------------------------------------------------ tick
  private tick(): void {
    const now = Date.now();
    const vapur = vapurState(this.cls.vapurNow());
    for (const a of this.avatars.values()) {
      const p = this.state.players.get(a.id);
      for (let k = 0; k < 3 && a.queue.length; k++) {
        const input = a.queue.shift()!;
        a.lastSeq = a.queueSeq.shift()!;
        // riders walk on the deck; their input is already in the deck frame
        if (a.deck) stepDeck(a.deck, input.mx, input.mz, SIM_DT);
        else if (p && p.table < 0 && p.tavla < 0 && p.spot < 0) stepBody(a.body, input, SIM_DT, KAHVE_WORLD);
      }
      if (a.deck) this.placeOnDeck(a, vapur);
      // walking away from the table you watch ends the watching
      if (p && (p.watch >= 0 || p.watchTavla >= 0)) {
        const okey = p.watch >= 0;
        const c = okey ? TABLES[p.watch]! : TAVLA_TABLES[p.watchTavla]!;
        if (a.deck || Math.hypot(a.body.x - c.x, a.body.z - c.z) > (okey ? SIT_REACH : TAVLA_REACH) + WATCH_SLACK) this.unwatch(a.id);
      }
      // walking off reels the line in
      if (p && p.fish > 0 && Math.hypot(a.body.x - a.castX, a.body.z - a.castZ) > 1.2) {
        p.fish = 0;
        a.cast++;
      }
    }
    for (let ti = 0; ti < TABLE_COUNT; ti++) this.tickTable(ti, now);
    for (let ti = 0; ti < TAVLA_COUNT; ti++) this.tickTavla(ti, now);
    if (now >= this.tvCheckAt) {
      this.tvCheckAt = now + 1000;
      if (this.tour.nextAt && now >= this.tour.nextAt) {
        this.tour.nextAt = 0;
        this.tourFinal();
      }
      if (now >= this.festivalCheckAt) {
        this.festivalCheckAt = now + 5_000;
        this.state.festival = this.cls.festival?.current() ?? '';
      }
      this.checkTvGoal(now);
    }
    this.sendSnapshots(now);
  }

  private tickTable(ti: number, now: number): void {
    const t = this.state.tables[ti]!;
    const rt = this.runtime[ti]!;
    if (t.status === 'between' && now >= rt.until) return this.dealHand(ti);
    if (t.status === 'result' && now >= rt.until) return this.resetTable(ti, false);
    const g = rt.game;
    if (t.status !== 'playing' || !g || g.phase === 'ended') return;
    for (const [seat, at] of rt.botAccuse) {
      if (now < at) continue;
      rt.botAccuse.delete(seat);
      const r = g.accuse(seat, now);
      if (r.ok) this.applyEvents(ti, r.events);
      if ((g.phase as string) === 'ended') return;
    }
    const sid = t.seats[g.turn]!;
    const pl = this.state.players.get(sid);
    // a person thinking for long: a bot at the table hurries them, once per turn
    if (pl && !pl.isBot && pl.connected && rt.nagged !== t.turnEndsAt && t.turnEndsAt - now < ((this.cls.timing.turn * t.turnSecs) / TURN_SECONDS) * 0.35) {
      rt.nagged = t.turnEndsAt;
      if (this.cls.rng() < 0.6) this.botSay(ti, 'Hadi oyna!');
    }
    if (pl?.isBot || !pl?.connected) {
      if (now < rt.botAt) return;
      rt.botAt = now + this.botDelay() * 0.6;
      const s = g.turn;
      const act = botAction(g, s);
      let r: Result;
      switch (act.type) {
        case 'drawDeck':
          r = g.drawFromDeck(s);
          break;
        case 'takeLeft':
          r = g.takeFromLeft(s);
          break;
        case 'deckEmpty':
          r = g.declareDeckEmpty(s);
          break;
        case 'show':
          r = g.showGosterge(s);
          break;
        case 'finish':
          r = g.finishHand(s, act.tile);
          break;
        case 'open':
          r = g.open(s, act.groups);
          break;
        case 'lay':
          r = g.layMeld(s, act.tiles);
          break;
        case 'add':
          r = g.addToMeld(s, act.tile, act.meldId);
          break;
        case 'discard': {
          // now and then a bot tries its luck stealing from the player opposite
          const opp = g.partners ? (s + 1) % 4 : (s + 2) % 4;
          if (pl?.isBot && g.variant === '101' && !g.stealUsed[s] && g.topDiscard(opp) !== null && this.cls.rng() < 0.06) {
            r = g.steal(s, act.tile, opp, now);
            break;
          }
          r = g.discard(s, act.tile);
          break;
        }
      }
      if (!r.ok) r = g.autoPlay(s);
      if (r.ok) this.applyEvents(ti, r.events);
      return;
    }
    if (now >= t.turnEndsAt) {
      const seat = g.turn;
      const r = g.autoPlay(seat);
      if (r.ok) {
        this.tableEvent(ti, { type: 'timeout', seat });
        this.applyEvents(ti, r.events);
      }
    }
  }

  private sendSnapshots(t: number): void {
    const all: PlayerSnap[] = [];
    for (const a of this.avatars.values()) {
      const p = this.state.players.get(a.id);
      // riders are sent in deck coordinates: every client places them on its own (exact) vapur
      if (a.deck) all.push([a.id, r2(a.deck.x), 0, r2(a.deck.z), r2(a.yaw), 8]);
      else all.push([a.id, r2(a.body.x), r2(a.body.y), r2(a.body.z), r2(a.yaw), p && (p.table >= 0 || p.tavla >= 0 || p.spot >= 0) ? 4 : 0]);
    }
    for (const a of this.avatars.values()) {
      if (!a.client) continue;
      const b = a.body;
      const me: NonNullable<SnapshotMsg['me']> = [b.x, b.y, b.z, b.vy, b.onGround ? 1 : 0, b.stamina, b.tired ? 1 : 0, -1];
      if (a.deck) me.push(a.deck.x, a.deck.z);
      const msg: SnapshotMsg = { t, a: a.lastSeq, me, p: all.filter((x) => x[0] !== a.id) };
      a.client.send(MSG.snapshot, msg);
    }
  }

  // ------------------------------------------------------------ seyirci (kibitzers) & the end-of-hand replay
  /** ids watching a table */
  private spectators(kind: 'okey' | 'tavla', ti: number): string[] {
    const out: string[] = [];
    this.state.players.forEach((p) => {
      if ((kind === 'okey' ? p.watch : p.watchTavla) === ti) out.push(p.id);
    });
    return out;
  }

  /** "👀 Seyret": stand behind a free side of a running table and get its public view (never a hand). */
  private watchTable(id: string, kindRaw: unknown, tableRaw: unknown): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const kind = kindRaw === 'tavla' ? 'tavla' : 'okey';
    const ti = Number(tableRaw);
    const count = kind === 'okey' ? TABLE_COUNT : TAVLA_COUNT;
    if (!p || !a || p.isBot || !Number.isInteger(ti) || ti < 0 || ti >= count || p.table >= 0 || p.tavla >= 0) return;
    if (p.aboard) return this.error(id, 'Vapurdasın! Önce iskelede in.');
    if ((kind === 'okey' ? p.watch : p.watchTavla) === ti) return;
    const t = kind === 'okey' ? this.state.tables[ti]! : this.state.tavla[ti]!;
    if (t.status === 'open') return this.error(id, 'Bu masada şu an oyun yok.');
    const c = kind === 'okey' ? TABLES[ti]! : TAVLA_TABLES[ti]!;
    if (Math.hypot(a.body.x - c.x, a.body.z - c.z) > (kind === 'okey' ? SIT_REACH : TAVLA_REACH) + 0.6) return this.error(id, 'Seyretmek için masaya biraz daha yaklaş.');
    const n = this.spectators(kind, ti).length;
    if (n >= SPECTATOR_LIMIT) return this.error(id, `Bu masanın etrafı dolu (${SPECTATOR_LIMIT} seyirci).`);
    if (p.spot >= 0) this.leaveSpot(id);
    p.watch = kind === 'okey' ? ti : -1;
    p.watchTavla = kind === 'tavla' ? ti : -1;
    this.seatAvatar(id, this.watchSpot(kind, ti, n));
  }

  /** Where the n-th spectator stands: okey at the four corners (then a step further out), tavla at the free ends. */
  private watchSpot(kind: 'okey' | 'tavla', ti: number, n: number): { x: number; z: number; yaw: number } {
    if (kind === 'okey') {
      const c = TABLES[ti]!;
      const th = ((n % 4) * Math.PI) / 2 + Math.PI / 4;
      const r = 1.6 + 0.45 * Math.floor(n / 4);
      return { x: c.x + Math.sin(th) * r, z: c.z + Math.cos(th) * r, yaw: th };
    }
    const c = TAVLA_TABLES[ti]!;
    const sx = n % 2 === 0 ? 1 : -1;
    const dz = [0, 0.55, -0.55][Math.floor(n / 2)] ?? 0;
    const x = c.x + sx * 1.2;
    const z = c.z + dz;
    return { x, z, yaw: Math.atan2(x - c.x, z - c.z) };
  }

  private unwatch(id: string): void {
    const p = this.state.players.get(id);
    if (!p || (p.watch < 0 && p.watchTavla < 0)) return;
    p.watch = -1;
    p.watchTavla = -1;
  }

  /** the match is over (table open again): everybody watching it steps back */
  private dropSpectators(kind: 'okey' | 'tavla', ti: number): void {
    for (const id of this.spectators(kind, ti)) this.unwatch(id);
  }

  /** Record the public part of an okey event for the end-of-hand replay (thefts and deck tiles stay secret). */
  private logMove(ti: number, e: OkeyEvent): void {
    const rt = this.runtime[ti]!;
    const g = rt.game;
    let m: ReplayMove | null = null;
    switch (e.type) {
      case 'drew':
        // a tile taken from the left was face up on the pile; a deck tile is never logged
        m = e.from === 'left' && g?.takenFromLeft != null ? { s: e.seat, k: 'draw', from: 'left', tile: g.takenFromLeft } : { s: e.seat, k: 'draw', from: e.from };
        break;
      case 'discarded':
        m = e.islek ? { s: e.seat, k: 'discard', tile: e.tile, islek: true } : { s: e.seat, k: 'discard', tile: e.tile };
        break;
      case 'opened':
        m = { s: e.seat, k: 'open', mode: e.mode, points: e.points };
        break;
      case 'laid': {
        const meld = g?.melds.find((x) => x.id === e.meldId);
        if (meld) m = { s: e.seat, k: 'lay', tiles: [...meld.tiles] };
        break;
      }
      case 'added':
        m = { s: e.seat, k: 'add', tile: e.tile, meld: e.meldId };
        break;
      case 'jokerSwapped':
        m = { s: e.seat, k: 'swap', meld: e.meldId };
        break;
      case 'shownGosterge':
        m = { s: e.seat, k: 'show', tile: e.tile };
        break;
    }
    if (!m) return;
    rt.log.push(m);
    if (rt.log.length > REPLAY_KEEP) rt.log.shift();
  }

  /** Hand over: the finisher's melds (public) and the last public moves, to the table's players and spectators. */
  private sendReplay(ti: number, finisher: number | null, okeyFinish: boolean): void {
    const t = this.state.tables[ti]!;
    const rt = this.runtime[ti]!;
    const g = rt.game;
    if (!g) return;
    const msg: HandReplayMsg = {
      table: ti,
      handNo: t.handNo,
      finisher,
      okeyFinish,
      okey: { ...g.ctx.okey },
      gosterge: g.gosterge,
      melds: finisher === null ? [] : g.melds.filter((m) => m.owner === finisher).map((m) => ({ ...m, tiles: [...m.tiles] })),
      moves: rt.log.slice(-REPLAY_SEND),
    };
    const to = new Set([...[...t.seats].filter((id) => id && this.isHuman(id)), ...this.spectators('okey', ti)]);
    for (const id of to) this.avatars.get(id)?.client?.send(KMSG.replay, msg);
  }

  // ------------------------------------------------------------ tavla
  private seatAvatar(id: string, sp: { x: number; z: number; yaw: number }): void {
    const a = this.avatars.get(id);
    if (!a) return;
    a.body = createBody(sp.x, sp.z);
    a.yaw = sp.yaw;
    a.queue = [];
    a.queueSeq = [];
    a.client?.send(MSG.teleport, { x: sp.x, y: 0, z: sp.z, yaw: sp.yaw } satisfies TeleportMsg);
  }

  private tavlaSit(id: string, tableRaw: unknown, seatRaw: unknown): void {
    const p = this.state.players.get(id);
    const a = this.avatars.get(id);
    const ti = Number(tableRaw);
    if (!p || !a || !Number.isInteger(ti) || ti < 0 || ti >= TAVLA_COUNT || p.table >= 0 || p.tavla >= 0 || p.spot >= 0) return;
    if (p.aboard) return this.error(id, 'Vapurdasın! Önce iskelede in.');
    const t = this.state.tavla[ti]!;
    if (t.status !== 'open') return this.error(id, 'Bu masada oyun sürüyor.');
    this.unwatch(id);
    const tc = TAVLA_TABLES[ti]!;
    if (Math.hypot(a.body.x - tc.x, a.body.z - tc.z) > TAVLA_REACH + 0.6) return this.error(id, 'Masaya biraz daha yaklaş.');
    let seat = Number(seatRaw);
    if (!(seat === 0 || seat === 1) || t.seats[seat] !== '') {
      seat = -1;
      let best = Infinity;
      for (let s = 0; s < 2; s++) {
        if (t.seats[s] !== '') continue;
        const sp = tavlaSeatPosition(ti, s);
        const d = Math.hypot(sp.x - a.body.x, sp.z - a.body.z);
        if (d < best) [seat, best] = [s, d];
      }
    }
    if (seat < 0) return this.error(id, 'Masa dolu.');
    t.seats[seat] = id;
    p.tavla = ti;
    p.seat = seat;
    if (!t.hostId || !this.isHuman(t.hostId)) t.hostId = id;
    this.seatAvatar(id, tavlaSeatPosition(ti, seat));
  }

  /** Leave a tavla table; during a match a bot takes over the seat (the bet stays in the pot). */
  private tavlaStand(id: string, leaving: boolean): void {
    const p = this.state.players.get(id);
    if (!p || p.tavla < 0) return;
    const ti = p.tavla;
    const t = this.state.tavla[ti]!;
    const seat = p.seat;
    p.tavla = -1;
    p.seat = -1;
    if (t.status !== 'open') {
      const bot = this.createBot(ti, seat, true);
      t.seats[seat] = bot.id;
      this.tavlaEvent(ti, { type: 'botTookOver', seat, name: bot.name });
    } else t.seats[seat] = '';
    if (t.hostId === id) t.hostId = [...t.seats].find((s) => s && this.isHuman(s)) ?? '';
    if (!leaving) {
      const sp = tavlaSeatPosition(ti, seat);
      const tc = TAVLA_TABLES[ti]!;
      this.seatAvatar(id, { x: tc.x + (sp.x - tc.x) * 1.9, z: tc.z + (sp.z - tc.z) * 1.9, yaw: sp.yaw });
    }
    if (![...t.seats].some((s) => s && this.isHuman(s))) this.resetTavla(ti, true);
  }

  private tavlaBot(id: string, m: { remove?: boolean }): void {
    const p = this.state.players.get(id);
    if (!p || p.tavla < 0) return;
    const t = this.state.tavla[p.tavla]!;
    if (t.hostId !== id || t.status !== 'open') return;
    if (m?.remove) {
      for (let s = 1; s >= 0; s--) {
        const sid = t.seats[s]!;
        if (sid && this.state.players.get(sid)?.isBot) {
          t.seats[s] = '';
          this.state.players.delete(sid);
          return;
        }
      }
      return;
    }
    const seat = [0, 1].find((s) => t.seats[s] === '');
    if (seat !== undefined) t.seats[seat] = this.createBot(p.tavla, seat, true).id;
  }

  private tavlaConfigure(id: string, m: { bet?: unknown; points?: unknown }): void {
    const p = this.state.players.get(id);
    if (!p || p.tavla < 0) return;
    const t = this.state.tavla[p.tavla]!;
    if (t.hostId !== id || t.status !== 'open') return;
    if ((BET_OPTIONS as readonly number[]).includes(Number(m?.bet))) t.bet = Number(m.bet);
    if ((MATCH_LENGTHS as readonly number[]).includes(Number(m?.points))) t.target = Number(m.points);
  }

  private tavlaStart(id: string): void {
    const p = this.state.players.get(id);
    if (!p || p.tavla < 0) return;
    const ti = p.tavla;
    const t = this.state.tavla[ti]!;
    if (t.hostId !== id || t.status !== 'open') return;
    if ([...t.seats].some((s) => !s)) return this.error(id, '2 kişi gerekli (boş yere bot oturtabilirsin).');
    const players = [...t.seats].map((s) => this.state.players.get(s)!);
    const poor = players.find((x) => x.money < t.bet);
    if (poor) return this.error(id, `${poor.name} masaya yetecek kadar para yok.`);
    for (const x of players) x.money -= t.bet;
    t.pot = t.bet * 2;
    t.score[0] = 0;
    t.score[1] = 0;
    t.lastMatch = '';
    this.tavlaRt[ti]!.match = new TavlaMatch(t.target, this.cls.rng);
    this.cls.analyticsSink?.tavlaStarted?.(players.filter((x) => !x.isBot).length, t.bet);
    this.tavlaBeginGame(ti, true);
  }

  private tavlaBeginGame(ti: number, first: boolean): void {
    const t = this.state.tavla[ti]!;
    const rt = this.tavlaRt[ti]!;
    if (!rt.match) return;
    if (!first) rt.match.nextGame();
    t.game = rt.match.games;
    t.status = 'playing';
    t.lastGame = '';
    for (const e of rt.match.game.openingEvents) this.tavlaEvent(ti, { ...e, game: t.game });
    this.syncTavla(ti, true);
  }

  private syncTavla(ti: number, newTurn: boolean): void {
    const t = this.state.tavla[ti]!;
    const rt = this.tavlaRt[ti]!;
    const g = rt.match?.game;
    t.view = g ? JSON.stringify(g.publicView()) : '';
    if (!g || g.phase === 'ended') return;
    const now = Date.now();
    if (newTurn) {
      t.turnEndsAt = now + this.cls.timing.turn;
      rt.botAt = now + this.botDelay();
    }
    // nothing (more) to play: pass the turn soon by itself (all dice played: a moment to undo first)
    rt.autoEndAt = g.canEndTurn ? now + (g.dice.length ? 1800 : 6000) : 0;
  }

  private tavlaAction(id: string, a: TavlaAction): void {
    const p = this.state.players.get(id);
    if (!p || p.tavla < 0 || !a || typeof a.t !== 'string') return;
    const ti = p.tavla;
    const g = this.tavlaRt[ti]!.match?.game;
    if (!g || this.state.tavla[ti]!.status !== 'playing') return;
    const side = p.seat as Side;
    const int = (v: unknown) => (typeof v === 'number' && Number.isInteger(v) ? v : -1);
    let r: TavlaResult;
    switch (a.t) {
      case 'roll':
        r = g.roll(side);
        break;
      case 'move':
        r = g.move(side, int(a.from), int(a.to));
        break;
      case 'undo':
        r = g.undo(side);
        break;
      case 'end':
        r = g.endTurn(side);
        break;
      default:
        return;
    }
    if (!r.ok) return this.error(id, r.error);
    this.tavlaApply(ti, r.events);
  }

  private tavlaApply(ti: number, events: TavlaEvent[]): void {
    let turnChanged = false;
    let ended: Extract<TavlaEvent, { type: 'gameEnd' }> | null = null;
    for (const e of events) {
      if (e.type === 'turn') turnChanged = true;
      if (e.type === 'gameEnd') ended = e;
      this.tavlaEvent(ti, { ...e });
    }
    if (ended) this.tavlaGameEnd(ti, ended);
    else this.syncTavla(ti, turnChanged);
  }

  private tavlaGameEnd(ti: number, e: Extract<TavlaEvent, { type: 'gameEnd' }>): void {
    const t = this.state.tavla[ti]!;
    const rt = this.tavlaRt[ti]!;
    const m = rt.match!;
    m.record();
    t.score[0] = m.score[0];
    t.score[1] = m.score[1];
    t.view = JSON.stringify(m.game.publicView());
    t.turnEndsAt = 0;
    rt.autoEndAt = 0;
    t.lastGame = JSON.stringify({ winner: e.winner, value: e.value, mars: e.mars, score: [...m.score] } satisfies TavlaGameResultView);
    this.cls.analyticsSink?.tavlaGamePlayed?.();
    if (e.mars) this.ach(t.seats[e.winner]!, 'tavlaMars');
    if (!m.over) {
      t.status = 'between';
      rt.until = Date.now() + this.cls.timing.between;
      return;
    }
    const w = m.winner!;
    const payout = [0, 1].map((s) => (s === w ? t.pot : 0) - t.bet);
    const winner = this.state.players.get(t.seats[w]!);
    if (winner) winner.money += t.pot;
    for (let s = 0; s < 2; s++) {
      const pl = this.state.players.get(t.seats[s]!);
      if (!pl || pl.isBot) continue;
      pl.played = Math.min(65535, pl.played + 1);
      if (s === w) pl.won = Math.min(65535, pl.won + 1);
      this.saveWallet(pl.id);
      this.recordWeekly(pl.id, s === w, payout[s]!);
      this.mission(pl.id, 'match');
      this.ach(pl.id, 'tavlaPlayed');
      if (s === w) this.ach(pl.id, 'tavlaWon');
    }
    this.achTable([...t.seats]);
    t.lastMatch = JSON.stringify({ score: [...m.score], winner: w, pot: t.pot, payout } satisfies TavlaMatchResultView);
    t.pot = 0;
    t.status = 'result';
    rt.until = Date.now() + this.cls.timing.result;
  }

  private resetTavla(ti: number, kickBots: boolean): void {
    const t = this.state.tavla[ti]!;
    const rt = this.tavlaRt[ti]!;
    rt.match = null;
    rt.autoEndAt = 0;
    t.status = 'open';
    t.pot = 0;
    t.game = 0;
    t.view = '';
    t.turnEndsAt = 0;
    this.dropSpectators('tavla', ti);
    if (!kickBots) return;
    for (let s = 0; s < 2; s++) {
      const sid = t.seats[s]!;
      if (sid && this.state.players.get(sid)?.isBot) {
        this.state.players.delete(sid);
        t.seats[s] = '';
      }
    }
  }

  private tickTavla(ti: number, now: number): void {
    const t = this.state.tavla[ti]!;
    const rt = this.tavlaRt[ti]!;
    if (t.status === 'between' && now >= rt.until) return this.tavlaBeginGame(ti, false);
    if (t.status === 'result' && now >= rt.until) return this.resetTavla(ti, false);
    const g = rt.match?.game;
    if (t.status !== 'playing' || !g || g.phase === 'ended') return;
    const side = g.turn;
    const pl = this.state.players.get(t.seats[side]!);
    if (pl?.isBot || !pl?.connected) {
      if (now < rt.botAt) return;
      const step = botStep(g, side);
      if (!step) return;
      rt.botAt = now + this.botDelay() * (step.type === 'move' ? 0.5 : 0.8);
      let r: TavlaResult = step.type === 'roll' ? g.roll(side) : step.type === 'move' ? g.move(side, step.from, step.to) : g.endTurn(side);
      if (!r.ok) r = autoTurn(g, side);
      if (r.ok) this.tavlaApply(ti, r.events);
      return;
    }
    if (rt.autoEndAt && now >= rt.autoEndAt && g.canEndTurn) {
      const r = g.endTurn(side);
      if (r.ok) this.tavlaApply(ti, r.events);
      return;
    }
    if (now >= t.turnEndsAt) {
      const r = autoTurn(g, side);
      if (r.ok) {
        this.tavlaEvent(ti, { type: 'timeout', seat: side });
        this.tavlaApply(ti, r.events);
      }
    }
  }

  private tavlaEvent(ti: number, e: TavlaEventMsg['e']): void {
    this.broadcast(KMSG.tavlaEvent, { table: ti, e } satisfies TavlaEventMsg);
  }

  // ------------------------------------------------------------ staff (admin panel, via matchMaker.remoteRoomCall)
  /** players of this salon for the owner's panel (no device tokens) */
  staffInfo(): StaffSalonInfo {
    const players: StaffSalonInfo['players'] = [];
    this.state.players.forEach((p) => players.push({ sessionId: p.id, name: p.name, money: p.money, isBot: p.isBot, connected: p.connected, table: p.table }));
    return { roomId: this.roomId, name: this.meta.name, private: this.meta.private, players };
  }

  /** remove a player (not a bot) from this salon; their device cannot rejoin it */
  staffKick(sessionId: string): boolean {
    const p = this.state.players.get(sessionId);
    const a = this.avatars.get(sessionId);
    if (!p || p.isBot || !a) return false;
    if (a.device) this.staffBanned.add(a.device);
    const c = a.client;
    if (p.aboard) this.leaveVapur(sessionId, false);
    // remove first: the player's seat goes to a bot and the wallet is saved
    this.removePlayer(sessionId);
    c?.leave(STAFF_KICK_CODE);
    return true;
  }

  /** close the salon: everybody is sent back to the lobby with a notice */
  staffClose(): number {
    const n = this.clients.length;
    for (const id of [...this.avatars.keys()]) this.saveWallet(id);
    void this.disconnect(STAFF_CLOSE_CODE);
    return n;
  }

  /** banner for everybody in this salon */
  staffAnnounce(text: string): void {
    this.broadcast(KMSG.announce, String(text).slice(0, 160));
  }

  /** give (or take) play money; returns the new balance, or null for an unknown/bot player */
  staffGrant(sessionId: string, amount: number): number | null {
    const p = this.state.players.get(sessionId);
    if (!p || p.isBot || !Number.isFinite(amount)) return null;
    const before = p.money;
    p.money = Math.max(0, Math.min(1_000_000_000, Math.round(p.money + amount)));
    this.saveWallet(sessionId);
    const d = p.money - before;
    if (d) this.avatars.get(sessionId)?.client?.send(KMSG.notice, d > 0 ? `🎁 Kahvehaneden hediye: +${d} ₺` : `🧾 Bakiyen düzeltildi: ${d} ₺`);
    return p.money;
  }

  // ------------------------------------------------------------ test helpers
  debugTavla(ti: number): TavlaMatch | null {
    return this.tavlaRt[ti]?.match ?? null;
  }

  debugGame(ti: number): OkeyGame | null {
    return this.runtime[ti]?.game ?? null;
  }

  debugPlace(id: string, x: number, z: number): void {
    const a = this.avatars.get(id);
    if (a) a.body = createBody(x, z);
  }

  debugDeck(id: string): { x: number; z: number } | null {
    const d = this.avatars.get(id)?.deck;
    return d ? { ...d } : null;
  }

  debugBody(id: string): { x: number; y: number; z: number } | null {
    const b = this.avatars.get(id)?.body;
    return b ? { x: b.x, y: b.y, z: b.z } : null;
  }
}

function r2(n: number): number {
  return Math.round(n * 100) / 100;
}
