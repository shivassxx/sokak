import { Suspense, lazy, useEffect, useState } from 'react';
import { AVATARS, NAME_MAX, levelOf, levelTitle, wearToggle, type SalonInfo } from '@sokak/shared';
import { loadPrefs, savePrefs, type Prefs } from '../prefs';
import { play } from '../../game/audio';
import { getAccessories, getWallet, listSalons, type KahveJoin } from '../../net/connection';
import { Preview } from '../Home';
import { SettingsPanel } from '../Settings';
import { Icon, Sheet } from './Sheet';

const Wardrobe = lazy(() => import('../Wardrobe').then((m) => ({ default: m.Wardrobe })));

interface Props {
  /** roomId from a friend's salon link */
  invite: string | null;
  busy: boolean;
  error: string | null;
  onJoin: (p: Prefs, how: KahveJoin) => void;
}

type Open = null | 'profile' | 'private' | 'settings';

/** The iOS app's start screen: one big Oyna, a private-table sheet, profile and settings. No lobby page. */
export function AppHome({ invite, busy, error, onJoin }: Props) {
  const [prefs, setPrefs] = useState<Prefs>(loadPrefs);
  const [open, setOpen] = useState<Open>(null);
  const [wallet, setWallet] = useState<{ money: number; played: number; won: number } | null>(null);
  const [wardrobe, setWardrobe] = useState<{ owned: number; wear: number; money: number } | null>(null);
  // after the name sheet closes, carry on with the join the player asked for
  const [pending, setPending] = useState<KahveJoin | null>(null);

  useEffect(() => {
    getWallet()
      .then(setWallet)
      .catch(() => setWallet(null));
  }, []);

  const update = (p: Partial<Prefs>) => {
    const next = { ...prefs, ...p };
    setPrefs(next);
    savePrefs(next);
  };

  const join = (how: KahveJoin) => {
    play('click');
    if (!prefs.name.trim()) {
      setPending(how);
      setOpen('profile');
      return;
    }
    setOpen(null);
    onJoin(prefs, how);
  };
  const closeProfile = () => {
    setOpen(null);
    if (pending && prefs.name.trim()) onJoin(prefs, pending);
    setPending(null);
  };

  const openWardrobe = () => {
    play('click');
    getAccessories()
      .then((w) => {
        setWardrobe(w);
        if (prefs.acc === undefined) update({ acc: w.wear });
      })
      .catch(() => setWardrobe({ owned: 0, wear: 0, money: wallet?.money ?? 0 }));
  };

  const level = wallet ? levelOf(wallet.played, wallet.won) : 1;
  const name = prefs.name.trim() || 'Adını yaz';

  return (
    <div className="app-home">
      <div className="scene" aria-hidden="true">
        <Skyline />
      </div>
      <div className="preview">
        <Preview prefs={prefs} />
      </div>

      <button className="app-profile app-glass" onClick={() => (play('click'), setOpen('profile'))} aria-label="Profil">
        <span className="lv">{level}</span>
        <span className="who">
          <b>{name}</b>
          <small>{levelTitle(level)}</small>
        </span>
      </button>

      <div className="app-money app-glass">
        <span className="coin">₺</span>
        {wallet ? wallet.money.toLocaleString('tr-TR') : '—'}
        <button className="plus" aria-label="Dolap" onClick={openWardrobe}>
          <Icon name="plus" />
        </button>
      </div>

      <div className="app-corner">
        <button className="app-btn icon" aria-label="Ayarlar" onClick={() => (play('click'), setOpen('settings'))}>
          <Icon name="gear" />
        </button>
      </div>

      <div className="title">
        <h1>Sokak Okey</h1>
        <p>{invite ? 'Arkadaşların masada, seni bekliyor!' : 'Akşam oldu, masalar kuruldu'}</p>
        <Tips />
        <Online />
      </div>

      {error && <div className="err">{error}</div>}

      <div className="cta">
        <button className="app-btn solid play" disabled={busy} onClick={() => join(invite ? { roomId: invite, invited: true } : { quick: true })}>
          {busy ? 'Bağlanıyor…' : invite ? 'Katıl' : 'Oyna'}
        </button>
        <button className="app-btn" disabled={busy} onClick={() => (play('click'), setOpen('private'))}>
          <Icon name="lock" />
          Özel masa
        </button>
      </div>

      {open === 'profile' && (
        <Sheet title="Profil" sub={pending ? 'Önce bir takma ad seç' : undefined} onClose={closeProfile}>
          <div className="app-list">
            <label className="app-field">
              <span>Takma adın</span>
              <input
                value={prefs.name}
                maxLength={NAME_MAX}
                placeholder="ör. Afacan Ali"
                autoFocus={!!pending}
                onChange={(e) => update({ name: e.target.value })}
                onKeyDown={(e) => e.key === 'Enter' && closeProfile()}
              />
            </label>
            <div className="app-field">
              <span>Karakterin</span>
              <div className="app-pick">
                <button className="app-row" style={{ width: 52, justifyContent: 'center' }} aria-label="Önceki karakter" onClick={() => update({ avatar: (prefs.avatar + AVATARS.length - 1) % AVATARS.length })}>
                  <Icon name="left" />
                </button>
                <span className="name">{AVATARS[prefs.avatar]?.name}</span>
                <button className="app-row" style={{ width: 52, justifyContent: 'center' }} aria-label="Sonraki karakter" onClick={() => update({ avatar: (prefs.avatar + 1) % AVATARS.length })}>
                  <Icon name="right" />
                </button>
              </div>
            </div>
            <button className="app-row" onClick={openWardrobe}>
              <Icon name="plus" />
              <span className="grow">Dolap</span>
              <small>aksesuarlar</small>
            </button>
            {pending && (
              <button className="app-btn solid" disabled={!prefs.name.trim()} onClick={closeProfile}>
                Devam
              </button>
            )}
            <p className="app-note">Hesap yok, kayıt yok. Sadece bir takma ad. Oyun parası gerçek değildir.</p>
          </div>
        </Sheet>
      )}

      {open === 'private' && <PrivateSheet busy={busy} onClose={() => setOpen(null)} onJoin={join} />}

      {open === 'settings' && (
        <Sheet title="Ayarlar" onClose={() => setOpen(null)}>
          <SettingsPanel inGame={false} onClose={() => setOpen(null)} />
        </Sheet>
      )}

      {wardrobe && (
        <Suspense fallback={null}>
          <Wardrobe
            look={prefs}
            owned={wardrobe.owned}
            worn={(prefs.acc ?? wardrobe.wear) & wardrobe.owned}
            money={wardrobe.money}
            onWear={(id, on) => update({ acc: wearToggle((prefs.acc ?? wardrobe.wear) & wardrobe.owned, id, on) })}
            onClose={() => setWardrobe(null)}
          />
        </Suspense>
      )}
    </div>
  );
}

