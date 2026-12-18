#!/usr/bin/env python3
"""The four districts. Usage: districts.py world.json places.json"""
import json, sys
sys.argv += []
from world_gen import *

LOG = []

def cell_free(dist, x, z):
    for b in dist.buildings:
        if b["x"] - 1 <= x < b["x"] + b["w"] + 1 and b["z"] - 1 <= z < b["z"] + b["d"] + 1: return False
    for a in dist.areas:
        if a["x"] <= x < a["x"] + a["w"] and a["z"] <= z < a["z"] + a["d"]: return False
    for p in dist.props:
        if abs(p["x"] - (x + 0.5)) < 1.2 and abs(p["z"] - (z + 0.5)) < 1.2: return False
    return True

def zone_at(dist, x, z):
    k = None
    for zz in dist.ground:
        if zz["x"] <= x < zz["x"] + zz["w"] and zz["z"] <= z < zz["z"] + zz["d"]: k = None if zz["kind"] == "none" else zz["kind"]
    if (x, z) in dist.walks: k = "sidewalk"
    for r in dist.roads + dist.cross:
        if r["x"] <= x < r["x"] + r["w"] and r["z"] <= z < r["z"] + r["d"]: k = r["kind"]
    return k

def trees(dist, x0, z0, x1, z1, step=4, kinds=("tree",), chance=0.75, seed=1):
    """Trees (and bushes) scattered on grass inside a rectangle, away from buildings, paths and other props."""
    for z in range(z0, z1, step):
        for x in range(x0, x1, step):
            h = h01(x, z, seed)
            if h > chance: continue
            px = x + int(h01(x, z, seed + 1) * (step - 1))
            pz = z + int(h01(x, z, seed + 2) * (step - 1))
            if not (0 <= px < dist.w and 0 <= pz < dist.d): continue
            if zone_at(dist, px, pz) not in (None, "yard", "lawn", "dirt"): continue
            if not cell_free(dist, px, pz): continue
            kind = kinds[int(h01(px, pz, seed + 3) * len(kinds)) % len(kinds)]
            dist.prop(kind, px + 0.5, pz + 0.5, rot=0, solid=kind not in ("flower",))

def lamps(dist, z, x0, x1, step=12, vertical=False):
    for t in range(x0, x1, step):
        x, zz = (z, t) if vertical else (t, z)
        if zone_at(dist, x, zz) == "sidewalk" and cell_free(dist, x, zz):
            dist.prop("lamp", x + 0.5, zz + 0.5, solid=False)

def home(dist, pid, x, z, w, d, tier, family=False, player_bed=False, kids=False, door="S", off=None, **kw):
    b = dist.building(pid, x, z, w, d, door=door, off=off, **kw)
    rooms = home_rooms(b, tier, family, player_bed, kids, seed=x * 7 + z)
    if rooms: b["objects"], b["walls"] = rooms
    else: b["objects"] = furnish(b, home_set(tier, family, player_bed, kids), seed=x * 7 + z, log=LOG)
    return b

def shop(dist, pid, x, z, w, d, door="S", off=None, dw=1, extra=None, **kw):
    b = dist.building(pid, x, z, w, d, door=door, off=off, dw=dw, **kw)
    t = places[pid]["type"]
    objs = template(t, w, d, pid) + (extra or [])
    b["objects"] = furnish(b, objs, seed=x * 7 + z, log=LOG)
    return b

def classroom(dist, pid, x, z, w, d, **kw):
    b = dist.building(pid, x, z, w, d, **kw)
    extra = [O("board", 0.5, 1.0, 3, work=True, id=pid + "_quadro"), O("teacher_desk", 0.75, 0.82, 1, work=True, id=pid + "_mesa"),
             O("bookshelf", 0.0, 1.0, 3), O("bookshelf", 1.0, 1.0, 3), O("trash_bin", 1.0, 0.0, 3), O("plant", 0.0, 0.0, 3)]
    b["objects"] = rows_layout(b, "desk", front_gap=2, back_gap=3, extra=extra)
    return b

def cinema(dist, pid, x, z, w, d, **kw):
    b = dist.building(pid, x, z, w, d, **kw)
    t = places[pid]["type"]
    b["objects"] = rows_layout(b, "cinema_seat", front_gap=3, back_gap=3, aisle_every=4, extra=template(t, w, d, pid))
    return b

def bus_stop(dist, pid, x, z, rot=180):
    """A 3x2 bus stop area on a sidewalk with the shelter prop."""
    dist.area(pid, x, z, 3, 2)
    dist.prop("busstop", x + 1.5, z + 1.5, rot=rot, id="busstop_" + pid, placeId=pid)

