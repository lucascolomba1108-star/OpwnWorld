"""Generate a searchable offline atlas and a building inventory from the shipped maps."""
import csv
import json
import math
from pathlib import Path
import sys

root = Path(__file__).resolve().parents[2] / "Assets/OpwnWorld/Resources/Content"
out = Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)
catalog = json.loads((root/"places.json").read_text())
places = {p["id"]:p for p in catalog["places"]}
types = {t["id"]:t["name"] for t in catalog["types"]}
cities = json.loads((root/"world.json").read_text())["districts"]
groups = ["Térreo com laje", "Laje com vários andares", "Outras coberturas", "Arena aberta"]
rows, maps = [], []
for city in cities:
    sectors = {s["id"]:s["name"] for s in city["sectors"]}
    def rect(g):
        return [g[k] for k in ("x","z","w","d")]
    maps.append(dict(name=city["name"], w=city["width"], h=city["depth"],
                     borders=[[s["name"],*rect(s)] for s in city["sectors"]],
                     zones=[[g["kind"],*rect(g)] for g in city["zones"] if g["kind"] in
                            ("road","track","water","pool","sea","shallows","lawn","sand","plaza","court","crop","pasture")],
                     homes=[rect(b) for b in city["buildings"] if places[b["placeId"]]["type"]=="home"],
                     stops=[[q["x"],q["z"]] for q in city["props"] if q["type"]=="busstop"]))
    for b in city["buildings"]+city["areas"]:
        place = places[b["placeId"]]
        kind = place["type"]
        if kind=="home" or ("roofType" not in b and kind!="stadium"):
            continue
        x,z,w,h = rect(b)
        floors = b.get("floors", 1)
        group = 3 if kind=="stadium" else 2 if b["roofType"]!="flat" else int(floors>1)
        distance = min(math.hypot(x+w/2-u,z+h/2-v) for u,v in maps[-1]["stops"])
        rows.append([place["name"],types[kind],city["name"],sectors[place["district"]],w*h,
                     w,h,x,z,groups[group],floors if group!=3 else "",round(distance),
                     place["id"],b.get("style") or "padrão",b.get("roofType","aberta")])
rows.sort(key=lambda r:(groups.index(r[9]),-r[4],r[0]))
headers = ["Nome","Uso","Cidade","Bairro","Área (m²)","Largura (m)","Profundidade (m)","X","Z","Grupo","Pisos base","Parada (m)","ID","Estilo","Cobertura"]
with (out/"Edificios.csv").open("w", encoding="utf-8-sig", newline="") as f:
    writer=csv.writer(f,delimiter=";")
    writer.writerow(headers)
    writer.writerows(rows)
data=json.dumps([maps,rows,groups],ensure_ascii=False,separators=(",",":")).replace("<","\\u003c")
(out/"Atlas.html").write_text(Path(__file__).with_name("atlas.html").read_text().replace("/*DATA*/",data))
