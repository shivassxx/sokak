/**
 * The iOS app UI ("Gün Batımı Sahil") is used inside the Capacitor app, or in a browser with ?app=1
 * (for development). The plain web page keeps the old UI.
 */
export function isAppUi(loc: { protocol: string; search: string } = location): boolean {
  if (loc.protocol === 'capacitor:') return true;
  return new URLSearchParams(loc.search).get('app') === '1';
}

/** Computed once per page load. */
export const APP_UI = typeof location !== 'undefined' && isAppUi();
