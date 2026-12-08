/**
 * Data the Unity client needs from this package, as plain JSON: the kahve layout
 * (one source of truth for both clients) and golden physics traces that the C#
 * port of `stepBody` must reproduce. Written by `pnpm gen:unity-world`.
 */
import { CAYCI_SPOT, KAHVE_HALF, KAHVE_OBJECTS, KAHVE_SPAWN, KAHVE_WORLD, SEA_Z, SHOPS, SIT_SPOTS, TABLES, TAVLA_TABLES } from './kahve';
import { cloneBody, createBody, SIM_DT, stepBody, type Body, type MoveInput } from './physics';

export function buildWorldJson() {
  return {
    half: KAHVE_HALF,
    seaZ: SEA_Z,
    spawn: KAHVE_SPAWN,
    cayci: CAYCI_SPOT,
    objects: KAHVE_OBJECTS.map((o) => ({ ...o, tint: o.tint ?? -1 })),
    tables: TABLES,
    tavla: TAVLA_TABLES,
    shops: SHOPS.filter((s) => !s.deck).map((s) => ({ id: s.id, x: s.x, z: s.z })),
    spots: SIT_SPOTS.map((s) => ({ x: s.x, z: s.z, yaw: s.yaw, h: s.h })),
  };
}

export interface GoldenCase {
  name: string;
  start: Body;
  inputs: MoveInput[];
  after: Body[];
}

function trace(name: string, start: Body, inputs: MoveInput[]): GoldenCase {
  const b = cloneBody(start);
  const after = inputs.map((i) => {
    stepBody(b, i, SIM_DT, KAHVE_WORLD);
    return cloneBody(b);
  });
  return { name, start, inputs, after };
}

const walk = (mx: number, mz: number, n: number, extra: Partial<MoveInput> = {}): MoveInput[] =>
  Array.from({ length: n }, () => ({ mx, mz, jump: false, crouch: false, sprint: false, ...extra }));

export function buildGolden(): { cases: GoldenCase[] } {
  const ledge = walk(0, 1, 60);
  for (const i of [28, 29, 30, 31, 32]) ledge[i] = { ...ledge[i]!, jump: true };
  return {
    cases: [
      // inside the hall, walk east into the side wall (x = 14)
      trace('hallWall', createBody(8, -10), walk(1, 0, 60)),
      // diagonally through the okey rows
      trace('tables', createBody(-18, -18), walk(1, 0.35, 60)),
      // sprint along the street until exhausted
      trace('sprintTired', createBody(-40, 13.5), walk(1, 0, 120, { sprint: true })),
      // walk to the sahil ledge and jump onto / against it
      trace('ledgeJump', createBody(-4, 31), ledge),
      // step up onto a bench and down again
      trace('benchStep', createBody(-22.5, 24), walk(0, 1, 60)),
      // slide diagonally along a parked car, crouching half the way
      trace('carSlide', createBody(-34, 13.5), [...walk(1, -0.7, 30), ...walk(1, -0.7, 30, { crouch: true })]),
    ],
  };
}
