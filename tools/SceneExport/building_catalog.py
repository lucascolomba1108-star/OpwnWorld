"""python tools/SceneExport/building_catalog.py scene/ screenshots/ Catalogo.html

Export BUILDINGS=1 for each QUALITY. Capture each sheet as <sheet>.jpg
at 1440x1200, zoom 25, yaw 0, fy 2, pitch 38 with HUD hidden.
"""
import base64
import csv
import json
from pathlib import Path
import sys

scene, images, dest = map(Path, sys.argv[1:])
db = json.loads((Path(__file__).resolve().parents[2] /
                 "Assets/OpwnWorld/Resources/Content/places.json").read_text(encoding="utf8"))
places = {p["id"]: p for p in db["places"]}
types = {t["id"]: t["name"] for t in db["types"]}
rows, css = [], []
for tier in ("High", "Medium", "Low"):
    with (scene / f"buildings_{tier}.csv").open(encoding="utf-8-sig") as file:
        entries = list(csv.DictReader(file, delimiter=";"))
    for sheet in sorted({r["sheet"] for r in entries}):
        jpg = (images / (sheet + ".jpg")).read_bytes()
        data = base64.b64encode(jpg).decode()
        css.append(f'.{sheet}{{background-image:url(data:image/jpeg;base64,{data})}}')
    for row in entries:
        row["sheet"] = row["sheet"].replace(tier, "@")
        p = places.get(row["id"], {})
        row.update(name=p.get("name", row["id"]), use=types.get(p.get("type"), "Outro"))
    if rows and entries != rows:
        raise ValueError(f"Building layout changed at {tier}")
    rows = entries

html = """<!doctype html><html lang=pt-BR><meta charset=utf-8>
<meta name=viewport content="width=device-width, initial-scale=1">
<title>OpwnWorld • Arquitetura</title><style>
body{background:#f5f4eb;color:#173b34;font:16px system-ui;margin:4%}
h1{font:clamp(32px,5vw,60px) Georgia;margin:10px 0}
header,nav{display:flex;gap:8px;flex-wrap:wrap;align-items:center}
input,select,button{border:1px solid #b5c4b6;border-radius:6px;padding:10px;font:inherit;color:inherit;max-width:100%}
button{background:#164337;color:white}button:disabled{opacity:.4}
nav{margin:20px 0}output{margin-right:auto}
main{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,195px),240px));gap:16px}
article{background:white;border-radius:8px;overflow:hidden}
section{aspect-ratio:1;background-size:600% 500%}
p{margin:12px}small{display:block;color:#52645e;overflow-wrap:anywhere}
@images</style>
<b>OPWNWORLD &nbsp; / &nbsp; ESTUDO DE FACHADAS</b><h1>Arquitetura da cidade</h1>
<p>Escalas individuais para comparar formas e acabamentos. Coordenadas X e Z no mapa.</p>
<header><input type=search placeholder="Buscar nome, uso ou código" aria-label="Buscar">
<select id=zone aria-label="Mapa"><option value="">Todos os mapas</option></select>
<select id=tier aria-label="Qualidade"><option value=High>Alta</option><option value=Medium>Média</option><option value=Low>Baixa</option></select></header>
<nav><output></output><button id=prev>Anterior</button><button id=next>Próxima</button></nav>
<main></main><script>
const data=@rows, get=s=>document.querySelector(s), zone=get('#zone'), quality=get('#tier');
for(const d of new Set(data.map(r=>r.district)))zone.add(new Option(d,d));
const key=s=>s.normalize('NFD').replace(/[\\u0300-\\u036f]/g,'').toLowerCase();
let page=0;
function draw(){
 const q=key(get('input').value.trim());
 const list=data.filter(r=>(!zone.value||zone.value===r.district)&&key([r.name,r.id,r.use].join(' ')).includes(q));
 const start=page*30;
 get('output').textContent=list.length? (start+1)+'–'+Math.min(start+30,list.length)+' de '+list.length:'Sem resultados';
 get('#prev').disabled=!page;
 get('#next').disabled=start+30>=list.length;
 get('main').replaceChildren();
 for(const r of list.slice(start,start+30)){
  const card=document.createElement('article');
  card.innerHTML='<section></section><p><b></b><small></small><small></small></p>';
  const img=card.firstChild;
  img.className=r.sheet.replace('@',quality.value);
  img.style.backgroundPosition=((r.column-1)*20)+'% '+((r.row-1)*25)+'%';
  card.querySelector('b').textContent=r.name;
  card.querySelector('small').textContent=r.use+' · '+r.x+', '+r.z+' · '+r.floors+' pav.';
  card.querySelector('small:last-child').textContent=r.district+' / '+r.id;
  get('main').append(card);
 }
}
get('#prev').onclick=()=>{page--;draw()};
get('#next').onclick=()=>{page++;draw()};
get('input').oninput=zone.onchange=()=>{page=0;draw()};
quality.onchange=draw;
draw();
</script></html>"""
dest.write_text(html.replace("@images", "".join(css)).replace(
    "@rows", json.dumps(rows, ensure_ascii=False).replace("<", "\\u003c")), encoding="utf8")
print(len(rows), "buildings,", len(css), "sheets")
