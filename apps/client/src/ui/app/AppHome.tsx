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

/** Sunset sahil silhouette behind the home screen: Kız Kulesi and the old-city skyline (pure SVG, no download). */
function Skyline() {
  return (
    <svg viewBox="0 0 1000 400" preserveAspectRatio="xMidYMax slice" width="100%" height="100%">
      <defs>
        <linearGradient id="app-sky" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#7b5fc4" />
          <stop offset="0.55" stopColor="#ff7f9c" />
          <stop offset="1" stopColor="#ffb48a" />
        </linearGradient>
        <linearGradient id="app-sea" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#c0628f" />
          <stop offset="1" stopColor="#4a2340" />
        </linearGradient>
      </defs>
      <rect width="1000" height="400" fill="url(#app-sky)" />
      <circle cx="560" cy="250" r="46" fill="#ffd9a0" opacity="0.9" />
      {/* historic peninsula: domes and minarets */}
      <path
        fill="#6b3a63"
        opacity="0.85"
        d="M380 300 L380 270 Q410 240 440 270 L440 262 L446 200 L452 262 L470 262 Q505 222 540 262 L560 262 L566 196 L572 262 L600 262 L600 280 Q630 258 660 280 L700 280 L700 300 Z"
      />
      {/* Kız Kulesi */}
      <path fill="#5a2c55" d="M760 300 L760 276 L790 276 L790 300 Z M768 276 L768 236 L782 236 L782 276 Z M765 236 L775 214 L785 236 Z" />
      <rect y="300" width="1000" height="100" fill="url(#app-sea)" />
      <path fill="#ffd9a0" opacity="0.35" d="M520 306 h80 v3 h-80z M530 318 h60 v3 h-60z M540 330 h40 v3 h-40z" />
    </svg>
  );
}