function PrivateSheet({ busy, onClose, onJoin }: { busy: boolean; onClose: () => void; onJoin: (how: KahveJoin) => void }) {
  const [salons, setSalons] = useState<SalonInfo[] | null | undefined>(undefined);
  useEffect(() => {
    listSalons()
      .then(setSalons)
      .catch(() => setSalons(null));
  }, []);
  return (
    <Sheet title="Özel masa" onClose={onClose}>
      <div className="app-list">
        <button className="app-row on" disabled={busy} onClick={() => onJoin({ create: true, private: true })}>
          <Icon name="lock" />
          <span className="grow">Yeni özel masa</span>
          <small>linkini arkadaşlarına at</small>
        </button>
        <p className="app-note">Açık salonlar</p>
        {salons === undefined && <p className="app-note">Yükleniyor…</p>}
        {salons === null && <p className="app-note">Salonlar şu an alınamadı.</p>}
        {salons?.length === 0 && <p className="app-note">Şu an açık salon yok. Oyna’ya bas, sana bir tane açalım.</p>}
        {salons?.map((s) => (
          <button key={s.roomId} className="app-row" disabled={busy || s.players >= s.max} onClick={() => onJoin({ roomId: s.roomId })}>
            <Icon name="table" />
            <span className="grow">{s.name}</span>
            <small>
              {s.players}/{s.max} kişi{s.waiting ? ` · ${s.waiting} masa bekliyor` : ''}
            </small>
          </button>
        ))}
      </div>
    </Sheet>
  );
}