# ================================================================== Riverside (pobre)
def riverside():
    D = District("pobre", "Riverside", 106, 90, "bus_stop")
    # grounds
    D.zone("yard", 1, 9, 24, 11)
    D.zone("yard", 1, 28, 24, 16)
    D.zone("yard", 33, 28, 23, 16)
    D.zone("plaza", 33, 9, 15, 11)
    D.zone("yard", 49, 9, 7, 11)
    D.zone("parking", 35, 28, 16, 2)
    D.zone("yard", 64, 9, 42, 11)
    D.zone("yard", 64, 28, 42, 16)
    D.zone("yard", 0, 52, 25, 12)
    D.zone("yard", 33, 52, 23, 12)
    D.zone("yard", 64, 52, 42, 12)
    for (x, z, w, d) in ((7, 9, 1, 2), (19, 9, 1, 2), (21, 28, 1, 2), (10, 28, 2, 2), (68, 9, 1, 1), (77, 9, 1, 1), (86, 9, 1, 1),
                         (95, 9, 1, 1), (102, 9, 1, 1), (4, 52, 1, 1), (13, 52, 1, 1), (94, 52, 1, 1), (40, 52, 1, 1), (70, 52, 1, 1), (82, 52, 1, 1)):
        D.zone("dirt", x, z, w, d)
    # streets
    D.hstreet(3, 0, 106, walk_s=1)
    D.hstreet(22, 0, 106)
    D.hstreet(46, 0, 106)
    D.hstreet(66, 0, 106)
    D.vstreet(27, 3, 90)
    D.vstreet(58, 3, 90)
    for (x, z) in ((27, 3), (27, 22), (27, 46), (58, 3), (58, 22), (58, 46), (27, 66), (58, 66)): D.crossing(x, z)
    D.zebra(12, 66, 2, 4); D.zebra(44, 66, 2, 4); D.zebra(86, 66, 2, 4)
    D.zebra(10, 22, 2, 4); D.zebra(42, 22, 2, 4); D.zebra(80, 22, 2, 4); D.zebra(14, 46, 2, 4); D.zebra(84, 46, 2, 4)

    warm = dict(roofType="gable", height=2.8, trim="#FFF6E8")
    home(D, "home_player", 1, 11, 13, 9, 0, family=True, player_bed=True, kids=True, off=6, wall="#F2D9B8", roof="#C96A4A", floor="#D8B894", **warm)
    home(D, "home_2", 16, 11, 8, 9, 0, family=True, off=3, wall="#BFD8E6", roof="#5E7F99", floor="#D9C7A8", **warm)
    home(D, "kitnet", 19, 30, 6, 11, 0, player_bed=True, off=2, wall="#D8E6C3", roof="#6E8F5E", floor="#D6CDB5", roofType="flat", height=2.8, sign="Estúdio")
    classroom(D, "school_public", 4, 30, 14, 11, door="S", off=6, dw=2, height=3.6, wall="#FCE7A2", roof="#E08E45", floor="#E6D9B8", sign="Escola")
    shop(D, "supermarket", 35, 30, 16, 10, off=7, dw=2, height=3.8, wall="#F7F3EA", roof="#3FA7A0", floor="#E4E7E2", trim="#3FA7A0", sign="FreshWay")
    shop(D, "lanchonete", 49, 9, 7, 5, door="W", off=2, wall="#FFD1A6", roof="#D9534F", floor="#E8D2B8", sign="Lanchonete")
    shop(D, "bazar", 49, 15, 7, 5, door="W", off=2, wall="#E3D0F2", roof="#8667A8", floor="#D9CDE3", sign="Bazar")
    D.area("plaza", 33, 9, 15, 11)
    bus_stop(D, "bus_stop", 50, 26)
    # east: small local commerce
    shop(D, "padaria_rv", 65, 10, 8, 7, wall="#F6E2C0", roof="#B5743E", floor="#E5D2B5", sign="Padaria")
    shop(D, "farmacia_rv", 74, 10, 7, 7, wall="#E3F2E6", roof="#3E9C6A", floor="#E2E8E3", sign="Farmácia")
    shop(D, "bar_rv", 82, 10, 9, 8, wall="#E7C9A9", roof="#7A4A2E", floor="#C9A985", sign="Bar")
    shop(D, "barbearia_rv", 92, 10, 6, 6, wall="#DDE6F0", roof="#3B5B8C", floor="#D8D8D8", sign="Barbearia")
    shop(D, "lavanderia_rv", 99, 10, 6, 7, wall="#D7ECF5", roof="#4A9CC2", floor="#E1E9EC", sign="Lavanderia")
    shop(D, "academia_rv", 65, 29, 11, 9, wall="#E8E2D6", roof="#555B66", floor="#9AA3AE", sign="Academia")
    shop(D, "hortifruti_rv", 77, 29, 7, 7, wall="#E9F3D6", roof="#6E9E3A", floor="#E0DCCB", sign="Hortifrúti")
    shop(D, "acougue_rv", 85, 29, 7, 7, wall="#F5DCDC", roof="#A33B3B", floor="#E8E4E1", sign="Açougue")
    shop(D, "oficina", 93, 29, 11, 9, dw=2, wall="#D9D4C7", roof="#4B5563", floor="#A7A9AC", sign="Oficina")
    # south row
    home(D, "home_3", 1, 53, 8, 9, 0, family=True, off=3, wall="#F4C9C4", roof="#A05A5A", floor="#DCC3A1", **warm)
    home(D, "casa_rv_4", 10, 53, 8, 9, 0, player_bed=True, off=3, wall="#F1E3A6", roof="#B36B3C", floor="#D9C29C", **warm)
    home(D, "casa_rv_5", 90, 53, 9, 9, 0, family=True, off=3, wall="#CFE5CF", roof="#5D8A5D", floor="#D6C6A6", **warm)
    shop(D, "centro_comunitario", 34, 53, 12, 10, dw=2, height=3.4, wall="#F3E7D3", roof="#C0763B", floor="#D9C7A9", sign="Centro Comunitário")
    D.area("quadra_rv", 47, 52, 9, 12)
    D.zone("court", 48, 53, 7, 10)
    shop(D, "posto_saude", 65, 53, 11, 9, dw=2, height=3.2, wall="#F2F8F6", roof="#4FA79A", floor="#E1EBE8", sign="Posto de Saúde")
    shop(D, "creche", 77, 53, 11, 9, wall="#FDE8D0", roof="#F29E4C", floor="#EBDCC4", sign="Creche")
    D.spawn = (7.5, 10.5)

    # props: plaza (kept from the original layout), bus stop, streets and yards
    D.prop("fountain", 40.5, 14.5, id="fountain", placeId="plaza")
    D.prop("playground", 36.5, 16.5, id="playground", placeId="plaza")
    for i, (x, z, r) in enumerate(((38.5, 11.5, 0), (43.5, 11.5, 0), (44.5, 17.5, 180), (40.5, 18.5, 180), (34.5, 12.5, 90))):
        D.prop("bench", x, z, rot=r, id="bench_%d" % (i + 1), placeId="plaza")
    for (x, z) in ((36.5, 13.5), (44.5, 13.5), (40.5, 10.5)): D.prop("lamp", x, z, solid=False)
    for (x, z, r) in ((37.5, 28.5, 90), (47.5, 28.5, 90), (18.5, 6.5, 0), (45.5, 3.5, 0), (16.5, 25.5, 0), (70.5, 6.5, 0), (90.5, 23.5, 180), (40.5, 49.5, 0)):
        D.prop("car", x, z, rot=r)
    D.prop("hoop", 51.5, 53.5, rot=0, id="hoop_rv_1", placeId="quadra_rv")
    D.prop("hoop", 51.5, 62.5, rot=180, id="hoop_rv_2", placeId="quadra_rv")
    D.prop("bench", 47.5, 58.5, rot=90, id="bench_quadra_rv", placeId="quadra_rv")
    D.prop("litter_bin", 55.5, 52.5)
    for z in (8, 20, 27, 50):
        lamps(D, z, 2, 106, step=14)
    for (x, z, w, d) in ((22, 9, 3, 11), (1, 41, 24, 3), (100, 52, 6, 12), (19, 52, 6, 12), (64, 17, 42, 3), (64, 38, 42, 6), (1, 61, 24, 3), (33, 41, 23, 3), (52, 9, 3, 1)):
        trees(D, x, z, x + w, z + d, step=3, kinds=("tree", "bush", "tree", "flower"), seed=x + z)
    D.prop("picnic_table", 21.5, 57.5)
    D.prop("planter", 34.5, 52.5)

    # ---- south extension: more houses, the neighbourhood park and the football pitch
    D.zone("yard", 0, 72, 25, 18); D.zone("yard", 33, 72, 23, 18); D.zone("yard", 64, 72, 42, 18)
    for (x, z) in ((5, 72), (14, 72), (22, 72), (89, 72), (99, 72)): D.zone("dirt", x, z, 1, 1)
    home(D, "casa_rv_6", 1, 73, 8, 9, 0, family=True, off=3, wall="#F3E2A9", roof="#B5803C", floor="#D9C29C", **warm)
    home(D, "casa_rv_7", 10, 73, 8, 9, 0, player_bed=True, off=3, wall="#D9E8D2", roof="#4F7F5A", floor="#D6C6A6", **warm)
    home(D, "casa_rv_8", 19, 73, 6, 11, 0, off=2, wall="#EAD3C4", roof="#8C5A45", floor="#D8C4A4", roofType="flat", height=2.8)
    P2 = "parque_rv"
    D.area(P2, 33, 72, 23, 17)
    D.zone("lawn", 33, 72, 23, 17)
    D.zone("path", 33, 79, 23, 2)
    D.zone("path", 43, 72, 2, 17)
    D.zone("water", 47, 83, 7, 4)
    D.zone("plaza", 35, 82, 6, 5)
    D.prop("playground", 37.5, 75.5, id="playground_rv2", placeId=P2)
    for i, (x, z, r) in enumerate(((41.5, 78.5, 0), (48.5, 78.5, 0), (46.5, 82.5, 0), (42.5, 84.5, 90))):
        D.prop("bench", x, z, rot=r, id="bench_prv_%d" % i, placeId=P2)
    for i, (x, z) in enumerate(((48.5, 74.5), (52.5, 74.5))):
        D.prop("picnic_table", x, z, id="picnic_rv_%d" % i, placeId=P2)
    D.prop("sculpture", 38.0, 84.5, id="sculpture_rv", placeId=P2)
    D.prop("litter_bin", 45.5, 78.5)
    for (x, z) in ((42.5, 81.5), (36.5, 78.5), (53.5, 81.5)): D.prop("lamp", x, z, solid=False)
    for (x, z) in ((34.5, 73.5), (41.5, 73.5), (55.0, 77.5), (46.5, 76.5), (34.5, 88.0), (55.0, 88.0), (45.5, 87.5), (51.5, 81.5)):
        D.prop("tree", x, z)
    for (x, z) in ((39.5, 81.5), (46.0, 81.8), (50.5, 87.6), (35.5, 80.6)): D.prop("flower", x, z, solid=False)
    D.area("campo_rv", 64, 72, 22, 17)
    D.zone("court", 66, 74, 18, 13)
    D.prop("goal", 67.0, 80.5, rot=90, id="goal_rv_1", placeId="campo_rv")
    D.prop("goal", 83.0, 80.5, rot=270, id="goal_rv_2", placeId="campo_rv")
    D.prop("bench", 70.5, 88.0, rot=180, id="bench_campo_rv", placeId="campo_rv")
    D.prop("bench", 79.5, 88.0, rot=180)
    home(D, "casa_rv_9", 87, 73, 8, 9, 0, player_bed=True, off=3, wall="#F2D0C0", roof="#A3553F", floor="#DCC3A1", **warm)
    home(D, "casa_rv_10", 96, 73, 9, 9, 0, family=True, kids=True, off=3, wall="#C9DCEC", roof="#4E6E8E", floor="#D9C7A8", **warm)
    for (x, z, r) in ((20.5, 67.5, 0), (50.5, 68.5, 180), (92.5, 67.5, 0)): D.prop("car", x, z, rot=r)
    lamps(D, 71, 2, 106, step=14)
    for (x, z, w, d) in ((0, 83, 25, 7), (86, 83, 20, 7), (64, 72, 2, 18)):
        trees(D, x, z, x + w, z + d, step=3, kinds=("tree", "bush", "tree", "flower"), seed=x + z)
    return D

