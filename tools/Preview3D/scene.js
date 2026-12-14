// Prévia aproximada do OpwnWorld fora do Unity.
// Porta para three.js a mesma geometria que Assets/OpwnWorld/Game/World/WorldBuilder.cs e
// Game/Character/CharacterModel.cs geram, com a câmera e a luz de Game/Core/IsoCameraRig.cs.
// NÃO é o render do jogo: sombras, materiais e antialiasing do URP são diferentes.
/* global THREE, WORLD, PLACE_TYPES */
(function () {
  'use strict';

  // ------------------------------------------------------------------ parâmetros (URL)
  const q = new URLSearchParams(location.search);
  const num = (k, d) => (q.has(k) ? parseFloat(q.get(k)) : d);
  const state = {
    hour: num('hour', 10),
    zoom: num('zoom', 9),            // IsoCameraRig.DefaultZoom
    fx: num('fx', WORLD.spawnX),
    fz: num('fz', WORLD.spawnZ),
    inside: q.get('inside') || '',   // placeId com o corte de telhado/paredes ligado
    hud: q.get('hud') !== '0',
    view: q.get('view') || 'phone',  // phone | wide | cast
    light: q.get('light') || 'game', // game = valores do IsoCameraRig
  };

  // ------------------------------------------------------------------ utilidades
  const rad = (d) => (d * Math.PI) / 180;
  const clamp01 = (v) => Math.min(1, Math.max(0, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const invLerp = (a, b, v) => clamp01((v - a) / (b - a));
  const hex = (h) => {
    const n = parseInt(h.replace('#', ''), 16);
    return [((n >> 16) & 255) / 255, ((n >> 8) & 255) / 255, (n & 255) / 255];
  };
  const shade = (c, f) => [clamp01(c[0] * f), clamp01(c[1] * f), clamp01(c[2] * f)];
  const mix = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
  const col = (c) => new THREE.Color().setRGB(c[0], c[1], c[2], THREE.SRGBColorSpace);

  // Mathf.RoundToInt (arredonda .5 para o par) e Prims.Hash, com a mesma aritmética de float/int do C#.
  function roundToInt(v) {
    const f = Math.floor(v), d = v - f;
    if (d > 0.5) return f + 1;
    if (d < 0.5) return f;
    return f % 2 === 0 ? f : f + 1;
  }
  function hash(x, z, salt) {
    const fx = Math.fround(Math.fround(Math.fround(x) * Math.fround(12.9898)) * 37);
    const fz = Math.fround(Math.fround(Math.fround(z) * Math.fround(78.233)) * 17);
    let h = Math.imul(roundToInt(fx) | 0, 73856093) ^ Math.imul(roundToInt(fz) | 0, 19349663) ^ Math.imul(salt | 0, 83492791);
    h ^= h >> 13; h = Math.imul(h, 1274126177); h ^= h >> 16;
    return (h & 0xffffff) / 0x1000000;
  }

  // ------------------------------------------------------------------ paleta (WorldBuilder.cs)
  const C = {
    Grass: hex('#B4DBA2'), GrassOuter: hex('#A5CF98'), Road: hex('#8A93A1'), RoadMark: hex('#F4F1E6'),
    Sidewalk: hex('#E3DED2'), Plaza: hex('#EDDDBB'), PlazaTrim: hex('#DCC79E'), Yard: hex('#C6E4B0'),
    Dirt: hex('#D8BE96'), Parking: hex('#A2AAB6'), Glass: hex('#BFE4F0'), Wood: hex('#C99B6B'),
    WoodDark: hex('#9C6F4A'), WoodLight: hex('#DDB98F'), Metal: hex('#6B7280'), MetalDark: hex('#3D4148'),
    White: hex('#F5F2EA'), Cream: hex('#EDE7DA'),
  };
  const Greens = ['#8CCB8A', '#77BD83', '#A3D59A', '#6FB07C'].map(hex);
  const Accents = ['#EF6F6C', '#F2A65A', '#F7D460', '#7CC68D', '#5BB5C5', '#5C8DD6', '#9B7EDE', '#F29BC1'].map(hex);
  const CarColors = ['#EF6F6C', '#5C8DD6', '#F7D460', '#F4F1E6', '#7CC68D'].map(hex);
  const WallThickness = 0.25, DoorHeight = 2.05, GroundMargin = 14, CutawayWallHeight = 0.18;

  // ------------------------------------------------------------------ primitivas (Prims.cs)
  const matCache = new Map();
  function mat(c, flat) {
    const key = c.map((v) => Math.round(v * 255)).join(',') + (flat ? 'f' : '');
    let m = matCache.get(key);
    if (!m) {
      // URP/Lit com _Smoothness 0.08 e _Metallic 0.
      m = new THREE.MeshStandardMaterial({ color: col(c), roughness: 0.92, metalness: 0, flatShading: !!flat });
      matCache.set(key, m);
    }
    return m;
  }
  const geo = {
    cube: new THREE.BoxGeometry(1, 1, 1),
    sphere: new THREE.SphereGeometry(0.5, 10, 7),
    cyl: new Map(), cone: new Map(),
    gable: (() => {
      const h = 0.5;
      const a = [-h, 0, -h], b = [h, 0, -h], c = [h, 0, h], e = [-h, 0, h], r0 = [-h, 1, 0], r1 = [h, 1, 0];
      const v = [];
      const quad = (p, q2, r, s) => v.push(...p, ...q2, ...r, ...p, ...r, ...s);
      const tri = (p, q2, r) => v.push(...p, ...q2, ...r);
      quad(a, r0, r1, b); quad(c, r1, r0, e); tri(e, r0, a); tri(b, r1, c); quad(e, a, b, c);
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3));
      g.computeVertexNormals();
      return g;
    })(),
  };
  function cylGeo(sides) {
    if (!geo.cyl.has(sides)) geo.cyl.set(sides, new THREE.CylinderGeometry(0.5, 0.5, 1, sides));
    return geo.cyl.get(sides);
  }
  function coneGeo(sides) {
    if (!geo.cone.has(sides)) { const g = new THREE.ConeGeometry(0.5, 1, sides); g.translate(0, 0.5, 0); geo.cone.set(sides, g); }
    return geo.cone.get(sides);
  }
  // Unity: Quaternion.Euler(x, y, z) = Ry * Rx * Rz, a mesma matriz numérica de three com ordem 'YXZ'.
  function euler(o, x, y, z) { o.rotation.set(rad(x), rad(y), rad(z), 'YXZ'); return o; }
  function empty(parent, p) { const g = new THREE.Group(); g.position.set(p[0], p[1], p[2]); parent.add(g); return g; }
  function spawn(parent, g, m, p, s) {
    const o = new THREE.Mesh(g, m);
    o.position.set(p[0], p[1], p[2]); o.scale.set(s[0], s[1], s[2]);
    o.castShadow = true; o.receiveShadow = true;
    parent.add(o); return o;
  }
  const cube = (parent, p, s, c) => spawn(parent, geo.cube, mat(c), p, s);
  const cylinder = (parent, p, dia, h, c, sides) => spawn(parent, cylGeo(sides || 10), mat(c, true), p, [dia, h, dia]);
  const sphere = (parent, p, s, c) => spawn(parent, geo.sphere, mat(c), p, s);
  const cone = (parent, p, dia, h, c, sides) => spawn(parent, coneGeo(sides || 7), mat(c, true), p, [dia, h, dia]);
  function gableRoof(parent, p, sx, sz, h, ridgeX, c) {
    const o = spawn(parent, geo.gable, mat(c), p, ridgeX ? [sx, h, sz] : [sz, h, sx]);
    if (!ridgeX) euler(o, 0, 90, 0);
    return o;
  }
  const noShadow = (o) => { o.castShadow = false; return o; };

  // ------------------------------------------------------------------ cena
  const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.NoToneMapping;   // URP sem pós-processamento: sem tone mapping, estoura em 1
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  const scene = new THREE.Scene();
  // Unity é canhoto: tudo é montado com as coordenadas do Unity dentro de um grupo espelhado em Z.
  const U = new THREE.Group(); U.scale.z = -1; scene.add(U);
  const textRoot = new THREE.Group(); scene.add(textRoot);   // textos ficam fora do espelho para não saírem invertidos

  function text(str, pos, facing, height, cssColor) {
    const cv = document.createElement('canvas');
    const px = 96, ctx0 = cv.getContext('2d');
    ctx0.font = px + 'px Arial, "Liberation Sans", sans-serif';
    const w = Math.ceil(ctx0.measureText(str).width) + 16;
    cv.width = w; cv.height = Math.ceil(px * 1.3);
    const ctx = cv.getContext('2d');
    ctx.font = px + 'px Arial, "Liberation Sans", sans-serif';
    ctx.textBaseline = 'middle'; ctx.textAlign = 'center'; ctx.fillStyle = cssColor || '#fff';
    ctx.fillText(str, w / 2, cv.height / 2);
    const tex = new THREE.CanvasTexture(cv); tex.colorSpace = THREE.SRGBColorSpace; tex.anisotropy = 8;
    const h = height * 1.3, m = new THREE.Mesh(new THREE.PlaneGeometry((h * w) / cv.height, h),
      new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false }));
    m.position.set(pos[0], pos[1], -pos[2]);
    if (facing === 'W') m.rotation.y = -Math.PI / 2;
    textRoot.add(m);
    return m;
  }

  // ------------------------------------------------------------------ chão e zonas
  function buildGround() {
    const w = WORLD.width, d = WORLD.depth, m = GroundMargin;
    noShadow(cube(U, [w * 0.5, -0.27, d * 0.5], [w + m * 2, 0.5, d + m * 2], C.GrassOuter));
    noShadow(cube(U, [w * 0.5, -0.05, d * 0.5], [w, 0.1, d], C.Grass));
  }
  const isRoadLike = (k) => k === 'road' || k === 'crosswalk';
  function insideOtherRoad(self, x, z) {
    return WORLD.zones.some((o) => o !== self && isRoadLike(o.kind) && x >= o.x && x <= o.x + o.w && z >= o.z && z <= o.z + o.d);
  }
  function buildZones() {
    WORLD.zones.forEach((z, i) => {
      if (z.w <= 0 || z.d <= 0) return;
      let color, top;
      switch (z.kind) {
        case 'road': color = C.Road; top = 0.02; break;
        case 'crosswalk': color = C.Road; top = 0.022; break;
        case 'parking': color = C.Parking; top = 0.02; break;
        case 'sidewalk': color = C.Sidewalk; top = 0.06; break;
        case 'plaza': color = C.Plaza; top = 0.05; break;
        case 'dirt': color = C.Dirt; top = 0.03; break;
        default: color = C.Yard; top = 0.03; break;
      }
      top += i * 0.0004;
      const cx = z.x + z.w * 0.5, cz = z.z + z.d * 0.5;
      noShadow(cube(U, [cx, top * 0.5, cz], [z.w, top, z.d], color));
      const alongX = z.w >= z.d, len = alongX ? z.w : z.d, wid = alongX ? z.d : z.w, markY = top + 0.003;
      if (z.kind === 'road' && wid >= 3) {
        for (let s = 1.1; s < len - 0.5; s += 2.2) {
          const px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
          if (insideOtherRoad(z, px, pz)) continue;
          noShadow(cube(U, [px, markY, pz], alongX ? [1, 0.006, 0.12] : [0.12, 0.006, 1], C.RoadMark));
        }
      } else if (z.kind === 'crosswalk') {
        const n = Math.max(1, Math.floor(len / 0.8)), step = len / n;
        for (let k = 0; k < n; k++) {
          const s = (k + 0.5) * step, px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
          noShadow(cube(U, [px, markY, pz], alongX ? [step * 0.5, 0.006, wid - 0.2] : [wid - 0.2, 0.006, step * 0.5], C.RoadMark));
        }
      } else if (z.kind === 'parking') {
        for (let s = 0; s <= len + 0.01; s += 2.5) {
          const px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
          noShadow(cube(U, [px, markY, pz], alongX ? [0.1, 0.006, wid - 0.3] : [wid - 0.3, 0.006, 0.1], C.RoadMark));
        }
      } else if (z.kind === 'plaza' && z.w >= 3 && z.d >= 3) {
        const y = top + 0.003, t = 0.18;
        noShadow(cube(U, [cx, y, z.z + t * 0.5], [z.w, 0.006, t], C.PlazaTrim));
        noShadow(cube(U, [cx, y, z.z + z.d - t * 0.5], [z.w, 0.006, t], C.PlazaTrim));
        noShadow(cube(U, [z.x + t * 0.5, y, cz], [t, 0.006, z.d], C.PlazaTrim));
        noShadow(cube(U, [z.x + z.w - t * 0.5, y, cz], [t, 0.006, z.d], C.PlazaTrim));
      }
    });
  }

  // ------------------------------------------------------------------ prédios
  function wallSegment(parent, alongX, line, a, b, y0, y1, wall, outward) {
    const len = b - a; if (len < 0.02) return;
    const T = WallThickness, mid = (a + b) * 0.5, cy = (y0 + y1) * 0.5, h = y1 - y0;
    cube(parent, alongX ? [mid, cy, line] : [line, cy, mid], alongX ? [len, h, T] : [T, h, len], wall);
    const off = outward * (T * 0.5 + 0.01);
    cube(parent, alongX ? [mid, 0.14, line + off] : [line + off, 0.14, mid], alongX ? [len, 0.28, 0.04] : [0.04, 0.28, len], shade(wall, 0.84));
  }
  function wallRun(parent, detail, alongX, line, a, b, H, wall, trim, hasDoor, g0, g1, outward) {
    const T = WallThickness;
    if (!hasDoor) { wallSegment(parent, alongX, line, a, b, 0, H, wall, outward); return; }
    g0 = Math.min(Math.max(g0, a + 0.05), b - 0.1);
    g1 = Math.min(Math.max(g1, g0 + 0.1), b - 0.05);
    wallSegment(parent, alongX, line, a, g0, 0, H, wall, outward);
    wallSegment(parent, alongX, line, g1, b, 0, H, wall, outward);
    const mid = (g0 + g1) * 0.5, len = g1 - g0;
    if (H - DoorHeight > 0.12) {
      const y = (DoorHeight + H) * 0.5;
      cube(detail, alongX ? [mid, y, line] : [line, y, mid], alongX ? [len, H - DoorHeight, T] : [T, H - DoorHeight, len], wall);
    }
    const fy = DoorHeight * 0.5, ft = T + 0.07;
    cube(detail, alongX ? [g0 + 0.04, fy, line] : [line, fy, g0 + 0.04], alongX ? [0.08, DoorHeight, ft] : [ft, DoorHeight, 0.08], trim);
    cube(detail, alongX ? [g1 - 0.04, fy, line] : [line, fy, g1 - 0.04], alongX ? [0.08, DoorHeight, ft] : [ft, DoorHeight, 0.08], trim);
    cube(detail, alongX ? [mid, DoorHeight + 0.04, line] : [line, DoorHeight + 0.04, mid], alongX ? [len, 0.08, ft] : [ft, 0.08, len], trim);
  }
  function windows(parent, alongX, line, origin, cells, hasDoor, g0, g1, H, trim, commercial) {
    if (H < 2.3 || cells < 4) return;
    const T = WallThickness, w = commercial ? 1.15 : 0.72, h = commercial ? 1.05 : 0.72, cy = commercial ? 1.32 : 1.5;
    for (let i = 1; i <= cells - 2; i++) {
      if ((i - 1) % 2 !== 0) continue;
      const c = origin + i + 0.5;
      if (hasDoor && c + w * 0.5 > g0 - 0.35 && c - w * 0.5 < g1 + 0.35) continue;
      if (c + w * 0.5 > origin + cells - 0.9) continue;
      cube(parent, alongX ? [c, cy, line] : [line, cy, c], alongX ? [w + 0.14, h + 0.14, T + 0.05] : [T + 0.05, h + 0.14, w + 0.14], trim);
      cube(parent, alongX ? [c, cy, line] : [line, cy, c], alongX ? [w, h, T + 0.09] : [T + 0.09, h, w], C.Glass);
    }
  }

  function buildBuilding(b) {
    const wall = b.wall ? hex(b.wall) : C.Cream, roofColor = b.roof ? hex(b.roof) : Accents[0];
    const floorColor = b.floor ? hex(b.floor) : C.WoodLight, trim = b.trim ? hex(b.trim) : C.White;
    const H = Math.max(2.3, b.height || 0), T = WallThickness;
    const x0 = b.x, z0 = b.z, x1 = b.x + b.w, z1 = b.z + b.d;
    const wx0 = x0 + 0.5, wx1 = x1 - 0.5, wz0 = z0 + 0.5, wz1 = z1 - 0.5;
    const cx = (x0 + x1) * 0.5, cz = (z0 + z1) * 0.5;
    const type = PLACE_TYPES[b.placeId] || '';
    const commercial = type !== 'home' && type !== 'school' && type !== '';
    const cut = state.inside === b.placeId;

    const stat = empty(U, [0, 0, 0]);
    cube(stat, [cx, 0.015, cz], [b.w - 0.5, 0.03, b.d - 0.5], shade(wall, 0.82));
    noShadow(cube(stat, [cx, 0.0225, cz], [wx1 - wx0 - T, 0.045, wz1 - wz0 - T], floorColor));

    const side = (b.door && b.door.side ? b.door.side : 'S').toUpperCase();
    const doorOnX = side === 'S' || side === 'N';
    const g0 = (doorOnX ? x0 : z0) + (b.door ? b.door.offset : 0);
    const g1 = g0 + Math.max(1, b.door ? b.door.width : 1);
    const doorMid = (g0 + g1) * 0.5;

    const pivotS = empty(U, [0, 0, 0]), pivotW = empty(U, [0, 0, 0]), detail = empty(U, [0, 0, 0]);
    wallRun(pivotS, detail, true, wz0, wx0 - T * 0.5, wx1 + T * 0.5, H, wall, trim, side === 'S', g0, g1, -1);
    wallRun(pivotW, detail, false, wx0, wz0 - T * 0.5, wz1 + T * 0.5, H, wall, trim, side === 'W', g0, g1, -1);
    wallRun(stat, stat, true, wz1, wx0 - T * 0.5, wx1 + T * 0.5, H, wall, trim, side === 'N', g0, g1, 1);
    wallRun(stat, stat, false, wx1, wz0 - T * 0.5, wz1 + T * 0.5, H, wall, trim, side === 'E', g0, g1, 1);
    windows(detail, true, wz0, b.x, b.w, side === 'S', g0, g1, H, trim, commercial);
    windows(detail, false, wx0, b.z, b.d, side === 'W', g0, g1, H, trim, commercial);

    const out = side === 'S' ? [0, 0, -1] : side === 'N' ? [0, 0, 1] : side === 'W' ? [-1, 0, 0] : [1, 0, 0];
    const doorLine = side === 'S' ? wz0 : side === 'N' ? wz1 : side === 'W' ? wx0 : wx1;
    const dc = doorOnX ? [doorMid, 0, doorLine] : [doorLine, 0, doorMid];
    const doorWidth = g1 - g0;
    noShadow(cube(stat, [dc[0] + out[0] * 0.55, 0.075, dc[2] + out[2] * 0.55], doorOnX ? [doorWidth * 0.85, 0.02, 0.6] : [0.6, 0.02, doorWidth * 0.85], shade(roofColor, 0.95)));
    if (commercial && (side === 'S' || side === 'W') && H >= 2.5) {
      const aw = cube(detail, [dc[0] + out[0] * 0.55, 2.22, dc[2] + out[2] * 0.55], doorOnX ? [doorWidth + 1.2, 0.07, 0.9] : [0.9, 0.07, doorWidth + 1.2], roofColor);
      if (side === 'S') euler(aw, -12, 0, 0); else euler(aw, 0, 0, 12);
    }

    let signMesh = null;
    if (b.sign) {
      const onSouth = side !== 'W';
      let along = onSouth ? (side === 'S' ? doorMid : cx) : doorMid;
      const runLen = onSouth ? b.w - 1 : b.d - 1;
      const boardLen = Math.min(Math.max(b.sign.length * 0.2 + 0.5, 1.2), Math.max(1.2, runLen - 0.4));
      along = Math.min(Math.max(along, (onSouth ? x0 : z0) + 0.6 + boardLen * 0.5), (onSouth ? x1 : z1) - 0.6 - boardLen * 0.5);
      const y = Math.min(H - 0.3, 2.62), face = (onSouth ? wz0 : wx0) - T * 0.5 - 0.05;
      const bp = onSouth ? [along, y, face] : [face, y, along];
      cube(detail, bp, onSouth ? [boardLen, 0.46, 0.08] : [0.08, 0.46, boardLen], shade(roofColor, 0.78));
      const tp = onSouth ? [bp[0], bp[1], bp[2] - 0.05] : [bp[0] - 0.05, bp[1], bp[2]];
      signMesh = text(b.sign, tp, onSouth ? 'S' : 'W', 0.3, '#ffffff');
    }

    const roof = empty(U, [cx, H, cz]);
    if (b.roofType === 'flat') {
      const rw = b.w - 0.55, rd = b.d - 0.55;
      cube(roof, [0, 0.09, 0], [rw, 0.18, rd], roofColor);
      cube(roof, [0, 0.3, -rd * 0.5 + 0.08], [rw, 0.28, 0.16], trim);
      cube(roof, [0, 0.3, rd * 0.5 - 0.08], [rw, 0.28, 0.16], trim);
      cube(roof, [-rw * 0.5 + 0.08, 0.3, 0], [0.16, 0.28, rd], trim);
      cube(roof, [rw * 0.5 - 0.08, 0.3, 0], [0.16, 0.28, rd], trim);
      if (b.w >= 5 && b.d >= 5) cube(roof, [rw * 0.22, 0.42, rd * 0.18], [1.1, 0.5, 0.8], C.Metal);
    } else {
      const rw = b.w - 0.15, rd = b.d - 0.15, ridgeX = b.w >= b.d;
      const rh = Math.min(Math.max(Math.min(rw, rd) * 0.32, 0.8), 1.9);
      cube(roof, [0, 0.04, 0], [rw, 0.08, rd], trim);
      gableRoof(roof, [0, 0.08, 0], rw - 0.06, rd - 0.06, rh, ridgeX, roofColor);
    }

    // BuildingView.SetCutaway(true): telhado e detalhes somem, paredes sul e oeste viram um rodapé.
    if (cut) {
      roof.visible = false; detail.visible = false; if (signMesh) signMesh.visible = false;
      pivotS.scale.y = CutawayWallHeight / Math.max(0.5, H);
      pivotW.scale.y = CutawayWallHeight / Math.max(0.5, H);
    }
    (b.objects || []).forEach((o) => buildObject(b, o, stat, roofColor));
  }

  // ------------------------------------------------------------------ móveis
  function buildObject(b, o, parent, accent) {
    const w = Math.max(1, o.w || 1), d = Math.max(1, o.d || 1);
    const center = [b.x + o.x + w * 0.5, 0.045, b.z + o.z + d * 0.5];
    const t = empty(parent, center);
    const alongX = w >= d, L = Math.max(w, d), S = Math.min(w, d);
    const hsh = hash(center[0], center[2], 7);
    const turned = (rotate) => { const g = empty(t, [0, 0, 0]); if (rotate) euler(g, 0, 90, 0); return g; };
    switch (o.type) {
      case 'bed': {
        const g = turned(alongX), X = S - 0.16, Z = L - 0.14;
        const blanket = o.owner === 'player' ? Accents[5] : Accents[Math.floor(hsh * 4) % 4];
        cube(g, [0, 0.17, 0], [X, 0.34, Z], C.Wood);
        cube(g, [0, 0.4, 0], [X - 0.08, 0.14, Z - 0.08], C.White);
        cube(g, [0, 0.475, -Z * 0.15], [X - 0.04, 0.05, Z * 0.62], blanket);
        cube(g, [0, 0.52, Z * 0.5 - 0.32], [X * 0.62, 0.1, 0.3], C.Cream);
        cube(g, [0, 0.45, Z * 0.5 - 0.04], [X, 0.9, 0.08], C.WoodDark);
        break;
      }
      case 'fridge': {
        const bw = Math.min(w, 0.95) - 0.2, bd = Math.min(d, 0.95) - 0.22;
        cube(t, [0, 0.9, 0], [bw, 1.8, bd], hex('#EEF2F4'));
        cube(t, [0, 1.2, -bd * 0.5 - 0.005], [bw, 0.02, 0.02], C.Metal);
        cube(t, [bw * 0.32, 1.5, -bd * 0.5 - 0.02], [0.04, 0.32, 0.04], C.Metal);
        cube(t, [bw * 0.32, 0.85, -bd * 0.5 - 0.02], [0.04, 0.4, 0.04], C.Metal);
        break;
      }
      case 'table': {
        const tw = w - 0.24, td = d - 0.24;
        cube(t, [0, 0.74, 0], [tw, 0.07, td], C.WoodLight);
        for (let sx = -1; sx <= 1; sx += 2) for (let sz = -1; sz <= 1; sz += 2)
          cube(t, [sx * (tw * 0.5 - 0.08), 0.35, sz * (td * 0.5 - 0.08)], [0.08, 0.7, 0.08], C.Wood);
        sphere(t, [0, 0.82, 0], [0.28, 0.14, 0.28], Accents[1]);
        break;
      }
      case 'shower': {
        const tile = hex('#BFE0EA');
        cube(t, [0, 0.04, 0], [w - 0.12, 0.08, d - 0.12], hex('#DDEEF2'));
        cube(t, [0, 1.0, d * 0.5 - 0.1], [w - 0.12, 2.0, 0.06], tile);
        cube(t, [w * 0.5 - 0.1, 1.0, 0], [0.06, 2.0, d - 0.12], tile);
        cylinder(t, [w * 0.5 - 0.2, 1.0, d * 0.5 - 0.2], 0.05, 2.0, C.Metal, 6);
        cube(t, [w * 0.5 - 0.36, 1.96, d * 0.5 - 0.36], [0.22, 0.05, 0.22], C.Metal);
        break;
      }
      case 'sofa': {
        const g = turned(!alongX), X = L - 0.16, Z = S - 0.16, fabric = hex('#86B6B0');
        cube(g, [0, 0.2, 0], [X, 0.4, Z], fabric);
        cube(g, [0, 0.55, Z * 0.5 - 0.1], [X, 0.6, 0.2], shade(fabric, 0.9));
        cube(g, [-X * 0.5 + 0.1, 0.42, 0], [0.2, 0.36, Z], shade(fabric, 0.9));
        cube(g, [X * 0.5 - 0.1, 0.42, 0], [0.2, 0.36, Z], shade(fabric, 0.9));
        cube(g, [0, 0.43, -0.06], [X - 0.44, 0.08, Z - 0.3], shade(fabric, 1.1));
        break;
      }
      case 'desk': {
        const tw = w - 0.18, td = d - 0.3;
        cube(t, [0, 0.7, 0.08], [tw, 0.06, td], C.WoodLight);
        cube(t, [-tw * 0.5 + 0.04, 0.34, 0.08], [0.06, 0.68, td - 0.06], C.Wood);
        cube(t, [tw * 0.5 - 0.04, 0.34, 0.08], [0.06, 0.68, td - 0.06], C.Wood);
        cube(t, [-tw * 0.18, 0.755, 0.05], [0.26, 0.05, 0.34], Accents[Math.floor(hsh * 8) % 8]);
        cube(t, [0, 0.22, -d * 0.5 + 0.2], [0.34, 0.44, 0.3], Accents[Math.floor(hsh * 5 + 3) % 8]);
        break;
      }
      case 'stove': {
        const bw = w - 0.18, bd = d - 0.18;
        cube(t, [0, 0.43, 0], [bw, 0.86, bd], hex('#F1F1EE'));
        cube(t, [0, 0.875, 0], [bw, 0.03, bd], C.MetalDark);
        for (let sx = -1; sx <= 1; sx += 2) for (let sz = -1; sz <= 1; sz += 2)
          cylinder(t, [sx * bw * 0.22, 0.9, sz * bd * 0.22], 0.2, 0.02, hex('#2E3033'), 8);
        cube(t, [0, 0.4, -bd * 0.5 - 0.01], [bw - 0.2, 0.45, 0.02], hex('#5A5F66'));
        cylinder(t, [bw * 0.22, 0.98, bd * 0.22], 0.22, 0.14, hex('#C9CED6'), 8);
        break;
      }
      case 'shelf': {
        const g = turned(!alongX), X = L - 0.12, Z = Math.min(S - 0.3, 0.7);
        cube(g, [0, 0.1, 0], [X, 0.2, Z], hex('#8E99A8'));
        cube(g, [0, 0.85, 0], [X, 1.5, 0.06], hex('#C9D1DB'));
        const levels = [0.2, 0.62, 1.07];
        for (let lv = 0; lv < levels.length; lv++) {
          if (lv > 0) cube(g, [0, levels[lv] - 0.02, 0], [X, 0.04, Z], hex('#E8ECF1'));
          const n = Math.max(1, roundToInt(X / 0.66)), step = X / n;
          for (let k = 0; k < n; k++) {
            const px = -X * 0.5 + (k + 0.5) * step;
            const hh = 0.2 + hash(center[0] + k, center[2] + lv, 3) * 0.12;
            const c = Accents[Math.floor(hash(center[0] + k * 1.7, center[2] + lv * 2.3, 5) * 8) % 8];
            cube(g, [px, levels[lv] + hh * 0.5, 0], [step - 0.14, hh, Z - 0.12], c);
          }
        }
        break;
      }
      case 'checkout': {
        const bw = w - 0.34, bd = d - 0.2;
        cube(t, [0, 0.45, 0], [bw, 0.9, bd], hex('#E7E2D8'));
        cube(t, [0, 0.91, -0.05], [bw - 0.12, 0.02, bd - 0.3], C.MetalDark);
        cube(t, [0, 1.04, bd * 0.5 - 0.2], [0.32, 0.24, 0.28], hex('#5C6470'));
        cylinder(t, [bw * 0.5 - 0.06, 1.3, bd * 0.5 - 0.08], 0.05, 0.8, C.Metal, 6);
        cube(t, [bw * 0.5 - 0.06, 1.78, bd * 0.5 - 0.08], [0.3, 0.22, 0.06], accent);
        break;
      }
      case 'counter': {
        cube(t, [0, 0.5, 0], [w - 0.12, 1.0, d - 0.34], C.Wood);
        cube(t, [0, 1.025, 0], [w - 0.04, 0.05, d - 0.24], hex('#F3EDE2'));
        cube(t, [w * 0.5 - 0.45, 1.16, 0], [0.32, 0.22, 0.28], hex('#5C6470'));
        sphere(t, [-w * 0.5 + 0.4, 1.17, 0], [0.22, 0.26, 0.22], Accents[Math.floor(hsh * 8) % 8]);
        break;
      }
      case 'board': {
        const g = turned(!alongX), X = L - 0.1, edge = S * 0.5;
        cube(g, [0, 1.5, edge - 0.06], [X, 1.12, 0.06], C.Wood);
        cube(g, [0, 1.5, edge - 0.1], [X - 0.16, 0.96, 0.04], hex('#3F6B58'));
        cube(g, [0, 0.97, edge - 0.14], [X - 0.3, 0.04, 0.1], C.Wood);
        break;
      }
      case 'bookshelf': {
        const g = turned(!alongX), X = L - 0.12, edge = S * 0.5;
        cube(g, [0, 0.95, edge - 0.24], [X, 1.9, 0.36], C.WoodDark);
        [0.32, 0.77, 1.22, 1.67].forEach((ry, r) => {
          const c = Accents[Math.floor(hash(center[0] + r * 3.1, center[2], 11) * 8) % 8];
          cube(g, [0, ry, edge - 0.28], [X - 0.16, 0.3, 0.36], c);
        });
        break;
      }
      default:
        cube(t, [0, 0.3, 0], [w - 0.24, 0.6, d - 0.24], hex('#C9B79C'));
    }
  }

  // ------------------------------------------------------------------ objetos de rua
  function buildProp(p) {
    const t = empty(U, [p.x, 0, p.z]);
    if (p.rot) euler(t, 0, p.rot, 0);
    const h = hash(p.x, p.z, 1), h2 = hash(p.x, p.z, 2);
    switch (p.type) {
      case 'tree': {
        const s = 0.85 + 0.4 * h, g1 = Greens[Math.floor(h2 * 4) % 4], g2 = Greens[(Math.floor(h2 * 4) + 2) % 4];
        cylinder(t, [0, 0.6 * s, 0], 0.28 * s, 1.2 * s, hex('#9A7B5B'), 6);
        if (h > 0.62) { cone(t, [0, 0.95 * s, 0], 1.75 * s, 1.5 * s, g1); cone(t, [0, 1.85 * s, 0], 1.25 * s, 1.3 * s, g2); }
        else { sphere(t, [0, 1.85 * s, 0], [1.7 * s, 1.45 * s, 1.7 * s], g1); sphere(t, [0.36 * s, 2.45 * s, -0.16 * s], [1.1 * s, 0.95 * s, 1.1 * s], g2); }
        break;
      }
      case 'bench':
        cube(t, [0, 0.42, 0], [1.5, 0.07, 0.45], C.Wood); cube(t, [0, 0.74, 0.2], [1.5, 0.38, 0.06], C.Wood);
        cube(t, [-0.6, 0.2, 0], [0.08, 0.4, 0.4], C.Metal); cube(t, [0.6, 0.2, 0], [0.08, 0.4, 0.4], C.Metal);
        break;
      case 'lamp':
        cylinder(t, [0, 0.08, 0], 0.26, 0.16, C.MetalDark, 8); cylinder(t, [0, 1.5, 0], 0.09, 3.0, C.Metal, 6);
        sphere(t, [0, 3.08, 0], [0.36, 0.32, 0.36], hex('#FFE9A8'));
        break;
      case 'playground': {
        const blue = Accents[5], red = Accents[0], yellow = Accents[2], orange = Accents[1];
        cube(t, [-0.6, 2.1, 0], [2.1, 0.08, 0.08], red);
        cube(t, [-1.6, 1.05, 0], [0.09, 2.1, 0.09], blue); cube(t, [0.4, 1.05, 0], [0.09, 2.1, 0.09], blue);
        for (let k = 0; k < 2; k++) {
          const sx = -1.1 + k * 0.95;
          cube(t, [sx, 0.5, 0], [0.42, 0.05, 0.2], yellow);
          cube(t, [sx - 0.18, 1.3, 0], [0.025, 1.6, 0.025], C.Metal); cube(t, [sx + 0.18, 1.3, 0], [0.025, 1.6, 0.025], C.Metal);
        }
        cube(t, [1.4, 1.0, 0.55], [0.8, 0.08, 0.8], orange);
        for (let sx = -1; sx <= 1; sx += 2) for (let sz = -1; sz <= 1; sz += 2)
          cube(t, [1.4 + sx * 0.35, 0.5, 0.55 + sz * 0.35], [0.08, 1.0, 0.08], blue);
        euler(cube(t, [1.4, 0.55, -0.7], [0.6, 0.06, 1.95], yellow), -27.5, 0, 0);
        cube(t, [-0.5, 0.06, -1.35], [1.7, 0.12, 1.0], hex('#EBD9A8'));
        break;
      }
      case 'fountain': {
        const stone = hex('#D9D4C7'), water = hex('#9FD6E8');
        cylinder(t, [0, 0.25, 0], 2.8, 0.5, stone, 8); cylinder(t, [0, 0.47, 0], 2.4, 0.1, water, 8);
        cylinder(t, [0, 0.85, 0], 0.35, 1.0, stone, 8); cylinder(t, [0, 1.32, 0], 1.0, 0.14, stone, 8);
        cylinder(t, [0, 1.38, 0], 0.8, 0.06, water, 8); sphere(t, [0, 1.56, 0], [0.2, 0.36, 0.2], hex('#CFEFF8'));
        break;
      }
      case 'busstop': {
        const blue = Accents[5];
        cube(t, [0, 2.3, 0], [2.6, 0.1, 1.2], blue);
        cube(t, [-1.2, 1.15, 0.5], [0.08, 2.3, 0.08], C.Metal); cube(t, [1.2, 1.15, 0.5], [0.08, 2.3, 0.08], C.Metal);
        cube(t, [0, 1.3, 0.52], [2.4, 1.6, 0.05], hex('#CFE8F2'));
        cube(t, [0, 0.45, 0.25], [1.8, 0.07, 0.4], C.Wood);
        cube(t, [-0.75, 0.21, 0.25], [0.07, 0.42, 0.36], C.Metal); cube(t, [0.75, 0.21, 0.25], [0.07, 0.42, 0.36], C.Metal);
        cylinder(t, [1.65, 1.3, -0.3], 0.07, 2.6, C.Metal, 6);
        cube(t, [1.65, 2.4, -0.3], [0.46, 0.46, 0.05], hex('#3B82C4')); cube(t, [1.65, 2.4, -0.33], [0.26, 0.16, 0.02], C.White);
        break;
      }
      case 'bush': {
        const k = 0.85 + h * 0.3;
        sphere(t, [0, 0.3, 0], [0.95 * k, 0.62 * k, 0.95 * k], Greens[Math.floor(h2 * 4) % 4]);
        sphere(t, [0.3, 0.25, 0.2], [0.6, 0.5, 0.6], Greens[(Math.floor(h2 * 4) + 1) % 4]);
        break;
      }
      case 'car': {
        const body = CarColors[Math.floor(h * CarColors.length) % CarColors.length];
        cube(t, [0, 0.52, 0], [1.7, 0.5, 3.9], body); cube(t, [0, 1.0, -0.15], [1.5, 0.46, 2.0], C.Glass);
        cube(t, [0, 1.26, -0.15], [1.54, 0.07, 2.04], body);
        for (let sx = -1; sx <= 1; sx += 2) for (let sz = -1; sz <= 1; sz += 2)
          euler(cylinder(t, [sx * 0.82, 0.32, sz * 1.22], 0.64, 0.26, hex('#2E3033'), 10), 0, 0, 90);
        cube(t, [-0.55, 0.58, 1.96], [0.3, 0.14, 0.04], hex('#FFE9A8')); cube(t, [0.55, 0.58, 1.96], [0.3, 0.14, 0.04], hex('#FFE9A8'));
        break;
      }
      case 'flower': {
        const petals = [Accents[7], Accents[2], Accents[0], C.White, Accents[6]];
        noShadow(cylinder(t, [0, 0.05, 0], 1.0, 0.1, Greens[0], 8));
        for (let k = 0; k < 5; k++) {
          const a = k * 1.2566 + h * 6.28, r = 0.16 + hash(p.x + k, p.z, 9) * 0.2;
          sphere(t, [Math.cos(a) * r, 0.17, Math.sin(a) * r], [0.15, 0.13, 0.15], petals[(k + Math.floor(h2 * 5)) % 5]);
        }
        break;
      }
      default:
        cube(t, [0, 0.3, 0], [0.6, 0.6, 0.6], hex('#C9B79C'));
    }
  }

  // ------------------------------------------------------------------ bonecos (CharacterModel.cs)
  const Skin = ['#F6D7BD', '#EBC19C', '#D3A074', '#A9744F', '#7A5038'].map(hex);
  const Hair = ['#2B2320', '#5A3A22', '#A5682A', '#E2C16B', '#8A3B2E'].map(hex);
  const Shirt = Accents;
  const Pants = ['#3F4E6B', '#6B7280', '#7A5C43', '#2F3A3D'].map(hex);
  const GreyHair = hex('#C9C9C9'), Dark = hex('#2A2A2E'), Shoe = hex('#3A3A40');
  const blobTexture = (() => {
    const cv = document.createElement('canvas'); cv.width = cv.height = 64;
    const ctx = cv.getContext('2d'), g = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
    g.addColorStop(0, 'rgba(0,0,0,1)'); g.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = g; ctx.fillRect(0, 0, 64, 64);
    return new THREE.CanvasTexture(cv);
  })();

  // look: {skin, hair, hairStyle, shirt, pants}; female: bool; age em anos; yaw em graus (180 = de frente para a câmera);
  // mood 0..1; stride -1..1 congela um instante do ciclo de caminhada.
  function character(x, z, look, female, age, yaw, mood, stride) {
    const root = empty(U, [x, 0, z]);
    const skin = Skin[look.skin % 5], hairBase = Hair[look.hair % 5], shirt = Shirt[look.shirt % 8], pants = Pants[look.pants % 4];
    const t = invLerp(6, 18, age), elder = invLerp(58, 72, age);
    const bodyScale = lerp(0.55, 1, t) * lerp(1, 0.95, elder);
    const hair = mix(hairBase, GreyHair, Math.round(elder * 4) / 4);
    const parts = [];
    const c = (parent, p, s, color) => { const o = cube(parent, p, s, color); parts.push(o); return o; };
    const s = (parent, p, sz, color) => { const o = sphere(parent, p, sz, color); parts.push(o); return o; };

    const blob = new THREE.Mesh(new THREE.CircleGeometry(0.5, 20), new THREE.MeshBasicMaterial({ map: blobTexture, transparent: true, opacity: 0.28, depthWrite: false }));
    blob.rotation.x = -Math.PI / 2; blob.position.set(0, 0.09, 0); blob.scale.set(0.95 * bodyScale, 0.95 * bodyScale, 1);
    root.add(blob);

    const visual = empty(root, [0, 0.05, 0]);
    visual.scale.setScalar(bodyScale);
    euler(visual, 0, yaw, 0);
    const swing = stride || 0;
    const legL = empty(visual, [-0.13, 0.62, 0]), legR = empty(visual, [0.13, 0.62, 0]);
    euler(legL, swing * 34, 0, 0); euler(legR, -swing * 34, 0, 0);
    [legL, legR].forEach((leg) => { c(leg, [0, -0.27, 0], [0.2, 0.54, 0.22], pants); c(leg, [0, -0.575, 0.04], [0.22, 0.09, 0.3], Shoe); });

    const upper = empty(visual, [0, 0.6, 0]);
    euler(upper, lerp(0, 11, elder), 0, 0);
    c(upper, [0, 0.31, 0], [0.5, 0.62, 0.3], shirt);
    if (female) c(upper, [0, 0.04, 0], [0.56, 0.16, 0.36], shade(shirt, 0.86));
    const armL = empty(upper, [-0.32, 0.56, 0]), armR = empty(upper, [0.32, 0.56, 0]);
    euler(armL, -swing * 28, 0, 3); euler(armR, swing * 28, 0, -3);
    [armL, armR].forEach((arm) => { c(arm, [0, -0.1, 0], [0.15, 0.22, 0.17], shirt); c(arm, [0, -0.36, 0], [0.13, 0.32, 0.15], skin); });

    const head = empty(upper, [0, 0.92, 0]);
    head.scale.setScalar(lerp(1.28, 1, t));
    s(head, [0, 0, 0], [0.64, 0.62, 0.62], skin);
    const hm = clamp01(mood === undefined ? 0.6 : mood);
    const eye = hm > 0.8 ? 0.07 : hm < 0.25 ? 0.075 : 0.095;
    s(head, [-0.13, 0.03, 0.275], [0.075, eye, 0.05], Dark); s(head, [0.13, 0.03, 0.275], [0.075, eye, 0.05], Dark);
    const angle = lerp(-24, 24, hm), lift = Math.abs(angle) * 0.0009 * (angle >= 0 ? 1 : -1);
    euler(c(head, [-0.045, -0.13 + lift, 0.285], [0.1, 0.028, 0.03], Dark), 0, 0, -angle);
    euler(c(head, [0.045, -0.13 + lift, 0.285], [0.1, 0.028, 0.03], Dark), 0, 0, angle);
    s(head, [-0.21, -0.08, 0.21], [0.1, 0.07, 0.06], hex('#F3A9A0')); s(head, [0.21, -0.08, 0.21], [0.1, 0.07, 0.06], hex('#F3A9A0'));

    const style = look.hairStyle % 3;
    s(head, [0, 0.09, -0.03], [0.69, 0.52, 0.67], hair);
    c(head, [0, 0.22, 0.2], [0.5, 0.12, 0.2], hair);
    if (style === 1 || (female && style === 0)) {
      const len = style === 1 ? 0.5 : 0.34;
      c(head, [0, -0.02 - len * 0.3, -0.24], [0.58, len, 0.2], hair);
      if (style === 1) { c(head, [-0.3, -0.08, -0.04], [0.09, 0.36, 0.3], hair); c(head, [0.3, -0.08, -0.04], [0.09, 0.36, 0.3], hair); }
    } else if (style === 2) {
      if (female) s(head, [0, 0.36, -0.12], [0.28, 0.26, 0.28], hair);
      else c(head, [0, 0.36, 0.04], [0.3, 0.12, 0.36], hair);
    }
    parts.forEach((o) => { o.receiveShadow = false; });
    return root;
  }

  // ------------------------------------------------------------------ elenco da prévia
  function populate() {
    const L = (skin, hair, hairStyle, shirt, pants) => ({ skin, hair, hairStyle, shirt, pants });
    if (state.view === 'cast') {
      // Mesma pessoa em várias idades (linha da frente) e variações de aparência (linha de trás).
      const ages = [7, 11, 15, 22, 40, 62, 78];
      ages.forEach((a, i) => character(2 + i * 1.25, 2.0, L(1, 1, 0, 5, 0), false, a, 180, 0.6, 0));
      ages.forEach((a, i) => character(2 + i * 1.25, 3.6, L(2, 0, 1, 7, 2), true, a, 180, 0.6, 0));
      const moods = [0.05, 0.3, 0.5, 0.75, 1.0];
      moods.forEach((m, i) => character(2.6 + i * 1.25, 5.2, L(i % 5, (i + 2) % 5, i % 3, (i * 3 + 1) % 8, i % 4), i % 2 === 0, 28, 180, m, i === 2 ? 0.8 : 0));
      return;
    }
    const inHome = state.inside === 'home_player';
    // Jogador (7 anos) e os pais.
    if (inHome) {
      character(5.6, 13.4, L(1, 1, 0, 5, 0), false, 7, 150, 0.7, 0);
      character(7.3, 14.3, L(1, 1, 1, 7, 2), true, 34, 215, 0.7, 0);
      character(4.3, 15.6, L(2, 0, 0, 3, 1), false, 37, 140, 0.6, 0);
    } else {
      character(WORLD.spawnX, WORLD.spawnZ, L(1, 1, 0, 5, 0), false, 7, 180, 0.7, 0);
      character(6.9, 9.9, L(1, 1, 1, 7, 2), true, 34, 200, 0.7, 0);
      character(9.4, 8.4, L(2, 0, 0, 3, 1), false, 37, 90, 0.6, 0.8);
    }
    // Vizinhos espalhados por calçadas, praça e comércio.
    const spots = [
      [14.6, 9.6, 46, false, 270, 0.6], [21.2, 10.4, 29, true, 160, 0.6], [27.5, 9.2, 68, false, 200, 0.5],
      [37.2, 13.4, 9, true, 60, 1.0], [38.4, 14.6, 10, false, 250, 0.9], [36.2, 15.2, 8, true, 120, 0.9],
      [43.4, 12.3, 71, true, 180, 0.5], [41.8, 17.3, 24, false, 20, 0.6], [45.6, 15.4, 31, true, 240, 0.7],
      [34.6, 20.6, 52, false, 90, 0.4], [47.6, 11.6, 19, false, 80, 0.6], [47.9, 17.2, 26, true, 100, 0.6],
      [11.2, 27.4, 12, true, 0, 0.7], [12.4, 27.9, 13, false, 330, 0.7], [9.6, 28.3, 41, true, 30, 0.5],
      [41.5, 28.1, 36, false, 10, 0.5], [44.3, 27.2, 58, true, 190, 0.6], [51.2, 26.6, 22, false, 180, 0.4],
      [30.5, 21.5, 33, true, 270, 0.6], [22.6, 28.4, 27, false, 180, 0.6],
    ];
    spots.forEach((p, i) => {
      const look = L(Math.floor(hash(p[0], p[1], 21) * 5), Math.floor(hash(p[0], p[1], 22) * 5), Math.floor(hash(p[0], p[1], 23) * 3),
        Math.floor(hash(p[0], p[1], 24) * 8), Math.floor(hash(p[0], p[1], 25) * 4));
      character(p[0], p[1], look, p[3], p[2], p[4], p[5], i % 3 === 0 ? 0.8 : 0);
    });
  }

  // ------------------------------------------------------------------ luz (IsoCameraRig + GameController.ApplyDaylight)
  const day = clamp01(invLerp(5, 8, state.hour)) * clamp01(invLerp(20.5, 17.5, state.hour));
  // Valores do jogo por padrão; ?sun= e ?amb= permitem testar outros sem recompilar nada.
  const SUN_DAY = num('sun', 1.15), SUN_NIGHT = 0.32, AMB = num('amb', 1);
  const sunColor = mix([0.62, 0.70, 1], [1, 0.96, 0.88], day);
  const tint = mix([0.40, 0.46, 0.68], [1, 1, 1], day);
  const mul = (a, b) => [a[0] * b[0], a[1] * b[1], a[2] * b[2]];
  // three divide a luz difusa por π; o Unity não. Multiplicar por π iguala a exposição.
  const sun = new THREE.DirectionalLight(col(sunColor), lerp(SUN_NIGHT, SUN_DAY, day) * Math.PI);
  const hemi = new THREE.HemisphereLight(col(mul([0.80, 0.86, 0.95], tint)), col(mul([0.56, 0.53, 0.48], tint)), Math.PI * AMB);
  scene.add(hemi); scene.add(sun); scene.add(sun.target);
  scene.background = col(mix([0.10, 0.13, 0.22], [0.74, 0.87, 0.93], day));
  // Direção em que a luz viaja no Unity: Euler(52, 22, 0) * forward.
  const sunDir = [Math.sin(rad(22)) * Math.cos(rad(52)), -Math.sin(rad(52)), Math.cos(rad(22)) * Math.cos(rad(52))];
  sun.castShadow = true;
  sun.shadow.mapSize.set(4096, 4096);
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.03;
  if ('intensity' in sun.shadow) sun.shadow.intensity = 0.5;   // shadowStrength 0.5

  // ------------------------------------------------------------------ câmera
  const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 400);
  const fwd = [Math.sin(rad(45)) * Math.cos(rad(50)), -Math.sin(rad(50)), Math.cos(rad(45)) * Math.cos(rad(50))];   // Euler(50,45,0)
  function placeCamera() {
    const el = renderer.domElement, aspect = el.clientWidth / Math.max(1, el.clientHeight);
    const size = state.inside ? Math.min(state.zoom, 6) : state.zoom;   // indoorZoom = 6
    camera.top = size; camera.bottom = -size; camera.left = -size * aspect; camera.right = size * aspect;
    const f = new THREE.Vector3(state.fx, 0, -state.fz);
    const dist = state.view === 'wide' ? 120 : 30;   // CameraDistance = 30
    camera.position.set(f.x - fwd[0] * dist, -fwd[1] * dist, f.z + fwd[2] * dist);
    camera.lookAt(f); camera.updateProjectionMatrix();
    const r = Math.max(size * Math.max(1, aspect) * 1.9, 14);
    sun.target.position.copy(f);
    sun.position.set(f.x - sunDir[0] * 80, -sunDir[1] * 80, f.z + sunDir[2] * 80);
    const sc = sun.shadow.camera;
    sc.left = -r; sc.right = r; sc.top = r; sc.bottom = -r; sc.near = 1; sc.far = 220; sc.updateProjectionMatrix();
  }

  // ------------------------------------------------------------------ montagem
  if (state.view === 'cast') {
    noShadow(cube(U, [6, -0.25, 4], [40, 0.5, 40], C.Sidewalk));
    state.fx = num('fx', 5.75); state.fz = num('fz', 3.6); state.zoom = num('zoom', 3.4);
  } else {
    buildGround(); buildZones();
    WORLD.buildings.forEach(buildBuilding);
    WORLD.props.forEach(buildProp);
  }
  populate();

  const stage = document.getElementById('stage');
  stage.appendChild(renderer.domElement);
  function resize() {
    renderer.setPixelRatio(window.devicePixelRatio || 1);
    renderer.setSize(stage.clientWidth, stage.clientHeight, false);
    renderer.domElement.style.width = '100%'; renderer.domElement.style.height = '100%';
    placeCamera(); draw();
  }
  function draw() { renderer.render(scene, camera); }

  // Arrastar move o foco no chão; a roda do mouse (ou pinça) muda o zoom, nos limites do jogo (4,5 a 16).
  let drag = null;
  const el = renderer.domElement;
  el.addEventListener('pointerdown', (e) => { drag = { x: e.clientX, y: e.clientY }; el.setPointerCapture(e.pointerId); });
  el.addEventListener('pointerup', () => { drag = null; });
  el.addEventListener('pointermove', (e) => {
    if (!drag) return;
    const k = (2 * camera.top) / el.clientHeight, dx = (e.clientX - drag.x) * k, dy = (e.clientY - drag.y) * k;
    drag = { x: e.clientX, y: e.clientY };
    const s = Math.SQRT1_2, up = dy / Math.sin(rad(50));
    state.fx += -dx * s + up * s; state.fz += dx * s + up * s;
    placeCamera(); draw();
  });
  el.addEventListener('wheel', (e) => {
    e.preventDefault();
    const max = state.view === 'wide' ? 60 : 16;
    state.zoom = Math.min(max, Math.max(state.view === 'cast' ? 1.5 : 4.5, state.zoom * (e.deltaY > 0 ? 1.1 : 0.9)));
    placeCamera(); draw();
  }, { passive: false });
  window.addEventListener('resize', resize);

  document.body.classList.toggle('no-hud', !state.hud || state.view !== 'phone');
  document.body.classList.add('view-' + state.view);
  const hh = Math.floor(state.hour), mm = Math.round((state.hour - hh) * 60);
  const dateEl = document.getElementById('hud-date');
  if (dateEl) dateEl.textContent = '1 Fev 2026  ·  ' + String(hh).padStart(2, '0') + ':' + String(mm).padStart(2, '0');
  resize();
  window.__ready = true;
})();
