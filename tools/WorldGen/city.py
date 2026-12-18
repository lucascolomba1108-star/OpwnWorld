#!/usr/bin/env python3
"""The whole city as ONE walkable map. Usage: city.py world.json places.json

The hand-made neighbourhoods (districts.py) are set side by side on one canvas and joined by avenues; their streets
are extended until they meet the avenues. The land left between them is filled with rows of houses and shops, and
three new areas are laid out procedurally: the industrial zone, the gang neighbourhood and the outskirts (bus
terminal, prison, airport). Places created here are written to places.json flagged "generated"."""
import json, sys, collections, math
import districts as DS
from districts import *
from urban import plan
from interiors import arrange, service_court

CITY_ID, CITY_NAME = "cidade", "Northvale"
A = 10                      # corridor between neighbourhoods: 2 sidewalk + 6 avenue + 2 sidewalk
CW, CD = 200, 170           # size of a neighbourhood
COLS = (A, A + CW + A, A + 2 * (CW + A))
ROWS = (A, A + CD + A, A + 2 * (CD + A), A + 3 * (CD + A))      # the last row is the outskirts
OUT_D = 96
W, D = COLS[2] + CW + A, ROWS[3] + OUT_D + A

GEN = []                    # places created by this run

def gen_place(pid, name, ptype, sector, **extra):
    p = {"id": pid, "name": name, "type": ptype, "district": sector, "generated": True}
    p.update(extra)
    places[pid] = p
    GEN.append(p)
    return pid

# ------------------------------------------------------------------ composing
def merge(city, sub, ox, oz):
    """Copies a neighbourhood built on its own grid onto the city canvas. Returns its roads (canvas coordinates)."""
    def moved(r):
        r = dict(r); r["x"] += ox; r["z"] += oz
        return r
    city.ground += [moved(z) for z in sub.ground]
    city.late += [moved(z) for z in sub.late]
    city.cross += [moved(z) for z in sub.cross]
    roads = [moved(r) for r in sub.roads]
    city.roads += roads
    city.walks |= {(x + ox, z + oz) for (x, z) in sub.walks}
    city.buildings += [moved(b) for b in sub.buildings]
    city.areas += [moved(a) for a in sub.areas]
    city.props += [moved(p) for p in sub.props]
    return roads

def road_cells(city, skip=None):
    cells = set()
    for r in city.roads:
        if r is skip: continue
        for i in range(r["x"], r["x"] + r["w"]):
            for j in range(r["z"], r["z"] + r["d"]): cells.add((i, j))
    return cells

def extend(city, roads, rect, stop=None, reach=8, limit=140):
    """Streets of a neighbourhood that end at (or near) its border go on until they meet an avenue (`stop` cells),
    or any other street when no avenues are given."""
    ox, oz, w, d = rect
    for r in roads:
        horiz = r["w"] >= r["d"]
        others = stop if stop is not None else road_cells(city, skip=r)
        ends = []
        if horiz:
            if r["x"] - ox <= reach: ends.append(-1)
            if ox + w - (r["x"] + r["w"]) <= reach: ends.append(1)
        else:
            if r["z"] - oz <= reach: ends.append(-1)
            if oz + d - (r["z"] + r["d"]) <= reach: ends.append(1)
        for sign in ends:
            n = 0
            while n < limit:
                if horiz:
                    c = r["x"] - 1 - n if sign < 0 else r["x"] + r["w"] + n
                    if not 0 <= c < city.w or (c, r["z"]) in others: break
                else:
                    c = r["z"] - 1 - n if sign < 0 else r["z"] + r["d"] + n
                    if not 0 <= c < city.d or (r["x"], c) in others: break
                n += 1
            if n == 0 or n >= limit: continue
            if horiz:
                x0 = r["x"] - n if sign < 0 else r["x"] + r["w"]
                city.walk(x0, r["z"] - 2, n, 2); city.walk(x0, r["z"] + r["d"], n, 2)
                # where the street cuts the avenue's sidewalk people cross on a zebra
                city.zebra(x0 if sign < 0 else x0 + n - 2, r["z"], 2, r["d"])
                if sign < 0: r["x"] -= n
                r["w"] += n
            else:
                z0 = r["z"] - n if sign < 0 else r["z"] + r["d"]
                city.walk(r["x"] - 2, z0, 2, n); city.walk(r["x"] + r["w"], z0, 2, n)
                city.zebra(r["x"], z0 if sign < 0 else z0 + n - 2, r["w"], 2)
                if sign < 0: r["z"] -= n
                r["d"] += n

def clear_props_on_roads(city):
    cells = road_cells(city)
    for c in city.cross:
        for i in range(c["x"], c["x"] + c["w"]):
            for j in range(c["z"], c["z"] + c["d"]): cells.add((i, j))
    city.props = [p for p in city.props if p["type"] == "car" or (int(p["x"]), int(p["z"])) not in cells]

# ------------------------------------------------------------------ what each social class builds
# tier: comfort of the furniture; sizes: house footprints; arch: facade family drawn by the 3D builder;
# ground: what the lots are made of; green: how many trees; cars: parked cars per block; extras: pools, hedges...
def _st(**kw): return kw
STYLE = {
    "pobre": _st(tier=0, sizes=((11, 9), (12, 9), (10, 10)), arch="humble", kw=dict(roofType="gable", height=2.7, trim="#FFF6E8"), floors=(1, 1),
                 walls=("#F2D9B8", "#BFD8E6", "#D8E6C3", "#F3C9C0", "#F4E3A3", "#D9CBE8", "#F0D2A8"), roofs=("#C96A4A", "#5E7F99", "#6E8F5E", "#B5654A", "#8C6B4F"),
                 floor=("#D8B894", "#D9C7A8", "#D6CDB5"), rent=(150, 195), comfort=(0.18, 0.3), ground="yard", green=0.25, cars=0.25,
                 streets=("Rua da Ponte", "Rua do Moinho", "Travessa Norte", "Rua Nova", "Rua do Rio", "Rua das Flores")),
    "gangue": _st(tier=0, sizes=((10, 9), (11, 9), (10, 10)), arch="rundown", kw=dict(roofType="flat", height=2.6, trim="#C8C0B4"), floors=(1, 2),
                  walls=("#B9B2A6", "#A9B4B8", "#C7B29A", "#9FA89A", "#BFA6A0", "#C9C3B6", "#8E9AA6"), roofs=("#5A5550", "#6B5A4E", "#4E5A5E", "#7A6654"),
                  floor=("#B8A78E", "#A99C88", "#BDB09A"), rent=(100, 140), comfort=(0.05, 0.16), ground="dirt", green=0.08, cars=0.35,
                  streets=("Rua do Cais", "Beco do Ferro", "Rua Baixa", "Travessa do Porto", "Rua da Maré")),
    "velha": _st(tier=0, sizes=((11, 10), (12, 10), (11, 9)), arch="townhouse", kw=dict(roofType="gable", height=3.0, trim="#F3E9D2"), floors=(1, 2),
                 walls=("#D9B48A", "#C9A07A", "#E3C9A0", "#B9886A", "#D8C3A8", "#C2A890"), roofs=("#8A4A32", "#7A3E2E", "#6B4A3A", "#9A5A3E"),
                 floor=("#B8946E", "#C4A27C"), rent=(210, 290), comfort=(0.3, 0.42), ground="yard", green=0.2, cars=0.3,
                 streets=("Rua do Mercado", "Rua da Matriz", "Largo Velho", "Rua dos Ofícios", "Travessa do Sino")),
    "medio": _st(tier=1, sizes=((13, 11), (15, 11), (14, 12)), arch="", kw=dict(roofType="gable", height=2.9, trim="#FFFFFF"), floors=(1, 2),
                 walls=("#F6EBD9", "#DCE8F0", "#F3E0C9", "#EFE3CF", "#D9E6DA", "#F1D9CF", "#DDE3F0"), roofs=("#8C4B3A", "#46576B", "#7E5A3B", "#3F6B57", "#8A4B45"),
                 floor=("#C9A27A", "#C9A982", "#BF9C77"), rent=(350, 430), comfort=(0.48, 0.6), ground="yard", green=0.4, cars=0.4,
                 streets=("Alameda Oak", "Alameda Pine", "Alameda Linden", "Alameda Maple", "Alameda Cedar", "Alameda Birch")),
    "lago": _st(tier=1, sizes=((14, 12), (15, 11), (13, 12)), arch="cottage", kw=dict(roofType="gable", height=3.0, trim="#F7F4EC"), floors=(1, 2),
                walls=("#E7EEF0", "#DCE9E2", "#F2EAD8", "#E9DFD0", "#D5E3EA", "#EDE6DA"), roofs=("#3E5F6E", "#4A6B5A", "#5A5F6B", "#6E5A4A"),
                floor=("#CDB08A", "#C4A882"), rent=(460, 580), comfort=(0.6, 0.72), ground="lawn", green=0.5, cars=0.4,
                streets=("Alameda do Lago", "Rua das Garças", "Alameda das Águas", "Rua do Píer", "Alameda dos Salgueiros")),
    "nobre": _st(tier=2, sizes=((17, 13), (16, 13), (18, 14)), arch="villa", kw=dict(roofType="gable", height=3.2, trim="#FFFFFF"), floors=(2, 2),
                 walls=("#F7F3EA", "#F2ECE0", "#E9E4EC", "#EDEBE6", "#E8E2D6", "#F1EEE8"), roofs=("#4A4F57", "#3F4A45", "#5A4A5E", "#6B5B4B", "#3D4652"),
                 floor=("#C8A77E", "#C3A27C"), rent=(1500, 1800), comfort=(0.9, 1.0), ground="lawn", green=0.55, cars=0.5, pools=0.5, hedges=True,
                 streets=("Avenida Golden", "Alameda dos Jardins", "Alameda das Magnólias", "Rua do Mirante", "Alameda Imperial")),
    "colina": _st(tier=2, sizes=((18, 13), (17, 14), (16, 13)), arch="modern", kw=dict(roofType="flat", height=3.3, trim="#2E2E2E"), floors=(2, 3),
                  walls=("#FAFAF7", "#ECEEF0", "#E6E1D8", "#DADFE2", "#F3F1EC"), roofs=("#2F3438", "#3A3F44", "#4A4640"),
                  floor=("#BFA98A", "#C9B79A"), rent=(1600, 2100), comfort=(0.92, 1.0), ground="lawn", green=0.45, cars=0.5, pools=0.7, hedges=True,
                  streets=("Rua do Horizonte", "Alameda do Alto", "Rua das Nuvens", "Alameda Panorama")),
    "comercial": _st(tier=1, sizes=((12, 11), (13, 12)), arch="apartment", kw=dict(roofType="flat", height=3.0), floors=(5, 10), block=True,
                     walls=("#E8E1D8", "#E4DCCF", "#D5DEE6", "#E9E6E0", "#DDD6CC"), roofs=("#6F6A66", "#7A6A5C", "#55606E", "#4C5560"),
                     floor=("#CDBBA3", "#C8B79E"), rent=(240, 330), comfort=(0.36, 0.5), ground="path", green=0.12, cars=0.5,
                     streets=("Edifício Metro", "Edifício Plaza", "Edifício Lincoln", "Edifício Horizon", "Edifício Union", "Edifício Atlas", "Edifício Mercury")),
    "industrial": _st(tier=0, sizes=((11, 9), (12, 9)), arch="humble", kw=dict(roofType="flat", height=2.8, trim="#E6E0D4"), floors=(1, 1),
                      walls=("#D6CFC2", "#C4CBD0", "#D9C9B0"), roofs=("#6A6560", "#59636B", "#7B6A58"), floor=("#C2B299", "#B9AD98"),
                      rent=(130, 170), comfort=(0.14, 0.22), ground="dirt", green=0.12, cars=0.3, streets=("Rua da Fundição", "Rua dos Operários", "Rua do Trilho")),
    "arredores": _st(tier=0, sizes=((11, 9), (12, 10)), arch="", kw=dict(roofType="gable", height=2.8, trim="#FFFFFF"), floors=(1, 1),
                     walls=("#EFE6D2", "#DDE6D2", "#E9D9C4"), roofs=("#8C5A3C", "#5F7352", "#70606A"), floor=("#CDB893", "#C4AE8C"),
                     rent=(140, 185), comfort=(0.2, 0.3), ground="yard", green=0.45, cars=0.25, streets=("Estrada do Campo", "Rua da Estação")),
    # ---- Coral Bay, the town by the sea: whitewash, bright frames and clay tiles in the village; white blocks with
    # coloured balconies on the seafront; low pale villas with pools under the palms
    "orla": _st(tier=1, sizes=((12, 11), (13, 12), (13, 11)), arch="resort", kw=dict(roofType="flat", height=3.1), floors=(3, 6), block=True,
                walls=("#FBF8F1", "#F6F1E6", "#F3F6F7", "#FFF7EC", "#F1F4EE"), roofs=("#D9D2C4", "#C9C3B6", "#E0D6C2"),
                trims=("#2F9FB0", "#E8795B", "#F0B93A", "#3B7FC4", "#3FA98A"),
                floor=("#D6C3A2", "#CDB898"), rent=(420, 560), comfort=(0.55, 0.72), ground="path", green=0.2, cars=0.45,
                streets=("Avenida Beira-Mar", "Edifício Maré Alta", "Edifício Atlântico", "Edifício Coral", "Edifício Brisa", "Edifício Sol Nascente")),
    "vila": _st(tier=0, sizes=((11, 9), (12, 10), (10, 10), (12, 9)), arch="coastal", kw=dict(roofType="gable", height=2.8), floors=(1, 2),
                walls=("#FBF7EE", "#F7F1E3", "#FDF3D8", "#F6E3D6", "#E4F1F0", "#FFFDF8", "#F9E9C9"), roofs=("#C7673F", "#B85A3A", "#D0784A", "#A9532F"),
                trims=("#2F74C0", "#2FA3A0", "#E0A52E", "#D9654A", "#3E9A62", "#7A5AA8"),
                floor=("#CFAE86", "#D6BC96"), rent=(190, 260), comfort=(0.28, 0.42), ground="yard", green=0.4, cars=0.25,
                streets=("Rua dos Pescadores", "Rua da Maré", "Travessa das Redes", "Rua do Farol", "Rua das Conchas", "Travessa da Âncora")),
    "palmar": _st(tier=2, sizes=((17, 13), (16, 13), (18, 13)), arch="resort", kw=dict(roofType="flat", height=3.3), floors=(1, 2),
                  walls=("#FBF9F3", "#F5F0E4", "#EFF3F2", "#FAF3E6"), roofs=("#E3DCCB", "#D2CCBE", "#C8BFAE"),
                  trims=("#2F9FB0", "#C98A4B", "#3FA98A", "#E8795B"),
                  floor=("#D2BE9C", "#C9B48F"), rent=(1300, 1700), comfort=(0.88, 1.0), ground="lawn", green=0.55, cars=0.5, pools=0.85, hedges=True,
                  streets=("Alameda dos Coqueiros", "Alameda do Coqueiral", "Rua da Enseada", "Alameda Maresia")),
    "porto": _st(tier=0, sizes=((11, 9), (12, 10)), arch="coastal", kw=dict(roofType="gable", height=2.8), floors=(1, 1),
                 walls=("#F7F1E3", "#FBF7EE", "#E4F1F0"), roofs=("#B85A3A", "#C7673F"), trims=("#2F74C0", "#2FA3A0", "#E0A52E"),
                 floor=("#CFAE86", "#D6BC96"), rent=(170, 220), comfort=(0.24, 0.34), ground="yard", green=0.45, cars=0.3,
                 streets=("Estrada da Baía", "Rua do Porto")),
    # ---- Silverpine, the town in the snow: chalets with a stone base, white render and dark timber under steep roofs
    # in the village; log cabins among the firs; big timber lodges at the foot of the mountain
    "chales": _st(tier=1, sizes=((12, 10), (13, 11), (12, 11)), arch="alpine", kw=dict(roofType="gable", height=3.0), floors=(1, 2),
                  walls=("#F4EFE6", "#EFE8DA", "#F7F3EA", "#E9E1D2", "#F2E9D8"), roofs=("#5B4636", "#4A3B30", "#6B5140", "#3E3A38"),
                  trims=("#5A3E2B", "#6B4A2F", "#4A3424", "#7A2E2A", "#2F5A44"),
                  floor=("#B98E62", "#C49A6C"), rent=(380, 520), comfort=(0.5, 0.66), ground="yard", green=0.5, cars=0.3,
                  streets=("Rua dos Abetos", "Rua da Neve", "Travessa do Teleférico", "Rua do Lago Gelado", "Alameda do Pico", "Rua da Lareira")),
    "cabanas": _st(tier=0, sizes=((11, 9), (12, 9), (10, 10)), arch="cabin", kw=dict(roofType="gable", height=2.8), floors=(1, 1),
                   walls=("#8A6242", "#7A5538", "#96704C", "#6E4C32", "#A07850"), roofs=("#4A3B30", "#3E3A38", "#5B4636"),
                   trims=("#3E2C1E", "#7A2E2A", "#2F5A44", "#33506B"),
                   floor=("#A9825A", "#B58E64"), rent=(170, 240), comfort=(0.26, 0.4), ground="yard", green=0.75, cars=0.2,
                   streets=("Trilha do Urso", "Trilha da Lenha", "Caminho do Bosque", "Trilha do Cervo", "Caminho da Coruja")),
    "pico": _st(tier=2, sizes=((15, 12), (16, 12)), arch="alpine", kw=dict(roofType="gable", height=3.2), floors=(2, 2),
                walls=("#F4EFE6", "#EFE8DA", "#F7F3EA"), roofs=("#4A3B30", "#3E3A38", "#5B4636"), trims=("#5A3E2B", "#4A3424", "#7A2E2A"),
                floor=("#B98E62", "#C49A6C"), rent=(1100, 1500), comfort=(0.85, 1.0), ground="yard", green=0.7, cars=0.3,
                streets=("Alameda do Cume", "Caminho do Teleférico")),
    # ---- Willow Creek, the town in the country: clapboard farmhouses with a porch, timber shop fronts with a false
    # front on Main Street, red barns among the fields
    "vilarejo": _st(tier=1, sizes=((12, 10), (13, 10), (12, 11)), arch="farmhouse", kw=dict(roofType="gable", height=2.9, trim="#FFFFFF"), floors=(1, 2),
                    walls=("#F7F4EA", "#E9EEE4", "#F3E7C9", "#E3ECF2", "#F2DDD3", "#EDE7D6"), roofs=("#6E7780", "#7C3F33", "#58656E", "#5E6B4A", "#8A5A40"),
                    floor=("#C4A27C", "#CDAE86"), rent=(230, 320), comfort=(0.36, 0.52), ground="yard", green=0.5, cars=0.3,
                    streets=("Main Street", "Rua da Estação", "Rua do Celeiro", "Rua do Moinho", "Rua da Feira", "Travessa do Riacho")),
    "sitios": _st(tier=1, sizes=((14, 11), (13, 11), (15, 11)), arch="farmhouse", kw=dict(roofType="gable", height=3.0, trim="#FFFFFF"), floors=(1, 2),
                  walls=("#F7F4EA", "#F3E7C9", "#E9EEE4", "#F5EBD9"), roofs=("#7C3F33", "#6E7780", "#5E6B4A", "#8A5A40"),
                  floor=("#C4A27C", "#CDAE86"), rent=(260, 360), comfort=(0.42, 0.58), ground="yard", green=0.55, cars=0.25,
                  streets=("Estrada do Pomar", "Estrada do Salgueiro", "Estrada da Colina", "Estrada do Lago")),
    "fazendas": _st(tier=1, sizes=((14, 11), (15, 11)), arch="farmhouse", kw=dict(roofType="gable", height=3.0, trim="#FFFFFF"), floors=(2, 2),
                    walls=("#F7F4EA", "#F3E7C9", "#F5EBD9"), roofs=("#7C3F33", "#6E7780", "#5E6B4A"),
                    floor=("#C4A27C", "#CDAE86"), rent=(300, 420), comfort=(0.5, 0.64), ground="yard", green=0.4, cars=0.2,
                    streets=("Estrada das Fazendas",)),
}
COAST = ("orla", "vila", "palmar", "porto")
SNOW = ("chales", "cabanas", "pico")
FARM = ("vilarejo", "sitios", "fazendas")
COLOR_WORDS = ("bege", "azul", "verde", "rosa", "amarela", "lilás", "creme", "clara", "cinza", "branca", "laranja", "marrom")
BRANDS = ("Aurora", "Bluebird", "Cedar", "Delta", "Echo", "Falcon", "Garnet", "Harbor", "Iris", "Juniper", "Kestrel", "Lotus", "Meridian", "Nova", "Olive", "Pearl",
          "Quartz", "Raven", "Sage", "Terra", "Umber", "Vista", "Willow", "Zenith", "Amber", "Breeze", "Comet", "Dune", "Ember", "Fern", "Glacier", "Halo", "Indigo",
          "Jade", "Koi", "Lumen", "Mosaic", "Nimbus", "Onyx", "Prism", "Quill", "Ridge", "Solstice", "Tide", "Unity", "Velvet", "Wren", "Yarrow", "Atlas", "Beacon",
          "Cobalt", "Drift", "Elm", "Flint", "Grove", "Hearth", "Ivy", "Jasper", "Kite", "Lark", "Mint", "North", "Orbit", "Pine", "Reef", "Stone", "Thistle", "Vale")
