/**
 * Runs AvatarLab's own headless test bench, built from its last commit. AvatarLab's folder is only read.
 *   node tools/avatarlab.cjs list               writes every clip, character type and item id to tools/.cache/ids.json
 *   node tools/avatarlab.cjs export [name ...]  exports the cast from tools/cast.json into game/assets/characters
 *   node tools/avatarlab.cjs sheet out.png type/seed ...   a contact sheet, to choose who joins the cast
 * AVATARLAB overrides where AvatarLab lives.
 */
const path = require('path'), fs = require('fs'), { spawnSync } = require('child_process');
const cache = path.join(__dirname, '.cache', 'avatarlab');
if (!process.versions.electron) {
  const avatar = path.resolve(process.env.AVATARLAB ?? path.join(__dirname, '../../AvatarLab')), modules = path.join(avatar, 'node_modules');
  const head = String(spawnSync('git', ['-C', avatar, 'rev-parse', 'HEAD']).stdout).trim(), stamp = path.join(cache, 'built-from.txt');
  if (!fs.existsSync(stamp) || fs.readFileSync(stamp, 'utf8') !== head) {
    fs.mkdirSync(cache, { recursive: true });
    const tar = spawnSync('git', ['-C', avatar, 'archive', 'HEAD', 'src', 'public/data', 'lab.html'], { maxBuffer: 1 << 30 }); if (tar.status) throw new Error(String(tar.stderr));
    spawnSync('tar', ['-xf', '-'], { cwd: cache, input: tar.stdout, stdio: ['pipe', 'inherit', 'inherit'] });
    if (!fs.existsSync(path.join(cache, 'node_modules'))) fs.symlinkSync(modules, path.join(cache, 'node_modules'), 'junction');
    fs.writeFileSync(path.join(cache, 'vite.config.mjs'), "export default { base: './', build: { target: 'es2022', rollupOptions: { input: 'lab.html' } } };\n");
    const v = spawnSync(process.execPath, [path.join(modules, 'vite/bin/vite.js'), 'build', '--logLevel', 'warn'], { cwd: cache, stdio: 'inherit' }); if (v.status) process.exit(v.status);
    fs.writeFileSync(stamp, head);
  }
  const env = { ...process.env }; delete env.ELECTRON_RUN_AS_NODE;
  process.exit(spawnSync(require(path.join(modules, 'electron')), [__filename, ...process.argv.slice(2)], { stdio: 'inherit', env }).status ?? 1);
}
const { app, BrowserWindow, protocol, net } = require('electron'), { pathToFileURL } = require('url');
const [mode, ...rest] = process.argv.slice(process.argv.indexOf(__filename) + 1), root = path.join(cache, 'dist');
app.setPath('userData', path.join(app.getPath('temp'), 'insohands-avatarlab'));
protocol.registerSchemesAsPrivileged([{ scheme: 'app', privileges: { standard: true, secure: true, supportFetchAPI: true } }]);
app.whenReady().then(async () => {
  protocol.handle('app', r => net.fetch(pathToFileURL(path.join(root, decodeURIComponent(new URL(r.url).pathname))).toString()));
  const w = new BrowserWindow({ show: false, width: 1600, height: 1200, webPreferences: { backgroundThrottling: false } });
  w.webContents.on('console-message', e => { if (e.level === 'error') console.log('PAGE', e.message); });
  await w.loadURL('app://lab/lab.html');
  const js = s => w.webContents.executeJavaScript(s);
  for (let i = 0; i < 300 && !(await js('!!window.lab?.exp && !!window.lab?.LIST')); i++) await new Promise(r => setTimeout(r, 100));

  if (mode === 'list') {
    const ids = await js(`({ clips: lab.CLIPS.map(c => [c.id, c.label ?? c.name, c.cat, c.dur]), types: lab.ARCHETYPES.map(a => [a.id, a.label, a.cat]), items: lab.EQUIPMENT.map(e => [e.id, e.label ?? e.name]), godot: lab.ENGINES.godot.set, defaults: lab.DEFAULT_EXPORT })`);
    fs.writeFileSync(path.join(__dirname, '.cache', 'ids.json'), JSON.stringify(ids)); console.log(ids.clips.length, 'clips', ids.types.length, 'types');
  } else if (mode === 'sheet') {
    const [file, ...who] = rest, rows = who.map(x => x.split('/'));
    const png = await js(`(async () => { const log = await lab.sheet(${JSON.stringify(rows)}.map(([t, s]) => [lab.generate(t, +(s ?? 1)), 'three']), 6, 260, 330); console.log(log); return document.querySelector('canvas').toDataURL('image/png'); })()`);
    fs.writeFileSync(file, Buffer.from(png.split(',')[1], 'base64'));
  } else if (mode === 'export') {
    const cast = JSON.parse(fs.readFileSync(path.join(__dirname, 'cast.json'), 'utf8')), have = new Set(await js('lab.CLIPS.map(c => c.id)'));
    for (const [name, c] of Object.entries(cast)) {
      if (rest.length && !rest.includes(name)) continue;
      const missing = c.clips.filter(k => !have.has(k)); if (missing.length) throw new Error(`${name}: AvatarLab has no clip ${missing.join(', ')}`);
      const x = await js(`(async () => { const r = lab.generate(${JSON.stringify(c.type)}, ${c.seed}); if (!${!!c.gear}) r.equipment = []; return lab.exp(r, { ...lab.ENGINES.godot.set, name: ${JSON.stringify(name)}, clips: ${JSON.stringify(c.clips)}, fpArms: false, fpBody: false, mergeMeshes: true, textureSize: ${c.texture ?? 1024}, grips: ${!!c.grips}, sockets: true, animations: 'embedded' }); })()`);
      const out = path.join(__dirname, '../game/assets/characters', name); fs.mkdirSync(out, { recursive: true });
      for (const [f, b] of x.files) { const p = path.join(out, f); fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, Buffer.from(b, 'base64')); }
      console.log(name, x.ms + ' ms', x.files.map(f => f[0]).join(' '));
    }
  } else console.log('list, sheet or export');
  app.exit(0);
}).catch(e => { console.error(e); app.exit(1); });
