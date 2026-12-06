/** What the big round button in the app HUD does right now (the E key's job, else the çaycı). */
export interface CtxIn {
  aboard: boolean;
  /** the vapur is at the pier */
  docked: boolean;
  nearPier: boolean;
  /** sitting on a bench or stool */
  onSpot: boolean;
  watching: boolean;
  near: null | { kind: 'table' | 'tavla' | 'spot' | 'shop'; busy?: boolean };
  money: number;
}

export interface CtxAction {
  /** spot = the interact action (E), tea = open the çaycı menu, credit = ask for veresiye */
  kind: 'spot' | 'tea' | 'credit';
  label: string;
}

const spot = (label: string): CtxAction => ({ kind: 'spot', label });

export function contextAction(s: CtxIn): CtxAction {
  if (s.onSpot) return spot('Kalk');
  if (s.watching) return spot('Bırak');
  if (s.aboard) return spot('İn');
  if (s.nearPier && s.docked) return spot('Bin');
  if (s.near) {
    if (s.near.kind === 'shop') return spot('Al');
    if (s.near.kind === 'spot') return spot('Otur');
    return spot(s.near.busy ? 'Seyret' : 'Otur');
  }
  if (s.money < 50) return { kind: 'credit', label: 'Veresiye' };
  return { kind: 'tea', label: 'Çaycı!' };
}
