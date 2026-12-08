import { describe, expect, it } from 'vitest';
import { NORMAL_FINISH_POINTS, OkeyGame, botAction, canFinish, type OkeyCtx } from '../src';

const T = (color: number, num: number, copy = 0) => color * 26 + copy * 13 + (num - 1);
// okey = red 6
const ctx: OkeyCtx = { okey: { color: 0, num: 6 } };
const OKEY = T(0, 6);
const OKEY2 = T(0, 6, 1);

function seeded(seed: number) {
  return () => ((seed = (seed * 16807) % 2147483647) / 2147483647);
}

function rigged(hands: number[][], dealer = 0, deck: number[] = []): OkeyGame {
  const g = new OkeyGame(dealer, seeded(1), { variant: 'okey' });
  (g as unknown as { ctx: OkeyCtx }).ctx.okey = ctx.okey;
  g.hands = hands.map((h) => [...h]);
  g.deck = [...deck];
  return g;
}

// 14 tiles: yellow 1-2-3-4, blue 7-8-9, black 11-12-13-1, 5 set (red/yellow/blue)
const WIN14 = [T(1, 1), T(1, 2), T(1, 3), T(1, 4), T(2, 7), T(2, 8), T(2, 9), T(3, 11), T(3, 12), T(3, 13), T(3, 1), T(0, 5), T(1, 5), T(2, 5)];
const PAIRS14 = [T(1, 1), T(1, 1, 1), T(1, 9), T(1, 9, 1), T(2, 3), T(2, 3, 1), T(3, 7), T(3, 7, 1), T(0, 2), T(0, 2, 1), T(3, 12), T(3, 12, 1), T(2, 10), T(2, 10, 1)];

describe('normal okey: dealing', () => {
  it('deals 15 to the dealer and 14 to others', () => {
    const g = new OkeyGame(1, seeded(7), { variant: 'okey' });
    expect(g.variant).toBe('okey');
    expect(g.hands.map((h) => h.length)).toEqual([14, 15, 14, 14]);
    expect(g.deck.length).toBe(106 - 1 - 57);
    expect(g.publicView().variant).toBe('okey');
  });

  it('101 stays the default variant', () => {
    const g = new OkeyGame(0, seeded(7));
    expect(g.variant).toBe('101');
    expect(g.publicView().variant).toBe('101');
  });

  it('never deals eşli in normal okey', () => {
    const g = new OkeyGame(0, seeded(7), { variant: 'okey', partners: true });
    expect(g.partners).toBe(false);
  });
});

describe('canFinish', () => {
  it('runs and sets, ace high', () => expect(canFinish(WIN14, ctx)).toBe('series'));
  it('seven identical pairs', () => expect(canFinish(PAIRS14, ctx)).toBe('pairs'));
  it('two okeys fill gaps', () => {
    const hand = [...WIN14];
    hand[1] = OKEY; // yellow 1-okey-3-4
    hand[8] = OKEY2; // black 11-okey-13-1
    expect(canFinish(hand, ctx)).toBe('series');
  });
  it('an okey completes a pair', () => {
    const hand = [...PAIRS14];
    hand[1] = OKEY;
    expect(canFinish(hand, ctx)).toBe('pairs');
  });
  it('fake okey plays as the okey face', () => {
    // red 4-5-6(fake) run
    const hand = [...WIN14.slice(0, 11), T(0, 4), T(0, 5), 104];
    expect(canFinish(hand, ctx)).toBe('series');
  });
  it('rejects a wrapping run 13-1-2', () => {
    const hand = [...WIN14.slice(0, 11), T(0, 13), T(0, 1), T(0, 2)];
    expect(canFinish(hand, ctx)).toBeNull();
  });
  it('rejects a loose tile', () => {
    const hand = [...WIN14];
    hand[13] = T(3, 8);
    expect(canFinish(hand, ctx)).toBeNull();
  });
  it('a 4-tile set and a set with an okey', () => {
    const hand = [...WIN14.slice(0, 11), T(0, 10), T(1, 10), OKEY];
    expect(canFinish(hand, ctx)).toBe('series');
  });
  it('rejects the wrong count', () => expect(canFinish(WIN14.slice(0, 13), ctx)).toBeNull());
});

