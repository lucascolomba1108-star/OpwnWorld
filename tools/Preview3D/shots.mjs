// Tira as capturas da prévia com o Chromium do Playwright.
// Uso: node shots.mjs [pasta-de-saida]
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { chromium } = require('playwright');

const here = path.dirname(fileURLToPath(import.meta.url));
const outDir = process.argv[2] || path.join(here, 'out');
const page0 = pathToFileURL(path.join(here, 'out', 'preview.html')).href;
const phone = { width: 540, height: 960 }, wide = { width: 1600, height: 1000 };
const shots = [
  ['01_inicio_0630', phone, 'hour=6.5'],
  ['02_casa_dia', phone, 'hour=10'],
  ['03_dentro_de_casa', phone, 'hour=10&inside=home_player&fx=5.6&fz=14.2'],
  ['04_praca', phone, 'hour=15&fx=40&fz=14.5'],
  ['05_escola_zoom_max', phone, 'hour=9&fx=11&fz=31&zoom=16'],
  ['06_mercado', phone, 'hour=16&fx=43&fz=29&zoom=12'],
  ['07_noite', phone, 'hour=21&fx=40&fz=14.5'],
  ['08_bairro_inteiro', wide, 'view=wide&hour=10&fx=28&fz=22&zoom=27'],
  ['09_bonecos', { width: 1400, height: 800 }, 'view=cast&hour=10'],
];
const extra = process.env.PREVIEW_QUERY ? '&' + process.env.PREVIEW_QUERY : '';
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
for (const [name, viewport, query] of shots) {
  const ctx = await browser.newContext({ viewport, deviceScaleFactor: 2 });
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
  await page.goto(page0 + '?' + query + extra);
  await page.waitForFunction('window.__ready === true', null, { timeout: 60000 }).catch(() => {});
  await page.waitForTimeout(400);
  await page.screenshot({ path: path.join(outDir, name + '.png') });
  console.log(name, errors.length ? 'ERROS: ' + errors.join(' | ') : 'ok');
  await ctx.close();
}
await browser.close();