# type -> (name prefix, footprint, facade args)
KIND = {
    "bakery": ("Padaria", (10, 9)), "pharmacy": ("Farmácia", (10, 9)), "supermarket": ("Supermercado", (16, 11)), "convenience": ("Mercadinho", (11, 9)),
    "bar": ("Bar", (11, 9)), "cafe": ("Café", (10, 9)), "restaurant": ("Restaurante", (12, 10)), "pizzeria": ("Pizzaria", (12, 10)), "ice_cream": ("Sorveteria", (9, 8)),
    "gym": ("Academia", (13, 10)), "barber": ("Barbearia", (9, 8)), "salon": ("Salão", (10, 9)), "laundromat": ("Lavanderia", (9, 8)), "shop": ("Loja", (11, 9)),
    "clothing_store": ("Boutique", (11, 9)), "bookstore": ("Livraria", (11, 9)), "hardware": ("Ferragens", (11, 9)), "pet_shop": ("Pet shop", (10, 9)),
    "butcher": ("Açougue", (9, 8)), "greengrocer": ("Hortifruti", (9, 8)), "stationery": ("Papelaria", (10, 8)), "electronics_store": ("Eletrônicos", (12, 9)),
    "toy_store": ("Brinquedos", (11, 9)), "furniture_store": ("Móveis", (14, 10)), "vet": ("Veterinária", (11, 9)), "health_post": ("Posto de saúde", (12, 10)),
    "clinic": ("Clínica", (13, 11)), "bank": ("Banco", (13, 10)), "tech": ("Estúdio de software", (13, 11)), "coworking": ("Coworking", (13, 11)),
    "office_law": ("Advocacia", (12, 10)), "accounting": ("Contabilidade", (12, 10)), "agency": ("Agência", (12, 10)), "realestate": ("Imobiliária", (11, 9)),
    "newsroom": ("Jornal", (13, 11)), "hotel": ("Hotel", (15, 12)), "gas_station": ("Posto", (11, 8)), "internet_cafe": ("Cyber café", (11, 9)),
    "garage": ("Oficina", (13, 10)), "spa": ("Spa", (13, 10)), "community_center": ("Centro comunitário", (13, 10)), "daycare": ("Creche", (12, 10)),
    "library": ("Biblioteca", (14, 11)), "museum": ("Galeria", (14, 11)), "police": ("Posto policial", (12, 10)), "fire_station": ("Bombeiros", (14, 11)),
    "post_office": ("Correio", (11, 9)), "nightclub": ("Clube", (14, 11)), "pawn_shop": ("Penhores", (10, 9)), "warehouse": ("Armazém", (20, 14)),
    "factory": ("Fábrica", (22, 15)), "scrapyard": ("Ferro-velho", (14, 11)), "school": ("Escola", (18, 13)),
    # Places that take the lot of another kind ("jewelry@restaurant" in MIX): the footprint is the other's, so nothing around moves.
    "jewelry": ("Joalheria", (10, 9)), "car_dealer": ("Concessionária", (12, 10)), "central_bank": ("Banco Central", (13, 11)),
    "parliament": ("Assembleia Nacional", (13, 11)), "palace": ("Palácio do Governo", (15, 12)), "city_hall": ("Prefeitura", (13, 10)),
}
# Institutions with a name of their own instead of a brand ({town} is the city they stand in).
PROPER = {"central_bank": "Banco Central", "parliament": "Assembleia Nacional", "palace": "Palácio do Governo", "city_hall": "Prefeitura de {town}"}
TOWN_OF = {}
for _s in ("orla", "vila", "palmar", "porto"): TOWN_OF[_s] = "Coral Bay"
for _s in ("chales", "cabanas", "pico"): TOWN_OF[_s] = "Silverpine"
for _s in ("vilarejo", "sitios", "fazendas"): TOWN_OF[_s] = "Willow Creek"
OFFICE = {"tech", "coworking", "office_law", "accounting", "agency", "newsroom", "bank", "hotel", "clinic", "central_bank", "parliament", "city_hall"}
SHOP_COLORS = (("#F6E2C0", "#B5743E"), ("#E3F2E6", "#3E9C6A"), ("#DDE6F0", "#3B5B8C"), ("#F5DCDC", "#A33B3B"), ("#E9F3D6", "#6E9E3A"), ("#FFD1A6", "#D9534F"),
               ("#E3D0F2", "#8667A8"), ("#F7F3EA", "#3FA7A0"), ("#E7C9A9", "#7A4A2E"), ("#D7ECF5", "#4A9CC2"), ("#F4EFE4", "#3E4A3D"), ("#EFE3CF", "#C58A2A"))
# what a neighbourhood of each class has besides houses (in order of importance)
MIX = {
    "pobre": "convenience bakery bar pharmacy barber laundromat butcher greengrocer restaurant shop gym internet_cafe garage hardware ice_cream pizzeria "
             "health_post community_center daycare pet_shop stationery car_dealer@bar convenience police".split(),
    "gangue": "bar convenience pawn_shop internet_cafe garage barber restaurant shop laundromat bar gym pizzeria hardware pharmacy".split(),
    "velha": "bakery cafe restaurant bar bookstore pharmacy shop clothing_store barber salon stationery hardware museum library post_office pizzeria "
             "greengrocer butcher convenience ice_cream toy_store bank community_center gym".split(),
    "medio": "supermarket bakery cafe pizzeria restaurant bar pharmacy gym salon barber pet_shop vet bookstore stationery hardware clothing_store ice_cream bank "
             "clinic laundromat car_dealer@toy_store electronics_store coworking daycare police fire_station".split(),
    "lago": "cafe restaurant bakery supermarket pharmacy gym spa salon bookstore pet_shop vet ice_cream clothing_store bar pizzeria clinic bank library".split(),
    "nobre": "restaurant cafe spa gym clothing_store salon bookstore pharmacy vet bank agency furniture_store palace@hotel clinic museum jewelry@restaurant cafe bakery "
             "electronics_store toy_store".split(),
    "colina": "restaurant cafe spa clothing_store gym bakery pharmacy bank museum salon vet agency hotel".split(),
    "comercial": "tech office_law accounting agency newsroom realestate coworking bank hotel restaurant cafe bar nightclub clothing_store electronics_store "
                 "bookstore pharmacy convenience gym clinic jewelry@restaurant cafe central_bank@tech parliament@coworking shop pizzeria supermarket bakery police".split(),
    "industrial": "warehouse factory garage restaurant bar convenience hardware warehouse gas_station".split(),
    "arredores": "gas_station restaurant hotel convenience".split(),
    "orla": "hotel restaurant bar cafe ice_cream clothing_store nightclub spa shop convenience pharmacy pizzeria gym bakery bank "
            "hotel restaurant bar cafe ice_cream shop restaurant city_hall@hotel bookstore salon toy_store pizzeria car_dealer@bar cafe electronics_store".split(),
    "vila": "bakery convenience bar restaurant greengrocer butcher pharmacy barber shop hardware laundromat cafe health_post community_center police "
            "bookstore pet_shop supermarket ice_cream post_office".split(),
    "palmar": "restaurant spa cafe clothing_store gym bank vet jewelry@salon museum bakery".split(),
    "porto": "hotel restaurant gas_station convenience garage warehouse".split(),
    "chales": "bakery cafe restaurant convenience pharmacy bar clothing_store supermarket barber bookstore health_post police hardware ice_cream "
              "car_dealer@pizzeria salon gym bank post_office city_hall@laundromat".split(),
    "cabanas": "convenience bar hardware garage cafe".split(),
    "pico": "restaurant cafe clothing_store spa bar shop".split(),
    "vilarejo": "shop restaurant bar bakery hardware pharmacy bank post_office greengrocer butcher barber cafe convenience health_post police "
                "garage gas_station clothing_store salon vet city_hall@bookstore community_center car_dealer@ice_cream".split(),
    "sitios": "convenience greengrocer vet garage".split(),
    "fazendas": "warehouse greengrocer".split(),
}
COUNT = collections.Counter()
BRAND_AT = [0]

BRAND_TAILS = ("Lane", "Corner", "House", "Point", "Yard", "Bay", "Hill", "Square", "Row", "Garden", "Bridge", "Harbor", "Field", "Court", "Park")

