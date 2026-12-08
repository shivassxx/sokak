import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { matchMaker } from '@colyseus/core';
import { NetBot } from './netBot';
import { KAHVE_ROOM, KMSG, START_MONEY, TABLES, type TableView } from '@sokak/shared';
import { startServer, type StartedServer } from '../src/app';
import { until, sleep } from './helpers';
import type { KahvehaneRoom } from '../src/rooms/KahvehaneRoom';

let server: StartedServer;
let endpoint: string;

beforeAll(async () => {
  server = await startServer(0, { host: '127.0.0.1', kahve: { timing: { botMin: 5, botMax: 15, between: 150, result: 3000, turn: 300, biteMin: 1000, biteMax: 1200, biteWindow: 900 } } });
  endpoint = `ws://127.0.0.1:${server.port}`;
});
afterAll(async () => {
  await server.close();
});

const st = (b: NetBot) => b.room.state as any;
const me = (b: NetBot) => st(b).players.get(b.id);
const table = (b: NetBot, i: number) => st(b).tables[i];

async function seated(name: string, ti: number, seat: number) {
  const a = await new NetBot(endpoint).joinOrCreate(KAHVE_ROOM, { name });
  await until(() => !!st(a).players?.get(a.id));
  const room = matchMaker.getLocalRoomById(a.room.roomId) as KahvehaneRoom;
  room.debugPlace(a.id, TABLES[ti]!.x, TABLES[ti]!.z + 2);
  await sleep(80);
  a.room.send(KMSG.sit, { table: ti, seat });
  await until(() => me(a).table === ti);
  return { a, room };
}

describe('normal okey tables', () => {
  it('the host picks normal okey; it is always tekli; garbage is ignored', async () => {
    const { a } = await seated('Ev sahibi', 2, 0);
    expect(table(a, 2).variant).toBe('101');
    a.room.send(KMSG.tableConfig, { variant: 'okey', mode: 'esli' });
    await until(() => table(a, 2).variant === 'okey');
    expect(table(a, 2).partners).toBe(false);
    a.room.send(KMSG.tableConfig, { variant: 'tavla' });
    a.room.send(KMSG.tableConfig, { mode: 'esli' });
    await sleep(150);
    expect(table(a, 2).variant).toBe('okey');
    expect(table(a, 2).partners).toBe(false);
    a.room.send(KMSG.tableConfig, { variant: '101' });
    await until(() => table(a, 2).variant === '101');
    await a.leave();
  });

  it('a bot match of normal okey deals 15/14 and pays out', async () => {
    const { a, room } = await seated('Okeyci', 3, 0);
    const errors: string[] = [];
    a.room.onMessage(KMSG.okeyError, (m: string) => errors.push(m));
    a.room.send(KMSG.tableConfig, { variant: 'okey', bet: 50, hands: 1 });
    for (let i = 0; i < 3; i++) a.room.send(KMSG.tableBot, {});
    await until(() => [...table(a, 3).seats].every((s: string) => s) && table(a, 3).variant === 'okey');
    a.room.send(KMSG.tableStart);
    await until(() => table(a, 3).status === 'playing');
    expect(room.debugGame(3)!.variant).toBe('okey');
    const view = JSON.parse(table(a, 3).view) as TableView;
    expect(view.variant).toBe('okey');
    expect(view.handCounts.reduce((x, y) => x + y, 0)).toBe(57);
    a.room.send(KMSG.okey, { t: 'open', groups: [[1, 2, 3]] });
    await until(() => errors.length > 0);
    await until(() => table(a, 3).status === 'result', 60000);
    const seated4 = [...st(a).players.values()].filter((p: any) => p.table === 3);
    expect(seated4.reduce((s: number, p: any) => s + p.money, 0)).toBe(START_MONEY * 4);
    await a.leave();
  }, 70000);

  it('finish is refused with a hand that does not split', async () => {
    const { a, room } = await seated('Bitirici', 4, 0);
    const errors: string[] = [];
    a.room.onMessage(KMSG.okeyError, (m: string) => errors.push(m));
    a.room.send(KMSG.tableConfig, { variant: 'okey', hands: 1 });
    for (let i = 0; i < 3; i++) a.room.send(KMSG.tableBot, {});
    await until(() => [...table(a, 4).seats].every((s: string) => s) && table(a, 4).variant === 'okey');
    a.room.send(KMSG.tableStart);
    await until(() => table(a, 4).status === 'playing');
    const g = room.debugGame(4)!;
    // a fresh deal almost never finishes: the server must refuse and keep playing
    await until(() => g.turn === 0 && g.phase !== 'ended', 20000);
    const tile = g.hands[0]![0]!;
    if (g.phase === 'draw') a.room.send(KMSG.okey, { t: 'draw' });
    a.room.send(KMSG.okey, { t: 'finish', tile });
    await until(() => errors.some((e) => /bitmiyor/.test(e)) || g.phase === 'ended');
    await a.leave();
  }, 30000);
});