# ================================================================== Centro (comercial)
def centro():
    D = District("comercial", "Centro", 144, 104, "bus_stop_centro")
    D.zone("yard", 1, 14, 27, 16)
    D.zone("yard", 36, 14, 26, 16)
    D.zone("yard", 1, 38, 27, 10)
    D.zone("yard", 36, 38, 26, 10)
    D.zone("yard", 70, 14, 22, 16); D.zone("yard", 100, 14, 44, 16)
    D.zone("yard", 70, 38, 22, 10); D.zone("yard", 100, 38, 44, 10)
    D.zone("yard", 0, 56, 28, 22); D.zone("yard", 36, 56, 26, 22); D.zone("yard", 70, 56, 22, 22); D.zone("yard", 100, 56, 44, 22)
    D.zone("plaza", 2, 14, 18, 9)
    D.zone("parking", 38, 25, 22, 5)
    D.zone("parking", 118, 56, 16, 4)
    D.zone("plaza", 70, 31, 22, 1)
    # the avenue: 7 m wide with a planted median
    D.hstreet(4, 0, 144, walk_s=2, walk_n=3, width=7)
    for (x, w) in ((0, 12), (14, 14), (36, 14), (52, 14), (70, 22), (100, 44)):
        D.late.append({"kind": "yard", "x": x, "z": 7, "w": w, "d": 1})
    D.hstreet(32, 0, 144)
    D.hstreet(50, 0, 144)
    D.hstreet(80, 0, 144)
    D.vstreet(30, 4, 104)
    D.vstreet(64, 4, 104)
    D.vstreet(94, 4, 104)
    for x in (30, 64, 94):
        D.crossing(x, 4, d=7, sw=2, sn=3)
        D.crossing(x, 32)
        D.crossing(x, 50)
        D.crossing(x, 80)
    D.zebra(14, 80, 2, 4); D.zebra(48, 80, 2, 4); D.zebra(82, 80, 2, 4); D.zebra(120, 80, 2, 4)
    D.zebra(12, 4, 2, 7); D.zebra(50, 4, 2, 7); D.zebra(110, 4, 2, 7); D.zebra(10, 32, 2, 4); D.zebra(48, 32, 2, 4); D.zebra(120, 32, 2, 4); D.zebra(14, 50, 2, 4)
    # fix the north sidewalk of the avenue: 3 deep (z 11-14), the median rows are planted
    off = dict(roofType="flat")
    shop(D, "restaurante_centro", 20, 14, 8, 9, door="W", off=4, dw=2, height=3.2, wall="#FFF1C9", roof="#E2954A", floor="#EBD9BC", sign="Restaurante")
    shop(D, "escritorio_adv", 2, 23, 8, 7, off=3, dw=2, height=3.2, wall="#EFE6D6", roof="#8C7260", floor="#DCCDB6", sign="Advocacia", floors=3, style="office")
    shop(D, "imobiliaria", 11, 23, 7, 7, off=3, height=3.0, wall="#E4F1DA", roof="#7FAE6B", floor="#D9D2BC", sign="HomeKey")
    shop(D, "farmacia", 19, 24, 8, 6, door="W", off=2, height=3.0, wall="#E3F2E6", roof="#3E9C6A", floor="#E2E8E3", sign="Farmácia")
    shop(D, "banco", 37, 14, 9, 9, off=4, height=3.8, wall="#E7EEF5", roof="#4F7CAC", floor="#DDE3E8", sign="Banco", floors=4, style="office")
    shop(D, "loja_centro", 47, 14, 13, 10, off=5, dw=2, height=4.0, wall="#FBE6DA", roof="#E07A5F", floor="#EADFD3", sign="Magazine")
    classroom(D, "faculdade", 3, 38, 14, 9, off=6, dw=2, height=4.2, wall="#ECE0F4", roof="#7D6BAE", floor="#DDD6E4", sign="Universidade", floors=3, style="office")
    shop(D, "tech_company", 18, 38, 9, 8, off=4, height=3.6, wall="#DFF1F7", roof="#4FA3C7", floor="#D6E2E6", sign="Cloudnine", floors=6, style="office")
    shop(D, "hospital", 37, 38, 15, 9, off=6, dw=2, height=4.2, wall="#F5F9F8", roof="#6FBFB3", floor="#E1EBE8", sign="Hospital", floors=4, style="office")
    shop(D, "clinica_odonto", 53, 38, 7, 7, off=3, height=3.0, wall="#FDE4EC", roof="#E58FB1", floor="#E9DCDF", sign="Clínica")
    D.area("praca_centro", 2, 14, 18, 9)
    bus_stop(D, "bus_stop_centro", 9, 11, rot=0)
    # east blocks
    shop(D, "hotel", 70, 14, 12, 11, off=5, dw=2, height=3.8, wall="#F3EEE6", roof="#8A6E5A", floor="#D9CBB8", sign="Hotel Grand Meridian", floors=9, style="tower")
    shop(D, "coworking", 83, 14, 9, 9, off=4, height=3.4, wall="#E2E8EE", roof="#596B7C", floor="#CFD6DC", sign="Coworking Hive", floors=5, style="office")
    cinema(D, "cinema", 100, 14, 13, 12, off=1, dw=2, height=5.0, wall="#2F3442", roof="#C8344A", floor="#5A4A4E", sign="Cinema Starlight")
    shop(D, "cafe_centro", 114, 14, 8, 7, wall="#EFE2D0", roof="#6B4A35", floor="#CDB08E", sign="Café")
    shop(D, "conveniencia", 123, 14, 7, 7, wall="#F7F1E1", roof="#E2A33B", floor="#E6E1D3", sign="QuickStop")
    home(D, "apto_centro", 131, 14, 11, 10, 1, player_bed=True, off=4, height=3.0, wall="#E8E1D8", roof="#6F6A66", floor="#CDBBA3", floors=8, style="apartment")
    shop(D, "jornal", 70, 38, 10, 9, height=3.4, wall="#E9E6E1", roof="#3B3F45", floor="#CFCAC3", sign="City Herald", floors=4, style="office")
    shop(D, "boate", 81, 38, 10, 9, height=4.0, wall="#352C4A", roof="#B03AA8", floor="#2B2735", sign="Neon")
    shop(D, "papelaria", 100, 39, 7, 7, wall="#FFF3D6", roof="#E08C3A", floor="#EDE3CF", sign="Papelaria")
    shop(D, "livraria", 108, 39, 8, 7, wall="#EADCC8", roof="#7B5A3A", floor="#D7C2A3", sign="Livraria")
    shop(D, "eletronicos", 117, 38, 9, 8, wall="#E1E6EF", roof="#2F5DA8", floor="#D7DCE3", sign="Volt")
    shop(D, "loja_roupas", 127, 38, 8, 8, wall="#F6E1E6", roof="#B4436C", floor="#E8DCDF", sign="Urban Thread")
    shop(D, "padaria", 136, 39, 7, 7, wall="#F6E2C0", roof="#B5743E", floor="#E5D2B5", sign="Padaria")
    # north row: civic buildings
    shop(D, "prefeitura", 2, 57, 14, 12, off=6, dw=2, height=4.2, wall="#F2EEE4", roof="#6E7F8F", floor="#DAD3C4", sign="Prefeitura", floors=2, style="office")
    shop(D, "forum", 17, 57, 10, 11, off=4, dw=2, height=4.2, wall="#E9E4DA", roof="#5C5A57", floor="#D4CCBD", sign="Fórum")
    shop(D, "museu", 37, 57, 13, 11, off=5, dw=2, height=4.6, wall="#F4EFE6", roof="#8F7A5E", floor="#DCD2C2", sign="Museu")
    cinema(D, "teatro", 51, 57, 11, 12, off=4, dw=2, height=5.0, wall="#8E2F3C", roof="#4A2028", floor="#6A4A3E", sign="Teatro Aurora")
    shop(D, "biblioteca", 70, 57, 11, 9, off=4, dw=2, height=3.8, wall="#EDE5D4", roof="#5E7056", floor="#D6CAB1", sign="Biblioteca")
    shop(D, "agencia_postal", 82, 57, 9, 8, off=3, height=3.2, wall="#FFF4CC", roof="#2F5DA8", floor="#E6DFC9", sign="Correio")
    shop(D, "batalhao", 100, 57, 10, 9, off=4, height=3.4, wall="#E4E9F0", roof="#27406B", floor="#CDD3DB", sign="Polícia")
    shop(D, "posto_combustivel", 120, 61, 12, 8, off=5, dw=2, height=3.2, wall="#F2F2F0", roof="#D9342B", floor="#D7D7D2", sign="Rapid")
    D.spawn = (10.5, 11.5)

    # props
    D.prop("fountain", 10.5, 18.5, id="fountain_centro", placeId="praca_centro")
    for i, (x, z, r) in enumerate(((5.5, 20.5, 0), (15.5, 20.5, 0), (3.5, 17.5, 270), (17.5, 16.5, 90))):
        D.prop("bench", x, z, rot=r, id="bench_centro_%d" % (i + 1), placeId="praca_centro")
    for (x, z) in ((6.5, 15.5), (14.5, 15.5), (10.5, 21.5)): D.prop("lamp", x, z, solid=False)
    D.prop("sculpture", 5.5, 16.5, id="sculpture_centro", placeId="praca_centro")
    D.prop("flagpole", 9.5, 56.5)
    for (x, z) in ((41.75, 27.5), (54.25, 27.5), (121.5, 58.5)):
        D.prop("car", x, z, rot=0)
    for (x, z, r) in ((20.5, 5.5, 90), (53.5, 35.0, 90), (80.5, 9.5, 90), (100.5, 52.0, 90)):
        D.prop("car", x, z, rot=r)
    # fuel pumps under the canopy in front of the gas station
    D.prop("fuel_canopy", 126.0, 58.0, solid=False)
    D.prop("fuel_pump", 123.5, 57.5, id="pump_1", placeId="posto_combustivel")
    D.prop("fuel_pump", 128.5, 57.5, id="pump_2", placeId="posto_combustivel")
    for z in (13, 37, 55):
        lamps(D, z, 3, 144, step=15)
    for x in (29, 69):
        lamps(D, x, 15, 78, step=16, vertical=True)
    for (x, z, w, d) in ((1, 47, 27, 1), (36, 47, 26, 1), (70, 26, 22, 4), (100, 27, 44, 3), (70, 47, 22, 1), (100, 47, 44, 1),
                         (0, 70, 28, 8), (36, 70, 26, 8), (70, 67, 22, 11), (100, 70, 44, 8), (60, 14, 2, 16), (113, 22, 18, 5)):
        trees(D, x, z, x + w, z + d, step=4, kinds=("tree", "bush", "flower", "bush"), chance=0.55, seed=x * 3 + z)

    # ---- north extension: apartment blocks, the clock square and the central park
    D.zone("yard", 0, 86, 28, 18); D.zone("yard", 36, 86, 26, 18); D.zone("yard", 70, 86, 22, 18); D.zone("yard", 100, 86, 44, 18)
    home(D, "apto_centro_2", 2, 87, 11, 10, 1, player_bed=True, off=4, height=3.0, wall="#E4DCCF", roof="#7A6A5C", floor="#CDBBA3", floors=6, style="apartment")
    home(D, "apto_centro_3", 15, 87, 11, 10, 1, family=True, kids=True, off=4, height=3.0, wall="#D5DEE6", roof="#55606E", floor="#C8B79E", floors=7, style="apartment")
    D.area("praca_sul", 36, 86, 26, 17)
    D.zone("plaza", 36, 86, 26, 17)
    D.prop("fountain", 49.0, 94.5, id="fountain_sul", placeId="praca_sul")
    for i, (x, z, r) in enumerate(((43.5, 90.5, 0), (54.5, 90.5, 0), (43.5, 99.5, 180), (54.5, 99.5, 180), (39.5, 95.5, 270), (58.5, 95.5, 90))):
        D.prop("bench", x, z, rot=r, id="bench_sul_%d" % i, placeId="praca_sul")
    D.prop("sculpture", 49.0, 89.0, id="sculpture_sul", placeId="praca_sul")
    D.prop("flagpole", 49.0, 100.5)
    for (x, z) in ((38.5, 88.5), (59.5, 88.5), (38.5, 101.0), (59.5, 101.0)): D.prop("planter", x, z)
    for (x, z) in ((41.5, 87.5), (56.5, 87.5), (41.5, 101.5), (56.5, 101.5), (37.5, 94.5), (60.5, 92.5)): D.prop("tree", x, z)
    for (x, z) in ((45.5, 93.5), (52.5, 93.5), (45.5, 97.5), (52.5, 97.5)): D.prop("lamp", x, z, solid=False)
    D.prop("litter_bin", 46.5, 100.5); D.prop("bike_rack", 52.5, 87.5)
    home(D, "apto_centro_4", 71, 87, 12, 11, 1, player_bed=True, off=5, dw=2, height=3.2, wall="#E9E6E0", roof="#4C5560", floor="#C9B595", floors=9, style="tower")
    D.zone("parking", 84, 87, 8, 10)
    for (x, z) in ((86.0, 89.5), (90.0, 93.5)): D.prop("car", x, z, rot=0)
    P2 = "parque_centro"
    D.area(P2, 100, 86, 43, 17)
    D.zone("lawn", 100, 86, 43, 17)
    D.zone("path", 100, 93, 43, 2)
    D.zone("path", 120, 86, 2, 17)
    D.zone("water", 104, 97, 12, 5)
    D.zone("plaza", 124, 96, 8, 6)
    D.prop("playground", 127.5, 89.5, id="playground_centro", placeId=P2)
    D.prop("fountain", 128.0, 99.0, id="fountain_parque_centro", placeId=P2)
    for i, (x, z) in enumerate(((104.5, 88.5), (108.5, 88.5), (112.5, 88.5), (136.5, 89.5))):
        D.prop("picnic_table", x, z, id="picnic_centro_%d" % i, placeId=P2)
    for i, (x, z, r) in enumerate(((110.5, 92.5, 0), (117.5, 95.5, 180), (123.5, 92.5, 0), (133.5, 95.5, 180), (119.5, 99.5, 270), (140.5, 92.5, 0))):
        D.prop("bench", x, z, rot=r, id="bench_pc_%d" % i, placeId=P2)
    for (x, z) in ((101.5, 87.5), (116.5, 87.5), (101.5, 101.5), (118.0, 101.5), (133.5, 87.5), (141.5, 87.5), (141.5, 100.5), (135.5, 99.5), (123.5, 88.5)):
        D.prop("tree", x, z)
    for (x, z) in ((106.5, 95.6), (113.5, 95.8), (102.5, 96.5), (137.5, 96.5), (131.0, 88.0)): D.prop("flower", x, z, solid=False)
    for (x, z) in ((108.5, 95.5), (122.5, 95.5), (136.5, 92.5)): D.prop("lamp", x, z, solid=False)
    D.prop("litter_bin", 122.5, 92.5); D.prop("bike_rack", 102.5, 92.0)
    for (x, z, r) in ((20.5, 81.5, 0), (76.5, 82.0, 180), (110.5, 81.5, 0)): D.prop("car", x, z, rot=r)
    lamps(D, 85, 3, 144, step=15)
    for (x, z, w, d) in ((0, 98, 28, 6), (70, 99, 22, 5)):
        trees(D, x, z, x + w, z + d, step=4, kinds=("tree", "bush", "flower", "bush"), chance=0.55, seed=x * 3 + z)
    return D

