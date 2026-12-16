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
  // MOTION=1 accepts the first frame of each MotionCheck shot. Share topology and
  // quantize poses in millimetres so an offline preview does not need hundreds of files.
  let bytes = read(data.bin);
  if (process.env.MOTION === '1' || (process.env.MATCHES === '1' && !data.tape)) {
    const stem = data.name.replace(/0$/, '');
    const chunks = [bytes], seen = new Map();
    let offset = bytes.length;
    const append = (array, unique = false) => {
      const b = Buffer.from(array.buffer, array.byteOffset, array.byteLength);
      const key = unique ? b.toString('base64') : null;
      if (unique && seen.has(key)) return seen.get(key);
      const loc = [offset,array.length];
      if (unique) seen.set(key,loc);
      chunks.push(b);
      const pad = (4 - b.length % 4) % 4;
      chunks.push(Buffer.alloc(pad));
      offset += b.length + pad;
      return loc;
    };
    data.frames = [];
    const key = b => [b.material,b.cast,b.receive].join('/');
    const batches = new Map(data.batches.map((b,j) => [key(b),j]));
    const frameCount = fs.readdirSync(path.dirname(file)).filter(f=>f.startsWith(stem) && /^\d+\.json$/.test(f.slice(stem.length))).length;
    if (frameCount < 2) throw Error('Expected a numbered frame sequence for '+stem);
    for (let i=process.env.MATCHES === '1' ? 0 : 1;i<frameCount;i++) {
      const frame = JSON.parse(read(stem+i+'.json').toString());
      const raw = read(frame.bin);
      const buffers = [];
      data.materials = frame.materials;
      for (const tex of (frame.textures || []).slice(data.textures.length)) {
        data.textures.push({...tex,file:"data:image/png;base64,"+read(tex.file).toString("base64")});
      }
      for (const batch of frame.batches) {
        const id = key(batch);
        if (!batches.has(id)) {
          batches.set(id, data.batches.length);
          data.batches.push({...batch, pos:[0,0], nrm:[0,0], uv:[0,0], idx:[0,0]});
        }
        const floats = ([start,n]) => new Float32Array(raw.buffer,raw.byteOffset+start,n);
        buffers[batches.get(id)] = [append(Int16Array.from(floats(batch.pos),
            (x,n)=>Math.round((x-data.focus[n%3])*1000)),true),
          append(Int8Array.from(floats(batch.nrm), x=>Math.round(x*127)),true),
          append(floats(batch.uv),true),
          append(new Uint32Array(raw.buffer,raw.byteOffset+batch.idx[0],batch.idx[1]),true)];
      }
      data.frames.push(buffers);
    }
    bytes = Buffer.concat(chunks);
  }
  scenes[data.name] = {data, bytes: gzipSync(bytes).toString('base64')};
}
const embed = Object.keys(scenes).length ? 'window.scenes=' + JSON.stringify(scenes).replaceAll('<', '\\u003c') + ';' : '';
const html = fs.readFileSync(path.join(here, 'template.html'), 'utf8')
  .replace('/*__THREE__*/', () => three)
  .replace('/*__SCENE__*/', () => embed + (process.env.MATCHES === '1' ? fs.readFileSync(path.join(here, 'matches.js'), 'utf8') : '') + fs.readFileSync(path.join(here, 'viewer.js'), 'utf8'));

fs.mkdirSync(path.dirname(out), { recursive: true });
fs.writeFileSync(out, html);
console.log('gerado', out, (html.length / 1024).toFixed(0) + ' KB');
