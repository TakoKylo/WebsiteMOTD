// The materials the textures are made from, from ambientCG (CC0), each into a folder of its own in sources:
//   node get.mjs                       all of them, 215 MB
//   node get.mjs <id:resolution>...    only these
import fs from 'fs'; import path from 'path'; import { execFileSync } from 'child_process'; import { fileURLToPath } from 'url';
const all = `Asphalt031:1K Bricks092:2K Carpet012:1K Concrete046:2K Fabric030:1K Fingerprints002:1K Granite002A:1K Leather037:2K Marble014:1K Marble016:1K
  PaintedMetal004:1K Plaster001:1K SurfaceImperfections003:2K SurfaceImperfections013:2K Terrazzo018:1K Travertine009:2K Wood066:2K`.split(/\s+/);
const want = process.argv.length > 2 ? process.argv.slice(2) : all, to = path.join(path.dirname(fileURLToPath(import.meta.url)), 'sources');
// Windows' own tar opens zip files, the one of Git Bash doesn't.
const tar = path.join(process.env.SystemRoot || 'C:/Windows', 'System32/tar.exe');
fs.mkdirSync(to, { recursive: true });
await Promise.all(want.map(async w => {
  const [id, size] = w.split(':'), dir = path.join(to, id);
  if (fs.existsSync(dir)) { console.log(id, 'is there already'); return; }
  const r = await fetch(`https://ambientcg.com/get?file=${id}_${size}-JPG.zip`, { signal: AbortSignal.timeout(300000) });
  if (!r.ok) { console.log(id, r.status); process.exitCode = 1; return; }
  const data = Buffer.from(await r.arrayBuffer());
  fs.mkdirSync(dir); fs.writeFileSync(path.join(dir, id + '.zip'), data);
  execFileSync(tar, ['-xf', id + '.zip'], { cwd: dir });
  fs.unlinkSync(path.join(dir, id + '.zip'));
  console.log(id, (data.length / 1e6).toFixed(1) + ' MB');
}));
