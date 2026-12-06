import { describe, expect, it } from 'vitest';
import { isAppUi } from '../src/ui/app/mode';
import { contextAction, type CtxIn } from '../src/ui/app/action';

describe('isAppUi', () => {
  it('is on inside the Capacitor app', () => {
    expect(isAppUi({ protocol: 'capacitor:', search: '' })).toBe(true);
  });
  it('is on with ?app=1 in a browser', () => {
    expect(isAppUi({ protocol: 'https:', search: '?app=1' })).toBe(true);
    expect(isAppUi({ protocol: 'http:', search: '?kahve=abc&app=1' })).toBe(true);
  });
  it('is off on the plain web page', () => {
    expect(isAppUi({ protocol: 'https:', search: '' })).toBe(false);
    expect(isAppUi({ protocol: 'https:', search: '?app=0' })).toBe(false);
  });
});

const base: CtxIn = { aboard: false, docked: false, nearPier: false, onSpot: false, watching: false, near: null, money: 500 };

describe('contextAction (the big round button)', () => {
  it('opens the tea menu when nothing is near', () => {
    expect(contextAction(base)).toEqual({ kind: 'tea', label: 'Çaycı!' });
  });
  it('offers credit when money is low and nothing is near', () => {
    expect(contextAction({ ...base, money: 20 })).toEqual({ kind: 'credit', label: 'Veresiye' });
  });
  it('gets off the vapur', () => {
    expect(contextAction({ ...base, aboard: true })).toEqual({ kind: 'spot', label: 'İn' });
  });
  it('boards at the pier only when the vapur is docked', () => {
    expect(contextAction({ ...base, nearPier: true, docked: true })).toEqual({ kind: 'spot', label: 'Bin' });
    expect(contextAction({ ...base, nearPier: true, docked: false })).toEqual({ kind: 'tea', label: 'Çaycı!' });
  });
  it('stands up from a bench', () => {
    expect(contextAction({ ...base, onSpot: true, near: { kind: 'table' } })).toEqual({ kind: 'spot', label: 'Kalk' });
  });
  it('stops watching', () => {
    expect(contextAction({ ...base, watching: true, near: { kind: 'table', busy: true } })).toEqual({ kind: 'spot', label: 'Bırak' });
  });
  it('sits at an open table or watches a busy one', () => {
    expect(contextAction({ ...base, near: { kind: 'table' } })).toEqual({ kind: 'spot', label: 'Otur' });
    expect(contextAction({ ...base, near: { kind: 'tavla', busy: true } })).toEqual({ kind: 'spot', label: 'Seyret' });
  });
  it('shops and sits on spots', () => {
    expect(contextAction({ ...base, near: { kind: 'shop' } })).toEqual({ kind: 'spot', label: 'Al' });
    expect(contextAction({ ...base, near: { kind: 'spot' } })).toEqual({ kind: 'spot', label: 'Otur' });
  });
  it('a nearby action wins over credit', () => {
    expect(contextAction({ ...base, money: 0, near: { kind: 'table' } })).toEqual({ kind: 'spot', label: 'Otur' });
  });
});

describe('prefsStore', () => {
  it('keeps the nickname across app launches, per tab on the web', async () => {
    const { prefsStore } = await import('../src/ui/prefs');
    expect(prefsStore(true)).toBe('localStorage');
    expect(prefsStore(false)).toBe('sessionStorage');
  });
});