const TIPS = [
  'Okeyi yerinde kullan, el çabuk biter',
  'Göstergeyi gösteren 101 puan kazanır',
  'Kazanınca çaylar senden!',
  'Masada eksik varsa bot çağırabilirsin',
  'Çaycıya seslen, herkese çay ısmarla',
  'Akşam vapuru Kız Kulesi’ne gider',
];

/** One short tip under the title, changing every few seconds. */
function Tips() {
  const [i, setI] = useState(() => Math.floor(Math.random() * TIPS.length));
  useEffect(() => {
    const t = setInterval(() => setI((n) => (n + 1) % TIPS.length), 5000);
    return () => clearInterval(t);
  }, []);
  return (
    <p className="tip" key={i}>
      {TIPS[i]}
    </p>
  );
}

/** "12 kişi kahvede · 3 masa kuruldu" from the open salon list; hidden when the server cannot be reached. */
function Online() {
  const [s, setS] = useState<{ players: number; tables: number } | null>(null);
  useEffect(() => {
    let alive = true;
    const load = () =>
      listSalons()
        .then((l) => alive && setS({ players: l.reduce((a, x) => a + x.players, 0), tables: l.reduce((a, x) => a + x.playing + x.waiting, 0) }))
        .catch(() => alive && setS(null));
    void load();
    const t = setInterval(load, 15000);
    return () => {
      alive = false;
      clearInterval(t);
    };
  }, []);
  if (!s) return null;
  return (
    <div className="online app-glass">
      <i />
      {s.players > 0 ? `${s.players} kişi kahvede` : 'Kahve seni bekliyor'}
      {s.tables > 0 && ` · ${s.tables} masa kuruldu`}
    </div>
  );
}

