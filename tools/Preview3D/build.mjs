// Gera um preview.html autossuficiente (three.js embutido) a partir dos dados do jogo.
// Uso: node build.mjs [saida.html]
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const content = path.join(here, '..', '..', 'Assets', 'OpwnWorld', 'Resources', 'Content');
const out = process.argv[2] || path.join(here, 'out', 'preview.html');

const world = JSON.parse(fs.readFileSync(path.join(content, 'world.json'), 'utf8'));
const places = JSON.parse(fs.readFileSync(path.join(content, 'places.json'), 'utf8'));
const placeTypes = {};
for (const p of places.places) placeTypes[p.id] = p.type;

// three.module.min.js termina com um único "export{a as Nome,...}": vira um objeto global, sem depender de rede.
let three = fs.readFileSync(path.join(here, 'node_modules', 'three', 'build', 'three.module.min.js'), 'utf8');
const at = three.lastIndexOf('export{');
if (at < 0) throw new Error('formato inesperado do three.module.min.js');
const names = three.slice(at + 7, three.lastIndexOf('}')).split(',').map((s) => {
  const [local, exported] = s.trim().split(/\s+as\s+/);
  return (exported || local) + ':' + local;
});
three = '(function(){' + three.slice(0, at) + 'window.THREE={' + names.join(',') + '};})();';

const html = fs.readFileSync(path.join(here, 'template.html'), 'utf8')
  .replace('/*__THREE__*/', () => three)
  .replace('/*__DATA__*/', () => 'window.WORLD=' + JSON.stringify(world) + ';window.PLACE_TYPES=' + JSON.stringify(placeTypes) + ';')
  .replace('/*__SCENE__*/', () => fs.readFileSync(path.join(here, 'scene.js'), 'utf8'));

fs.mkdirSync(path.dirname(out), { recursive: true });
fs.writeFileSync(out, html);
console.log('gerado', out, (html.length / 1024).toFixed(0) + ' KB');