# ================================================================== Maple Grove (medio)
def maple():
    D = District("medio", "Maple Grove", 96, 92, "bus_stop_mg")
    D.zone("yard", 0, 9, 42, 13); D.zone("yard", 50, 9, 46, 13)
    D.zone("yard", 0, 28, 42, 17); D.zone("yard", 50, 28, 46, 17)
    D.zone("yard", 0, 51, 42, 15); D.zone("yard", 50, 51, 46, 15)
    D.hstreet(3, 0, 96, walk_s=1)
    D.hstreet(22, 0, 96)
    D.hstreet(45, 0, 96)
    D.hstreet(68, 0, 96)
    D.vstreet(44, 3, 92)
    for z in (3, 22, 45, 68): D.crossing(44, z)
    D.zebra(18, 68, 2, 4); D.zebra(72, 68, 2, 4)
    D.zebra(20, 22, 2, 4); D.zebra(70, 22, 2, 4); D.zebra(20, 45, 2, 4); D.zebra(76, 45, 2, 4)
    # houses with gardens
    gable = dict(roofType="gable", trim="#FFFFFF")
    home(D, "casa_mg_1", 2, 10, 10, 10, 1, player_bed=True, off=4, height=2.9, wall="#F6EBD9", roof="#8C4B3A", floor="#C9A27A", **gable)
    home(D, "casa_mg_2", 14, 10, 11, 10, 1, player_bed=True, off=4, height=2.9, wall="#DCE8F0", roof="#46576B", floor="#C9A982", floors=2, **gable)
    home(D, "casa_mg_3", 27, 10, 11, 10, 1, family=True, kids=True, off=4, height=2.9, wall="#F3E0C9", roof="#7E5A3B", floor="#BF9C77", floors=2, **gable)
    shop(D, "supermercado_mg", 51, 10, 15, 10, off=6, dw=2, height=3.8, wall="#F4F1E8", roof="#C2463B", floor="#E4E2DA", trim="#C2463B", sign="Harvest")
    shop(D, "padaria_mg", 67, 10, 8, 8, wall="#F8E7C9", roof="#A8653A", floor="#E7D3B4", sign="Padaria Maple")
    shop(D, "farmacia_mg", 76, 10, 8, 8, wall="#E5F3EC", roof="#2E8B64", floor="#E2EAE5", sign="Farmácia")
    shop(D, "cafe_mg", 85, 10, 9, 8, wall="#EDE1D2", roof="#5C4033", floor="#CFB394", sign="Café Maple Leaf")
    # park and court
    D.area("parque_mg", 1, 28, 30, 16)
    D.area("quadra_mg", 32, 29, 10, 15)
    D.zone("court", 33, 30, 8, 13)
    home(D, "apto_mg_1", 51, 29, 11, 11, 1, player_bed=True, off=5, height=3.0, wall="#E6D8C6", roof="#6E5E52", floor="#CDB79A", floors=4, style="apartment")
    home(D, "apto_mg_2", 63, 29, 11, 11, 1, family=True, kids=True, off=5, height=3.0, wall="#D8E2D0", roof="#56664E", floor="#C9B595", floors=4, style="apartment")
    shop(D, "academia_mg", 75, 29, 11, 10, height=3.6, wall="#E4E6EA", roof="#E2532F", floor="#8D96A3", sign="Academia Pulse")
    shop(D, "bar_mg", 87, 29, 8, 9, wall="#E2C7A6", roof="#5E3B25", floor="#B89270", sign="The Oak")
    # south row
    shop(D, "pizzaria_mg", 2, 52, 10, 9, wall="#F6E0C7", roof="#B5402F", floor="#D9B790", sign="Bella Napoli")
    shop(D, "sorveteria_mg", 13, 52, 7, 7, wall="#FCE3EE", roof="#E07BA8", floor="#F0E4EA", sign="Sorveteria")
    shop(D, "salao", 21, 52, 8, 8, wall="#F7E4F1", roof="#B0578D", floor="#EADCE4", sign="Belle")
    shop(D, "petshop_mg", 30, 52, 7, 7, wall="#E9F2DC", roof="#5F9E45", floor="#E3E0D0", sign="Happy Paws")
    shop(D, "veterinaria_mg", 51, 52, 9, 8, wall="#E6F0F3", roof="#3D8FA8", floor="#E0E7EA", sign="Veterinária")
    shop(D, "ferragens_mg", 61, 52, 10, 9, wall="#EDE6D8", roof="#C97A2B", floor="#CFC6B5", sign="Ferragens Bolt")
    shop(D, "bombeiros", 73, 51, 13, 11, off=1, dw=3, height=4.2, wall="#F1DCD6", roof="#C0302B", floor="#BDB7B0", sign="Bombeiros")
    D.area("bus_stop_mg", 38, 7, 3, 2)
    D.prop("busstop", 39.5, 7.5, rot=0, id="busstop_mg", placeId="bus_stop_mg")
    D.spawn = (36.5, 8.5)

    # park: paths, pond, playground, picnic tables, flower beds
    P = "parque_mg"
    D.zone("path", 1, 35, 30, 2)
    D.zone("path", 14, 28, 2, 16)
    D.zone("water", 4, 38, 8, 5)
    D.zone("plaza", 17, 37, 6, 6)
    D.prop("playground", 21.0, 31.5, id="playground_mg", placeId=P)
    D.prop("fountain", 20.0, 40.0, id="fountain_mg", placeId=P)
    for i, (x, z) in enumerate(((5.5, 31.5), (9.5, 31.5))):
        D.prop("picnic_table", x, z, id="picnic_mg_%d" % i, placeId=P)
    for i, (x, z, r) in enumerate(((13.5, 39.5, 90), (8.5, 34.5, 0), (25.5, 34.5, 0), (16.5, 30.5, 270))):
        D.prop("bench", x, z, rot=r, id="bench_mg_%d" % i, placeId=P)
    for (x, z) in ((2.5, 29.5), (27.5, 42.5), (2.5, 43.5), (12.5, 29.5), (24.5, 29.5), (28.5, 38.5), (27.5, 30.5), (6.5, 29.5)):
        D.prop("tree", x, z)
    for (x, z) in ((18.5, 29.5), (11.5, 37.5), (3.5, 37.0), (26.5, 37.5)):
        D.prop("flower", x, z, solid=False)
    D.prop("litter_bin", 13.5, 34.5)
    D.prop("lamp", 16.5, 34.5, solid=False); D.prop("lamp", 5.5, 36.5, solid=False)
    D.prop("goal", 37.0, 30.5, rot=0, id="goal_mg_1", placeId="quadra_mg")
    D.prop("goal", 37.0, 42.5, rot=180, id="goal_mg_2", placeId="quadra_mg")
    for (x, z, r) in ((10.5, 6.5, 0), (60.5, 23.5, 180), (80.5, 49.5, 0), (30.5, 25.5, 180), (88.5, 6.5, 0)):
        D.prop("car", x, z, rot=r)
    for z in (8, 27, 50):
        lamps(D, z, 3, 96, step=13)
    for (x, z, w, d) in ((0, 20, 42, 2), (50, 40, 46, 5), (0, 61, 42, 5), (50, 62, 46, 4), (86, 51, 10, 11), (38, 9, 4, 13), (12, 9, 2, 13), (25, 9, 2, 13)):
        trees(D, x, z, x + w, z + d, step=3, kinds=("tree", "bush", "flower", "tree"), seed=x * 5 + z)

    # ---- south extension: another street of houses and a garden with a pond
    D.zone("yard", 0, 74, 42, 18); D.zone("yard", 50, 74, 46, 18)
    home(D, "casa_mg_4", 2, 75, 10, 10, 1, player_bed=True, off=4, height=2.9, wall="#EFE3CF", roof="#6B4E3D", floor="#C9A27A", **gable)
    home(D, "casa_mg_5", 14, 75, 11, 10, 1, family=True, kids=True, off=4, height=2.9, wall="#D9E6DA", roof="#3F6B57", floor="#C4A57E", floors=2, **gable)
    home(D, "casa_mg_6", 27, 75, 11, 10, 1, family=True, off=4, height=2.9, wall="#F1D9CF", roof="#8A4B45", floor="#BF9C77", **gable)
    home(D, "casa_mg_7", 51, 75, 10, 10, 1, player_bed=True, off=4, height=2.9, wall="#DDE3F0", roof="#4A5878", floor="#C9A982", floors=2, **gable)
    P2 = "jardim_mg"
    D.area(P2, 63, 74, 32, 17)
    D.zone("lawn", 63, 74, 32, 17)
    D.zone("path", 63, 81, 32, 2)
    D.zone("path", 78, 74, 2, 17)
    D.zone("water", 66, 84, 10, 5)
    D.zone("plaza", 81, 84, 7, 6)
    D.prop("fountain", 84.5, 87.0, id="fountain_jardim_mg", placeId=P2)
    D.prop("sculpture", 71.5, 77.5, id="sculpture_mg", placeId=P2)
    for i, (x, z, r) in enumerate(((69.5, 80.5, 0), (75.5, 83.5, 180), (83.5, 80.5, 0), (90.5, 83.5, 180), (77.5, 86.5, 270))):
        D.prop("bench", x, z, rot=r, id="bench_jmg_%d" % i, placeId=P2)
    for i, (x, z) in enumerate(((86.5, 76.5), (91.5, 76.5))):
        D.prop("picnic_table", x, z, id="picnic_jmg_%d" % i, placeId=P2)
    for (x, z) in ((64.5, 75.5), (76.5, 75.5), (81.5, 77.5), (94.0, 79.5), (64.5, 89.5), (93.5, 89.5), (89.5, 86.5), (77.0, 89.8)):
        D.prop("tree", x, z)
    for (x, z) in ((67.5, 78.5), (74.5, 78.6), (66.5, 83.4), (88.5, 79.5), (82.5, 76.5), (92.5, 85.5)): D.prop("flower", x, z, solid=False)
    for (x, z) in ((72.5, 83.5), (80.5, 80.5), (88.5, 83.5)): D.prop("lamp", x, z, solid=False)
    D.prop("litter_bin", 80.5, 83.5)
    for (x, z, r) in ((12.5, 69.5, 0), (62.5, 70.5, 180)): D.prop("car", x, z, rot=r)
    lamps(D, 73, 3, 96, step=13)
    for (x, z, w, d) in ((0, 86, 42, 6), (50, 86, 12, 6), (12, 74, 2, 12), (25, 74, 2, 12), (38, 74, 4, 12)):
        trees(D, x, z, x + w, z + d, step=3, kinds=("tree", "bush", "flower", "tree"), seed=x * 5 + z)
    return D