describe('normal okey: playing', () => {
  it('finishing with a plain tile gives the others +2', () => {
    const g = rigged([[...WIN14, T(3, 9)], [T(0, 1)], [T(0, 2)], [T(0, 3)]]);
    const r = g.finishHand(0, T(3, 9));
    expect(r.ok).toBe(true);
    expect(g.phase).toBe('ended');
    expect(g.result!.scores).toEqual([0, NORMAL_FINISH_POINTS, NORMAL_FINISH_POINTS, NORMAL_FINISH_POINTS]);
    expect(g.result!.finisher).toBe(0);
    expect(g.discards[0]).toContain(T(3, 9));
  });

  it('finishing with the okey doubles, pairs double again', () => {
    const g = rigged([[...PAIRS14, OKEY], [], [], []]);
    expect(g.finishHand(0, OKEY).ok).toBe(true);
    expect(g.result!.okeyFinish).toBe(true);
    expect(g.result!.multiplier).toBe(4);
    expect(g.result!.scores).toEqual([0, 8, 8, 8]);
  });

  it('refuses a finish that does not split', () => {
    const hand = [...WIN14, T(3, 9)];
    hand[0] = T(3, 3);
    const g = rigged([hand, [], [], []]);
    const r = g.finishHand(0, T(3, 9));
    expect(r.ok).toBe(false);
    expect(g.phase).toBe('play');
  });

  it('refuses finishing out of turn or before drawing', () => {
    const g = rigged([[T(0, 1)], [...WIN14, T(3, 9)], [], []]);
    expect(g.finishHand(1, T(3, 9)).ok).toBe(false);
  });

  it('refuses the 101-only actions in Turkish', () => {
    const g = rigged([[T(1, 1), T(1, 2), T(1, 3), T(3, 9)], [], [], []]);
    for (const r of [g.open(0, [[T(1, 1), T(1, 2), T(1, 3)]]), g.layMeld(0, [T(1, 1)]), g.addToMeld(0, T(1, 1), 1), g.swapJoker(0, T(1, 1), 1), g.steal(0, T(1, 1), 2, 0)]) {
      expect(r.ok).toBe(false);
      expect((r as { error: string }).error).toMatch(/101/);
    }
  });

  it('a tile taken from the left may be discarded right away, no işlek fine', () => {
    const g = rigged([[T(1, 1), T(1, 7)], [T(2, 2), T(2, 5)], [], []], 0, [T(3, 3), T(3, 4)]);
    g.discard(0, T(1, 1));
    expect(g.takeFromLeft(1).ok).toBe(true);
    const r = g.discard(1, T(1, 1));
    expect(r.ok).toBe(true);
    expect(g.penalties[1]).toBe(0);
  });

  it('showing the gösterge twin is −1', () => {
    const g = new OkeyGame(0, seeded(3), { variant: 'okey' });
    const twin = g.gostergeTwin(0);
    if (twin === null) g.hands[0]!.push(g.gosterge % 26 < 13 ? g.gosterge + 13 : g.gosterge - 13);
    expect(g.showGosterge(0).ok).toBe(true);
    expect(g.penalties[0]).toBe(-1);
  });

  it('deck runs out: only gösterge points count', () => {
    const g = rigged([[T(1, 1), T(1, 2)], [T(2, 2)], [], []], 0, []);
    g.penalties[2] = -1;
    g.discard(0, T(1, 1));
    expect(g.declareDeckEmpty(1).ok).toBe(true);
    expect(g.result!.scores).toEqual([0, 0, -1, 0]);
  });
});

describe('normal okey: bots', () => {
  it('a bot holding a winning hand finishes', () => {
    const g = rigged([[...WIN14, T(3, 9)], [], [], []]);
    expect(botAction(g, 0)).toEqual({ type: 'finish', tile: T(3, 9) });
  });

  it('bots play seeded hands to the end', () => {
    for (let seed = 1; seed <= 6; seed++) {
      const g = new OkeyGame(seed % 4, seeded(seed * 97), { variant: 'okey' });
      let steps = 0;
      while (g.phase !== 'ended' && steps++ < 2000) {
        const s = g.turn;
        const a = botAction(g, s);
        const r =
          a.type === 'drawDeck' ? g.drawFromDeck(s)
          : a.type === 'takeLeft' ? g.takeFromLeft(s)
          : a.type === 'deckEmpty' ? g.declareDeckEmpty(s)
          : a.type === 'show' ? g.showGosterge(s)
          : a.type === 'finish' ? g.finishHand(s, a.tile)
          : a.type === 'discard' ? g.discard(s, a.tile)
          : { ok: false as const, error: `unexpected ${a.type}` };
        expect(r.ok, JSON.stringify(a) + (r.ok ? '' : r.error)).toBe(true);
      }
      expect(g.phase).toBe('ended');
      const all = [...g.hands.flat(), ...g.deck, ...g.discards.flat(), g.gosterge];
      expect(new Set(all).size).toBe(106);
    }
  });
});
