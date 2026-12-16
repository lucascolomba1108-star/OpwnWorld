// Gera out/preview.html (three.js embutido). A página carrega as cenas de out/scene/, exportadas por tools/SceneExport.
// Uso: node build.mjs [saida.html]
import { gzipSync } from 'node:zlib';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const out = process.argv[2] || path.join(here, 'out', 'preview.html');

// three.module.min.js termina com um único "export{a as Nome,...}": vira um objeto global, sem depender de rede.
let three = fs.readFileSync(path.join(here, 'node_modules', 'three', 'build', 'three.module.min.js'), 'utf8');
const at = three.lastIndexOf('export{');
if (at < 0) throw new Error('formato inesperado do three.module.min.js');
const names = three.slice(at + 7, three.lastIndexOf('}')).split(',').map((s) => {
  const [local, exported] = s.trim().split(/\s+as\s+/);
  return (exported || local) + ':' + local;
});
three = '(function(){' + three.slice(0, at) + 'window.THREE={' + names.join(',') + '};})();';

// Extra arguments are scene JSON paths. Pack them and their local resources for offline inspection.
const scenes = {};
for (const file of process.argv.slice(3)) {
  const data = JSON.parse(fs.readFileSync(file, 'utf8'));
  const read = name => fs.readFileSync(path.join(path.dirname(file), path.basename(name)));
  for (const tex of data.textures || []) tex.file = 'data:image/png;base64,' + read(tex.file).toString('base64');
  scenes[data.name] = {data, bytes: gzipSync(read(data.bin)).toString('base64')};
}
const embed = Object.keys(scenes).length ? 'window.scenes=' + JSON.stringify(scenes).replaceAll('<', '\\u003c') + ';' : '';
const html = fs.readFileSync(path.join(here, 'template.html'), 'utf8')
  .replace('/*__THREE__*/', () => three)
  .replace('/*__SCENE__*/', () => embed + fs.readFileSync(path.join(here, 'viewer.js'), 'utf8'));

fs.mkdirSync(path.dirname(out), { recursive: true });
fs.writeFileSync(out, html);
console.log('gerado', out, (html.length / 1024).toFixed(0) + ' KB');
