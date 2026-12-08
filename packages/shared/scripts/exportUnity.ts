// Writes the Unity client's world layout and physics golden traces. Run: pnpm gen:unity-world
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { buildGolden, buildWorldJson } from '../src/exportUnity';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../..');
function write(rel: string, data: unknown): void {
  const p = resolve(root, rel);
  mkdirSync(dirname(p), { recursive: true });
  writeFileSync(p, JSON.stringify(data, null, 1) + '\n');
  console.log('wrote', rel);
}
write('apps/unity/Assets/Resources/World/kahve.json', buildWorldJson());
write('apps/unity/Assets/Tests/Editor/Fixtures/physics-golden.json', buildGolden());