# ================================================================== Golden Hills (nobre)
def golden():
    D = District("nobre", "Golden Hills", 120, 102, "bus_stop_gh")
    D.zone("yard", 0, 9, 48, 21); D.zone("yard", 56, 9, 64, 21)
    D.zone("yard", 0, 36, 48, 18); D.zone("yard", 56, 36, 64, 18)
    D.zone("yard", 0, 60, 48, 16); D.zone("yard", 56, 60, 64, 16)
    D.hstreet(3, 0, 120, walk_s=1, walk_n=2, width=5)
    D.hstreet(30, 0, 120)
    D.hstreet(54, 0, 120)
    D.hstreet(78, 0, 120)
    D.vstreet(50, 3, 102)
    for (x, z, d) in ((50, 3, 5), (50, 30, 4), (50, 54, 4), (50, 78, 4)):
        D.crossing(x, z, d=d)
    D.zebra(26, 78, 2, 4); D.zebra(88, 78, 2, 4)
    D.zebra(30, 30, 2, 4); D.zebra(90, 30, 2, 4); D.zebra(24, 54, 2, 4); D.zebra(86, 54, 2, 4); D.zebra(14, 3, 2, 5)
    # the mall and the fine restaurants on the avenue
    units = [
        {"x": 1, "z": 10, "w": 6, "d": 5, "name": "Urban Thread", "color": "#E7B7C8"},
        {"x": 7, "z": 10, "w": 6, "d": 5, "name": "Volt", "color": "#B5C8E8"},
        {"x": 13, "z": 10, "w": 6, "d": 5, "name": "Kiddo", "color": "#F5D58A"},
        {"x": 19, "z": 10, "w": 6, "d": 5, "name": "Food Court", "color": "#E8C9A0"},
        {"x": 1, "z": 3, "w": 4, "d": 6, "name": "Chapter One", "color": "#C9B79C"},
        {"x": 21, "z": 3, "w": 4, "d": 6, "name": "Glow", "color": "#D9C2E6"},
    ]
    b = D.building("shopping", 2, 10, 26, 16, off=11, dw=3, height=5.6, wall="#F1EEE8", roof="#B08D57", floor="#E9E4DA", trim="#C9A45C",
                   sign="Shopping Golden Hills", style="mall", units=units)
    mall_objs = [
        O("clothes_rack", 0.06, 0.78, 0), O("clothes_rack", 0.14, 0.95, 3), O("mirror", 0.02, 1.0, 3), O("checkout", 0.22, 0.75, 0, work=True, id="shopping_caixa_1"),
        O("display_case", 0.32, 0.95, 3), O("tv", 0.42, 1.0, 3), O("display_case", 0.38, 0.78, 0), O("counter", 0.46, 0.78, 0, work=True, id="shopping_eletronicos"),
        O("shelf", 0.58, 1.0, 3), O("toy_box", 0.7, 1.0, 3), O("display_case", 0.6, 0.78, 0), O("counter", 0.7, 0.78, 0, work=True, id="shopping_brinquedos"),
        O("counter", 0.86, 0.95, 3, work=True, id="shopping_praca"), O("stove", 0.95, 1.0, 3), O("fridge", 1.0, 0.9, 3),
        O("table", 0.78, 0.45, -2), O("table", 0.9, 0.45, -2), O("table", 0.78, 0.6, -2), O("table", 0.9, 0.6, -2),
        O("chair", 0.72, 0.5, -2), O("chair", 0.84, 0.5, -2),
        O("bookshelf", 0.0, 0.35, 3), O("bookshelf", 0.0, 0.6, 3), O("armchair", 0.1, 0.45, 1),
        O("shelf", 1.0, 0.25, 3), O("mirror", 1.0, 0.4, 3), O("display_case", 0.95, 0.3, 1),
        O("atm", 0.3, 0.0, 3), O("vending_machine", 0.7, 0.0, 3), O("plant", 0.25, 0.3, 0), O("plant", 0.75, 0.3, 0), O("plant", 0.5, 0.55, -2),
        O("sofa", 0.4, 0.35, -2), O("sofa", 0.6, 0.35, -2), O("trash_bin", 0.35, 0.55, -1), O("trash_bin", 0.65, 0.55, -1),
    ]
    b["objects"] = furnish(b, mall_objs, seed=5, log=LOG)
    shop(D, "restaurante_gh_1", 30, 10, 9, 10, wall="#F4EFE4", roof="#3E4A3D", floor="#BFA27E", sign="Le Jardin")
    shop(D, "restaurante_gh_2", 40, 10, 8, 10, wall="#2E2B2A", roof="#B23A3A", floor="#A88A6A", sign="Sakura")
    # towers along the avenue
    home(D, "apto_gh_1", 57, 10, 12, 12, 2, player_bed=True, off=5, dw=2, height=3.2, wall="#EDEBE6", roof="#5F6670", floor="#CBB494", floors=10, style="tower")
    home(D, "cobertura_gh", 71, 10, 12, 12, 2, player_bed=True, off=5, dw=2, height=3.2, wall="#DDE3E8", roof="#3D4652", floor="#BFA382", floors=12, style="tower")
    shop(D, "condominio", 85, 10, 12, 12, off=5, dw=2, height=3.4, wall="#F2E9DC", roof="#8A7355", floor="#D8C8AE", sign="Golden Tower", floors=9, style="tower")
    shop(D, "agencia", 99, 10, 11, 10, off=4, dw=2, height=3.4, wall="#E6EBEF", roof="#2C3E50", floor="#D0D6DB", sign="Lumen", floors=5, style="office")
    shop(D, "barbearia_gh", 111, 10, 8, 7, wall="#2F3437", roof="#B08D57", floor="#7A6A5A", sign="Gentleman")
    # park with a lake, the pool club and the private school
    P = "parque_gh"
    D.area(P, 1, 36, 33, 18)
    D.zone("path", 1, 43, 33, 2)
    D.zone("path", 22, 36, 2, 18)
    D.zone("water", 4, 46, 14, 7)
    D.zone("plaza", 25, 46, 8, 7)
    shop(D, "clube", 36, 37, 12, 9, off=5, dw=2, height=3.4, wall="#F4F7F8", roof="#2F87B8", floor="#D8E3E8", sign="Blue Wave")
    D.zone("plaza", 35, 47, 13, 7)
    D.zone("pool", 37, 48, 9, 5)
    for i, x in enumerate((37.5, 39.5, 41.5, 43.5)):
        D.prop("lounger", x, 53.5, rot=180, id="lounger_%d" % i, placeId="clube")
    D.prop("parasol", 46.5, 50.5, solid=False)
    classroom(D, "escola_particular", 57, 37, 16, 11, off=7, dw=2, height=3.8, wall="#F1ECE2", roof="#5B3F6E", floor="#D9CDB8", sign="Westbrook", floors=2, style="office")
    shop(D, "spa_gh", 75, 37, 11, 9, wall="#EEF3EE", roof="#7FA88A", floor="#D9D2C4", sign="Serenity")
    shop(D, "academia_gh", 87, 37, 12, 10, height=3.8, wall="#E5E7EA", roof="#1F2933", floor="#7D8793", sign="Elite Fitness")
    shop(D, "concessionaria", 100, 37, 18, 10, off=8, dw=2, height=4.2, wall="#EEF1F4", roof="#1C2B3A", floor="#E4E6E8", sign="Prestige")
    # south row: mansion, tower, everyday shops
    home(D, "casa_gh_1", 2, 61, 14, 11, 2, player_bed=True, off=6, dw=2, height=3.2, wall="#F7F3EA", roof="#4A4F57", floor="#C8A77E", floors=2, roofType="gable", trim="#FFFFFF")
    home(D, "apto_gh_2", 18, 61, 12, 12, 2, family=True, kids=True, off=5, dw=2, height=3.2, wall="#E8E2D6", roof="#6B5B4B", floor="#C3A27C", floors=8, style="tower")
    shop(D, "supermercado_gh", 32, 61, 15, 10, off=6, dw=2, height=3.8, wall="#F2EFE8", roof="#2E5E4E", floor="#E2DFD6", trim="#2E5E4E", sign="Gourmet Market")
    shop(D, "padaria_gh", 57, 61, 8, 8, wall="#F5E9D6", roof="#8B5A2B", floor="#D9C3A2", sign="Artisan")
    shop(D, "farmacia_gh", 66, 61, 8, 8, wall="#EAF4F0", roof="#2B7A62", floor="#E2EAE6", sign="Golden Care")
    shop(D, "bar_gh", 75, 61, 9, 9, wall="#3B302B", roof="#8E6B3E", floor="#7B5E45", sign="Vintage")
    shop(D, "cafe_gh", 85, 61, 8, 8, wall="#F0E6DA", roof="#6E4B3A", floor="#C7A987", sign="Aroma")
    shop(D, "brinquedos_gh", 94, 61, 8, 8, wall="#FFF1D6", roof="#E5553F", floor="#F0E6D2", sign="Kiddo")
    shop(D, "moveis_gh", 103, 61, 14, 10, off=6, dw=2, wall="#EDE7DD", roof="#4E5A52", floor="#C9B597", sign="Nordic Home")
    D.area("bus_stop_gh", 44, 8, 3, 2)
    D.prop("busstop", 45.5, 8.5, rot=0, id="busstop_gh", placeId="bus_stop_gh")
    D.spawn = (43.5, 9.5)

    # props: the lake park
    D.prop("playground", 28.5, 39.5, id="playground_gh", placeId=P)
    D.prop("fountain", 29.0, 49.5, id="fountain_gh", placeId=P)
    for i, (x, z) in enumerate(((4.5, 38.5), (8.5, 38.5), (12.5, 38.5))):
        D.prop("picnic_table", x, z, id="picnic_gh_%d" % i, placeId=P)
    for i, (x, z, r) in enumerate(((19.5, 45.5, 0), (6.5, 45.5, 0), (25.5, 45.5, 0), (21.5, 40.5, 90), (24.5, 49.5, 270), (19.0, 50.5, 90))):
        D.prop("bench", x, z, rot=r, id="bench_gh_%d" % i, placeId=P)
    for (x, z) in ((2.5, 41.5), (16.5, 41.5), (20.5, 37.5), (2.5, 52.5), (32.5, 37.5), (32.5, 44.5), (26.5, 37.5), (11.5, 41.5)):
        D.prop("tree", x, z)
    for (x, z) in ((18.5, 38.5), (6.5, 41.5), (19.5, 47.5), (30.5, 52.5), (14.5, 38.0)):
        D.prop("flower", x, z, solid=False)
    D.prop("sculpture", 26.5, 47.5, id="sculpture_gh", placeId=P)
    D.prop("litter_bin", 23.5, 42.5)
    for (x, z) in ((10.5, 44.5), (23.5, 47.5), (28.5, 44.5)): D.prop("lamp", x, z, solid=False)
    for (x, z, r) in ((20.5, 6.5, 0), (66.5, 4.5, 180), (60.5, 32.5, 0), (40.5, 56.5, 0)):
        D.prop("car", x, z, rot=r)
    # cars on display in front of the dealership and a planter row on the avenue
    for z in (9, 35, 59):
        lamps(D, z, 3, 120, step=14)
    for (x, z, w, d) in ((0, 26, 48, 3), (56, 23, 64, 6), (99, 20, 21, 3), (56, 48, 64, 5), (0, 72, 48, 4), (56, 71, 64, 5), (117, 61, 3, 11), (47, 60, 2, 14)):
        trees(D, x, z, x + w, z + d, step=4, kinds=("tree", "bush", "flower", "bush"), chance=0.6, seed=x * 11 + z)

    # ---- south extension: mansions, two more towers, formal gardens and a tennis court
    D.zone("yard", 0, 84, 48, 18); D.zone("yard", 56, 84, 64, 18)
    home(D, "casa_gh_2", 2, 85, 14, 11, 2, player_bed=True, off=6, dw=2, height=3.2, wall="#F2ECE0", roof="#3F4A45", floor="#C8A77E", floors=2, roofType="gable", trim="#FFFFFF")
    home(D, "casa_gh_3", 18, 85, 14, 11, 2, family=True, kids=True, off=6, dw=2, height=3.2, wall="#E9E4EC", roof="#5A4A5E", floor="#C3A27C", floors=2, roofType="gable", trim="#FFFFFF")
    home(D, "apto_gh_3", 34, 85, 12, 12, 2, player_bed=True, off=5, dw=2, height=3.2, wall="#E6E9EC", roof="#46505C", floor="#CBB494", floors=11, style="tower")
    home(D, "apto_gh_4", 57, 85, 12, 12, 2, player_bed=True, off=5, dw=2, height=3.2, wall="#EFE8DC", roof="#6A5A48", floor="#BFA382", floors=14, style="tower")
    P2 = "jardins_gh"
    D.area(P2, 71, 84, 33, 17)
    D.zone("lawn", 71, 84, 33, 17)
    D.zone("path", 71, 91, 33, 2)
    D.zone("path", 86, 84, 2, 17)
    D.zone("water", 74, 94, 10, 5)
    D.zone("plaza", 90, 94, 9, 6)
    D.prop("fountain", 94.5, 97.0, id="fountain_jardins_gh", placeId=P2)
    D.prop("sculpture", 79.0, 87.5, id="sculpture_jardins_gh", placeId=P2)
    D.prop("sculpture", 100.5, 87.5)
    for i, (x, z, r) in enumerate(((76.5, 90.5, 0), (82.5, 93.5, 180), (91.5, 90.5, 0), (99.5, 93.5, 180), (85.5, 96.5, 270), (89.5, 87.5, 90))):
        D.prop("bench", x, z, rot=r, id="bench_jgh_%d" % i, placeId=P2)
    for (x, z) in ((72.5, 85.5), (84.5, 85.5), (95.5, 85.5), (103.0, 89.5), (72.5, 100.0), (102.5, 100.0), (88.5, 99.5)):
        D.prop("tree", x, z)
    for (x, z) in ((73.5, 88.5), (76.5, 87.5), (82.5, 88.5), (91.5, 87.5), (97.5, 88.5), (73.0, 93.5)): D.prop("hedge", x, z)
    for (x, z) in ((75.5, 93.4), (80.5, 93.6), (93.5, 93.5), (98.5, 89.5), (90.5, 99.6)): D.prop("flower", x, z, solid=False)
    for (x, z) in ((79.5, 93.5), (88.5, 90.5), (97.5, 93.5)): D.prop("lamp", x, z, solid=False)
    D.prop("litter_bin", 85.5, 90.5)
    D.area("quadra_gh", 106, 84, 13, 17)
    D.zone("court", 107, 86, 11, 14)
    D.prop("bench", 106.5, 92.5, rot=270, id="bench_quadra_gh", placeId="quadra_gh")
    for (x, z, r) in ((16.5, 79.5, 0), (70.5, 80.5, 180), (100.5, 79.5, 0)): D.prop("car", x, z, rot=r)
    lamps(D, 83, 3, 120, step=14)
    for (x, z, w, d) in ((0, 97, 34, 5), (46, 84, 2, 18), (56, 98, 14, 4)):
        trees(D, x, z, x + w, z + d, step=4, kinds=("tree", "bush", "flower", "bush"), chance=0.6, seed=x * 11 + z)
    return D

def main():
    out = {"startDistrict": "pobre", "districts": []}
    for f in (riverside, centro, maple, golden):
        d = f().to_json()
        validate(d)
        out["districts"].append(d)
    for l in LOG: print("WARN", l)
    open(WORLD, "w").write(json.dumps(out, indent=1, ensure_ascii=False) + "\n")
    for d in out["districts"]:
        print(d["id"], d["width"], "x", d["depth"], len(d["buildings"]), "buildings", len(d["props"]), "props", sum(len(b["objects"]) for b in d["buildings"]), "objects")

if __name__ == "__main__":
    main()
