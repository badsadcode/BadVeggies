// node drive.mjs <AvatarLab> <out folder>: serves AvatarLab's sources, opens them in a hidden window of its own Electron and runs export.js there.
// AvatarLab has no command line, and its textures are painted by the graphics card. Nothing in its folder is changed.
import { spawn } from 'node:child_process'; import { pathToFileURL } from 'node:url'; import path from 'node:path'; import os from 'node:os';
const [lab, out] = process.argv.slice(2).map(p => path.resolve(p)), here = path.dirname(path.resolve(process.argv[1]));
process.chdir(lab);
const { createServer } = await import(pathToFileURL(path.join(lab, 'node_modules/vite/dist/node/index.js')).href);
// Crowds have no switch for smooth shading, so it is turned on while the file is being served.
const smooth = { name: 'smooth', enforce: 'pre', transform(code, id) { if (!/core[\\/]defaults\.ts/.test(id)) return; if (!code.includes('smooth: false')) throw new Error('AvatarLab changed: no smooth: false in defaults.ts'); return code.replace('smooth: false', 'smooth: true'); } };
// AvatarLab puts its anvil wherever the hammer comes down. The island's anvil is higher, so the hard blow has to land higher as well.
const anvil = { name: 'anvil', enforce: 'pre', transform(code, id) { if (!/core[\\/]clips-village\.ts/.test(id)) return; for (const [from, to] of [['R(0.12, -0.5, 0.64)', 'R(0.12, -0.16, 0.64)'], ['R(0.13, -0.42, 0.64)', 'R(0.13, -0.09, 0.64)']]) { if (code.split(from).length !== 2) throw new Error('AvatarLab changed: hammer_heavy no longer has one ' + from); code = code.replace(from, to); } return code; } };
const server = await createServer({ plugins: [smooth, anvil], root: lab, cacheDir: path.join(os.tmpdir(), 'badveggies-avatarlab'), logLevel: 'warn', server: { port: 5377, strictPort: false, watch: null, hmr: false } });
await server.listen(); const url = server.resolvedUrls.local[0] + 'lab.html';
const env = { ...process.env, PEOPLE_JOB: [url, here, out].join('|') }; delete env.ELECTRON_RUN_AS_NODE;
const p = spawn(path.join(lab, 'node_modules/electron/dist/electron.exe'), [path.join(here, 'window.cjs')], { stdio: 'inherit', env });
p.on('exit', async c => { await server.close(); process.exit(c ?? 1); });
