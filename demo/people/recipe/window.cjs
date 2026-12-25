const { app, BrowserWindow } = require('electron'), fs = require('fs'), path = require('path');
// The page that does the work: see drive.mjs. The job comes through the environment, because Electron won't start with a web address among its arguments.
const [url, here, out] = process.env.PEOPLE_JOB.split('|');
const log = path.join(out, 'log.txt'); // a window's own output is lost on Windows
fs.mkdirSync(out, { recursive: true }); fs.writeFileSync(log, '');
const say = t => fs.appendFileSync(log, t + '\n');
app.setPath('userData', path.join(require('os').tmpdir(), 'badveggies-avatarlab-window'));
app.whenReady().then(async () => {
  const w = new BrowserWindow({ show: false, width: 900, height: 700, webPreferences: { backgroundThrottling: false, offscreen: false } });
  w.webContents.on('console-message', (e, l, m) => { const t = e.message ?? m; say(t.slice(0, 600)); });
  try {
    await w.loadURL(url);
    await w.webContents.executeJavaScript(`new Promise((ok, no) => { const t0 = Date.now(), f = () => window.lab?.LIST ? ok(1) : Date.now() - t0 > 60000 ? no(new Error('AvatarLab did not start')) : setTimeout(f, 100); f(); })`);
    const files = await w.webContents.executeJavaScript(`(async () => { const JOB = ${fs.readFileSync(path.join(here, 'people.json'), 'utf8')};\n${fs.readFileSync(path.join(here, 'export.js'), 'utf8')} })()`);
    for (const f of files) { const p = path.join(out, f.path); fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, Buffer.from(f.b64, 'base64')); }
    say(`wrote ${files.length} files`); app.exit(0);
  } catch (e) { say('FAILED ' + (e.stack ?? e)); app.exit(1); }
});