def brand():
    """A name no other establishment has: single words first, then two-word names."""
    BRAND_AT[0] += 1
    n = BRAND_AT[0] - 1
    word = BRANDS[(n * 37) % len(BRANDS)]
    if n < len(BRANDS): return word
    return word + " " + BRAND_TAILS[(n // len(BRANDS) - 1 + n * 7) % len(BRAND_TAILS)]

def shop_item(sector, ptype):
    """A new establishment of the given kind, dressed for the neighbourhood's class."""
    like = ptype
    if "@" in ptype: ptype, like = ptype.split("@")   # takes the lot another kind would have had
    prefix, (w, d) = KIND[ptype][0], KIND[like][1]
    COUNT[sector + ptype] += 1
    st = STYLE[sector]
    b = brand()
    name = prefix + " " + b
    if ptype in PROPER: name = b = PROPER[ptype].format(town=TOWN_OF.get(sector, ""))
    elif ptype == "car_dealer" and sector in ("pobre", "vilarejo"): name = "Revenda de usados " + b
    pid = gen_place("g_%s_%s_%d" % (sector, ptype, COUNT[sector + ptype]), name, ptype, sector)
    n = BRAND_AT[0]
    wall, roof = SHOP_COLORS[n % len(SHOP_COLORS)]
    kw = dict(height=3.3, wall=wall, roof=roof, floor="#D9CDB8", sign=b, roofType="flat")
    if sector in ("gangue", "industrial"): kw.update(wall=st["walls"][n % len(st["walls"])], roof=st["roofs"][n % len(st["roofs"])], trim="#BDB6AA")
    if sector in ("nobre", "colina", "lago"): kw.update(wall=("#F4EFE4", "#EDEBE6", "#2E2B2A", "#F1EEE8")[n % 4], roof=("#3E4A3D", "#B08D57", "#B23A3A", "#4A4F57")[n % 4], trim="#C9A45C", height=3.6)
    if sector == "velha": kw.update(wall=st["walls"][n % len(st["walls"])], roof=st["roofs"][n % len(st["roofs"])], roofType="gable", trim="#F3E9D2")
    if ptype in OFFICE or sector == "comercial":
        tall = sector == "comercial"
        kw.update(style="office" if ptype in OFFICE else "", floors=(3 + n % 7) if tall and ptype in OFFICE else (2 + n % 2) if ptype in OFFICE else 1)
        if ptype == "hotel": kw.update(style="tower" if tall else "apartment", floors=8 + n % 6 if tall else 4)
    if ptype in ("factory", "warehouse"): kw.update(height=5.0, style="office", roofType="sawtooth" if ptype == "factory" else "vault")
    if sector in COAST:
        # by the sea every front is whitewashed, with frames in one bright colour; the seafront and the villas build flat
        low = sector in ("vila", "porto")
        kw.update(wall=st["walls"][n % len(st["walls"])], roof=st["roofs"][n % len(st["roofs"])], trim=st["trims"][n % len(st["trims"])],
                  roofType="gable" if low else "flat", style="coastal" if low else "resort", height=3.2 if low else 3.5)
        kw.pop("floors", None)
        if ptype == "hotel": kw.update(style="resort", roofType="flat", floors=(5 + n % 4) if sector == "orla" else 3)
        elif ptype in OFFICE: kw.update(floors=2)
        if ptype == "warehouse": kw.update(style="coastal", roofType="vault", height=4.6)
    if sector in SNOW:
        # in the snow every front is a chalet: render over a stone base, dark timber above and a steep roof
        kw.update(wall=st["walls"][n % len(st["walls"])], roof=st["roofs"][n % len(st["roofs"])], trim=st["trims"][n % len(st["trims"])],
                  roofType="gable", style="cabin" if sector == "cabanas" else "alpine", height=3.3)
        kw.pop("floors", None)
        if ptype == "hotel": kw.update(floors=3)
        elif ptype in OFFICE or ptype in ("restaurant", "spa"): kw.update(floors=2)
    if sector in FARM:
        # on Main Street the shops are timber boxes behind a tall false front; what serves the farms is a barn
        fronts = (("#B5523B", "#6B3A2E"), ("#E9DFC6", "#7A5A3C"), ("#7E9A8A", "#3E5A4E"), ("#D9B56A", "#7A5A2E"), ("#8FA7BD", "#3E5670"), ("#C98F6B", "#6B4630"),
                  ("#F2EEE2", "#5A6470"), ("#A9B97A", "#55693A"))
        wall, trim = fronts[n % len(fronts)]
        kw.update(wall=wall, roof=("#6E7780", "#7C3F33", "#58656E")[n % 3], trim=trim, roofType="gable", style="frontier", height=3.4)
        kw.pop("floors", None)
        if ptype in ("warehouse", "garage"): kw.update(style="barn", wall=("#A63C2E", "#8E3428", "#B0563A")[n % 3], trim="#F4EFE2", height=4.4)
        elif ptype in ("bank", "hotel", "community_center"): kw.update(floors=2)
    if ptype in ("supermarket", "garage", "factory", "warehouse", "hotel", "bank", "clinic", "nightclub", "fire_station"): return Q(pid, w, d, dw=2, **kw)
    return Q(pid, w, d, **kw)

def occupied(city):
    """Cells already taken by anything painted or built."""
    cells = road_cells(city) | set(city.walks)
    for group in (city.ground, city.cross, city.late, city.buildings, city.areas):
        for r in group:
            for i in range(r["x"], r["x"] + r["w"]):
                for j in range(r["z"], r["z"] + r["d"]): cells.add((i, j))
    return cells

def free_rects(city, x0, z0, x1, z1, min_w=9, min_d=9):
    """Empty land inside a region, as rectangles."""
    taken = occupied(city)
    used, rects = set(), []
    for j in range(z0, z1):
        for i in range(x0, x1):
            if (i, j) in taken or (i, j) in used: continue
            w = 1
            while i + w < x1 and (i + w, j) not in taken and (i + w, j) not in used: w += 1
            d = 1
            while j + d < z1 and all((i + k, j + d) not in taken and (i + k, j + d) not in used for k in range(w)): d += 1
            for a in range(w):
                for c in range(d): used.add((i + a, j + c))
            if w >= min_w and d >= min_d: rects.append((i, j, w, d))
    return rects

def street_sides(city, x, z, w, d):
    """How much of each side of a block runs along a sidewalk."""
    s = {}
    s["S"] = sum(1 for i in range(x, x + w) if (i, z - 1) in city.walks) / w
    s["N"] = sum(1 for i in range(x, x + w) if (i, z + d) in city.walks) / w
    s["W"] = sum(1 for j in range(z, z + d) if (x - 1, j) in city.walks) / d
    s["E"] = sum(1 for j in range(z, z + d) if (x + w, j) in city.walks) / d
    return s

def new_home(city, sector, x, z, w, d, door):
    st = STYLE[sector]
    COUNT[sector] += 1
    n = COUNT[sector]
    wi = int(h01(x, z, 3) * len(st["walls"])) % len(st["walls"])
    wall = st["walls"][wi]
    roof = st["roofs"][int(h01(x, z, 5) * len(st["roofs"])) % len(st["roofs"])]
    floor = st["floor"][n % len(st["floor"])]
    street = st["streets"][(z // 28 + x // 44) % len(st["streets"])]
    block = st.get("block", False)
    rentable = n % 3 == 0 or (block and n % 3 == 1)
    family = not rentable and h01(x, z, 9) < 0.7
    rent = round(st["rent"][0] + (st["rent"][1] - st["rent"][0]) * h01(x, z, 11))
    comfort = round(st["comfort"][0] + (st["comfort"][1] - st["comfort"][0]) * h01(x, z, 11), 2)
    kw = dict(st["kw"])
    f0, f1 = st["floors"]
    floors = f0 + int(h01(x, z, 13) * (f1 - f0 + 1)) % (f1 - f0 + 1)
    if floors > 1: kw["floors"] = floors
    number = 10 + n * 2
    if st.get("trims"): kw["trim"] = st["trims"][int(h01(x, z, 17) * len(st["trims"])) % len(st["trims"])]
    if block:
        kw["style"] = st["arch"] or ("tower" if floors >= 8 else "apartment")
        name = ("Apartamento para alugar, " if rentable else "Apartamento, ") + street + " " + str(number)
    else:
        if st["arch"]: kw["style"] = st["arch"]
        big = "Mansão" if st["tier"] >= 2 else "Sobrado" if floors > 1 else "Casa"
        name = big + (" para alugar, " if rentable else ", ") + street + " " + str(number)
    pid = gen_place("g_%s_casa_%d" % (sector, n), name, "home", sector, rent=rent, comfort=comfort, **({"rentable": True} if rentable else {}))
    return home(city, pid, x, z, w, d, st["tier"], family=family, player_bed=rentable, kids=family and h01(x, z, 15) < 0.6, door=door,
                dw=2 if st["tier"] >= 2 else 1, wall=wall, roof=roof, floor=floor, **kw)

def put(city, sector, item, x, z, w, d, door):
    """Builds one queued establishment on its lot."""
    kw = dict(item.get("kw", {}))
    places[item["pid"]]["district"] = sector      # companies that used to be "elsewhere in town" now have an address
    return shop(city, item["pid"], x, z, w, d, door=door, dw=item.get("dw", 1), **kw)

def dress_lot(city, sector, bx, bz, bw, bd, door, lot):
    """What stands around a house says who lives there: pool and hedges uptown, a car in front, bare yards downhill."""
    st = STYLE[sector]
    lx, lz, lw, ld = lot
    h = h01(bx, bz, 31)
    if st.get("pools") and h < st["pools"]:
        # the pool goes behind the house, where the lot has room
        if door in "SN" and ld - bd >= 6:
            pz = bz + bd + 1 if door == "S" else lz + 1
            if pz + 3 <= lz + ld and pz >= lz: city.zone("pool", bx + 2, pz, min(5, bw - 4), 3)
        elif door in "WE" and lw - bd >= 6:
            px = bx + bw + 1 if door == "W" else lx + 1
            if px + 3 <= lx + lw and px >= lx: city.zone("pool", px, bz + 2, 3, min(5, bd - 4))
    if st.get("hedges"):
        for k in range(0, (lw if door in "SN" else ld), 2):
            if door == "S": city.prop("hedge", lx + k + 0.5, lz + ld - 0.5)
            elif door == "N": city.prop("hedge", lx + k + 0.5, lz + 0.5)
            elif door == "W": city.prop("hedge", lx + lw - 0.5, lz + k + 0.5)
            else: city.prop("hedge", lx + 0.5, lz + k + 0.5)

def lot_row(city, sector, x0, z0, length, depth, door, queue, homes=True):
    """One row of lots along a street. (x0, z0) is the corner of the strip; `length` runs along the street."""
    t = 1
    gap = 3 if STYLE[sector]["tier"] >= 2 else 2
    while t < length - 8:
        room = length - 1 - t
        item = next((q for q in queue if q["w"] <= room and q["d"] <= depth - 2), None)
        if item is not None:
            queue.remove(item)
            w, d = item["w"], item["d"]
        elif homes:
            sizes = STYLE[sector]["sizes"]
            fits = [sz for sz in sizes if sz[0] <= room and sz[1] <= depth - 2]
            if not fits: break
            w, d = fits[int(h01(x0 + t, z0, 21) * len(fits)) % len(fits)]
        else: break
        # the building stands one cell back from the sidewalk; the rest of the lot is its yard
        if door == "S": bx, bz, bw, bd, lot = x0 + t, z0 + 1, w, d, (x0 + t - 1, z0, w + 2, depth)
        elif door == "N": bx, bz, bw, bd, lot = x0 + t, z0 + depth - 1 - d, w, d, (x0 + t - 1, z0, w + 2, depth)
        elif door == "W": bx, bz, bw, bd, lot = x0 + 1, z0 + t, d, w, (x0, z0 + t - 1, depth, w + 2)
        else: bx, bz, bw, bd, lot = x0 + depth - 1 - d, z0 + t, d, w, (x0, z0 + t - 1, depth, w + 2)
        if item is not None: put(city, sector, item, bx, bz, bw, bd, door)
        else:
            new_home(city, sector, bx, bz, bw, bd, door)
            dress_lot(city, sector, bx, bz, bw, bd, door, lot)
        t += w + (gap if item is None else 3)

def fill(city, sector, x0, z0, x1, z1, queue=None, homes=True, row_depth=None, double=True):
    """Fills the empty land of a region with rows of lots facing its streets; `queue` holds what must be built first."""
    queue = queue if queue is not None else []
    st = STYLE[sector]
    need = max(s[1] for s in st["sizes"]) + 3
    row_depth = row_depth or need
    for (x, z, w, d) in free_rects(city, x0, z0, x1, z1):
        sides = street_sides(city, x, z, w, d)
        city.zone(st["ground"], x, z, w, d)
        horiz = [s for s in "SN" if sides[s] >= 0.6]
        vert = [s for s in "WE" if sides[s] >= 0.6]
        if horiz and (w >= d or not vert):
            if double and len(horiz) == 2 and d >= 2 * (need - 1):
                half = min(row_depth, d // 2)
                lot_row(city, sector, x, z, w, half, "S", queue, homes)
                lot_row(city, sector, x, z + d - half, w, half, "N", queue, homes)
            else:
                door = horiz[0] if len(horiz) == 1 else ("S" if sides["S"] >= sides["N"] else "N")
                dep = min(d, row_depth + 6)
                lot_row(city, sector, x, z if door == "S" else z + d - dep, w, dep, door, queue, homes)
        elif vert:
            if double and len(vert) == 2 and w >= 2 * (need - 1):
                half = min(row_depth, w // 2)
                lot_row(city, sector, x, z, d, half, "W", queue, homes)
                lot_row(city, sector, x + w - half, z, d, half, "E", queue, homes)
            else:
                door = vert[0] if len(vert) == 1 else ("W" if sides["W"] >= sides["E"] else "E")
                dep = min(w, row_depth + 6)
                lot_row(city, sector, x if door == "W" else x + w - dep, z, d, dep, door, queue, homes)
    return queue

def Q(pid, w, d, **kw):
    item = {"pid": pid, "w": w, "d": d}
    if "dw" in kw: item["dw"] = kw.pop("dw")
    item["kw"] = kw
    return item

def greenery(city, x0, z0, x1, z1, seed, kinds=("tree", "bush", "tree", "flower", "tree", "bush"), chance=0.5, step=4):
    trees(city, x0, z0, x1, z1, step=step, kinds=kinds, chance=min(0.9, chance + 0.12), seed=seed)

def street_trees(city, sectors, step=14):
    """Trees in the pavement, between the lamps. Run-down and factory streets get few."""
    roads = road_cells(city)
    taken = set()
    for b in city.buildings:
        for i in range(b["x"] - 1, b["x"] + b["w"] + 1):
            for j in range(b["z"] - 1, b["z"] + b["d"] + 1): taken.add((i, j))
    for a in city.areas:
        for i in range(a["x"], a["x"] + a["w"]):
            for j in range(a["z"], a["z"] + a["d"]): taken.add((i, j))
    for p in city.props:
        for di in (-1, 0, 1):
            for dj in (-1, 0, 1): taken.add((int(p["x"]) + di, int(p["z"]) + dj))
    share = {"gangue": 0.15, "industrial": 0.3, "comercial": 0.6, "pobre": 0.55}
    def sector_at(i, j):
        for sc in sectors:
            if sc["id"] not in ("arredores", "porto", "pico", "fazendas") and sc["x"] <= i < sc["x"] + sc["w"] and sc["z"] <= j < sc["z"] + sc["d"]: return sc["id"]
        return sectors[-1]["id"]
    kinds = {"nobre": "tree_ornamental", "colina": "tree_pine", "lago": "tree_palm", "velha": "tree_shade", "medio": "tree_ipe", "comercial": "tree_ornamental",
             "orla": "tree_palm", "vila": "tree_flamboyant", "palmar": "tree_palm", "porto": "tree_palm",
             "chales": "tree_fir_snow", "cabanas": "tree_fir_snow", "pico": "tree_fir_snow",
             "vilarejo": "tree_shade", "sitios": "tree_mango", "fazendas": "tree_shade"}
    for (i, j) in sorted(city.walks):
        if (i, j) in roads or (i, j) in taken: continue
        along_x = i % step == 10 and (i, j - 1) in roads
        along_z = j % step == 10 and (i - 1, j) in roads
        if not (along_x or along_z): continue
        # keep a walking lane: the pavement must continue behind the tree
        if along_x and (i, j + 1) not in city.walks: continue
        if along_z and (i + 1, j) not in city.walks: continue
        sid = sector_at(i, j)
        if h01(i, j, 977) > share.get(sid, 0.75): continue
        city.prop(kinds.get(sid, "tree"), i + 0.5, j + 0.5)
        taken.add((i, j))

def street_lamps(city, step=14):
    """Lamps along the kerbs, at regular steps."""
    roads = road_cells(city)
    taken = set()
    for b in city.buildings:
        for i in range(b["x"] - 1, b["x"] + b["w"] + 1):
            for j in range(b["z"] - 1, b["z"] + b["d"] + 1): taken.add((i, j))
    for a in city.areas:
        for i in range(a["x"], a["x"] + a["w"]):
            for j in range(a["z"], a["z"] + a["d"]): taken.add((i, j))
    for p in city.props: taken.add((int(p["x"]), int(p["z"])))
    for (i, j) in sorted(city.walks):
        if (i, j) in roads or (i, j) in taken: continue
        if (i % step == 3 and (i, j - 1) in roads) or (j % step == 3 and (i - 1, j) in roads):
            city.prop("lamp", i + 0.5, j + 0.5, solid=False)
            taken.add((i, j))

def parked_cars(city, x0, z0, x1, z1, share, seed):
    """Cars standing by the kerb of the streets of a region (park_cars lines them up on one side)."""
    for r in city.roads:
        if r["w"] > 6 and r["d"] > 6: continue
        horiz = r["w"] >= r["d"]
        if (r["d"] if horiz else r["w"]) != 4: continue     # avenues stay clear
        a0, a1 = (max(r["x"], x0), min(r["x"] + r["w"], x1)) if horiz else (max(r["z"], z0), min(r["z"] + r["d"], z1))
        if horiz and not (z0 <= r["z"] < z1): continue
        if not horiz and not (x0 <= r["x"] < x1): continue
        for t in range(a0 + 9, a1 - 9, 11):
            if h01(t, r["x"] + r["z"], seed) < share:
                if horiz: city.prop("car", t + 0.5, r["z"] + 1.0, rot=90)
                else: city.prop("car", r["x"] + 1.0, t + 0.5, rot=0)

def crossings(city):
    """Zebra crossings at every corner where two streets meet (the hand-made cores already have theirs)."""
    have = {(c["x"], c["z"], c["w"], c["d"]) for c in city.cross}
    hs = [r for r in city.roads if r["w"] >= r["d"]]
    vs = [r for r in city.roads if r["w"] < r["d"]]
    for h in hs:
        for v in vs:
            if not (h["x"] <= v["x"] and v["x"] + v["w"] <= h["x"] + h["w"] and v["z"] <= h["z"] and h["z"] + h["d"] <= v["z"] + v["d"]): continue
            before = len(city.cross)
            city.crossing(v["x"], h["z"], w=v["w"], d=h["d"])
            fresh = [c for c in city.cross[before:] if (c["x"], c["z"], c["w"], c["d"]) not in have]
            del city.cross[before:]
            for c in fresh:
                city.cross.append(c); have.add((c["x"], c["z"], c["w"], c["d"]))

# ------------------------------------------------------------------ pieces of a neighbourhood
def take(city, x0, z0, x1, z1, w, d, pick=0):
    """A w x d piece of empty land next to a sidewalk inside a region (the pick-th that fits), or None."""
    fits = []
    for (x, z, rw, rd) in free_rects(city, x0, z0, x1, z1, min_w=w, min_d=d):
        sides = street_sides(city, x, z, rw, rd)
        if max(sides.values()) < 0.5: continue
        fits.append((x, z, rw, rd))
    if not fits: return None
    x, z, rw, rd = fits[pick % len(fits)]
    return x, z

# How much room each thing in a park takes (metres around its centre; a pair is an oval, X then Z).
ROOM = {"fountain_grand": 5.5, "fountain": 1.7, "playground": 2.7, "gazebo": 3.0, "pond": (6.0, 4.2), "picnic_table": 1.3, "rose_bed": 1.35,
        "bush_big": 1.0, "bench": 0.8, "sculpture": 1.0, "hoop": 1.5, "goal": 1.8,
        "container": (3.3, 1.5), "scrap_pile": 1.5, "pipe_stack": 1.4, "crate_stack": (1.2, 0.8), "forklift": (0.8, 1.5), "dumpster": (1.1, 0.7),
        "pallet_stack": 0.8, "barrels": 0.9, "tyre_stack": 0.8, "trash_bags": 0.8, "weeds": 0.4, "car": (1.1, 2.2)}
AVENUE_TREES = ("tree_ipe", "tree_flamboyant", "tree_shade", "tree_ornamental", "tree_mango")

HAND_PARKS = ("parque_mg", "jardim_mg", "parque_centro", "parque_gh", "jardins_gh", "parque_rv")

def room_of(kind, other="", rot=0):
    # trees keep their distance from each other; anything else only has to clear the trunk
    if kind.startswith("tree"): return (1.35, 1.35) if other.startswith("tree") else (0.5, 0.5)
    r = ROOM.get(kind, 0.55)
    r = r if isinstance(r, tuple) else (r, r)
    return (r[1], r[0]) if rot % 180 == 90 else r

def roomy(city, px, pz, kind, rot=0):
    """True when a thing of this kind fits at (px, pz) without touching what is already there."""
    for p in city.props:
        if abs(p["x"] - px) > 14 or abs(p["z"] - pz) > 14: continue
        rx, rz = room_of(kind, p["type"], rot)
        ox, oz = room_of(p["type"], kind, p.get("rot", 0))
        dx, dz = (p["x"] - px) / (rx + ox), (p["z"] - pz) / (rz + oz)
        if dx * dx + dz * dz < 1: return False
    return True

def on_grass(city, px, pz, margin=0):
    """The cell is lawn, and so is everything within the margin (keeps plants off the paths and out of the water)."""
    for dx in range(-margin, margin + 1):
        for dz in range(-margin, margin + 1):
            if zone_at(city, int(px) + dx, int(pz) + dz) not in ("lawn", "yard"): return False
    return True

def plant(city, kind, px, pz, margin=0, x0=None, z0=None, x1=None, z1=None, **kw):
    if x0 is not None and not (x0 + 0.4 <= px <= x1 - 0.4 and z0 + 0.4 <= pz <= z1 - 0.4): return False
    if not on_grass(city, px, pz, margin) or not roomy(city, px, pz, kind): return False
    city.prop(kind, px, pz, **kw)
    return True

def park(city, sector, pid, name, region, w, d, pick=0, lake=False, playground=True, seed=1):
    """A park laid out around a fountain: two gravel walks crossing at its round court, lined with trees, benches and
    lamps; rose beds; a playground, a bandstand, a picnic lawn and (in the best ones) a pond; hedges all around and
    the rest of the lawn planted thick."""
    spot = take(city, *region, w, d, pick)
    if spot is None: LOG.append(sector + ": no land for " + pid); return
    x, z = spot
    gen_place(pid, name, "park", sector)
    city.area(pid, x, z, w, d)
    city.zone("lawn", x, z, w, d)
    big = w >= 28 and d >= 22
    grand = big
    pw = 2 if min(w, d) >= 18 else 1
    cx, cz = x + w // 2, z + d // 2
    fx, fz = (cx, cz) if pw == 2 else (cx + 0.5, cz + 0.5)          # a 2-wide walk is centred on a cell corner
    z_lo, z_hi = cz - (pw - 1), cz + 1                               # the rows / columns of lawn beside the walks
    x_lo, x_hi = cx - (pw - 1), cx + 1
    city.zone("path", x, z_lo, w, pw); city.zone("path", x_lo, z, pw, d)
    if big:
        for (px, pz, a, b) in ((x + 2, z + 2, w - 4, 1), (x + 2, z + d - 3, w - 4, 1), (x + 2, z + 2, 1, d - 4), (x + w - 3, z + 2, 1, d - 4)):
            city.zone("path", px, pz, a, b)
    box = dict(x0=x, z0=z, x1=x + w, z1=z + d)
    R = 5.4 if grand else 1.5
    pond = lake and w >= 40 and d >= 28
    if pond:
        px, pz = x + w - 9.5, z + d - 8.0
        if plant(city, "pond", px, pz, margin=1, radius=3.5, radiusX=5.1, **box):
            for k in range(8):
                a = k * 0.8 + 0.4
                plant(city, "reeds" if k % 3 else "rock", px + math.cos(a) * 6.2, pz + math.sin(a) * 4.4, solid=False, **box)
    if grand: city.prop("fountain_grand", fx, fz, id="fountain_" + pid, placeId=pid, radius=2.9)
    else: city.prop("fountain", fx, fz, id="fountain_" + pid, placeId=pid, radius=1.3)

    # What each quarter of the park is for.
    if big: qx0, qx1, qz0, qz1 = x + 6.5, x + w - 6.5, z + 6.0, z + d - 6.0
    else: qx0, qx1, qz0, qz1 = x + 5.5, x + w - 5.5, z + 4.5, z + d - 4.5
    if playground: plant(city, "playground", qx0, qz0, id="playground_" + pid, placeId=pid, **box)
    if big: plant(city, "gazebo", qx1, qz0, rot=180, id="gazebo_" + pid, placeId=pid, radius=2.7, **box)
    else: plant(city, "picnic_table", qx1, qz0, id="picnic2_" + pid, placeId=pid, **box)
    plant(city, "picnic_table", qx0, qz1, id="picnic_" + pid, placeId=pid, **box)
    if big: plant(city, "picnic_table", qx0 + 3, qz1 + 1, rot=90, id="picnic3_" + pid, placeId=pid, **box)
    if big and not pond: plant(city, "sculpture", qx1, qz1, **box)

    q = 5.5 if grand else 3.0
    for sx in (-1, 1):
        for sz in (-1, 1): plant(city, "rose_bed", fx + sx * q, fz + sz * q, solid=False, **box)

    # Benches and lamps along the walks, then an avenue of one kind of tree behind them.
    n = 0
    for t in range(3, w - 3, 6):
        px = x + t + 0.5
        if abs(px - fx) < R + 1.5: continue
        up = (t // 6) % 2 == 0
        n += 1
        plant(city, "bench", px, z_hi + 0.5 if up else z_lo - 0.5, rot=0 if up else 180, id="bench_%s_%d" % (pid, n), placeId=pid, **box)
        plant(city, "lamp", px + 2, z_lo - 0.5 if up else z_hi + 0.5, solid=False, **box)
    for t in range(3, d - 3, 6):
        pz = z + t + 0.5
        if abs(pz - fz) < R + 1.5: continue
        right = (t // 6) % 2 == 0
        n += 1
        plant(city, "bench", x_hi + 0.5 if right else x_lo - 0.5, pz, rot=90 if right else 270, id="bench_%s_%d" % (pid, n), placeId=pid, **box)
        plant(city, "lamp", x_lo - 0.5 if right else x_hi + 0.5, pz + 2, solid=False, **box)
    spec = AVENUE_TREES[seed % len(AVENUE_TREES)]
    for t in range(2, w - 1, 5):
        px = x + t + 0.5
        if abs(px - fx) < R + 2: continue
        for pz in (z_lo - 2.5, z_hi + 2.5): plant(city, spec, px, pz, **box)
    for t in range(2, d - 1, 5):
        pz = z + t + 0.5
        if abs(pz - fz) < R + 2: continue
        for px in (x_lo - 2.5, x_hi + 2.5): plant(city, spec, px, pz, **box)
    park_fill(city, x, z, w, d, seed)

def park_fill(city, x, z, w, d, seed, share=0.62):
    """Clipped hedges around a park (open wherever a walk or anything else reaches the edge) and the lawn planted
    thick with trees, big shrubs, flowers and a few boulders, clear of the walks and of everything people use."""
    box = dict(x0=x, z0=z, x1=x + w, z1=z + d)
    for i in range(0, w - 1, 2):
        for hz in (z, z + d - 1):
            if on_grass(city, x + i, hz) and on_grass(city, x + i + 1, hz): plant(city, "hedge", x + i + 1.0, hz + 0.5, **box)
    for j in range(1, d - 2, 2):
        for hx in (x, x + w - 1):
            if on_grass(city, hx, z + j) and on_grass(city, hx, z + j + 1): plant(city, "hedge", hx + 0.5, z + j + 1.0, rot=90, **box)
    trees = ("tree", "tree", "tree", "tree_shade", "tree_ipe", "tree_mango", "tree_ornamental")
    for j in range(z + 1, z + d - 2, 3):
        for i in range(x + 1, x + w - 2, 3):
            if h01(i, j, seed) > share + 0.1: continue
            px, pz = i + int(h01(i, j, seed + 1) * 3) + 0.5, j + int(h01(i, j, seed + 2) * 3) + 0.5
            plant(city, trees[int(h01(px, pz, seed + 3) * len(trees)) % len(trees)], px, pz, margin=1, **box)
    under = ("bush_big", "bush_big", "bush_big", "bush", "bush", "flower", "flower", "flower", "rock")
    for j in range(z + 1, z + d - 2, 2):
        for i in range(x + 1, x + w - 2, 2):
            if h01(i, j, seed + 4) > share - 0.12: continue
            px, pz = i + int(h01(i, j, seed + 5) * 2) + 0.5, j + int(h01(i, j, seed + 6) * 2) + 0.5
            kind = under[int(h01(px, pz, seed + 7) * len(under)) % len(under)]
            plant(city, kind, px, pz, margin=1 if kind == "bush_big" else 0, solid=kind not in ("flower", "rock"), **box)

YARD_TYPES = ("factory", "warehouse", "scrapyard", "garage", "construction", "delivery", "hardware", "pawn_shop", "hideout")
YARD_BIG = ("container", "container", "pallet_stack", "crate_stack", "dumpster", "pipe_stack", "scrap_pile", "forklift", "pallet_stack", "barrels")
YARD_SMALL = ("barrels", "tyre_stack", "trash_bags", "pallet_stack", "crate_stack", "dumpster", "trash_bags", "weeds", "weeds")
FOOT = {"container": (3, 1), "scrap_pile": (1, 1), "pipe_stack": (1, 1), "crate_stack": (1, 0), "forklift": (0, 1), "dumpster": (1, 0)}

def yards(city, sectors):
    """Bare ground is never empty for long. Behind and beside factories, warehouses and workshops: containers,
    pallets, crates, drums, skips, pipes, scrap and a forklift, leaving the front and a walkway along the walls
    clear. On every dirt lot: weeds, and in the rough parts of town old tyres and rubbish bags too."""
    grid = {}
    for zz in city.ground:
        for i in range(zz["x"], zz["x"] + zz["w"]):
            for j in range(zz["z"], zz["z"] + zz["d"]): grid[(i, j)] = zz["kind"]
    for c in city.walks: grid[c] = "sidewalk"
    for r in city.roads + city.cross:
        for i in range(r["x"], r["x"] + r["w"]):
            for j in range(r["z"], r["z"] + r["d"]): grid[(i, j)] = r["kind"]
    for b in city.buildings:
        for i in range(b["x"] - 1, b["x"] + b["w"] + 1):
            for j in range(b["z"] - 1, b["z"] + b["d"] + 1): grid[(i, j)] = "building"
    for a in city.areas:
        for i in range(a["x"], a["x"] + a["w"]):
            for j in range(a["z"], a["z"] + a["d"]):
                if grid.get((i, j)) == "dirt": grid[(i, j)] = "area"
    def fits(i, j, kind, rot):
        fx, fz = FOOT.get(kind, (0, 0))
        if rot % 180 == 90: fx, fz = fz, fx
        return all(grid.get((i + a, j + b)) == "dirt" for a in range(-fx, fx + 1) for b in range(-fz, fz + 1))
    for b in city.buildings:
        p = places.get(b["placeId"], {})
        work = p.get("type") in YARD_TYPES
        if not work and p.get("district") != "industrial": continue
        side, seed = b["door"]["side"], b["x"] * 7 + b["z"] * 13
        for j in range(b["z"] - 8, b["z"] + b["d"] + 8):
            for i in range(b["x"] - 8, b["x"] + b["w"] + 8):
                if grid.get((i, j)) != "dirt": continue
                dx = b["x"] - i if i < b["x"] else i - (b["x"] + b["w"] - 1) if i >= b["x"] + b["w"] else 0
                dz = b["z"] - j if j < b["z"] else j - (b["z"] + b["d"] - 1) if j >= b["z"] + b["d"] else 0
                dist = max(dx, dz)
                if dist < 2 or dist > 8: continue
                if (side == "S" and j < b["z"]) or (side == "N" and j >= b["z"] + b["d"]) or (side == "W" and i < b["x"]) or (side == "E" and i >= b["x"] + b["w"]): continue
                if h01(i, j, seed) > (0.22 if dist <= 5 else 0.12): continue
                kinds = YARD_BIG if work and h01(i, j, seed + 1) < 0.6 else YARD_SMALL
                kind = kinds[int(h01(i, j, seed + 2) * len(kinds)) % len(kinds)]
                rot = 90 * int(h01(i, j, seed + 3) * 4)
                if kind == "container" and dz > dx: rot = 0          # along the wall it stands by
                elif kind == "container": rot = 90
                if not fits(i, j, kind, rot) or not roomy(city, i + 0.5, j + 0.5, kind, rot): continue
                city.prop(kind, i + 0.5, j + 0.5, rot=rot, solid=kind not in ("weeds", "trash_bags"))
    rough = [(s["x"], s["z"], s["x"] + s["w"], s["z"] + s["d"]) for s in sectors if s["id"] in ("industrial", "gangue", "pobre")]
    for (i, j), kind in sorted(grid.items()):
        if kind != "dirt": continue
        h = h01(i, j, 977)
        if h < 0.03: pick = "weeds"
        elif h < 0.04 and any(x0 <= i < x1 and z0 <= j < z1 for (x0, z0, x1, z1) in rough): pick = ("tyre_stack", "trash_bags", "trash_bags")[int(h01(i, j, 978) * 3) % 3]
        else: continue
        if roomy(city, i + 0.5, j + 0.5, pick): city.prop(pick, i + 0.5, j + 0.5, solid=False)

def plaza(city, sector, pid, name, region, w, d, pick=0, fountain=True, tree="tree_ornamental", roses=True):
    spot = take(city, *region, w, d, pick)
    if spot is None: LOG.append(sector + ": no land for " + pid); return
    x, z = spot
    gen_place(pid, name, "plaza", sector)
    city.area(pid, x, z, w, d)
    city.zone("plaza", x, z, w, d)
    for k, (px, pz, r) in enumerate(((1.5, 1.5, 0), (w - 2.5, 1.5, 0), (1.5, d - 2.5, 180), (w - 2.5, d - 2.5, 180))):
        city.prop("bench", x + px, z + pz, rot=r, id="bench_%s_%d" % (pid, k + 1), placeId=pid)
    city.prop("fountain" if fountain else "sculpture", x + w // 2 + 0.5, z + d // 2 + 0.5, id="centro_" + pid, placeId=pid)
    for (px, pz) in ((w // 2 - 2.5, 1.5), (w // 2 + 3.5, d - 2.5), (1.5, d // 2 + 0.5), (w - 2.5, d // 2 + 0.5)): city.prop("planter", x + px, z + pz)
    for (px, pz) in ((4.5, 1.5), (w - 5.5, 1.5), (4.5, d - 2.5), (w - 5.5, d - 2.5)): city.prop(tree, x + px, z + pz)
    if roses and w >= 16 and d >= 12:
        for (px, pz) in ((-3.6, -2.8), (3.6, -2.8), (-3.6, 2.8), (3.6, 2.8)): city.prop("rose_bed", x + w // 2 + 0.5 + px, z + d // 2 + 0.5 + pz, solid=False)
    city.prop("litter_bin", x + 3.5, z + d // 2 + 0.5)

# Grounds where the town's biggest club plays: the same land as a court, kept under the same id, with stands, a ticket
# office and people working there (place type "stadium").
STADIUMS = {"quadra_gh_2": "Estádio Golden Hills", "quadra_lago": "Arena Lakeside", "quadra_vila": "Estádio de Coral Bay", "campo_wc": "Estádio de Willow Creek"}

def court(city, sector, pid, name, region, pick=0, w=16, d=12):
    spot = take(city, *region, w, d, pick)
    if spot is None: LOG.append(sector + ": no land for " + pid); return
    x, z = spot
    gen_place(pid, STADIUMS.get(pid, name), "stadium" if pid in STADIUMS else "sports_court", sector)
    city.area(pid, x, z, w, d)
    city.zone("court", x, z, w, d)
    city.prop("hoop", x + 1.5, z + d // 2 + 0.5, rot=90, id="hoop_" + pid, placeId=pid)
    city.prop("hoop", x + w - 1.5, z + d // 2 + 0.5, rot=270)

def stop(city, sector, pid, name, region):
    """A bus stop on the first long sidewalk of the region."""
    x0, z0, x1, z1 = region
    roads = road_cells(city)
    taken = {(i, j) for a in city.areas for i in range(a["x"], a["x"] + a["w"]) for j in range(a["z"], a["z"] + a["d"])}
    for z in range(z0 + 4, z1 - 4):
        for x in range((x0 + x1) // 2 - 30, x1 - 6):
            cells = [(x + i, z + j) for i in range(3) for j in range(2)]
            if all(c in city.walks and c not in roads and c not in taken for c in cells) and all((x + i, z - 1) in roads for i in range(3)):
                bus_stop(city, gen_place(pid, name, "bus_stop", sector), x, z)
                return
    LOG.append(sector + ": no sidewalk for " + pid)

def streets(city, x0, z0, x1, z1, hs, vs, width=4, walk=2):
    for z in hs: city.hstreet(z, x0 - 2, x1 + 2, walk, walk, width)
    for x in vs: city.vstreet(x, z0 - 2, z1 + 2, walk, walk, width)

def establishments(sector, n, skip=0):
    return [shop_item(sector, t) for t in MIX[sector][skip:skip + n]]

# ------------------------------------------------------------------ the neighbourhoods
def classic(city, sector, make, ox, oz, avenues, spacing, extra):
    """A hand-made core in the south-west corner of its neighbourhood, grown east and north with new blocks."""
    sub = make()
    roads = merge(city, sub, ox, oz)
    cx1, cz1 = ox + sub.w, oz + sub.d
    x1, z1 = ox + CW, oz + CD
    sx, sz = spacing
    vs = list(range(cx1 + sx - 6, x1 - 16, sx))
    hs = list(range(cz1 + sz - 6, z1 - 16, sz))
    width = 5 if STYLE[sector]["tier"] >= 2 else 4
    streets(city, ox, oz, x1, z1, hs, vs, width=width)
    extend(city, roads, (ox, oz, sub.w, sub.d), stop=avenues)
    return sub, (ox, oz, x1, z1), (cx1, cz1)

def grow(city, sector, region, core, n_shops, parks=(), plazas=(), courts=(), stops=(), seed=1):
    """Fills what a neighbourhood has outside its hand-made core: squares, parks, courts, shops and houses."""
    x0, z0, x1, z1 = region
    cx1, cz1 = core
    east = (cx1, z0, x1, z1)
    north = (x0, cz1, x1, z1)
    for k, (pid, name, w, d, where) in enumerate(parks):
        park(city, sector, pid, name, east if where == "E" else north, w, d, pick=k + 1, lake=(sector in ("nobre", "lago") and k == 0), seed=seed + k)
    for k, (pid, name, w, d, where) in enumerate(plazas):
        plaza(city, sector, pid, name, east if where == "E" else north, w, d, pick=k + 2)
    for k, (pid, name, where) in enumerate(courts):
        court(city, sector, pid, name, east if where == "E" else north, pick=k + 3)
    for (pid, name, where) in stops:
        stop(city, sector, pid, name, east if where == "E" else north)
    queue = establishments(sector, n_shops)
    half = len(queue) // 2
    left = fill(city, sector, cx1, z0, x1, cz1, queue[:half]) + queue[half:]
    left = fill(city, sector, x0, cz1, x1, z1, left)
    for q in left: LOG.append(sector + ": no lot for " + q["pid"])
    st = STYLE[sector]
    greenery(city, cx1, z0, x1, cz1, seed=seed * 7 + 1, chance=st["green"])
    greenery(city, x0, cz1, x1, z1, seed=seed * 7 + 2, chance=st["green"])
    parked_cars(city, cx1, z0, x1, z1, st["cars"], seed)
    parked_cars(city, x0, cz1, cx1, z1, st["cars"], seed + 1)

def fresh(city, sector, ox, oz, hs, vs, queue, n_shops, parks=(), plazas=(), courts=(), stops=(), seed=1, width=4, double=True, row_depth=None, homes=True,
          w=None, d=None):
    """A neighbourhood with no hand-made core: a street grid, its squares and parks, then shops and houses."""
    x1, z1 = ox + (w or CW), oz + (d or CD)
    streets(city, ox, oz, x1, z1, [oz + z for z in hs], [ox + x for x in vs], width=width)
    region = (ox, oz, x1, z1)
    for k, (pid, name, w, d) in enumerate(parks): park(city, sector, pid, name, region, w, d, pick=k * 3 + 1, lake=(sector in ("lago", "colina") and k == 0), seed=seed + k)
    for k, (pid, name, w, d) in enumerate(plazas): plaza(city, sector, pid, name, region, w, d, pick=k * 2 + 4)
    for k, (pid, name) in enumerate(courts): court(city, sector, pid, name, region, pick=k * 2 + 7)
    for (pid, name) in stops: stop(city, sector, pid, name, region)
    left = fill(city, sector, ox, oz, x1, z1, queue + establishments(sector, n_shops), homes=homes, double=double, row_depth=row_depth)
    for q in left: LOG.append(sector + ": no lot for " + q["pid"])
    st = STYLE[sector]
    greenery(city, ox, oz, x1, z1, seed=seed * 7 + 3, chance=st["green"])
    parked_cars(city, ox, oz, x1, z1, st["cars"], seed)

def foundry_row(city, ox, oz):
    """Foundry Row: factories, warehouses and the companies that used to be "somewhere else in town"."""
    ind = dict(roofType="flat", trim="#D9D4C8")
    fac = dict(roofType="sawtooth", trim="#D9D4C8")
    queue = [
        Q(gen_place("fabrica_alimentos", "Fábrica de alimentos Golden Grain", "factory", "industrial"), 24, 16, dw=2, height=5.0, wall="#D8CDB8", roof="#7A6A58", floor="#B9B0A2", sign="Golden Grain", style="office", **fac),
        Q(gen_place("fabrica_moveis", "Fábrica de móveis Oakline", "factory", "industrial"), 24, 16, dw=2, height=5.0, wall="#C9B79C", roof="#5E4E40", floor="#B4A894", sign="Oakline", style="office", **fac),
        Q(gen_place("fabrica_eletronicos", "Fábrica de eletrônicos Voltic", "factory", "industrial"), 24, 16, dw=2, height=5.2, wall="#C8D0D6", roof="#4E5A66", floor="#B6BCC0", sign="Voltic", style="office", **fac),
        Q(gen_place("fabrica_roupas", "Fábrica de roupas Loomworks", "factory", "industrial"), 22, 15, dw=2, height=5.0, wall="#D6C6CE", roof="#6A4E5C", floor="#B8ACA6", sign="Loomworks", style="office", **fac),
        Q(gen_place("fabrica_bebidas", "Fábrica de bebidas Clearspring", "factory", "industrial"), 22, 15, dw=2, height=5.0, wall="#C6D6D0", roof="#3E6A5E", floor="#AEB8B2", sign="Clearspring", style="office", **fac),
        Q(gen_place("armazem", "Armazém Harbor Stock", "warehouse", "industrial"), 20, 14, dw=2, height=5.0, wall="#BFC4BE", roof="#59605A", floor="#A9A99E", sign="Harbor Stock", roofType="vault", trim="#D9D4C8"),
        Q("confeccao", 16, 12, dw=2, height=4.2, wall="#E2D3D6", roof="#7A5A66", floor="#C4B7A6", sign="Fine Thread", style="office", **ind),
        Q("transportadora", 16, 12, dw=2, height=4.4, wall="#D3D9DE", roof="#4A5868", floor="#B8B4AA", sign="RoadLine", **ind),
        Q("construtora", 14, 12, height=4.0, wall="#E6DCC4", roof="#8A6A3C", floor="#C2B49A", sign="Keystone", style="office", **ind),
        Q("central_atendimento", 14, 11, height=3.6, floors=3, wall="#DCE4EA", roof="#55657A", floor="#C4C0B6", sign="CallOne", style="office"),
        Q("entregas", 12, 10, height=3.6, wall="#F0DDB4", roof="#B5762C", floor="#C6B8A0", sign="QuickRun", **ind),
        Q("contabilidade", 12, 10, height=3.4, floors=2, wall="#E8E4DA", roof="#5F5A52", floor="#C9BDA8", sign="Ledger", style="office"),
        Q("seguranca_patrimonial", 12, 10, height=3.4, wall="#CFD3D8", roof="#3E4652", floor="#BDB6A8", sign="Guardian", style="office"),
    ]
    fresh(city, "industrial", ox, oz, hs=(30, 62, 96, 132), vs=(46, 96, 148), queue=queue, n_shops=9,
          plazas=(("praca_fr", "Praça dos Operários", 14, 10),), stops=(("bus_stop_fr", "Ponto de ônibus Foundry Row"),), seed=71, double=False, row_depth=18)
    # the harbour basin at the far end, with the quay
    return

def blackwater(city, ox, oz):
    """Blackwater: the run-down neighbourhood by the old docks, where the gang rules the corners."""
    dark = dict(roofType="flat", trim="#BDB6AA")
    city.zone("water", ox + 150, oz + 140, 50, 30)
    city.zone("dirt", ox + 150, oz + 136, 50, 4)
    queue = [
        Q(gen_place("esconderijo", "Galpão abandonado do Cais", "hideout", "gangue"), 18, 13, dw=2, height=4.6, wall="#8C8478", roof="#4A4640", floor="#8E8676", style="rundown", **dark),
        Q("casa_shows", 16, 12, dw=2, height=4.4, wall="#2C2A33", roof="#5A2A4A", floor="#6E6258", sign="Full Moon", **dark),
        Q(gen_place("ferro_velho", "Ferro-velho Rust & Co", "scrapyard", "gangue"), 14, 11, dw=2, height=3.6, wall="#A39484", roof="#5E5248", floor="#948A7C", sign="Rust & Co", **dark),
        Q(gen_place("penhores", "Casa de penhores Second Chance", "pawn_shop", "gangue"), 10, 9, height=3.2, wall="#C9B98C", roof="#5A4A30", floor="#A8987C", sign="Second Chance", **dark),
        Q(gen_place("lan_house", "Cyber café Netzone", "internet_cafe", "gangue"), 11, 9, height=3.2, wall="#39465A", roof="#232C3A", floor="#8C8C92", sign="Netzone", **dark),
        Q(gen_place("bar_bw", "Bar Anchor", "bar", "gangue"), 11, 9, height=3.2, wall="#5A3A32", roof="#2E2220", floor="#7E6A58", sign="Anchor", **dark),
    ]
    fresh(city, "gangue", ox, oz, hs=(18, 40, 62, 84, 106, 128), vs=(34, 72, 110, 148), queue=queue, n_shops=12,
          plazas=(("praca_bw", "Largo do Cais", 14, 10),), courts=(("quadra_bw", "Quadra do Cais"),), stops=(("bus_stop_bw", "Ponto de ônibus Blackwater"),), seed=97)

def outskirts(city, ox, oz, w, d):
    """Northfield, east side: the bus terminal on the avenue and the prison at the end of the road."""
    city.vstreet(ox + 58, oz - 2, oz + d + 2)
    city.hstreet(oz + 30, ox - 2, ox + w + 2)
    # bus terminal with its platforms
    city.zone("parking", ox + 2, oz + 16, 52, 10)
    for k in range(4): city.zone("path", ox + 8 + k * 12, oz + 16, 2, 10)
    b = Q(gen_place("rodoviaria", "Rodoviária de Northvale", "bus_terminal", "arredores"), 30, 12, dw=3, height=4.6, wall="#E4E0D6", roof="#3F5A78", floor="#C8C2B4",
          trim="#F4F1EA", roofType="vault", sign="Rodoviária", style="terminal")
    put(city, "arredores", b, ox + 12, oz + 2, 30, 12, "S")
    bus_stop(city, gen_place("bus_stop_nf", "Ponto de ônibus da Rodoviária", "bus_stop", "arredores"), ox + 46, oz + 2, rot=180)
    for k in range(3): city.prop("bench", ox + 14.5 + k * 12, oz + 15.5, rot=0)
    for cx in (13.0, 17.5, 27.0, 39.5): city.prop("coach", ox + cx, oz + 21.0, rot=0, radius=4.9, radiusX=1.3)
    # prison: one building inside a walled yard of bare ground
    city.zone("dirt", ox + 66, oz + 38, 50, 30)
    p = Q(gen_place("presidio", "Presídio de Northvale", "prison", "arredores"), 30, 18, dw=2, height=4.8, wall="#B8B4AC", roof="#5A5852", floor="#A8A49A",
          trim="#8E8A82", roofType="flat", sign="Presídio", style="office")
    put(city, "arredores", p, ox + 76, oz + 44, 30, 18, "S")
    for i in range(0, 50, 5):
        if not 12 <= i <= 28: city.prop("hedge", ox + 66.5 + i, oz + 38.5)
        city.prop("hedge", ox + 66.5 + i, oz + 67.5)
    left = fill(city, "arredores", ox, oz, ox + w, oz + 28, establishments("arredores", 4), row_depth=14, double=False)
    left = fill(city, "arredores", ox, oz + 36, ox + 56, oz + d, left, row_depth=14)
    left = fill(city, "arredores", ox + 120, oz + 36, ox + w, oz + d, left, row_depth=14)
    for q in left: LOG.append("arredores: no lot for " + q["pid"])
    greenery(city, ox, oz, ox + w, oz + d, seed=131, chance=0.4)

def car_park(city, x, z, w, d, seed, share=0.55):
    """A car park with two rows of stalls facing a middle aisle (the builder paints the stalls the same way)."""
    city.zone("parking", x, z, w, d)
    k = 0
    t = x + 1.25
    while t < x + w - 1:
        for row, (cz, rot) in enumerate(((z + 2.4, 180), (z + d - 2.4, 0))):
            if h01(k, row, seed) < share: city.prop("car", t, cz, rot=rot)
        t += 2.5; k += 1

def airport(city, ox, oz, w, d):
    """Northfield, west side: the airport. Glass terminal and car parks on the avenue; behind the fence the apron with
    the aircraft at their bridges, the hangar, the taxiway and the runway."""
    mx = ox + w // 2
    land = 22
    city.zone("lawn", ox, oz, w, land)
    city.zone("airfield", ox, oz + land, w, d - land)
    # landside
    city.zone("plaza", mx - 40, oz, 80, 4)
    t = Q(gen_place("aeroporto", "Aeroporto de Northvale", "airport", "arredores"), 68, 16, dw=4, height=7.0, wall="#EEF1F4", roof="#3E6A92", floor="#D6DADE",
          trim="#FFFFFF", roofType="vault", sign="Aeroporto", style="terminal")
    put(city, "arredores", t, mx - 34, oz + 4, 68, 16, "S")
    car_park(city, mx - 98, oz + 5, 60, 15, seed=311)
    car_park(city, mx + 38, oz + 5, 45, 15, seed=313, share=0.45)
    bus_stop(city, gen_place("bus_stop_ap", "Ponto de ônibus do Aeroporto", "bus_stop", "arredores"), mx + 44, oz + 1, rot=180)
    for k in (-40, -36, 35, 39): city.prop("tree_palm", mx + k + 0.5, oz + 0.5)      # clear of the glass canopy
    for x in (mx - 38.5, mx + 38.5): city.prop("flagpole", x, oz + 2.5)
    for k in range(-30, 31, 12):
        if abs(k) > 6: city.prop("planter", mx + k + 0.5, oz + 3.5)
    for k in range(0, 60, 6): city.prop("tree_shade", mx - 96.5 + k, oz + 2.5)
    for k in range(0, 44, 6): city.prop("tree_shade", mx + 52.5 + k, oz + 2.5)
    city.prop("control_tower", mx + 94.5, oz + 11.5)
    city.prop("radar", mx + 108.5, oz + 8.5)
    for (hx, hz) in ((mx + 88, oz + 5), (mx + 88, oz + 17), (mx + 100, oz + 17)): city.prop("hedge", hx + 0.5, hz + 0.5)
    greenery(city, ox, oz + 1, mx - 100, oz + land - 2, seed=151, chance=0.6, step=4)
    greenery(city, mx + 114, oz + 1, ox + w, oz + land - 2, seed=157, chance=0.6, step=4)
    # the fence between town and airfield
    x = ox + 2.0
    while x < ox + w:
        if not (mx - 36 < x < mx + 36): city.prop("airfence", x, oz + land + 0.2, solid=False)
        x += 4
    for z in range(int(oz + land + 2), int(oz + d), 4):
        city.prop("airfence", ox + 0.3, z, rot=90, solid=False)
        city.prop("airfence", ox + w - 0.3, z, rot=270, solid=False)
    x = ox + 2.0
    while x < ox + w:
        city.prop("airfence", x, oz + d - 0.3, rot=180, solid=False); x += 4
    # airside
    az = oz + land
    city.zone("apron", mx - 72, az, 152, 44)
    for k, px in enumerate((mx - 36, mx - 4, mx + 28)):
        city.prop("airliner", px + 0.5, az + 24.2, rot=180, solid=False)
        city.prop("jet_bridge", px + 4.4, oz + 21.9, solid=False)
        city.prop("baggage_train", px - 8.5, az + 12.5 + k * 2, rot=90 if k % 2 else 270, solid=False)
        city.prop("floodlight", px - 16.5, az + 1.5, solid=False)
    city.prop("floodlight", mx + 46.5, az + 1.5, solid=False)
    city.prop("hangar", mx + 64.5, az + 20.5, rot=90, solid=False)
    for k, (lx, lz) in enumerate(((mx - 62, az + 9), (mx - 62, az + 21), (mx - 60, az + 33))):
        city.prop("light_plane", lx + 0.5, lz + 0.5, rot=90 + k * 12, solid=False)
    city.zone("taxiway", ox + 26, az + 44, w - 52, 8)
    for cx in (ox + 26, mx - 4, ox + w - 34): city.zone("taxiway", cx, az + 52, 8, 4)
    city.zone("runway", ox + 12, az + 56, w - 24, 16)
    city.prop("windsock", mx - 110.5, az + 53.5, solid=False)
    city.prop("windsock", mx + 120.5, az + 53.5, solid=False)
    city.prop("floodlight", mx - 90.5, az + 4.5, solid=False)


# ------------------------------------------------------------------ Coral Bay, the town by the sea
COAST_ID, COAST_NAME = "praia", "Coral Bay"
SEA, SHALLOWS, SAND = 24, 6, 18            # depth of each band, from the south edge of the map
SHORE = SEA + SHALLOWS                      # where the water ends
BEACH = SHORE + SAND                        # where the sand ends and the promenade begins
CB_CW = 190                                 # width of a neighbourhood
CB_COLS = (A, A + CB_CW + A)                # two columns of neighbourhoods with the middle avenue between them
CB_W = CB_COLS[1] + CB_CW + A
CB_ROWS = (BEACH + 12, 114, 264)            # seafront blocks, the town, the arrivals (terminal and airport)
CB_ARR = 88
CB_D = CB_ROWS[2] + CB_ARR

def small_airport(city, ox, oz, w, d):
    """Coral Bay's airfield: a small glass terminal on the avenue, one stand at the bridge, a hangar and one runway."""
    mx = ox + w // 2
    land = 20
    city.zone("lawn", ox, oz, w, land)
    city.zone("airfield", ox, oz + land, w, d - land)
    city.zone("plaza", mx - 26, oz, 52, 4)
    t = Q(gen_place("aeroporto_cb", "Aeroporto de Coral Bay", "airport", "porto"), 44, 14, dw=3, height=6.0, wall="#F4F6F4", roof="#2F9FB0", floor="#DAD6C8",
          trim="#FFFFFF", roofType="vault", sign="Aeroporto", style="terminal")
    put(city, "porto", t, mx - 22, oz + 4, 44, 14, "S")
    car_park(city, mx - 68, oz + 4, 42, 15, seed=411)
    bus_stop(city, gen_place("bus_stop_cb_ap", "Ponto de ônibus do Aeroporto de Coral Bay", "bus_stop", "porto"), mx + 28, oz + 1, rot=180)
    for k in (-26, -23, 24, 27): city.prop("tree_palm", mx + k + 0.5, oz + 2.5)
    for k in range(0, 40, 5): city.prop("tree_palm", mx - 66.5 + k, oz + 1.5)
    for k in range(0, 36, 6): city.prop("tree_palm", mx + 36.5 + k, oz + 9.5 + (k % 12) * 0.4)
    city.prop("flagpole", mx - 24.5, oz + 2.5)
    city.prop("control_tower", mx + 50.5, oz + 6.5)
    x = ox + 2.0
    while x < ox + w:
        if not (mx - 24 < x < mx + 24): city.prop("airfence", x, oz + land + 0.2, solid=False)
        x += 4
    for z in range(int(oz + land + 2), int(oz + d), 4):
        city.prop("airfence", ox + 0.3, z, rot=90, solid=False)
        city.prop("airfence", ox + w - 0.3, z, rot=270, solid=False)
    x = ox + 2.0
    while x < ox + w:
        city.prop("airfence", x, oz + d - 0.3, rot=180, solid=False); x += 4
    az = oz + land
    city.zone("apron", mx - 54, az, 108, 44)
    city.prop("airliner", mx - 9.5, az + 26.2, rot=180, solid=False)
    city.prop("jet_bridge", mx - 5.6, oz + 19.9, solid=False)
    city.prop("baggage_train", mx - 20.5, az + 13.5, rot=270, solid=False)
    for fx in (mx - 30.5, mx + 16.5): city.prop("floodlight", fx, az + 1.5, solid=False)
    city.prop("hangar", mx + 38.5, az + 20.5, rot=90, solid=False)
    for k, (lx, lz) in enumerate(((mx - 46, az + 10), (mx - 44, az + 24), (mx - 34, az + 36))):
        city.prop("light_plane", lx + 0.5, lz + 0.5, rot=80 + k * 14, solid=False)
    city.zone("taxiway", ox + 20, az + 44, w - 40, 6)
    for cx in (ox + 20, mx - 4, ox + w - 28): city.zone("taxiway", cx, az + 50, 8, 3)
    city.zone("runway", ox + 8, az + 53, w - 16, 12)
    city.prop("windsock", ox + 12.5, az + 50.5, solid=False)
    city.prop("windsock", ox + w - 12.5, az + 50.5, solid=False)

def seaside(city):
    """The beach, from the water up: sea, shallows, sand with parasols, kiosks and lifeguards, the pier with the
    lighthouse at its head and the marina with its boats."""
    W = city.w
    city.zone("sea", 0, 0, W, SEA)
    city.zone("shallows", 0, SEA, W, SHALLOWS)
    city.zone("sand", 0, SHORE, W, SAND)
    # the pier, straight out from the middle avenue, and the round head where the lighthouse stands
    px = CB_COLS[1] - A // 2 - 2
    city.zone("deck", px, 6, 4, BEACH - 6)
    city.zone("deck", px - 6, 2, 16, 10)
    gen_place("pier_cb", "Píer de Coral Bay", "pier", "orla")
    city.area("pier_cb", px - 6, 2, 16, 10)
    city.prop("lighthouse", px + 6.5, 5.5, id="farol_cb", placeId="pier_cb", radius=1.6)
    for k, (bx, bz) in enumerate(((px - 4.5, 3.5), (px - 4.5, 10.5), (px + 1.5, 10.5))):
        city.prop("bench", bx, bz, rot=0 if bz > 6 else 180, id="banco_pier_%d" % (k + 1), placeId="pier_cb")
    for z in range(14, BEACH - 2, 8): city.prop("lamp", px + 0.5, z + 0.5, solid=False)
    # the marina at the east end: a jetty with two pairs of finger docks
    mx = W - 52
    city.zone("deck", mx, 8, 3, BEACH - 8)
    for fz in (10, 22):
        city.zone("deck", mx - 14, fz, 31, 2)
    gen_place("marina_cb", "Marina de Coral Bay", "pier", "orla")
    city.area("marina_cb", mx - 14, 10, 31, 2)
    boats = (("sailboat", -10, 15.5, 0), ("fishing_boat", -4, 16.5, 180), ("sailboat", 7, 15.5, 0), ("fishing_boat", 13, 16.5, 0),
             ("fishing_boat", -10, 27.0, 180), ("sailboat", -4, 6.0, 180), ("sailboat", 12, 6.0, 0), ("fishing_boat", 7, 27.2, 0))
    for k, (kind, dx, bz, rot) in enumerate(boats):
        city.prop(kind, mx + 1.5 + dx, bz, rot=rot, solid=False, **({"id": "barco_cb", "placeId": "marina_cb"} if k == 1 else {}))
    for (bx, bz) in ((34, 9), (88, 13), (212, 11), (118, 5), (60, 18), (190, 19), (236, 4)): city.prop("buoy", bx + 0.5, bz + 0.5, solid=False)
    for (bx, bz, rot) in ((52, 7, 20), (104, 15, 200), (196, 8, 160)): city.prop("sailboat", bx + 0.5, bz + 0.5, rot=rot, solid=False)
    # two stretches of beach, west and east of the pier
    beaches = (("praia_oeste", "Praia do Coral", 14, px - 16), ("praia_leste", "Praia da Enseada", px + 20, mx - 18))
    for b, (pid, name, x0, x1) in enumerate(beaches):
        gen_place(pid, name, "beach", "orla")
        city.area(pid, x0, SHORE + 1, x1 - x0, 7)
        mid = (x0 + x1) // 2
        city.prop("lifeguard_tower", mid + 0.5, SHORE + 6.5, id="salva_vidas_" + pid, placeId=pid)
        # a beach bar on the sand, by the promenade
        bar = Q(gen_place("quiosque_" + pid, ("Quiosque Maré", "Quiosque Sol")[b], "bar", "orla"), 10, 7, height=3.0, wall="#FBF7EE", roof="#C7673F",
                floor="#D6BC96", trim=("#2F9FB0", "#E8795B")[b], sign=("Maré", "Sol")[b], roofType="gable", style="coastal")
        put(city, "orla", bar, mid + 12, BEACH - 9, 10, 7, "S")
        city.prop("surf_rack", mid + 25.5, BEACH - 4.5, rot=90)
        city.prop("beach_kiosk", x0 + 9.5, BEACH - 3.5, rot=180)
        city.prop("beach_kiosk", x1 - 9.5, BEACH - 3.5, rot=180)
        # beach volleyball
        gen_place("volei_" + pid, ("Vôlei de praia do Coral", "Vôlei de praia da Enseada")[b], "sports_court", "orla")
        city.area("volei_" + pid, mid - 34, SHORE + 9, 14, 7)
        city.prop("volley_net", mid - 26.5, SHORE + 12.5, id="rede_" + pid, placeId="volei_" + pid)
        # parasols in rows, each with two sunbeds facing the sea
        taken = [(mid - 36, mid - 18), (mid - 3, mid + 4), (mid + 10, mid + 28)]
        k = 0
        for x in range(x0 + 4, x1 - 4, 5):
            if any(a <= x <= c for (a, c) in taken): continue
            for row, z in enumerate((SHORE + 3.5, SHORE + 9.5)):
                if h01(x, row, 517) < 0.22: continue
                jx = (h01(x, row, 519) - 0.5) * 1.2
                first = k == 0 and row == 0
                city.prop("parasol", x + 0.5 + jx, z, solid=False, **({"id": "guarda_sol_" + pid, "placeId": pid} if first else {}))
                city.prop("lounger", x - 0.45 + jx, z - 1.1, rot=0, solid=False)
                city.prop("lounger", x + 1.45 + jx, z - 1.1, rot=0, solid=False)
            k += 1
    # palms along the promenade, on the edge of the sand
    for x in range(6, W - 4, 9):
        if abs(x - px) < 6 or abs(x - mx) < 5: continue
        cell = (x, BEACH - 1)
        if any(b["x"] - 1 <= x <= b["x"] + b["w"] and b["z"] - 1 <= BEACH - 1 <= b["z"] + b["d"] for b in city.buildings): continue
        city.prop("tree_palm", x + 0.5, BEACH - 0.5)

def courtyards(city, x0, z0, x1, z1, seed):
    """What the seafront blocks keep between their two rows of buildings: a pool, sunbeds, parasols and palms."""
    taken = set()
    for b in city.buildings:
        for i in range(b["x"] - 2, b["x"] + b["w"] + 2):
            for j in range(b["z"] - 2, b["z"] + b["d"] + 2): taken.add((i, j))
    for a in city.areas:
        for i in range(a["x"] - 1, a["x"] + a["w"] + 1):
            for j in range(a["z"] - 1, a["z"] + a["d"] + 1): taken.add((i, j))
    taken |= road_cells(city) | set(city.walks)
    w, d = 12, 8
    z = z0 + 3
    while z < z1 - d - 2:
        x = x0 + 3
        while x < x1 - 14:
            if any((i, j) in taken for i in range(x - 1, x + w + 1) for j in range(z - 1, z + d + 1)): x += 2; continue
            for i in range(x, x + w):
                for j in range(z, z + d): taken.add((i, j))
            r = h01(x, z, seed)
            if r < 0.4:
                city.zone("pool", x + 2, z + 2, 7, 4)
                for k in range(3): city.prop("lounger", x + 3.0 + k * 2.2, z + 7.0, rot=0, solid=False)
                city.prop("parasol", x + 10.5, z + 6.5, solid=False)
                city.prop("tree_palm", x + 0.5, z + 0.5); city.prop("tree_palm", x + 11.5, z + 0.5)
            elif r < 0.7:
                city.zone("lawn", x, z, w, d)
                for (px, pz) in ((1.5, 1.5), (6.5, 3.5), (10.5, 1.5), (3.5, 6.5), (9.5, 6.5)): city.prop("tree_palm", x + px, z + pz)
                for (px, pz) in ((4.5, 1.5), (8.5, 5.5), (1.5, 4.5)): city.prop("bush", x + px, z + pz, solid=False)
                for (px, pz) in ((3.5, 3.5), (7.5, 1.5), (10.5, 4.5), (5.5, 6.5)): city.prop("flower", x + px, z + pz, solid=False)
            else:
                city.zone("lawn", x, z, w, 2); city.zone("lawn", x, z + d - 2, w, 2)
                city.prop("fountain", x + 6.0, z + 4.0)
                for px in (1.5, 4.5, 7.5, 10.5): city.prop("flower", x + px, z + 0.5, solid=False); city.prop("bush", x + px, z + d - 0.5, solid=False)
                city.prop("bench", x + 2.5, z + 4.0, rot=90); city.prop("bench", x + 9.5, z + 4.0, rot=270)
                city.prop("tree_palm", x + 0.5, z + 2.5); city.prop("tree_palm", x + 11.5, z + 5.5)
            x += w + 3
        z += 3

def bayport(city, oz, d):
    """Where people arrive: the coach station on the west side of the avenue and the airfield on the east."""
    ox = CB_COLS[0]
    city.zone("parking", ox + 6, oz + 18, 52, 10)
    for k in range(4): city.zone("path", ox + 12 + k * 12, oz + 18, 2, 10)
    b = Q(gen_place("rodoviaria_cb", "Rodoviária de Coral Bay", "bus_terminal", "porto"), 30, 12, dw=3, height=4.6, wall="#FBF7EE", roof="#C7673F", floor="#D6CBB8",
          trim="#2F9FB0", roofType="vault", sign="Rodoviária", style="terminal")
    put(city, "porto", b, ox + 16, oz + 3, 30, 12, "S")
    bus_stop(city, gen_place("bus_stop_cb", "Ponto de ônibus da Rodoviária de Coral Bay", "bus_stop", "porto"), ox + 50, oz + 2, rot=180)
    for k in range(3): city.prop("bench", ox + 18.5 + k * 12, oz + 16.5, rot=0)
    for cx in (17.0, 21.5, 31.0, 43.5): city.prop("coach", ox + cx, oz + 23.0, rot=0, radius=4.9, radiusX=1.3)
    for k in range(0, 60, 7): city.prop("tree_palm", ox + 4.5 + k, oz + 30.5)
    city.vstreet(ox + 72, oz - 2, oz + d - 30)
    left = fill(city, "porto", ox + 78, oz, ox + 146, oz + d - 34, establishments("porto", 4), row_depth=16, double=False)
    left = fill(city, "porto", ox, oz + 34, ox + 70, oz + d - 4, left, row_depth=14)
    for q in left: LOG.append("porto: no lot for " + q["pid"])
    greenery(city, ox, oz + 30, ox + 148, oz + d, seed=433, chance=0.5, kinds=("tree_palm", "bush", "tree_palm", "flower", "tree_flamboyant", "bush"))
    small_airport(city, ox + 150, oz, CB_W - A - (ox + 150), d)

def build_coast():
    """Coral Bay: the sea and the beach along the south edge, the seafront behind the promenade, then the fishing
    village and the villas under the palms, and the arrivals (coach station and airfield) on the far avenue."""
    city = District(COAST_ID, COAST_NAME, CB_W, CB_D, "bus_stop_cb")
    seaside_first = len(city.ground)
    # avenues: the beach avenue with its wide promenade, the cross avenue, the arrivals avenue and three going inland
    city.hstreet(BEACH + 4, 0, CB_W, walk_s=4, walk_n=2, width=6)
    for z in (CB_ROWS[1] - A, CB_ROWS[2] - A): city.hstreet(z + 2, 0, CB_W, width=6)
    for x in (0, CB_COLS[1] - A, CB_W - A): city.vstreet(x + 2, BEACH, CB_ROWS[2] - 2, width=6)
    sectors = []
    seaside(city)
    # the seafront: white blocks with coloured balconies, hotels, bars and restaurants facing the sea
    for k, ox in enumerate(CB_COLS):
        fresh(city, "orla", ox, CB_ROWS[0], hs=(), vs=(62, 126), queue=establishments("orla", 15, skip=k * 15), n_shops=0, seed=211 + k, w=CB_CW, d=CB_ROWS[1] - A - CB_ROWS[0],
              plazas=((("praca_farol", "Praça do Farol", 18, 12),) if k == 0 else (("praca_mare", "Praça da Maré", 16, 12),)))
        bus_stop(city, gen_place("bus_stop_cb_orla" + ("_2" if k else ""), "Ponto de ônibus Seafront" + (" Leste" if k else ""), "bus_stop", "orla"), ox + 60, BEACH + 10, rot=180)
        courtyards(city, ox, CB_ROWS[0], ox + CB_CW, CB_ROWS[1] - A, seed=241 + k)
    sectors.append({"id": "orla", "name": "Seafront", "x": 0, "z": 0, "w": CB_W, "d": CB_ROWS[1] - A // 2})
    # the fishing village
    fresh(city, "vila", CB_COLS[0], CB_ROWS[1], hs=(28, 60, 92), vs=(34, 70, 106, 146), queue=[], n_shops=20, seed=223, w=CB_CW, d=CB_ROWS[2] - A - CB_ROWS[1],
          plazas=(("largo_pescadores", "Largo dos Pescadores", 16, 12),), courts=(("quadra_vila", "Quadra da Vila"),),
          parks=(("parque_vila", "Jardim das Conchas", 22, 16), ("parque_vila_2", "Bosque da Maré", 26, 20)), stops=(("bus_stop_cb_vila", "Ponto de ônibus Harbor Village"),))
    sectors.append({"id": "vila", "name": "Harbor Village", "x": 0, "z": CB_ROWS[1] - A // 2, "w": CB_COLS[1] - A // 2, "d": CB_ROWS[2] - CB_ROWS[1]})
    # the villas under the palms
    fresh(city, "palmar", CB_COLS[1], CB_ROWS[1], hs=(34, 68, 102), vs=(46, 96, 142), queue=[], n_shops=10, seed=227, width=5, w=CB_CW, d=CB_ROWS[2] - A - CB_ROWS[1],
          parks=(("parque_palmar", "Jardim dos Coqueiros", 34, 24),), courts=(("quadra_palmar", "Quadras de tênis Palm Heights"),), plazas=(("praca_palmar", "Praça do Coqueiral", 16, 12),),
          stops=(("bus_stop_cb_palmar", "Ponto de ônibus Palm Heights"),))
    sectors.append({"id": "palmar", "name": "Palm Heights", "x": CB_COLS[1] - A // 2, "z": CB_ROWS[1] - A // 2, "w": CB_W - CB_COLS[1] + A // 2, "d": CB_ROWS[2] - CB_ROWS[1]})
    bayport(city, CB_ROWS[2], CB_ARR)
    sectors.append({"id": "porto", "name": "Bayport", "x": 0, "z": CB_ROWS[2] - A // 2, "w": CB_W, "d": CB_D - CB_ROWS[2] + A // 2})
    # the shops of the seafront go where the blocks face the sea
    city.spawn = (CB_COLS[0] + 31.5, CB_ROWS[2] + 1.5)
    clear_props_on_roads(city)
    yards(city, sectors)
    crossings(city)
    street_lamps(city)
    street_trees(city, sectors)
    return city, sectors

# ------------------------------------------------------------------ what the two small towns share
def coach_station(city, sector, ox, oz, pid, name, stop_pid, stop_name, tree, **look):
    """A small-town coach station: the hall facing the avenue, a bus stop at its door and the yard with the coaches behind."""
    b = Q(gen_place(pid, name, "bus_terminal", sector), 22, 10, dw=3, floor="#D6CBB8", sign="Rodoviária", **look)
    put(city, sector, b, ox + 4, oz + 3, 22, 10, "S")
    bus_stop(city, gen_place(stop_pid, stop_name, "bus_stop", sector), ox + 29, oz + 1, rot=180)
    city.zone("parking", ox + 3, oz + 16, 37, 10)
    city.zone("parking", ox + 35, oz, 5, 16)                      # the way out to the avenue
    for cx in (9.0, 13.5, 27.0): city.prop("coach", ox + cx, oz + 21.0, rot=0, radius=4.9, radiusX=1.3)
    for k in range(2): city.prop("bench", ox + 7.5 + k * 12, oz + 14.5, rot=0)
    for k in range(0, 40, 8): city.prop(tree, ox + 2.5 + k, oz + 28.5)

def small_town(city, cols, row1, width):
    """The avenues of a two-column town: the road in along the south edge, the cross avenue and three going north."""
    for z in (0, row1 - A): city.hstreet(z + 2, 0, width, width=6)
    for x in (0, cols[1] - A, width - A): city.vstreet(x + 2, 0, row1 - 2, width=6)

# ------------------------------------------------------------------ Silverpine, the town in the snow
SNOW_ID, SNOW_NAME = "neve", "Silverpine"
SP_CW = 150
SP_COLS = (A, A + SP_CW + A)
SP_W = SP_COLS[1] + SP_CW + A
SP_VILLAGE = 112
SP_ROWS = (A, A + SP_VILLAGE + A)              # the village, then the foot of the mountain
SP_BASE = 86
SP_D = SP_ROWS[1] + SP_BASE
FIRS = ("tree_fir_snow", "tree_fir_snow", "bush_snow", "tree_fir_snow", "snow_pile", "tree_fir_snow")

def snow_park(city, sector, pid, name, region, w, d, pick=0, at=None):
    """A wood of firs under the snow: a cleared path across it, benches, lamps and the snowmen the children made."""
    spot = at or take(city, *region, w, d, pick)
    if spot is None: LOG.append(sector + ": no land for " + pid); return
    x, z = spot
    gen_place(pid, name, "park", sector)
    city.area(pid, x, z, w, d)
    cz = z + d // 2
    city.zone("path", x, cz, w, 2)
    city.zone("path", x + w // 2, z, 2, d)
    for k, (px, pz, rot) in enumerate(((4.5, -0.5, 0), (w - 5.5, -0.5, 0), (4.5, 2.5, 180), (w - 5.5, 2.5, 180))):
        city.prop("bench", x + px, cz + pz, rot=rot, id="bench_%s_%d" % (pid, k + 1), placeId=pid)
    for (px, pz) in ((w // 2 - 1.5, -1.5), (w // 2 + 3.5, 3.5)): city.prop("lamp", x + px, cz + pz, solid=False)
    city.prop("snowman", x + w // 2 - 2.5, cz + 4.5, id="boneco_" + pid, placeId=pid)
    city.prop("snowman", x + w - 4.5, z + 3.5)
    city.prop("sled", x + 3.5, z + d - 3.5, rot=30, solid=False)
    city.prop("log_pile", x + w - 3.5, z + d - 2.5)
    for j in range(z + 1, z + d - 1, 3):
        for i in range(x + 1, x + w - 1, 3):
            if abs(j - cz) < 4 or abs(i - (x + w // 2)) < 3 or h01(i, j, 613) > 0.62: continue
            if not cell_free(city, i, j): continue
            city.prop("tree_fir_snow" if h01(i, j, 617) < 0.8 else "bush_snow", i + 0.5, j + 0.5)

def lake(city, kind, x, z, w, d, seed, keep=()):
    """A lake with a natural shore: the zone is its bounding box, and "none" zones (plain ground again) bite the
    corners and the edges off it row by row. Cells of the `keep` rectangles (x, z, w, d) stay lake. Returns the shore
    cells: (i, j, nx, nz), a lake cell and the direction of the land beside it."""
    import math
    city.zone(kind, x, z, w, d)
    p1, p2 = h01(seed, 1, 701) * 6.283, h01(seed, 2, 703) * 6.283
    def inside(i, j):
        if not (x <= i < x + w and z <= j < z + d): return False
        for (kx, kz, kw, kd) in keep:
            if kx <= i < kx + kw and kz <= j < kz + kd: return True
        u, v = (i + 0.5 - x - w / 2.0) / (w / 2.0), (j + 0.5 - z - d / 2.0) / (d / 2.0)
        t = math.atan2(v, u)
        reach = 0.93 + 0.05 * math.sin(3 * t + p1) + 0.035 * math.sin(5 * t + p2)
        return (abs(u) ** 2.6 + abs(v) ** 2.6) ** (1 / 2.6) <= reach
    for j in range(z, z + d):
        i = x
        while i < x + w:
            if inside(i, j): i += 1; continue
            i0 = i
            while i < x + w and not inside(i, j): i += 1
            city.zone("none", i0, j, i - i0, 1)
    shore = []
    for j in range(z, z + d):
        for i in range(x, x + w):
            if not inside(i, j): continue
            for (nx, nz) in ((0, -1), (0, 1), (-1, 0), (1, 0)):
                if not inside(i + nx, j + nz): shore.append((i, j, nx, nz)); break
    return shore

def mountain_foot(city, oz, d):
    """Where the town meets the mountain: the lodge and the square of the lift on the avenue, the groomed slope with its
    lift going up to the north edge, the frozen lake where people skate, and firs everywhere else."""
    W = city.w
    mid = W // 2
    px0, px1 = mid - 40, mid + 44
    # the square at the foot of the slope
    gen_place("praca_teleferico", "Praça do Teleférico", "plaza", "pico")
    city.area("praca_teleferico", mid - 12, oz + 3, 24, 16)
    city.zone("plaza", mid - 12, oz + 3, 24, 16)
    for k, (bx, bz, rot) in enumerate(((mid - 10.5, oz + 4.5, 0), (mid + 9.5, oz + 4.5, 0), (mid - 10.5, oz + 17.5, 180), (mid + 9.5, oz + 17.5, 180))):
        city.prop("bench", bx, bz, rot=rot, id="bench_praca_teleferico_%d" % (k + 1), placeId="praca_teleferico")
    city.prop("fire_pit", mid + 0.5, oz + 11.5, id="fogueira_sp", placeId="praca_teleferico", radius=1.2)
    city.prop("ski_rack", mid - 6.5, oz + 17.5, rot=0)
    city.prop("ski_rack", mid + 6.5, oz + 17.5, rot=0)
    for (bx, bz) in ((mid - 10.5, oz + 11.5), (mid + 10.5, oz + 11.5)): city.prop("lamp", bx, bz, solid=False)
    bus_stop(city, gen_place("bus_stop_sp_pico", "Ponto de ônibus Summit Base", "bus_stop", "pico"), mid - 17, oz + 1, rot=180)
    # the slope
    city.zone("piste", px0, oz + 24, px1 - px0, d - 24)
    gen_place("pista_sp", "Pista de esqui de Silverpine", "ski_slope", "pico")
    city.area("pista_sp", px0 + 6, oz + 28, px1 - px0 - 22, 30)
    lx = px1 - 6.5
    city.prop("lift_station", lx, oz + 28.5, id="teleferico_sp", placeId="pista_sp", radius=1.8)
    for z in range(oz + 41, oz + d - 2, 13): city.prop("lift_tower", lx, z + 0.5)
    for k, z in enumerate(range(oz + 34, oz + d - 4, 8)):
        gx = px0 + 18.5 + (k % 2) * 18 + (h01(k, z, 631) - 0.5) * 6
        city.prop("ski_gate", gx, z + 0.5, solid=False, **({"id": "baliza_sp", "placeId": "pista_sp"} if k == 0 else {}))
    for z in range(oz + 26, oz + d - 1, 4):
        city.prop("snow_fence", px0 + 0.5, z + 0.5, rot=90, solid=False)
        city.prop("snow_fence", px1 - 0.5, z + 0.5, rot=90, solid=False)
    # the lodge, west of the square, and the rest of the row: what skiers need and a few big chalets
    lodge = Q(gen_place("lodge_sp", "Silverpine Lodge", "hotel", "pico"), 26, 14, dw=2, height=3.4, wall="#F4EFE6", roof="#4A3B30", trim="#5A3E2B", floor="#B98E62",
              roofType="gable", sign="Lodge", style="alpine", floors=3)
    put(city, "pico", lodge, mid - 44, oz + 4, 26, 14, "S")
    rental = Q(gen_place("aluguel_esqui_sp", "Aluguel de esqui Summit", "clothing_store", "pico"), 13, 10, height=3.3, wall="#EFE8DA", roof="#3E3A38", trim="#7A2E2A",
               floor="#B98E62", roofType="gable", sign="Esqui", style="alpine")
    put(city, "pico", rental, mid + 16, oz + 4, 13, 10, "S")
    left = fill(city, "pico", 4, oz, mid - 48, oz + 22, establishments("pico", 3), row_depth=18, double=False)
    left = fill(city, "pico", mid + 32, oz, W - 4, oz + 22, left + establishments("pico", 3, skip=3), row_depth=18, double=False)
    for q in left: LOG.append("pico: no lot for " + q["pid"])
    # the frozen lake
    ix, iz, iw, idp = px1 + 16, oz + 30, 50, 30
    lake(city, "ice", ix, iz, iw, idp, 643, keep=((ix + 5, iz + 5, iw - 10, idp - 10),))
    gen_place("lago_gelado_sp", "Lago Gelado", "ice_rink", "pico")
    city.area("lago_gelado_sp", ix + 5, iz + 5, iw - 10, idp - 10)
    for k, bx in enumerate((ix + 8.5, ix + 24.5, ix + 40.5)):
        city.prop("bench", bx, iz - 1.5, rot=180, id="banco_lago_sp_%d" % (k + 1), placeId="lago_gelado_sp")
    for bx in (ix + 2.5, ix + iw - 2.5): city.prop("lamp", bx, iz - 1.5, solid=False)
    city.prop("skate_hut", ix - 3.5, iz + 6.5, rot=90, id="cabana_patins_sp", placeId="lago_gelado_sp")
    snow_park(city, "pico", "bosque_sp", "Bosque dos Abetos", None, 44, 34, at=(px0 - 62, oz + 28))
    city.zone("path", px0 - 41, oz + 22, 2, 6)                    # the way in from the avenue
    trees(city, 2, oz + 22, W - 2, oz + d - 1, step=4, kinds=FIRS, chance=0.7, seed=641)

def build_snow():
    """Silverpine: the road in along the south edge, the chalet village and the cabins in the firs, and the foot of the
    mountain along the north edge, with the lodge, the ski slope and the frozen lake."""
    city = District(SNOW_ID, SNOW_NAME, SP_W, SP_D, "bus_stop_sp")
    small_town(city, SP_COLS, SP_ROWS[1], SP_W)
    sectors = []
    ox, oz = SP_COLS[0], SP_ROWS[0]
    coach_station(city, "chales", ox, oz, "rodoviaria_sp", "Rodoviária de Silverpine", "bus_stop_sp", "Ponto de ônibus da Rodoviária de Silverpine", "tree_fir_snow",
                  height=4.0, wall="#F4EFE6", roof="#4A3B30", trim="#5A3E2B", roofType="gable", style="alpine")
    fresh(city, "chales", ox, oz, hs=(36, 74), vs=(48, 98), queue=[], n_shops=20, seed=311, w=SP_CW, d=SP_VILLAGE, homes=True,
          stops=(("bus_stop_sp_vila", "Ponto de ônibus da Vila dos Chalés"),))
    sectors.append({"id": "chales", "name": "Chalet Village", "x": 0, "z": 0, "w": SP_COLS[1] - A // 2, "d": SP_ROWS[1] - A // 2})
    ox = SP_COLS[1]
    snow_park(city, "cabanas", "bosque_cabanas", "Bosque da Coruja", (ox, oz, ox + SP_CW, oz + SP_VILLAGE), 30, 24, pick=2)
    fresh(city, "cabanas", ox, oz, hs=(38, 76), vs=(50, 100), queue=[], n_shops=5, seed=313, w=SP_CW, d=SP_VILLAGE,
          stops=(("bus_stop_sp_cabanas", "Ponto de ônibus Pinewood"),))
    sectors.append({"id": "cabanas", "name": "Pinewood", "x": SP_COLS[1] - A // 2, "z": 0, "w": SP_W - SP_COLS[1] + A // 2, "d": SP_ROWS[1] - A // 2})
    mountain_foot(city, SP_ROWS[1], SP_BASE)
    sectors.append({"id": "pico", "name": "Summit Base", "x": 0, "z": SP_ROWS[1] - A // 2, "w": SP_W, "d": SP_D - SP_ROWS[1] + A // 2})
    city.spawn = (SP_COLS[0] + 15.5, SP_ROWS[0] + 1.5)
    clear_props_on_roads(city)
    yards(city, sectors)
    crossings(city)
    street_lamps(city)
    street_trees(city, sectors)
    # no garden plants under the snow: what the generic planting put down becomes firs and drifts
    swap = {"tree": "tree_fir_snow", "bush": "bush_snow", "flower": "snow_pile", "planter": "snow_pile", "weeds": "snow_pile"}
    for q in city.props:
        if q["type"] in swap:
            q["type"] = swap[q["type"]]
            if q["type"] == "snow_pile": q["solid"] = False
    return city, sectors

# ------------------------------------------------------------------ Willow Creek, the town in the country
FARM_ID, FARM_NAME = "campo", "Willow Creek"
WC_CW = 150
WC_COLS = (A, A + WC_CW + A)
WC_W = WC_COLS[1] + WC_CW + A
WC_TOWN = 112
WC_ROWS = (A, A + WC_TOWN + A)                 # the town, then the farms
WC_FARMS = 96
WC_D = WC_ROWS[1] + WC_FARMS

def fenced(city, x, z, w, d, gate=None):
    """A timber fence round a paddock (4 m panels), open at the gate."""
    for i in range(x, x + w, 4):
        if gate != ("S", i): city.prop("fence_wood", i + 2.0, z + 0.2, solid=False)
        city.prop("fence_wood", i + 2.0, z + d - 0.2, solid=False)
    for j in range(z, z + d, 4):
        city.prop("fence_wood", x + 0.2, j + 2.0, rot=90, solid=False)
        city.prop("fence_wood", x + w - 0.2, j + 2.0, rot=90, solid=False)

def farmstead(city, k, ox, oz, w, d, name, red):
    """One farm: the yard on the road with the red barn, the farmhouse, the silos and the windmill; behind them the
    ploughed field, the wheat, the paddock with the cattle and the orchard."""
    city.zone("dirt", ox + 2, oz, 58, 22)
    barn = Q(gen_place("fazenda_%d" % (k + 1), "Fazenda " + name, "farm", "fazendas"), 18, 12, dw=2, height=4.6, wall=red, roof="#5A5F66", trim="#F4EFE2",
             floor="#B9A27E", roofType="gable", sign=name, style="barn")
    put(city, "fazendas", barn, ox + 5, oz + 5, 18, 12, "S")
    new_home(city, "fazendas", ox + 38, oz + 5, 14, 11, "S")
    city.prop("silo", ox + 27.5, oz + 12.5, radius=1.7)
    city.prop("silo", ox + 31.5, oz + 9.5, radius=1.7)
    city.prop("windmill", ox + 56.5, oz + 4.5)
    city.prop("tractor", ox + 28.5, oz + 3.5, rot=90, id="trator_%d" % (k + 1), placeId="fazenda_%d" % (k + 1))
    city.prop("water_trough", ox + 8.5, oz + 19.5, solid=False)
    city.prop("log_pile", ox + 54.5, oz + 14.5)
    for (hx, hz) in ((2.5, 2.5), (4.0, 2.5), (3.2, 3.9)): city.prop("hay_bale", ox + hx + 0.5, oz + hz + 0.5, rot=int(h01(k, hx, 651) * 4) * 45, solid=False)
    # the fields behind the yard
    fz = oz + 26
    city.zone("crop", ox + 3, fz, 40, 28)
    city.prop("scarecrow", ox + 22.5, fz + 13.5, solid=False)
    city.zone("wheat", ox + 47, fz, w - 52, 28)
    for n in range(5):
        hx, hz = ox + 50 + int(h01(k, n, 653) * (w - 60)), fz + 3 + int(h01(k, n, 655) * 22)
        city.prop("hay_bale", hx + 0.5, hz + 0.5, rot=int(h01(k, n, 657) * 4) * 45, solid=False)
    pz = fz + 32
    pd = d - (pz - oz) - 4
    city.zone("pasture", ox + 3, pz, 44, pd)
    fenced(city, ox + 3, pz, 44, pd, gate=("S", ox + 3 + 20))
    for n in range(6):
        cx, cz = ox + 7 + int(h01(k, n, 659) * 36), pz + 3 + int(h01(k, n, 661) * (pd - 6))
        city.prop("cow", cx + 0.5, cz + 0.5, rot=int(h01(k, n, 663) * 8) * 45, solid=False)
    city.prop("water_trough", ox + 6.5, pz + 2.5, solid=False)
    # the orchard: fruit trees in rows
    for j in range(pz + 2, pz + pd - 1, 5):
        for i in range(ox + 52, ox + w - 6, 5):
            if cell_free(city, i, j): city.prop("tree_mango", i + 0.5, j + 0.5)

def farmland(city, oz, d):
    """The farms north of town, a track between each, and the pond with its jetty at the east end."""
    W = city.w
    names = (("Oak Hollow", "#A63C2E"), ("Three Willows", "#8E3428"), ("Sunny Acre", "#B0563A"))
    fw = 90
    for k, (name, red) in enumerate(names):
        ox = 4 + k * (fw + 6)
        if k: city.vstreet(ox - 5, oz - 2, oz + d - 2, walk_w=0, walk_e=0, width=4)
        farmstead(city, k, ox, oz, fw, d, name, red)
    bus_stop(city, gen_place("bus_stop_wc_fazendas", "Ponto de ônibus Willow Farms", "bus_stop", "fazendas"), 4 + 63, oz + 1, rot=180)
    # the pond
    wx = 4 + 3 * (fw + 6)
    if W - wx > 16:
        pw = W - wx - 4
        shore = lake(city, "water", wx + 1, oz + 30, pw - 2, 26, 665)
        city.zone("deck", wx + pw // 2, oz + 24, 2, 12)
        gen_place("acude_wc", "Lago de Willow Creek", "pier", "fazendas")
        city.area("acude_wc", wx + pw // 2, oz + 24, 2, 6)
        city.prop("bench", wx + pw // 2 - 2.5, oz + 23.5, rot=0, id="banco_acude", placeId="acude_wc")
        for n in range(8):
            i, j, nx, nz = shore[int(h01(n, 3, 667) * len(shore)) % len(shore)]
            if abs(i - (wx + pw // 2)) > 3: city.prop("reeds", i + 0.5 + nx, j + 0.5 + nz, solid=False)
    trees(city, 2, oz + 22, W - 2, oz + d - 1, step=7, kinds=("tree_shade", "bush", "tree_mango", "bush_big", "tree", "flower"), chance=0.35, seed=669)

def build_farm():
    """Willow Creek: the road in along the south edge, Main Street and the village around it, the homesteads on their
    big lots, and the farms along the north edge."""
    city = District(FARM_ID, FARM_NAME, WC_W, WC_D, "bus_stop_wc")
    small_town(city, WC_COLS, WC_ROWS[1], WC_W)
    paved = len(city.roads)
    sectors = []
    ox, oz = WC_COLS[0], WC_ROWS[0]
    coach_station(city, "vilarejo", ox, oz, "rodoviaria_wc", "Rodoviária de Willow Creek", "bus_stop_wc", "Ponto de ônibus da Rodoviária de Willow Creek", "tree_shade",
                  height=3.8, wall="#E9DFC6", roof="#7C3F33", trim="#7A5A3C", roofType="gable", style="frontier")
    fresh(city, "vilarejo", ox, oz, hs=(36, 74), vs=(48, 98), queue=[], n_shops=23, seed=331, w=WC_CW, d=WC_TOWN,
          plazas=(("feira_wc", "Praça da Feira", 18, 12),), parks=(("parque_wc", "Parque do Riacho", 26, 20),), courts=(("campo_wc", "Campinho de Willow Creek"),),
          stops=(("bus_stop_wc_main", "Ponto de ônibus Main Street"),))
    sectors.append({"id": "vilarejo", "name": "Main Street", "x": 0, "z": 0, "w": WC_COLS[1] - A // 2, "d": WC_ROWS[1] - A // 2})
    ox = WC_COLS[1]
    fresh(city, "sitios", ox, oz, hs=(40, 80), vs=(52, 102), queue=[], n_shops=4, seed=337, w=WC_CW, d=WC_TOWN, row_depth=17,
          parks=(("pomar_wc", "Pomar da Colina", 24, 18),), stops=(("bus_stop_wc_sitios", "Ponto de ônibus Orchard Lane"),))
    sectors.append({"id": "sitios", "name": "Orchard Lane", "x": WC_COLS[1] - A // 2, "z": 0, "w": WC_W - WC_COLS[1] + A // 2, "d": WC_ROWS[1] - A // 2})
    farmland(city, WC_ROWS[1], WC_FARMS)
    sectors.append({"id": "fazendas", "name": "Willow Farms", "x": 0, "z": WC_ROWS[1] - A // 2, "w": WC_W, "d": WC_D - WC_ROWS[1] + A // 2})
    city.spawn = (WC_COLS[0] + 15.5, WC_ROWS[0] + 1.5)
    # market stalls on the square: they stand where the generic square had its four trees and flower beds
    for a in city.areas:
        if a["placeId"] == "feira_wc":
            x0, z0, x1, z1 = a["x"], a["z"], a["x"] + a["w"], a["z"] + a["d"]
            inside = lambda q: x0 <= q["x"] < x1 and z0 <= q["z"] < z1
            spots = [(q["x"], q["z"]) for q in city.props if q["type"] == "tree_ornamental" and inside(q)]
            city.props = [q for q in city.props if not (inside(q) and q["type"] in ("tree_ornamental", "rose_bed", "planter"))]
            mid = (z0 + z1) / 2
            for k, (sx, sz) in enumerate(sorted(spots)):
                city.prop("market_stall", sx, sz + (0.6 if sz < mid else -0.6), rot=0 if sz < mid else 180, **({"id": "barraca_feira", "placeId": "feira_wc"} if k == 0 else {}))
    clear_props_on_roads(city)
    yards(city, sectors)
    crossings(city)
    # only the avenues are paved: every other street is a dirt track, with no zebra crossings
    tracks = city.roads[paved:]
    for r in tracks: r["kind"] = "track"
    def on_track(c): return any(r["x"] <= c["x"] and c["x"] + c["w"] <= r["x"] + r["w"] and r["z"] <= c["z"] and c["z"] + c["d"] <= r["z"] + r["d"] for r in tracks)
    city.cross = [c for c in city.cross if not on_track(c)]
    street_lamps(city, step=21)
    street_trees(city, sectors)
    return city, sectors

# ------------------------------------------------------------------ the city
def build():
    city = District(CITY_ID, CITY_NAME, W, D, "bus_stop_centro")
    xs = (0, COLS[1] - A, COLS[2] - A, W - A)
    zs = (0, ROWS[1] - A, ROWS[2] - A, ROWS[3] - A, D - A)
    # the avenue between the first two columns ends at the airport, which spans both
    for x in xs: city.vstreet(x + 2, 0, ROWS[3] if x == xs[1] else D, width=6)
    for z in zs: city.hstreet(z + 2, 0, W, width=6)
    avenues = road_cells(city)
    sectors = []
    def sector(sid, name, col, row): sectors.append({"id": sid, "name": name, "x": COLS[col] - A // 2, "z": ROWS[row] - A // 2, "w": CW + A, "d": CD + A})

    # middle row: the classic neighbourhoods, each grown to four times its old size
    cores = {}
    for sid, make, col, row, spacing in (("medio", DS.maple, 0, 1, (34, 32)), ("comercial", DS.centro, 1, 1, (30, 30)), ("nobre", DS.golden, 2, 1, (40, 38)),
                                         ("pobre", DS.riverside, 1, 2, (30, 28))):
        sub, region, core = classic(city, sid, make, COLS[col], ROWS[row], avenues, spacing, None)
        cores[sid] = (region, core)
        sector(sid, sub.name, col, row)
        if sid == "pobre": city.spawn = (sub.spawn[0] + COLS[col], sub.spawn[1] + ROWS[row])
    clear_props_on_roads(city)
    grow(city, "medio", *cores["medio"], n_shops=26, seed=11,
         parks=(("parque_mg_2", "Parque das Acácias", 30, 22, "E"), ("parque_mg_3", "Bosque Maple", 26, 20, "N")),
         plazas=(("praca_mg", "Praça Maple", 16, 12, "N"),), courts=(("quadra_mg_2", "Quadra da Alameda Pine", "E"),),
         stops=(("bus_stop_mg_2", "Ponto de ônibus Maple Norte", "N"),))
    grow(city, "comercial", *cores["comercial"], n_shops=31, seed=13,
         parks=(("parque_centro_2", "Jardim do Centro", 22, 18, "N"),), plazas=(("praca_norte", "Praça da Estação", 18, 12, "N"), ("praca_leste", "Praça do Comércio", 16, 12, "E")),
         stops=(("bus_stop_centro_2", "Ponto de ônibus Centro Norte", "N"),))
    grow(city, "nobre", *cores["nobre"], n_shops=20, seed=17,
         parks=(("parque_gh_2", "Parque do Mirante", 34, 26, "N"), ("parque_gh_3", "Jardim das Magnólias", 24, 18, "E")),
         plazas=(("praca_gh", "Praça Golden", 16, 12, "N"),), courts=(("quadra_gh_2", "Quadras do Mirante", "N"),),
         stops=(("bus_stop_gh_2", "Ponto de ônibus Golden Norte", "N"),))
    grow(city, "pobre", *cores["pobre"], n_shops=24, seed=19,
         parks=(("parque_rv_2", "Parque da Ponte", 24, 18, "N"),), plazas=(("praca_rv_2", "Praça do Moinho", 14, 10, "E"), ("praca_rv_3", "Largo da Feira", 16, 12, "N")),
         courts=(("quadra_rv_2", "Quadra do Moinho", "N"), ("campo_rv_2", "Campinho da Ponte", "E")), stops=(("bus_stop_rv_2", "Ponto de ônibus Riverside Norte", "N"),))

    foundry_row(city, COLS[0], ROWS[2]); sector("industrial", "Foundry Row", 0, 2)
    blackwater(city, COLS[2], ROWS[2]); sector("gangue", "Blackwater", 2, 2)
    fresh(city, "lago", COLS[0], ROWS[0], hs=(34, 68, 102, 136), vs=(48, 98, 148), queue=[], n_shops=18, seed=23,
          parks=(("parque_lago", "Parque do Lago", 44, 30), ("parque_lago_2", "Bosque das Garças", 26, 20)), plazas=(("praca_lago", "Praça do Píer", 16, 12),),
          courts=(("quadra_lago", "Quadras do Lago"),), stops=(("bus_stop_lago", "Ponto de ônibus Lakeside"),))
    sector("lago", "Lakeside", 0, 0)
    fresh(city, "velha", COLS[1], ROWS[0], hs=(22, 46, 70, 94, 118, 142), vs=(32, 66, 100, 134, 168), queue=[], n_shops=24, seed=29,
          parks=(("parque_velha", "Jardim da Matriz", 22, 16),), plazas=(("praca_velha", "Largo Velho", 20, 14), ("praca_mercado", "Praça do Mercado", 16, 12)),
          courts=(("quadra_velha", "Quadra dos Ofícios"),), stops=(("bus_stop_velha", "Ponto de ônibus Oldtown"),))
    sector("velha", "Oldtown", 1, 0)
    fresh(city, "colina", COLS[2], ROWS[0], hs=(38, 78, 118), vs=(50, 104, 156), queue=[], n_shops=13, seed=31, width=5,
          parks=(("parque_colina", "Parque Panorama", 40, 28), ("parque_colina_2", "Jardim do Alto", 24, 18)), plazas=(("praca_colina", "Praça do Horizonte", 16, 12),),
          courts=(("quadra_colina", "Quadras de tênis Hillcrest"),), stops=(("bus_stop_colina", "Ponto de ônibus Hillcrest"),))
    sector("colina", "Hillcrest", 2, 0)

    airport(city, COLS[0], ROWS[3], COLS[1] + CW - COLS[0], OUT_D)
    outskirts(city, COLS[2], ROWS[3], CW, OUT_D)
    sectors.append({"id": "arredores", "name": "Northfield", "x": 0, "z": ROWS[3] - A // 2, "w": W, "d": D - ROWS[3] + A // 2})

    clear_props_on_roads(city)
    for a in city.areas:
        if a["placeId"] in HAND_PARKS: park_fill(city, a["x"], a["z"], a["w"], a["d"], seed=a["x"] + a["z"], share=0.7)
    yards(city, sectors)
    crossings(city)
    street_lamps(city)
    street_trees(city, sectors)
    return city, sectors

def main():
    for p in list(places.values()):
        if p.get("generated"): del places[p["id"]]
    cities = []
    for make in (build, build_coast, build_snow, build_farm):
        city, sectors = make()
        dj = city.to_json()
        dj["sectors"] = sectors
        if dj["id"] == COAST_ID: dj["seaDepth"] = SHORE
        if dj["id"] == SNOW_ID: dj["climate"] = "snow"
        if dj["id"] == FARM_ID: dj["climate"] = "farm"
        # Keep the rear courtyard and service entrance clear in Full Moon.
        for building in dj["buildings"]:
            if building["placeId"] == "casa_shows":
                next(o for o in building["objects"] if o["type"] == "stage")["x"] = 1
        plan(dj, places, gen_place)
        for b in dj["buildings"]:
            arrange(b, places[b["placeId"]]["type"])
            service_court(b, places[b["placeId"]]["type"])
        settle(dj)
        cities.append(dj)
    finish(cities)

def settle(dj):
    for attempt in range(8):
        # Planting can fence a cell in (a hedge, two trees and a bench around one square of lawn): the plants around
        # it stop blocking, which opens the cell again without moving anything.
        try: validate(dj); break
        except AssertionError as e:
            if len(e.args[0]) < 3 or e.args[0][1] != "cut off cells" or attempt == 7: raise
            for (cx, cz) in e.args[0][2]:
                for q in dj["props"]:
                    if q["solid"] and not q.get("id") and abs(int(q["x"]) - cx) <= 1 and abs(int(q["z"]) - cz) <= 1: q["solid"] = False

def finish(cities):
    on_map = {b["placeId"] for dj in cities for b in dj["buildings"]} | {a["placeId"] for dj in cities for a in dj["areas"]}
    for p in places.values():
        if p["id"] in on_map and p.get("offMap"): p["offMap"] = False
    for pid in [p["id"] for p in places.values() if p.get("generated") and p["id"] not in on_map]: del places[pid]
    warn = [l for l in LOG if "no room for" not in l]
    for l in warn: print("WARN", l)
    print(len(LOG) - len(warn), "objects did not fit their rooms")
    open(WORLD, "w").write(json.dumps({"startDistrict": CITY_ID, "districts": cities}, separators=(",", ":"), ensure_ascii=False) + "\n")
    doc = json.load(open(PLACES))
    doc["places"] = list(places.values())
    open(PLACES, "w").write(json.dumps(doc, indent=1, ensure_ascii=False) + "\n")
    for dj in cities: report(dj)

def report(dj):
    homes = [b for b in dj["buildings"] if places[b["placeId"]]["type"] == "home"]
    print(dj["id"], dj["width"], "x", dj["depth"], len(dj["buildings"]), "buildings:", len(homes), "homes (" + str(sum(1 for b in homes if b.get("walls"))) + " with rooms),",
          len(dj["areas"]), "areas", len(dj["props"]), "props", sum(len(b["objects"]) for b in dj["buildings"]), "objects,", len(GEN), "generated places")
    by = collections.Counter(places[b["placeId"]]["district"] for b in dj["buildings"])
    print("  per neighbourhood:", dict(by))

if __name__ == "__main__":
    main()
