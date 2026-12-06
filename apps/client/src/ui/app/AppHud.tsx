import { useState, type ReactNode } from 'react';
import { EMOTES, type EmoteId } from '@sokak/shared';
import { play } from '../../game/audio';
import { EMOTE_ICON, EMOTE_NAME } from '../Social';
import { SettingsPanel } from '../Settings';
import type { CtxAction } from './action';
import { Icon, Sheet } from './Sheet';

export interface AppHudProps {
  name: string;
  level: number;
  levelTitle: string;
  money: number | null;
  /** friend requests waiting */
  badge: number;
  salon?: string;
  clock?: ReactNode;
  reconnecting: boolean;
  /** "2/4" daily missions done, null = not loaded */
  missions: string | null;
  achievements: number | null;
  richest: { id: string; name: string; money: number }[];
  me: string;
  action: CtxAction;
  onAction: () => void;
  voiceOn: boolean;
  micMuted: boolean;
  onMic: () => void;
  phrases: readonly string[];
  onEmote: (e: EmoteId) => void;
  onPhrase: (i: number) => void;
  onMissions: () => void;
  onAchievements: () => void;
  onWardrobe: () => void;
  onFriends: () => void;
  /** null while sitting at a table */
  onTables: (() => void) | null;
  onTour: () => void;
  onInvite: () => void;
  onVoice: () => void;
  onVoicePeople: () => void;
  onLeave: () => void;
}

type Open = null | 'profile' | 'menu' | 'emote' | 'settings';
const fmt = (n: number) => `${n.toLocaleString('tr-TR')} ₺`;

/** The app's kahvehane HUD: profile card, menu, emotes, mic and one big context button. Everything else lives in sheets. */
export function AppHud(p: AppHudProps) {
  const [open, setOpen] = useState<Open>(null);
  const show = (o: Open) => {
    play('click');
    setOpen(o);
  };
  // a row in a sheet: close the sheet, then open the panel it names
  const go = (fn: () => void) => () => {
    play('click');
    setOpen(null);
    fn();
  };

  return (
    <div className="app-hud" onPointerDown={(e) => e.stopPropagation()}>
      <button className="app-profile app-glass" aria-label="Profil" onClick={() => show('profile')}>
        <span className="lv">{p.level}</span>
        <span className="who">
          <b>{p.name}</b>
          <small>{p.money === null ? p.levelTitle : fmt(p.money)}</small>
        </span>
        {p.badge > 0 && <span className="app-badge">{p.badge}</span>}
      </button>

      {p.reconnecting && <div className="app-hud-reconnect app-glass">Bağlantı koptu, yeniden bağlanılıyor…</div>}

      <div className="app-corner">
        <button className="app-btn icon" aria-label="Menü" onClick={() => show('menu')}>
          <Icon name="menu" />
        </button>
      </div>

      <div className="app-hud-left">
        <button className="app-btn icon app-emote" aria-label="Selam ve sohbet" onClick={() => show('emote')}>
          <Icon name="smile" />
        </button>
        {p.voiceOn && (
          <button className={`app-btn icon app-mic ${p.micMuted ? 'off' : ''}`} aria-label={p.micMuted ? 'Mikrofonu aç' : 'Mikrofonu kapat'} onClick={p.onMic}>
            <Icon name={p.micMuted ? 'micOff' : 'mic'} />
          </button>
        )}
      </div>

      <button className={`app-btn solid app-act ${p.action.kind}`} onClick={p.onAction}>
        {p.action.label}
      </button>

      {open === 'profile' && (
        <Sheet title={p.name} sub={`${p.level}. seviye · ${p.levelTitle}`} onClose={() => setOpen(null)}>
          <div className="app-list">
            <button className="app-row" onClick={go(p.onMissions)} disabled={p.missions === null}>
              <Icon name="trophy" />
              <span className="grow">Günün görevleri</span>
              {p.missions && <small>{p.missions}</small>}
            </button>
            <button className="app-row" onClick={go(p.onAchievements)}>
              <Icon name="trophy" />
              <span className="grow">Başarımlar</span>
              {p.achievements !== null && <small>{p.achievements} kazanıldı</small>}
            </button>
            <button className="app-row" onClick={go(p.onWardrobe)}>
              <Icon name="plus" />
              <span className="grow">Dolap</span>
              <small>aksesuarlar</small>
            </button>
            <button className="app-row" onClick={go(p.onFriends)}>
              <Icon name="people" />
              <span className="grow">Arkadaşlar</span>
              {p.badge > 0 && <small>{p.badge} istek</small>}
            </button>
            <p className="app-note">Kahvenin en zenginleri</p>
            {p.richest.map((r, i) => (
              <div key={r.id} className={`app-row ${r.id === p.me ? 'on' : ''}`}>
                <b>{i + 1}.</b>
                <span className="grow">{r.name}</span>
                <small>{fmt(r.money)}</small>
              </div>
            ))}
          </div>
        </Sheet>
      )}

      {open === 'menu' && (
        <Sheet title={p.salon ?? 'Kahvehane'} sub={p.clock} onClose={() => setOpen(null)}>
          <div className="app-list">
            {p.onTables && (
              <button className="app-row" onClick={go(p.onTables)}>
                <Icon name="table" />
                <span className="grow">Masalar</span>
              </button>
            )}
            <button className="app-row" onClick={go(p.onTour)}>
              <Icon name="trophy" />
              <span className="grow">Turnuva</span>
            </button>
            <button className="app-row" onClick={go(p.onInvite)}>
              <Icon name="share" />
              <span className="grow">Arkadaşını davet et</span>
            </button>
            <button className={`app-row ${p.voiceOn ? 'on' : ''}`} onClick={go(p.onVoice)}>
              <Icon name="voice" />
              <span className="grow">Sesli sohbet</span>
              <small>{p.voiceOn ? 'açık' : 'kapalı'}</small>
            </button>
            {p.voiceOn && (
              <button className="app-row" onClick={go(p.onVoicePeople)}>
                <Icon name="people" />
                <span className="grow">Sesli sohbettekiler</span>
              </button>
            )}
            <button className="app-row" onClick={() => show('settings')}>
              <Icon name="gear" />
              <span className="grow">Ayarlar</span>
            </button>
            <button className="app-row danger" onClick={go(p.onLeave)}>
              <Icon name="exit" />
              <span className="grow">Kahveden çık</span>
            </button>
          </div>
        </Sheet>
      )}

      {open === 'settings' && (
        <Sheet title="Ayarlar" onClose={() => setOpen(null)}>
          <SettingsPanel inGame onClose={() => setOpen(null)} />
        </Sheet>
      )}

      {open === 'emote' && (
        <Sheet title="Selam ver" onClose={() => setOpen(null)}>
          <div className="app-grid">
            {EMOTES.map((e) => (
              <button key={e} className="app-tile" onClick={go(() => p.onEmote(e))}>
                <span className="em">{EMOTE_ICON[e]}</span>
                {EMOTE_NAME[e]}
              </button>
            ))}
          </div>
          <p className="app-note">Hızlı sohbet</p>
          <div className="app-list">
            {p.phrases.map((q, i) => (
              <button key={q} className="app-row" onClick={go(() => p.onPhrase(i))}>
                {q}
              </button>
            ))}
          </div>
        </Sheet>
      )}
    </div>
  );
}
