// Tira as capturas da prévia com o Chromium do Playwright.
// Antes: dotnet run --project tools/SceneExport   (gera out/scene)   e   node build.mjs   (gera out/preview.html)
// Uso: node shots.mjs [pasta-de-saida] [filtro-do-nome]
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { chromium } = require('playwright');

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.join(here, 'out');
const outDir = process.argv[2] || root;
const filter = process.argv[3] || '';
const types = { '.html': 'text/html', '.json': 'application/json', '.png': 'image/png', '.bin': 'application/octet-stream' };
const server = http.createServer((req, res) => {
  const file = path.join(root, decodeURIComponent(new URL(req.url, 'http://x').pathname));
  if (!file.startsWith(root) || !fs.existsSync(file) || fs.statSync(file).isDirectory()) { res.writeHead(404); res.end(); return; }
  res.writeHead(200, { 'content-type': types[path.extname(file)] || 'application/octet-stream' });
  fs.createReadStream(file).pipe(res);
});
await new Promise((r) => server.listen(0, '127.0.0.1', r));
const page0 = 'http://127.0.0.1:' + server.address().port + '/preview.html';

const phone = { width: 540, height: 960 }, wide = { width: 1600, height: 1000 }, sq = { width: 1200, height: 900 };
const shots = [
  ['review_start', {width:720,height:900}, 'scene=spawn&view=wide&hour=11&zoom=8'],
  ['review_tiles', {width:720,height:900}, 'scene=vila&view=wide&hour=15&fx=495&fz=326&zoom=6'],
  ['review_snow', {width:720,height:900}, 'scene=neve&view=wide&hour=12&zoom=11'],
  ['review_farm', {width:720,height:900}, 'scene=campo&view=wide&hour=10&zoom=11'],
  // The single city (scenes from SPOTS=..., see tools/SceneExport/Program.cs).
  ['cid_01_vila', sq, 'scene=vila&view=wide&hour=11&fx=495&fz=326&zoom=15'],
  ['cid_02_moderno', sq, 'scene=moderno&view=wide&hour=11&fx=439&fz=132&zoom=15'],
  ['cid_03_lago', sq, 'scene=lago&view=wide&hour=11&fx=172&fz=115&zoom=15'],
  ['cid_04_velha', sq, 'scene=velha&view=wide&hour=11&fx=226&fz=130&zoom=14'],
  ['cid_05_gangue', sq, 'scene=gangue&view=wide&hour=17&fx=514&fz=477&zoom=14'],
  ['cid_06_operario', sq, 'scene=operario&view=wide&hour=11&fx=170&fz=469&zoom=14'],
  ['cid_07_fabrica', sq, 'scene=fabrica&view=wide&hour=11&fx=30&fz=376&zoom=17'],
  ['cid_08_ribeira', sq, 'scene=ribeira&view=wide&hour=11&fx=245&fz=511&zoom=14'],
  ['cid_09_aeroporto', sq, 'scene=aeroporto&view=wide&hour=11&fx=215&fz=572&zoom=34'],
  ['cid_14_aero_terminal', sq, 'scene=aeroporto&view=wide&hour=11&fx=212&fz=560&zoom=17'],
  ['cid_15_aero_patio', sq, 'scene=aeroporto&view=wide&hour=16&fx=205&fz=592&zoom=22'],
  ['cid_16_aero_pista', sq, 'scene=pista&view=wide&hour=11&fx=60&fz=628&zoom=24'],
  ['cid_17_parque', sq, 'scene=parque&view=wide&hour=11&fx=189&fz=325&zoom=17'],
  ['cid_18_parque_fonte', sq, 'scene=parque&view=wide&hour=16&fx=189&fz=325&zoom=8'],
  ['cid_19_parque_lago', sq, 'scene=parque_lago&view=wide&hour=11&fx=186&fz=25&zoom=22'],
  ['cid_20_parque_lago_perto', sq, 'scene=parque_lago&view=wide&hour=16&fx=198&fz=30&zoom=11'],
  ['cid_21_parque_antigo', sq, 'scene=parque_antigo&view=wide&hour=11&fx=26&fz=226&zoom=15'],
  ['cid_22_rodoviaria', sq, 'scene=rodov&view=wide&hour=11&fx=457&fz=566&zoom=20'],
  ['cid_23_patio_fabrica', sq, 'scene=fabrica&view=wide&hour=16&fx=26&fz=392&zoom=11'],
  // Coral Bay, the town by the sea (SPOTS="praia1@praia:100,44,50;pier@praia:205,22,45;...")
  ['cb_01_praia', sq, 'scene=praia1&view=wide&hour=11&fx=100&fz=46&zoom=22'],
  ['cb_02_orla', sq, 'scene=praia1&view=wide&hour=15&fx=88&fz=78&zoom=24'],
  ['cb_03_pier', sq, 'scene=pier&view=wide&hour=11&fx=205&fz=22&zoom=24'],
  ['cb_04_marina', sq, 'scene=marina&view=wide&hour=16&fx=352&fz=24&zoom=20'],
  ['cb_05_vila', sq, 'scene=vila&view=wide&hour=11&fx=60&fz=150&zoom=20'],
  ['cb_06_vila_perto', sq, 'scene=vila&view=wide&hour=16&fx=66&fz=140&zoom=10'],
  // Close-ups to compare the models of each quality tier (SPOTS="vila:60,60,36" with QUALITY=low|medium|high)
  ['lod_01_carros', sq, 'scene=vila&view=wide&hour=11&fx=58&fz=44&zoom=6'],
  ['lod_02_canteiros', sq, 'scene=vila&view=wide&hour=11&fx=72&fz=59&zoom=6'],
  ['cb_07_palmar', sq, 'scene=palmar&view=wide&hour=11&fx=300&fz=150&zoom=20'],
  ['cb_08_rodoviaria', sq, 'scene=rodov_cb&view=wide&hour=11&fx=42&fz=280&zoom=20'],
  ['cb_09_aeroporto', sq, 'scene=aero_cb&view=wide&hour=11&fx=280&fz=290&zoom=30'],
  // Silverpine, the town in the snow (SPOTS="sp_vila@neve:60,70,50;sp_pico@neve:165,160,60;sp_lago@neve:240,165,45;sp_cab@neve:230,70,45")
  ['sp_01_vila', sq, 'scene=sp_vila&view=wide&hour=11&fx=60&fz=70&zoom=20'],
  ['sp_02_vila_perto', sq, 'scene=sp_vila&view=wide&hour=16&fx=44&fz=58&zoom=10'],
  ['sp_03_pico', sq, 'scene=sp_pico&view=wide&hour=11&fx=165&fz=160&zoom=26'],
  ['sp_04_teleferico', sq, 'scene=sp_pico&view=wide&hour=15&fx=186&fz=160&zoom=13'],
  ['sp_05_lago', sq, 'scene=sp_lago&view=wide&hour=11&fx=240&fz=165&zoom=18'],
  ['sp_06_cabanas', sq, 'scene=sp_cab&view=wide&hour=11&fx=230&fz=70&zoom=18'],
  ['sp_07_cabana_perto', sq, 'scene=sp_cab&view=wide&hour=16&fx=222&fz=62&zoom=9'],
  ['sp_08_base', sq, 'scene=sp_base&view=wide&hour=11&fx=156&fz=140&zoom=12'],
  // Willow Creek, the town in the country (SPOTS="wc_main@campo:60,70,50;wc_faz@campo:50,160,55;wc_sitios@campo:240,70,45;wc_acude@campo:300,165,40")
  ['wc_01_main', sq, 'scene=wc_main&view=wide&hour=11&fx=60&fz=70&zoom=20'],
  ['wc_02_main_perto', sq, 'scene=wc_main&view=wide&hour=16&fx=48&fz=60&zoom=10'],
  ['wc_03_fazenda', sq, 'scene=wc_faz&view=wide&hour=11&fx=45&fz=160&zoom=26'],
  ['wc_04_celeiro', sq, 'scene=wc_faz&view=wide&hour=16&fx=30&fz=140&zoom=12'],
  ['wc_05_sitios', sq, 'scene=wc_sitios&view=wide&hour=11&fx=240&fz=70&zoom=18'],
  ['wc_06_acude', sq, 'scene=wc_acude&view=wide&hour=11&fx=300&fz=165&zoom=18'],
  ['wc_07_feira', sq, 'scene=wc_feira&view=wide&hour=11&fx=73&fz=58&zoom=11'],
  ['cid_10_presidio', sq, 'scene=presidio&view=wide&hour=11&fx=521&fz=598&zoom=18'],
  ['cid_11_casa_quartos', sq, 'scene=casa_quartos&view=wide&hour=11&fx=227.5&fz=385.5&zoom=6.5'],
  ['cid_12_mansao_quartos', sq, 'scene=mansao_quartos&view=wide&hour=11&fx=495.5&fz=338.5&zoom=8'],
  ['cid_13_barraco_quartos', sq, 'scene=barraco_quartos&view=wide&hour=11&fx=514.5&fz=487.5&zoom=6'],
  ['01_inicio_0630', phone, 'scene=bairro&hour=6.5'],
  ['02_casa_dia', phone, 'scene=bairro&hour=10'],
  ['03_dentro_de_casa', phone, 'scene=dentro_home_player&hour=10'],
  ['04_praca', phone, 'scene=bairro&hour=15&fx=40&fz=14.5'],
  ['05_escola', phone, 'scene=bairro&hour=9&fx=11&fz=31&zoom=12'],
  ['06_mercado', phone, 'scene=bairro&hour=16&fx=43&fz=29&zoom=12'],
  ['07_noite', phone, 'scene=bairro_noite&hour=21'],
  ['07b_noite_praca', phone, 'scene=bairro_noite&hour=21&fx=40&fz=14.5'],
  ['08_bairro_inteiro', wide, 'scene=bairro&view=wide&hour=10&fx=28&fz=22&zoom=27'],
  ['09_elenco', { width: 1500, height: 760 }, 'scene=elenco&view=wide&hour=10&zoom=3.1&fy=0.9'],
  ['10_perto_rua', { width: 1200, height: 900 }, 'scene=bairro&view=wide&hour=10&fx=14&fz=10&zoom=5'],
  ['11_dentro_mercado', phone, 'scene=dentro_supermarket&hour=14'],
  ['12_dentro_escola', phone, 'scene=dentro_school_public&hour=9'],
  ['13_rosto', { width: 1200, height: 700 }, 'scene=elenco&view=wide&hour=10&zoom=1.25&fy=1.25&fx=0.7'],
  ['38_perto_corpo', { width: 1400, height: 1000 }, 'scene=elenco&view=wide&hour=10&zoom=1.05&fy=0.95&fx=1.0&fz=-1.2&yaw=0&pitch=6'],
  ['39_perto_rosto', { width: 1400, height: 800 }, 'scene=elenco&view=wide&hour=10&zoom=0.42&fy=1.5&fx=1.0&fz=-1.2&yaw=0&pitch=4'],
  ['40_perto_jogo', { width: 1400, height: 1000 }, 'scene=elenco&view=wide&hour=10&zoom=1.3&fy=0.9&fx=1.0&fz=-1.2'],
  ['14_elenco_frente', { width: 1600, height: 700 }, 'scene=elenco&view=wide&hour=10&zoom=2.6&fy=1&yaw=0&pitch=12'],
  ['17_centro', phone, 'scene=bairro_comercial&hour=11'],
  ['18_centro_inteiro', wide, 'scene=bairro_comercial&view=wide&hour=10&fx=72&fz=52&zoom=58'],
  ['19_riverside_inteiro', wide, 'scene=bairro&view=wide&hour=10&fx=53&fz=45&zoom=48'],
  ['20_maple_inteiro', wide, 'scene=bairro_medio&view=wide&hour=10&fx=48&fz=46&zoom=46'],
  ['21_golden_inteiro', wide, 'scene=bairro_nobre&view=wide&hour=10&fx=60&fz=51&zoom=52'],
  ['22_riverside_rua', phone, 'scene=bairro&hour=11&fx=82&fz=16&zoom=11'],
  ['23_centro_rua', phone, 'scene=bairro_comercial&hour=11&fx=88&fz=20&zoom=12'],
  ['24_maple_rua', phone, 'scene=bairro_medio&hour=11&fx=22&fz=16&zoom=12'],
  ['25_golden_rua', phone, 'scene=bairro_nobre&hour=11&fx=78&fz=16&zoom=13'],
  ['26_shopping_fora', { width: 1200, height: 900 }, 'scene=bairro_nobre&view=wide&hour=11&fx=16&fz=17&zoom=12'],
  ['25b_golden_rua_fantasma', phone, 'scene=bairro_nobre_fantasma&hour=11&fx=78&fz=16&zoom=13'],
  ['27_torre', { width: 1200, height: 900 }, 'scene=bairro_nobre&view=wide&hour=11&fx=78&fz=18&zoom=16'],
  ['28_parque_golden', { width: 1200, height: 900 }, 'scene=bairro_nobre&view=wide&hour=11&fx=17&fz=45&zoom=12'],
  ['29_parque_maple', { width: 1200, height: 900 }, 'scene=bairro_medio&view=wide&hour=11&fx=18&fz=36&zoom=12'],
  ['30_dentro_shopping', phone, 'scene=dentro_shopping&hour=14&zoom=15'],
  ['31_dentro_apto', phone, 'scene=dentro_apto_gh_1&hour=14&zoom=8'],
  ['32_dentro_academia', phone, 'scene=dentro_academia_rv&hour=14&zoom=8'],
  ['33_dentro_bar', phone, 'scene=dentro_bar_rv&hour=20&zoom=7'],
  ['44_moveis_casa', { width: 1600, height: 1200 }, 'scene=dentro_home_player&view=wide&hour=10&zoom=7'],
  ['34_dentro_casa_maple', phone, 'scene=dentro_casa_mg_1&hour=14&zoom=8'],
  ['35_dentro_cinema', phone, 'scene=dentro_cinema&hour=14&zoom=9'],
  ['36_golden_noite', wide, 'scene=bairro_nobre&view=wide&hour=21&fx=60&fz=30&zoom=30'],
  ['41_transito_cima', { width: 1400, height: 900 }, 'scene=bairro&view=wide&hour=11&fx=30&fz=8&zoom=13&yaw=0&pitch=75'],
  ['42_transito_rua', phone, 'scene=bairro&hour=17&fx=44&fz=24&zoom=10'],
  ['43_transito_centro', { width: 1400, height: 900 }, 'scene=bairro_comercial&view=wide&hour=11&fx=62&fz=10&zoom=16'],
  ['37_eventos_de_rua', { width: 1700, height: 1100 }, 'scene=eventos&view=wide&hour=10&zoom=6.2'],
  ['15_moveis', { width: 1600, height: 1200 }, 'scene=moveis&view=wide&hour=10&zoom=9'],
  // Close-ups of the furniture showcase (positions come from the LAYOUT lines printed by the exporter).
  ['15a_casa1', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=7&fz=9'],
  ['15b_casa2', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=19&fz=9'],
  ['15c_casa3', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=7&fz=12.5'],
  ['15d_casa4', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=17&fz=12.5'],
  ['15e_gym1', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=6&fz=15.5'],
  ['15f_gym2', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=17&fz=15.5'],
  ['15g_bar', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=21&fz=15'],
  ['15h_jogos', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=5.5&fx=9&fz=19'],
  ['15i_palco', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=5.5&fx=19&fz=19'],
  ['15j_saude', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=7&fz=22.5'],
  ['15k_loja', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=16&fz=22.5'],
  ['15l_cinema', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=5&fx=22&fz=22.5'],
  ['15m_lockers', { width: 1600, height: 1000 }, 'scene=moveis&view=wide&hour=10&zoom=4.6&fx=5&fz=25.7'],
  ['16_objetos', { width: 1600, height: 1200 }, 'scene=objetos&view=wide&hour=10&zoom=16'],
];
// Retratos: um close de corpo, um de rosto e um de costas por personagem da cena "retratos" (se exportada).
// BASE=cast lê as cenas de out/cast (exportadas com CAST_ONLY=1) em vez de out/scene.
const base = process.env.BASE || 'scene';
const castFile = path.join(root, base, 'retratos.json');
if (fs.existsSync(castFile)) {
  const cast = JSON.parse(fs.readFileSync(castFile, 'utf8')).cast || [];
  cast.forEach(([x, h], k) => {
    const id = String(k).padStart(2, '0');
    const at = 'scene=retratos&view=wide&hour=10&fz=0&fx=' + x.toFixed(2);
    shots.push(['r_corpo_' + id, { width: 360, height: 640 }, at + '&zoom=' + (h * 0.56).toFixed(2) + '&fy=' + (h * 0.5).toFixed(2) + '&yaw=0&pitch=6']);
    shots.push(['r_rosto_' + id, { width: 480, height: 480 }, at + '&zoom=0.21&fy=' + (h - 0.16).toFixed(2) + '&yaw=18&pitch=4']);
    shots.push(['r_costas_' + id, { width: 360, height: 640 }, at + '&zoom=' + (h * 0.56).toFixed(2) + '&fy=' + (h * 0.5).toFixed(2) + '&yaw=150&pitch=10']);
  });
}
const extra = (process.env.PREVIEW_QUERY ? '&' + process.env.PREVIEW_QUERY : '') + (base !== 'scene' ? '&base=' + base : '');
const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH, args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
for (const [name, viewport, query] of shots) {
  if (filter && !filter.split(',').some(f => name.includes(f))) continue;
  const scene = new URLSearchParams(query).get('scene');
  if (!fs.existsSync(path.join(root, base, scene + '.json'))) { console.log(name, 'pulado (cena ' + scene + ' não exportada)'); continue; }
  const ctx = await browser.newContext({ viewport, deviceScaleFactor: Number(process.env.SHOT_SCALE || 2) });
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
  await page.goto(page0 + '?' + query + extra);
  await page.waitForFunction('window.__ready === true', null, { timeout: 120000 }).catch(() => errors.push('timeout'));
  await page.waitForTimeout(500);
  await page.screenshot({ path: path.join(outDir, name + '.png') });
  console.log(name, errors.length ? 'ERROS: ' + errors.join(' | ') : 'ok');
  await ctx.close();
}
await browser.close();
server.close();
