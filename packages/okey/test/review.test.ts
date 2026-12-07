import { describe, expect, it } from 'vitest';
import { OkeyGame, canSwapJoker, type OkeyCtx } from '../src';

// review fixes (2026-12-07): okey swap, the tile taken from the left, finishing discard
const T = (color: number, num: number, copy = 0) => color * 26 + copy * 13 + (num - 1);
const ctx: OkeyCtx = { okey: { color: 0, num: 6 } };
const OKEY = T(0, 6);

function rigged(hands: number[][], dealer = 0, deck: number[] = []): OkeyGame {
  const g = new OkeyGame(dealer, () => 0.5);
  (g as unknown as { ctx: OkeyCtx }).ctx.okey = ctx.okey;
  g.hands = hands.map((h) => [...h]);
  g.deck = [...deck];
  return g;
}

describe('okey swap', () => {
  it('takes the okey from a 3-tile set with either missing colour', () => {
    for (const color of [1, 3]) {
      const g = rigged([[T(color, 7), T(2, 2), T(2, 3)], [], [], []]);
      g.opened[0] = 'series';
      g.melds.push({ id: 9, owner: 1, kind: 'set', tiles: [T(0, 7), T(2, 7), OKEY] });
      expect(canSwapJoker(g.melds[0]!, T(color, 7), g.ctx)).toBe(true);
      expect(g.swapJoker(0, T(color, 7), 9).ok).toBe(true);
      expect(g.hands[0]).toContain(OKEY);
    }
  });

  it('takes the okey from either end of a run (5-6-okey can be 4-5-6 or 5-6-7)', () => {
    for (const num of [4, 7]) {
      const g = rigged([[T(3, num), T(2, 2), T(2, 3)], [], [], []]);
      g.opened[0] = 'series';
      g.melds.push({ id: 9, owner: 1, kind: 'run', tiles: [T(3, 5), T(3, 6), OKEY] });
      expect(g.swapJoker(0, T(3, num), 9).ok).toBe(true);
    }
    const g = rigged([[T(3, 9), T(2, 2)], [], [], []]);
    g.opened[0] = 'series';
    g.melds.push({ id: 9, owner: 1, kind: 'run', tiles: [T(3, 5), T(3, 6), OKEY] });
    expect(g.swapJoker(0, T(3, 9), 9).ok).toBe(false);
  });

  it('using the tile taken from the left for the swap counts as laying it', () => {
    const g = rigged([[T(2, 2), T(2, 3)], [], [], [T(1, 1)]], 0);
    g.phase = 'draw';
    g.opened[0] = 'series';
    g.discards[3] = [T(3, 8)];
    g.melds.push({ id: 9, owner: 1, kind: 'run', tiles: [T(3, 7), OKEY, T(3, 9)] });
    expect(g.takeFromLeft(0).ok).toBe(true);
    expect(g.swapJoker(0, T(3, 8), 9).ok).toBe(true);
    expect(g.takenFromLeft).toBeNull();
    expect(g.discard(0, T(2, 2)).ok).toBe(true);
    expect(g.penalties[0]).toBe(0);
  });
});

describe('finishing discard', () => {
  it('the last tile may be işlek: no 101 fine for finishing', () => {
    const g = rigged([[T(1, 4)], [T(0, 5)], [T(0, 9)], [T(3, 3)]], 0);
    g.opened[0] = 'series';
    g.melds.push({ id: 50, owner: 2, kind: 'run', tiles: [T(1, 1), T(1, 2), T(1, 3)] });
    const r = g.discard(0, T(1, 4));
    expect(r.ok).toBe(true);
    expect(g.result!.finisher).toBe(0);
    expect(g.result!.scores[0]).toBe(-101);
  });
});

describe('pot shares', () => {
  it('splits the whole pot between tied winners, nothing lost to rounding', async () => {
    const { potShares } = await import('../src');
    expect(potShares(40, [0, 2, 3])).toEqual([14, 0, 13, 13]);
    expect(potShares(400, [1])).toEqual([0, 400, 0, 0]);
    expect(potShares(0, [0, 1])).toEqual([0, 0, 0, 0]);
  });
});
