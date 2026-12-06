import type { ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { play } from '../../game/audio';

export interface SheetTab {
  id: string;
  label: string;
  badge?: number;
}

/** Glass bottom sheet for the app UI: every panel opens in one of these. */
export function Sheet({
  title,
  sub,
  onClose,
  children,
  tabs,
  tab,
  onTab,
}: {
  title: string;
  sub?: ReactNode;
  onClose: () => void;
  children: ReactNode;
  tabs?: SheetTab[];
  tab?: string;
  onTab?: (id: string) => void;
}) {
  return createPortal(
    <div className="app-sheet-back" onPointerDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className="app-sheet" role="dialog" aria-label={title}>
        <div className="grip" aria-hidden="true" />
        <div className="head">
          <h2>{title}</h2>
          {sub && <span className="sub">{sub}</span>}
          <button className="close" aria-label="Kapat" onClick={onClose}>
            <Icon name="close" />
          </button>
        </div>
        {tabs && (
          <div className="tabs" role="tablist">
            {tabs.map((t) => (
              <button
                key={t.id}
                role="tab"
                aria-selected={t.id === tab}
                onClick={() => {
                  play('click');
                  onTab?.(t.id);
                }}
              >
                {t.label}
                {!!t.badge && <span className="app-badge">{t.badge}</span>}
              </button>
            ))}
          </div>
        )}
        <div className="body">{children}</div>
      </div>
    </div>,
    document.body,
  );
}

const PATHS: Record<string, string> = {
  close: 'M6 6l12 12M18 6L6 18',
  menu: 'M4 7h16M4 12h16M4 17h16',
  gear: 'M12 2.6v2.8M12 18.6v2.8M2.6 12h2.8M18.6 12h2.8M5.4 5.4l2 2M16.6 16.6l2 2M5.4 18.6l2-2M16.6 7.4l2-2',
  smile: 'M8 14.5c1 1.4 2.3 2 4 2s3-.6 4-2M9 9.5v1M15 9.5v1',
  plus: 'M12 5v14M5 12h14',
  mic: 'M12 4a3 3 0 0 1 3 3v5a3 3 0 0 1-6 0V7a3 3 0 0 1 3-3zM6 11a6 6 0 0 0 12 0M12 17v3',
  micOff: 'M4 4l16 16M9 9v3a3 3 0 0 0 5 2.2M15 11V7a3 3 0 0 0-5.7-1.3M6 11a6 6 0 0 0 9.5 4.9M18 11a6 6 0 0 1-.4 2.1M12 17v3',
  table: 'M4 9h16M6 9v9M18 9v9M8 13h8',
  trophy: 'M8 4h8v5a4 4 0 0 1-8 0zM8 6H5a3 3 0 0 0 3 4M16 6h3a3 3 0 0 1-3 4M12 13v4M9 20h6',
  share: 'M12 4v11M8 8l4-4 4 4M5 13v5a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-5',
  voice: 'M4 10v4M8 7v10M12 4v16M16 7v10M20 10v4',
  exit: 'M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4M10 8l-4 4 4 4M6 12h10',
  people: 'M9 11a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM3 20a6 6 0 0 1 12 0M16 5a3 3 0 0 1 0 6M18 20a6 6 0 0 0-3-5',
  left: 'M15 5l-7 7 7 7',
  right: 'M9 5l7 7-7 7',
  lock: 'M7 11V8a5 5 0 0 1 10 0v3M5 11h14v9H5z',
};

/** Stroke icons for the app UI (no emoji in chrome). */
export function Icon({ name }: { name: keyof typeof PATHS | string }) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2.2} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {name === 'gear' && <circle cx="12" cy="12" r="3.4" />}
      {name === 'smile' && <circle cx="12" cy="12" r="9" />}
      <path d={PATHS[name] ?? ''} />
    </svg>
  );
}
