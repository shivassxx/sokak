import { describe, expect, it } from 'vitest';
import { cloneBody, KAHVE_OBJECTS, KAHVE_WORLD, SIM_DT, stepBody } from '../src';
import { buildGolden, buildWorldJson } from '../src/exportUnity';

describe('Unity export', () => {
  it('copies every kahve object', () => {
    const w = buildWorldJson();
    expect(w.objects.length).toBe(KAHVE_OBJECTS.length);
    expect(w.half).toBe(48);
    expect(w.tables.length).toBeGreaterThan(0);
  });

  it('golden traces replay exactly', () => {
    const g = buildGolden();
    expect(g.cases.length).toBe(6);
    for (const c of g.cases) {
      expect(c.after.length).toBe(c.inputs.length);
      const b = cloneBody(c.start);
      c.inputs.forEach((inp, i) => {
        stepBody(b, inp, SIM_DT, KAHVE_WORLD);
        expect(b).toEqual(c.after[i]);
      });
    }
  });

  it('traces actually hit things (not just open floor)', () => {
    const g = buildGolden();
    const free = (c: (typeof g.cases)[number]) => {
      const last = c.after[c.after.length - 1]!;
      return Math.hypot(last.x - c.start.x, last.z - c.start.z);
    };
    // the wall case must be stopped short of its free-walk distance
    const wall = g.cases.find((c) => c.name === 'hallWall')!;
    expect(free(wall)).toBeLessThan(3.4 * SIM_DT * wall.inputs.length - 1);
    // the ledge case leaves the ground at some point
    expect(g.cases.find((c) => c.name === 'ledgeJump')!.after.some((b) => b.y > 0.3)).toBe(true);
    // the sprint case gets tired
    expect(g.cases.find((c) => c.name === 'sprintTired')!.after.some((b) => b.tired)).toBe(true);
  });
});