/** Sunset sahil behind the home screen: Kız Kulesi, the old-city skyline, a passing vapur, gulls, clouds and a string of lights (pure SVG + CSS motion, no download). */
function Skyline() {
  const bulbs = Array.from({ length: 15 }, (_, i) => {
    const x = 20 + i * 68;
    const y = 18 + 22 * Math.sin((i / 14) * Math.PI);
    return { x, y };
  });
  return (
    <svg viewBox="0 0 1000 400" preserveAspectRatio="xMidYMax slice" width="100%" height="100%">
      <defs>
        <linearGradient id="app-sky" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#6a4fb8" />
          <stop offset="0.5" stopColor="#ff7f9c" />
          <stop offset="1" stopColor="#ffb48a" />
        </linearGradient>
        <linearGradient id="app-sea" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#c0628f" />
          <stop offset="1" stopColor="#3d1c36" />
        </linearGradient>
        <radialGradient id="app-sun" cx="0.5" cy="0.5" r="0.5">
          <stop offset="0" stopColor="#fff2c8" />
          <stop offset="0.55" stopColor="#ffd9a0" stopOpacity="0.9" />
          <stop offset="1" stopColor="#ffb48a" stopOpacity="0" />
        </radialGradient>
        <radialGradient id="app-bulb" cx="0.5" cy="0.5" r="0.5">
          <stop offset="0" stopColor="#fff6d0" />
          <stop offset="0.4" stopColor="#ffd56b" stopOpacity="0.8" />
          <stop offset="1" stopColor="#ffd56b" stopOpacity="0" />
        </radialGradient>
      </defs>
      <rect width="1000" height="400" fill="url(#app-sky)" />
      {/* first stars */}
      {[
        [90, 40], [230, 70], [380, 30], [690, 55], [860, 35], [950, 80], [520, 60],
      ].map(([x, y], i) => (
        <circle key={i} className="star" cx={x} cy={y} r="1.6" fill="#fff" style={{ animationDelay: `${i * 0.7}s` }} />
      ))}
      <circle className="sun" cx="560" cy="252" r="90" fill="url(#app-sun)" />
      <circle cx="560" cy="252" r="44" fill="#ffe2b0" />
      {/* drifting clouds */}
      <g className="cloud c1" fill="#fff" opacity="0.35">
        <ellipse cx="0" cy="120" rx="70" ry="12" />
        <ellipse cx="30" cy="112" rx="40" ry="10" />
      </g>
      <g className="cloud c2" fill="#ffe1ec" opacity="0.4">
        <ellipse cx="0" cy="170" rx="90" ry="10" />
        <ellipse cx="-30" cy="163" rx="45" ry="9" />
      </g>
      {/* historic peninsula: domes and minarets */}
      <path
        fill="#6b3a63"
        opacity="0.8"
        d="M330 300 L330 284 Q350 268 370 284 L380 284 L380 270 Q410 240 440 270 L440 262 L446 200 L452 262 L470 262 Q505 222 540 262 L560 262 L566 196 L572 262 L600 262 L600 280 Q630 258 660 280 L700 280 L706 236 L712 280 L730 280 L730 300 Z"
      />
      {/* Kız Kulesi on its rock */}
      <path fill="#4f2649" d="M745 302 Q775 288 805 302 Z M760 292 L760 272 L790 272 L790 292 Z M767 272 L767 234 L783 234 L783 272 Z M764 234 L775 210 L786 234 Z" />
      <circle className="lamp" cx="775" cy="246" r="3" fill="#ffe08a" />
      <rect y="300" width="1000" height="100" fill="url(#app-sea)" />
      {/* sun path on the water */}
      <g className="shimmer" fill="#ffd9a0">
        <rect x="515" y="306" width="90" height="3" rx="1.5" opacity="0.5" />
        <rect x="528" y="318" width="64" height="3" rx="1.5" opacity="0.4" />
        <rect x="540" y="330" width="40" height="3" rx="1.5" opacity="0.3" />
        <rect x="548" y="342" width="24" height="3" rx="1.5" opacity="0.25" />
      </g>
      {/* the vapur crossing */}
      <g className="vapur">
        <path fill="#2e1630" d="M0 300 L70 300 L62 312 L8 312 Z" />
        <rect x="14" y="290" width="44" height="10" fill="#2e1630" />
        <rect x="30" y="279" width="7" height="11" fill="#2e1630" />
        {[18, 26, 34, 42, 50].map((x) => (
          <rect key={x} x={x} y="293" width="4" height="3" fill="#ffd56b" />
        ))}
      </g>
      {/* gulls */}
      {[0, 1, 2].map((i) => (
        <path key={i} className={`gull g${i}`} d="M0 0 q6 -6 12 0 q6 -6 12 0" fill="none" stroke="#3d1c36" strokeWidth="2" strokeLinecap="round" />
      ))}
      {/* string of lights over the terrace */}
      <path d={`M0 14 ${bulbs.map((b) => `L${b.x} ${b.y}`).join(' ')} L1000 14`} fill="none" stroke="#3d1c36" strokeWidth="1.5" opacity="0.7" />
      {bulbs.map((b, i) => (
        <g key={i}>
          <circle className="bulb" cx={b.x} cy={b.y + 7} r="12" fill="url(#app-bulb)" style={{ animationDelay: `${(i % 5) * 0.4}s` }} />
          <circle cx={b.x} cy={b.y + 7} r="3" fill="#fff3c4" />
        </g>
      ))}
      {/* terrace railing in front */}
      <g fill="#3d1c36" opacity="0.9">
        <rect y="372" width="1000" height="6" />
        {Array.from({ length: 26 }, (_, i) => (
          <rect key={i} x={i * 40 + 6} y="378" width="5" height="22" />
        ))}
      </g>
    </svg>
  );
}
