// Prévia do OpwnWorld fora do Unity.
// Mostra a cena exportada por tools/SceneExport: a geometria, os materiais e as texturas são os que o código
// real do jogo (Game/World e Game/Character) gera. A câmera e a luz repetem Game/Core/IsoCameraRig.cs.
// NÃO é o render do Unity: sombras, antialiasing, reflexos e pós-processamento do URP são diferentes.
/* global THREE */
(async function () {
  'use strict';

  const q = new URLSearchParams(location.search);
  const num = (k, d) => (q.has(k) ? parseFloat(q.get(k)) : d);
  const pack = window.scenes;
  const sceneName = pack ? (Object.hasOwn(pack, location.hash.slice(1)) ? location.hash.slice(1) : Object.keys(pack)[0]) : q.get('scene') || 'bairro';
  const entry = pack?.[sceneName];
  if (pack) {
    q.set('view','wide');
    const presets = {futebol:[7,0,40],basquete:[7,0,40],volei:[6,0,40],Kitchen0:[2.8,-38,38], studio:[1.48,0,5], elenco:[1.65,0,10], inicio:[7,45,50], interior:[6,45,50], torres:[12,45,50]};
    const [zoom,yaw,pitch,fy] = entry.data.camera || presets[sceneName] || (entry.data.frames ? [entry.data.zoom,0,14] : [9,45,50]);
    if (fy != null) q.set("fy",fy);
    for (const [k,v] of Object.entries({zoom,yaw,pitch})) q.set(k,v);
  }
  const base = (q.get('base') || 'scene') + '/';

  const rad = (d) => (d * Math.PI) / 180;
  const clamp01 = (v) => Math.min(1, Math.max(0, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const invLerp = (a, b, v) => clamp01((v - a) / (b - a));
  const mix = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
  const mul = (a, b) => [a[0] * b[0], a[1] * b[1], a[2] * b[2]];
  const col = (c) => new THREE.Color().setRGB(c[0], c[1], c[2], THREE.SRGBColorSpace);

  const data = entry?.data ?? await (await fetch(base + sceneName + '.json')).json();
  const bin = entry ? await new Response(new Blob([Uint8Array.from(atob(entry.bytes), ch => ch.charCodeAt(0))])
    .stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer() : await (await fetch(base + data.bin)).arrayBuffer();

  const state = {
    hour: num('hour', data.hour ?? 11),
    zoom: num('zoom', data.zoom || 9),                                   // IsoCameraRig.DefaultZoom
    fx: num('fx', data.focus ? data.focus[0] : data.spawn ? data.spawn[0] : 0),
    fy: num('fy', data.focus ? data.focus[1] : 0),
    fz: num('fz', data.focus ? data.focus[2] : data.spawn ? data.spawn[1] : 0),
    hud: q.get('hud') !== '0',
    view: q.get('view') || 'phone',                                      // phone | wide
    yaw: num('yaw', 45), pitch: num('pitch', 50),
  };

  // ------------------------------------------------------------------ cena
  const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.NoToneMapping;   // URP sem pós-processamento: sem tone mapping, estoura em 1
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  const scene = new THREE.Scene();
  // O Unity é canhoto: a geometria entra com as coordenadas do Unity num grupo espelhado em Z.
  const U = new THREE.Group(); U.scale.z = -1; scene.add(U);
  const textRoot = new THREE.Group(); scene.add(textRoot);

  // ------------------------------------------------------------------ texturas e materiais
  const loader = new THREE.TextureLoader();
  const textures = await Promise.all((data.textures || []).map((t) => new Promise((resolve) => {
    loader.load(entry ? t.file : base + t.file, (tex) => {
      tex.colorSpace = t.linear ? THREE.NoColorSpace : THREE.SRGBColorSpace;
      tex.wrapS = tex.wrapT = t.wrap === 'Clamp' ? THREE.ClampToEdgeWrapping : t.wrap === 'Mirror' ? THREE.MirroredRepeatWrapping : THREE.RepeatWrapping;
      if (t.filter === 'Point') { tex.magFilter = THREE.NearestFilter; tex.minFilter = t.mips ? THREE.NearestMipmapNearestFilter : THREE.NearestFilter; }
      else { tex.magFilter = THREE.LinearFilter; tex.minFilter = t.mips ? THREE.LinearMipmapLinearFilter : THREE.LinearFilter; }
      tex.generateMipmaps = !!t.mips;
      tex.anisotropy = Math.max(1, Math.min(8, t.aniso || 1));
      resolve(tex);
    }, undefined, () => resolve(null));
  })));
  function textureFor(index, st) {
    const src = textures[index];
    if (!src) return null;
    if (!st || (st[0] === 1 && st[1] === 1 && st[2] === 0 && st[3] === 0)) return src;
    const t = src.clone();
    t.repeat.set(st[0], st[1]); t.offset.set(st[2], st[3]); t.needsUpdate = true;
    return t;
  }

  const day = clamp01(invLerp(5, 8, state.hour)) * clamp01(invLerp(20.5, 17.5, state.hour));
  const tint = mix([0.44, 0.52, 0.72], [1, 1, 1], day);
  const skyAmb = mul([0.60, 0.68, 0.79], tint), groundAmb = mul([0.43, 0.39, 0.34], tint);

  // Ambiente simples (gradiente do céu) só para o brilho de materiais lisos: vidro, metal, água.
  const env = (() => {
    const w = 16, h = 8, px = new Uint8Array(w * h * 4);
    for (let y = 0; y < h; y++) {
      const t = y / (h - 1), c = t < 0.5 ? mix(groundAmb, [0.58 * tint[0], 0.59 * tint[1], 0.6 * tint[2]], t * 2) : mix([0.58 * tint[0], 0.59 * tint[1], 0.6 * tint[2]], [skyAmb[0] * 1.25, skyAmb[1] * 1.25, skyAmb[2] * 1.3], (t - 0.5) * 2);
      for (let x = 0; x < w; x++) { const o = (y * w + x) * 4; px[o] = Math.min(255, c[0] * 255); px[o + 1] = Math.min(255, c[1] * 255); px[o + 2] = Math.min(255, c[2] * 255); px[o + 3] = 255; }
    }
    const tex = new THREE.DataTexture(px, w, h); tex.mapping = THREE.EquirectangularReflectionMapping; tex.colorSpace = THREE.SRGBColorSpace; tex.needsUpdate = true;
    const pm = new THREE.PMREMGenerator(renderer);
    const out = pm.fromEquirectangular(tex).texture; pm.dispose();
    return out;
  })();

  const materials = data.materials.map((m) => {
    const side = m.cull === 0 ? THREE.DoubleSide : m.cull === 1 ? THREE.BackSide : THREE.FrontSide;
    const map = m.tex !== undefined ? textureFor(m.tex, m.texST) : null;
    let mat;
    if (m.unlit) {
      mat = new THREE.MeshBasicMaterial({ color: col(m.color), map, side });
    } else {
      mat = new THREE.MeshStandardMaterial({ color: col(m.color), map, side, roughness: 1 - (m.smoothness || 0), metalness: m.metallic || 0 });
      if ((m.smoothness || 0) > 0.3 || (m.metallic || 0) > 0.3) { mat.envMap = env; mat.envMapIntensity = 1; }
      if (m.emission) { mat.emissive = new THREE.Color(m.emission[0], m.emission[1], m.emission[2]); mat.emissiveIntensity = 1; }
      if (m.bump !== undefined && textures[m.bump]) { mat.normalMap = textures[m.bump]; mat.normalScale.set(m.bumpScale || 1, m.bumpScale || 1); }
    }
    if (m.transparent) { mat.transparent = true; mat.opacity = m.color[3]; mat.depthWrite = false; }
    if (m.alphaClip >= 0) mat.alphaTest = m.alphaClip;
    // URP's shadow caster pass culls with the material's own cull mode, so the faces drawn are the faces that cast
    // (three.js would cast from the opposite side by default).
    mat.shadowSide = side;
    mat.name = m.name;
    return mat;
  });

  // ------------------------------------------------------------------ geometria
  const geometries = [], actors = [];
  let triangles = 0;
  for (const b of data.batches) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(bin, b.pos[0], b.pos[1]), 3));
    g.setAttribute('normal', new THREE.BufferAttribute(new Float32Array(bin, b.nrm[0], b.nrm[1]), 3));
    g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(bin, b.uv[0], b.uv[1]), 2));
    g.setIndex(new THREE.BufferAttribute(new Uint32Array(bin, b.idx[0], b.idx[1]), 1));
    const mat = materials[b.material];
    const mesh = new THREE.Mesh(g, mat);
    mesh.castShadow = b.cast && !mat.transparent; mesh.receiveShadow = b.receive && !mat.transparent;
    mesh.frustumCulled = false;
    if (mat.transparent) mesh.renderOrder = 10;
    U.add(mesh);
    actors.push(mesh);
    geometries.push(g);
    triangles += b.triangles;
  }

  // ------------------------------------------------------------------ textos (TextMesh)
  const S = new THREE.Matrix4().makeScale(1, 1, -1);
  for (const t of data.texts || []) {
    const lines = String(t.text).split('\n');
    const px = 96, font = (t.bold ? 'bold ' : '') + px + 'px Arial, "Liberation Sans", sans-serif';
    const cv = document.createElement('canvas');
    let ctx = cv.getContext('2d'); ctx.font = font;
    const tw = Math.max(...lines.map((l) => ctx.measureText(l).width));
    const lineH = px * 1.16;
    cv.width = Math.ceil(tw) + 8; cv.height = Math.ceil(lineH * lines.length) + 8;
    ctx = cv.getContext('2d'); ctx.font = font; ctx.textBaseline = 'middle';
    ctx.textAlign = t.align === 'Left' ? 'left' : t.align === 'Right' ? 'right' : 'center';
    ctx.fillStyle = 'rgba(' + t.color.slice(0, 3).map((v) => Math.round(v * 255)).join(',') + ',' + t.color[3] + ')';
    const ax = t.align === 'Left' ? 4 : t.align === 'Right' ? cv.width - 4 : cv.width / 2;
    lines.forEach((l, i) => ctx.fillText(l, ax, 4 + lineH * (i + 0.5)));
    const tex = new THREE.CanvasTexture(cv); tex.colorSpace = THREE.SRGBColorSpace; tex.anisotropy = 8;
    // Altura de uma linha no mundo: characterSize * fontSize / 10 (Prims.Text usa fontSize 64).
    const worldLine = t.charSize * (t.fontSize || 13) * 0.1 * 1.16;
    const k = worldLine / lineH, w = cv.width * k, h = cv.height * k;
    const g = new THREE.PlaneGeometry(w, h);
    const a = t.anchor;
    const ox = a.endsWith('Left') ? w / 2 : a.endsWith('Right') ? -w / 2 : 0;
    const oy = a.startsWith('Upper') ? -h / 2 : a.startsWith('Lower') ? h / 2 : 0;
    g.translate(ox, oy, 0);
    const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false, depthTest: t.depthTested !== false, side: THREE.DoubleSide }));
    m.matrixAutoUpdate = false;
    m.matrix.fromArray(t.m).premultiply(S).multiply(S);
    m.renderOrder = 20;
    textRoot.add(m);
  }

  // ------------------------------------------------------------------ luz (IsoCameraRig + GameController.ApplyDaylight)
  const SUN_DAY = num('sun', 0.88), SUN_NIGHT = 0.25, AMB = num('amb', 1);
  const arc = clamp01((state.hour-5)/15.5), high = Math.sin(arc*Math.PI);
  const sunColor = mix(mix([0.62,0.70,1],[1,.96,.88],day),[1,.62,.32],day*(1-high));
  // three divide a luz difusa por π; o Unity não. Multiplicar por π iguala a exposição.
  const sun = new THREE.DirectionalLight(col(sunColor), lerp(SUN_NIGHT, SUN_DAY, day) * Math.PI);
  sun.castShadow = true;
  const hemi = new THREE.HemisphereLight(col(skyAmb), col(groundAmb), Math.PI * AMB);
  scene.add(hemi); scene.add(sun); scene.add(sun.target);
  scene.background = col(mix([0.10, 0.13, 0.22], [0.74, 0.87, 0.93], day));
  const az = rad(lerp(-49,82,arc)), altitude = rad(24+39*high);
  const sunDir = [Math.sin(az)*Math.cos(altitude),-Math.sin(altitude),Math.cos(az)*Math.cos(altitude)];
  const shadowPixels = data.tape || data.frames ? 1024 : pack ? 2048 : 4096;
  sun.shadow.mapSize.set(shadowPixels,shadowPixels);
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.03;
  if ('intensity' in sun.shadow) sun.shadow.intensity = .24+.39*day;
  let lightCount = 0;
  for (const l of data.lights || []) {
    if (l.type !== 'Point' && l.type !== 'Spot') continue;
    if (++lightCount > 48) break;
    const p = new THREE.PointLight(new THREE.Color(l.color[0], l.color[1], l.color[2]), l.intensity * Math.PI, l.range, 2);
    p.position.set(l.pos[0], l.pos[1], -l.pos[2]);
    scene.add(p);
  }

  // ------------------------------------------------------------------ câmera
  const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 600);
  function placeCamera() {
    const fwd = [Math.sin(rad(state.yaw)) * Math.cos(rad(state.pitch)), -Math.sin(rad(state.pitch)), Math.cos(rad(state.yaw)) * Math.cos(rad(state.pitch))];
    const el = renderer.domElement, aspect = el.clientWidth / Math.max(1, el.clientHeight);
    // Keep the featured building or full cast in view on a narrow portrait screen.
    const framing = data.frames ? 1.1 : data.camera ? (sceneName === 'studio' ? 1.46 : .97) : 0;
    const size = state.zoom * Math.max(1,framing/aspect);
    camera.top = size; camera.bottom = -size; camera.left = -size * aspect; camera.right = size * aspect;
    const f = new THREE.Vector3(state.fx, state.fy, -state.fz);
    const dist = state.view === 'wide' ? 160 : 30;   // CameraDistance = 30
    camera.position.set(f.x - fwd[0] * dist, f.y - fwd[1] * dist, f.z + fwd[2] * dist);
    camera.lookAt(f); camera.updateProjectionMatrix();
    const r = Math.max(size * Math.max(1, aspect) * 1.9, 14);
    sun.target.position.copy(f);
    sun.position.set(f.x - sunDir[0] * 90, f.y - sunDir[1] * 90, f.z + sunDir[2] * 90);
    const sc = sun.shadow.camera;
    sc.left = -r; sc.right = r; sc.top = r; sc.bottom = -r; sc.near = 1; sc.far = 260; sc.updateProjectionMatrix();
  }

  const stage = document.getElementById('stage');
  stage.appendChild(renderer.domElement);
  function draw() { renderer.render(scene, camera); }
  function resize() {
    renderer.setPixelRatio(Math.min(pack || data.tape || data.frames ? 1.5 : Infinity,window.devicePixelRatio || 1));
    renderer.setSize(stage.clientWidth, stage.clientHeight, false);
    renderer.domElement.style.width = '100%'; renderer.domElement.style.height = '100%';
    placeCamera(); draw();
  }

  // Um toque move o foco. Dois dedos controlam distância e rotação.
  const el = renderer.domElement;
  const fingers = new Map();
  const pinch = () => {
    const [a,b] = fingers.values();
    return {length:Math.max(1,Math.hypot(b.x-a.x,b.y-a.y)), angle:Math.atan2(b.y-a.y,b.x-a.x)};
  };
  el.addEventListener('pointerdown', e => {
    if (fingers.size >= 2) return;
    fingers.set(e.pointerId,{x:e.clientX,y:e.clientY});
    el.setPointerCapture(e.pointerId);
  });
  for (const event of ['pointerup','pointercancel','lostpointercapture'])
    el.addEventListener(event, e => fingers.delete(e.pointerId));
  el.addEventListener('pointermove', e => {
    const drag = fingers.get(e.pointerId);
    if (!drag) return;
    const before = fingers.size === 2 && pinch();
    fingers.set(e.pointerId,{x:e.clientX,y:e.clientY});
    if (before) {
      const after = pinch();
      state.zoom = Math.max(.45, Math.min(80,state.zoom*before.length/after.length));
      state.yaw += (after.angle-before.angle)*180/Math.PI;
    } else {
      const k = (2*camera.top)/el.clientHeight;
      const dx=(e.clientX-drag.x)*k, dy=(e.clientY-drag.y)*k;
      const sy=Math.sin(rad(state.yaw)), cy=Math.cos(rad(state.yaw)), up=dy/Math.max(.08,Math.sin(rad(state.pitch)));
      state.fx += -dx*cy+up*sy;
      state.fz += dx*sy+up*cy;
    }
    placeCamera(); draw();
  });
  el.addEventListener('wheel', (e) => {
    e.preventDefault();
    state.zoom = Math.min(80, Math.max(pack ? .45 : 1.2, state.zoom * (e.deltaY > 0 ? 1.1 : 0.9)));
    placeCamera(); draw();
  }, { passive: false });
  window.addEventListener('resize', resize);

  document.body.classList.toggle('no-hud', !state.hud || state.view !== 'phone');
  document.body.classList.add('view-' + state.view);
  const hh = Math.floor(state.hour), mm = Math.round((state.hour - hh) * 60);
  const dateEl = document.getElementById('hud-date');
  if (dateEl) dateEl.textContent = '1 Fev 2026  ·  ' + String(hh).padStart(2, '0') + ':' + String(mm).padStart(2, '0');
  const note = document.getElementById('note');
  if (note) note.textContent = 'Prévia fora do Unity · cena "' + sceneName + '" · ' + triangles.toLocaleString('pt-BR') + ' triângulos · arraste para mover, roda do mouse para zoom';
  if (pack) {
    note.hidden = true;
    if(data.tape) {
      await window.showMatch({pack,sceneName,data,U,state,placeCamera,draw,stage,loader});
    } else {
    const nav = document.createElement('nav');
    const labels = {fotografo0:'Fotógrafo',medico0:'Médico',mecanico0:'Mecânico',caixa0:'Caixa',barista0:'Barista',jardineiro0:'Jardineiro',Kitchen0:'Cozinha',Kick0:'Futebol e basquete',Dance0:'Dança e treino',Sweep0:'Limpeza e reparos',
      Read0:'Livro e celular',Cook0:'Preparo e prato',Guitar0:'Música e vôlei',Teach0:'Aula e escrita',Talk0:'Conversa e aceno',studio:'Estúdio',elenco:'Personagens',inicio:'Rua',interior:'Casa',torres:'Centro'};
    const select = document.createElement('select');
    select.setAttribute('aria-label', 'Cenário');
    for (const name of Object.keys(pack)) select.add(new Option(pack[name].data.label || labels[name] || name,name));
    select.value = sceneName;
    select.onchange = () => { location.hash = select.value; location.reload(); };
    nav.append(select);
    const initial = {...state};
    function control(text, action) {
      const button = document.createElement('button');
      button.textContent = text;
      button.onclick = () => {action(); placeCamera(); draw();};
      nav.append(button);
    }
    control('−', () => state.zoom = Math.min(24,state.zoom*1.3));
    control('+', () => state.zoom = Math.max(.45,state.zoom/1.3));
    if (data.frames) {
      let paused = false, frame = 0, last = 0;
      control('Pausa', () => {
        paused = !paused;
        nav.lastChild.textContent = paused ? 'Play' : 'Pausa';
      });
      // Buffers are reused while a batch keeps its topology. Face changes can alter the vertex count.
      function animate(now) {
        requestAnimationFrame(animate);
        if (paused || now-last < 1000/(data.fps || 15)) return;
        last = now - ((now-last) % (1000/(data.fps || 15)));
        renderFrame(frame);
        frame = (frame+1)%data.frames.length;
      }
      function renderFrame(frame) {
        for (let i=0;i<geometries.length;i++) {
          const batch = data.frames[frame][i];
          actors[i].visible = !!batch;
          if (!batch) continue;
          const [pos,nrm,uv,idx] = batch;
          const g = geometries[i];
          if (g.attributes.position.array.length !== pos[1] || g.index.array.length !== idx[1]) {
            g.dispose();
            g.setAttribute('position',new THREE.BufferAttribute(new Float32Array(pos[1]),3));
            g.setAttribute('normal',new THREE.BufferAttribute(new Float32Array(nrm[1]),3));
            g.setAttribute('uv',new THREE.BufferAttribute(new Float32Array(uv[1]),2));
            g.setIndex(new THREE.BufferAttribute(new Uint32Array(idx[1]),1));
          }
          const positions = new Int16Array(bin,...pos), normals = new Int8Array(bin,...nrm);
          const a = g.attributes;
          for (let j=0;j<pos[1];j++) {
            a.position.array[j] = positions[j]/1000 + data.focus[j%3];
            a.normal.array[j] = normals[j]/127;
          }
          a.uv.array.set(new Float32Array(bin,...uv));
          g.index.array.set(new Uint32Array(bin,...idx));
          a.position.needsUpdate = a.normal.needsUpdate = a.uv.needsUpdate = g.index.needsUpdate = true;
        }
        draw();
      }
      if (q.has('capture')) {
        window.renderFrame = renderFrame;
        window.frameCount = data.frames.length;
        nav.style.display = 'none';
        renderFrame(0);
      } else requestAnimationFrame(animate);
    } else {
      control('Girar', () => state.yaw = (state.yaw+45)%360);
      control('Início', () => Object.assign(state,initial));
    }
    document.body.append(nav);
    }
  }
  resize();
  window.__stats = data.stats;
  window.__ready = true;
})().catch((e) => { console.error(e); document.body.insertAdjacentHTML('beforeend', '<pre style="position:fixed;left:8px;top:8px;color:#f88">' + String(e && e.stack || e) + '</pre>'); window.__ready = true; });
