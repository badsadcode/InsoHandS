/**
 * Exports the weapons this game uses from NoorArmory into game/assets/weapons. Run from the NoorArmory folder, which is only read:
 *   npx tsx ../InsoHandS/tools/weapons.mts
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
const src = (p: string) => import(pathToFileURL(resolve('src', p)).href);
const { makeRecipe } = await src('core/recipe.ts'), { DEFAULT_EXPORT, exportFiles } = await src('export/exporter.ts');
const out = join(import.meta.dirname, '../game/assets/weapons');
const LIST: Record<string, [string, string]> = {
  wrench: ['pipe_wrench', 'red'], axe: ['axe', 'fire'], pistol: ['pistol', 'tactical'], shotgun: ['shotgun_pump', 'tactical'],
  arc: ['cannon_energy', 'arc'], smg: ['smg_compact', 'box'], revolver: ['revolver', 'snub'],
};
for (const [name, [type, style]] of Object.entries(LIST))
  for (const f of await exportFiles(makeRecipe(type, style), { ...DEFAULT_EXPORT, name, texture: 512 })) {
    const p = join(out, f.path); mkdirSync(dirname(p), { recursive: true }); writeFileSync(p, f.bytes); console.log(f.path, f.bytes.length);
  }
