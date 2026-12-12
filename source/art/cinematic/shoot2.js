// node shoot.js <out-prefix> <scenes(comma)> <views-json> [w] [h] [opts-json]
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path'), http = require('http');
const root = __dirname;
const server = http.createServer((req, res) => {
  const p = path.join(root, decodeURIComponent(req.url.split('?')[0]));
  fs.readFile(p, (e, d) => { if (e) { res.writeHead(404); res.end(); return; }
    const ext = path.extname(p); res.writeHead(200, {'Content-Type': ext === '.html' ? 'text/html' : ext === '.js' ? 'text/javascript' : ext === '.json' ? 'application/json' : ext === ".png" ? "image/png" : ext === ".jpg" ? "image/jpeg" : ext === ".glb" ? "model/gltf-binary" : ext === ".obj" ? "text/plain" : 'application/octet-stream'}); res.end(d); });
}).listen(0, async () => {
  const port = server.address().port;
  const [out, scenes, views, w, h, opts] = process.argv.slice(2);
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: +(w || 1280), height: +(h || 720) } });
  page.on('console', m => { if (m.type() === 'error') console.log('console:', m.text()); });
  page.on('pageerror', e => { console.log('pageerror:', e.message); process.exit(2); });
  // long options (many sprites) go in a file: a URL that long is refused by the server
  const optsFile = `_opts_${process.pid}.json`;
  fs.writeFileSync(path.join(root, optsFile), opts || '{}');
  process.on('exit', () => { try { fs.unlinkSync(path.join(root, optsFile)); } catch (e) {} });
  const url = `http://127.0.0.1:${port}/render2.html?w=${w || 1280}&h=${h || 720}&scenes=${encodeURIComponent(scenes)}&views=${encodeURIComponent(views)}&optsFile=${optsFile}`;
  await page.goto(url);
  await page.waitForFunction('window.done === true', null, { timeout: 600000 });
  const shots = await page.evaluate('window.shots');
  shots.forEach((s, i) => fs.writeFileSync(`${out}_${i}.png`, Buffer.from(s.split(',')[1], 'base64')));
  console.log('wrote', shots.length);
  await browser.close(); server.close();
});
