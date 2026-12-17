#!/usr/bin/env python3
"""Generates world.json: the four districts of the city with streets, buildings, interiors and props.
Interiors are placed by a small solver that keeps every free cell connected to the door and every object reachable."""
import json, sys, math, collections

WORLD = sys.argv[1]
PLACES = sys.argv[2]
old = json.load(open(WORLD))
places = {p["id"]: p for p in json.load(open(PLACES))["places"]}

def h01(*v):
    x = 0
    for a in v:
        x = (x * 1103515245 + int(a * 1000) + 12345) & 0x7FFFFFFF
    x ^= x >> 13
    x = (x * 2654435761) & 0xFFFFFFFF
    return (x % 10007) / 10007.0

# ------------------------------------------------------------------ object sizes (cells: w along x, d along z)
SIZE = {
    "bed": (1, 2), "bed2": (2, 2), "crib": (1, 1), "sofa": (2, 1), "armchair": (1, 1), "chair": (1, 1), "table": (1, 1),
    "table2": (2, 1), "desk": (1, 1), "computer": (1, 1), "tv": (1, 1), "bookshelf": (2, 1), "wardrobe": (2, 1),
    "nightstand": (1, 1), "mirror": (1, 1), "fridge": (1, 1), "stove": (1, 1), "kitchen_sink": (1, 1), "microwave": (1, 1),
    "toilet": (1, 1), "sink": (1, 1), "shower": (1, 1), "bathtub": (2, 1), "washer": (1, 1), "clothesline": (2, 1),
    "trash_bin": (1, 1), "plant": (1, 1), "rug": (2, 2), "lamp": (1, 1), "toy_box": (1, 1), "pet_bed": (1, 1),
    "shelf": (2, 1), "shelf3": (3, 1), "shelf4": (4, 1), "counter": (2, 1), "counter3": (3, 1), "checkout": (1, 2),
    "board": (3, 1), "teacher_desk": (2, 1), "crate": (1, 1), "treadmill": (1, 2), "weights": (2, 1), "exercise_bike": (1, 1),
    "yoga_mat": (1, 2), "bar_counter": (3, 1), "bar_counter4": (4, 1), "bar_stool": (1, 1), "pool_table": (2, 1), "arcade": (1, 1),
    "stage": (3, 2), "stage4": (4, 2), "salon_chair": (1, 1), "hospital_bed": (1, 2), "exam_table": (1, 2), "atm": (1, 1),
    "vending_machine": (1, 1), "display_case": (2, 1), "clothes_rack": (2, 1), "cinema_seat": (1, 1), "cinema_screen": (4, 1),
    "cinema_screen6": (6, 1), "locker": (2, 1),
}
BASE = {"bed2": "bed", "table2": "table", "shelf3": "shelf", "shelf4": "shelf", "counter3": "counter", "bar_counter4": "bar_counter",
        "stage4": "stage", "cinema_screen6": "cinema_screen"}

class O:
    """An object to place: kind (size key), anchor (u across the room seen from the door, v depth from the door, both 0..1),
    wall: preference for touching walls (+) or standing free (-), work flag, owner and id."""
    def __init__(self, kind, u, v, wall=1.0, work=False, owner="", id="", rotate=True):
        self.kind, self.u, self.v, self.wall, self.work, self.owner, self.id, self.rotate = kind, u, v, wall, work, owner, id, rotate

# ------------------------------------------------------------------ interiors
def home_set(tier, family, player_bed=False, kids=False, id_prefix=""):
    """Complete home: tier 0 humble, 1 middle, 2 upscale. Anchors: kitchen front-left, bathroom back-left,
    bedroom back-right, living front-right."""
    L = []
    owner = "player" if player_bed else ""
    if family:
        L.append(O("bed2", 0.85, 0.95, 2, owner="parents", id=id_prefix + "bed_parents"))
        L.append(O("bed", 0.6, 0.95, 2, owner=owner, id=id_prefix + ("bed_player" if player_bed else "bed_child")))
    else:
        L.append(O("bed2" if tier >= 1 else "bed", 0.85, 0.95, 2, owner=owner, id=id_prefix + "bed_main"))
    L += [O("wardrobe", 0.75, 1.0, 3), O("nightstand" if tier >= 1 else "lamp", 0.95, 0.8, 2) if tier >= 1 else None,
          O("toilet", 0.05, 1.0, 3), O("sink", 0.18, 1.0, 3), O("shower", 0.0, 0.85, 3), O("mirror", 0.3, 1.0, 3),
          O("washer", 0.0, 0.65, 3), O("fridge", 0.0, 0.1, 3), O("stove", 0.12, 0.05, 3), O("kitchen_sink", 0.25, 0.05, 3),
          O("trash_bin", 0.0, 0.3, 2), O("table", 0.3, 0.45, -1), O("chair", 0.38, 0.38, -1), O("sofa", 0.85, 0.3, 2),
          O("tv", 0.95, 0.05, 3), O("desk", 0.55, 0.8, 2)]
    if tier >= 1:
        L += [O("microwave", 0.35, 0.0, 3), O("armchair", 0.7, 0.2, 1), O("plant", 1.0, 0.45, 2), O("bookshelf", 0.62, 0.55, 2),
              O("chair", 0.22, 0.38, -1)]
    if tier >= 2:
        L += [O("bathtub", 0.1, 0.8, 3), O("computer", 0.5, 0.95, 2), O("lamp", 1.0, 0.6, 2), O("plant", 0.45, 0.02, 2)]
    if kids:
        L += [O("toy_box", 0.5, 0.75, 2)]
    if tier == 0 and family:
        L += [O("clothesline", 0.0, 0.5, 3)]
    return [o for o in L if o]

# ------------------------------------------------------------------ homes with rooms
ESSENTIAL_HOME = ("bed", "wardrobe", "sofa", "tv", "table", "chair", "fridge", "stove", "kitchen_sink", "toilet", "sink", "shower", "washer", "mirror", "trash_bin", "desk")

def _xf(side, cw, cd, r):
    """Canonical rect (seen with the front door on the south wall) -> the building's own cells."""
    x, z, w, d = r
    if side == "S": return x, z, w, d
    if side == "N": return cw - x - w, cd - z - d, w, d
    if side == "W": return z, cw - x - w, d, w
    return cd - z - d, x, d, w

def home_rooms(b, tier, family, player_bed=False, kids=False, id_prefix="", seed=0):
    """A home divided into rooms: living room and kitchen at the front, bathroom and bedrooms at the back, each behind
    its own doorway. Returns (objects, walls) in building cells, or None when the house is too small for walls or
    something essential did not fit (the caller then furnishes it as one open room)."""
    door = b["door"]
    side, dw, off = door["side"], max(1, door["width"]), door["offset"]
    cw, cd = (b["w"], b["d"]) if side in "SN" else (b["d"], b["w"])
    c_off = off if side in "SE" else cw - off - dw
    iw, idd = cw - 2, cd - 2
    bd = 3 if idd < 9 else 4 if idd < 12 else 5        # depth of the back rooms
    hall_d = idd - bd - 1
    if iw < 9 or hall_d < 3: return None
    zp = 1 + hall_d                                     # the partition row
    bath_w = 3 if iw < 14 else 4
    rest_w = iw - bath_w - 1
    beds = 3 if tier >= 2 and rest_w >= 15 else 2 if (family or tier >= 1) and rest_w >= 9 else 1
    rooms = [("bath", 1, bath_w)]
    x = 1 + bath_w + 1
    left = rest_w - (beds - 1)
    for k in range(beds):
        w = left // (beds - k)
        rooms.append(("bed%d" % (k + 1), x, w))
        x += w + 1
        left -= w
    gaps = {name: x0 + w // 2 for (name, x0, w) in rooms}
    walls, run = [], None
    for x in range(1, iw + 2):
        solid = x <= iw and x not in gaps.values()
        if solid and run is None: run = x
        if not solid and run is not None:
            walls.append((run, zp, x - run, 1)); run = None
    for (name, x0, w) in rooms[1:]: walls.append((x0 - 1, zp + 1, 1, bd))

    owner = "player" if player_bed else ""
    sets = {name: [] for (name, _, _) in rooms}
    sets["bath"] = [O("toilet", 0.0, 1.0, 3), O("shower", 1.0, 1.0, 3), O("sink", 0.0, 0.3, 3), O("mirror", 1.0, 0.3, 3)]
    hall = [O("fridge", 0.0, 0.9, 3), O("stove", 0.12, 1.0, 3), O("kitchen_sink", 0.25, 1.0, 3), O("trash_bin", 0.0, 0.45, 2), O("table", 0.22, 0.5, -1),
            O("chair", 0.32, 0.4, -1), O("sofa", 0.8, 0.75, 1), O("tv", 0.85, 0.0, 3)]
    if tier >= 1 and bd >= 4: sets["bath"].append(O("washer", 0.5, 1.0, 3))
    else: hall.append(O("washer", 0.0, 0.15, 3))
    if tier >= 2 and bath_w >= 4: sets["bath"].append(O("bathtub", 0.5, 1.0, 3))
    main = sets["bed1"]
    if family:
        main.append(O("bed2", 0.9, 1.0, 2, owner="parents", id=id_prefix + "bed_parents"))
        child = O("bed", 0.5, 1.0, 2, owner=owner, id=id_prefix + ("bed_player" if player_bed else "bed_child"))
        (sets["bed2"] if beds >= 2 else main).append(child)
    else:
        main.append(O("bed2" if tier >= 1 else "bed", 0.9, 1.0, 2, owner=owner, id=id_prefix + "bed_main"))
    main += [O("wardrobe", 0.1, 1.0, 3), O("nightstand" if tier >= 1 else "lamp", 1.0, 0.5, 2)]
    desk = O("desk", 0.0, 0.6, 2)
    if beds >= 2:
        second = sets["bed2"]
        second.append(desk)
        if family:
            second.append(O("wardrobe", 1.0, 1.0, 3))
            if kids: second.append(O("toy_box", 1.0, 0.4, 2))
        else: second += [O("bookshelf", 1.0, 1.0, 3), O("armchair", 0.9, 0.3, 1)]
        if tier >= 2: second.append(O("computer", 0.0, 0.9, 2))
    else: hall.append(O("desk", 0.55, 0.0, 2))
    if beds >= 3: sets["bed3"] += [O("bed", 0.9, 1.0, 2), O("wardrobe", 0.1, 1.0, 3), O("desk", 0.0, 0.4, 2), O("lamp", 1.0, 0.4, 2)]
    if tier >= 1: hall += [O("microwave", 0.38, 1.0, 3), O("armchair", 0.65, 0.5, 1), O("plant", 1.0, 0.4, 2), O("bookshelf", 0.62, 1.0, 3), O("chair", 0.14, 0.4, -1)]
    if tier >= 2: hall += [O("lamp", 1.0, 0.9, 2), O("plant", 0.45, 0.0, 2), O("rug", 0.8, 0.45, -2)]
    if kids and beds < 2: hall.append(O("toy_box", 0.5, 0.6, 2))
    if tier == 0 and family: hall.append(O("clothesline", 0.4, 0.0, 3))

    out = []
    def furnish_room(pb, origin, objs, reserve=()):
        room = Room(pb)
        for c in reserve: room.reserved.add(c)
        for o in objs:
            r = room.place(o, seed)
            if r is None: continue
            r["x"] += origin[0]; r["z"] += origin[1]
            out.append(r)
    pid = b["placeId"]
    furnish_room({"placeId": pid, "w": cw, "d": hall_d + 2, "door": {"side": "S", "offset": c_off, "width": dw}}, (0, 0), hall,
                 reserve=[(g, hall_d) for g in gaps.values()])
    for (name, x0, w) in rooms:
        furnish_room({"placeId": pid, "w": w + 2, "d": bd + 2, "door": {"side": "S", "offset": gaps[name] - (x0 - 1), "width": 1}}, (x0 - 1, zp), sets[name])
    have = {o["type"] for o in out}
    if any(t not in have for t in ESSENTIAL_HOME): return None
    objects = []
    for o in out:
        o["x"], o["z"], o["w"], o["d"] = _xf(side, cw, cd, (o["x"], o["z"], o["w"], o["d"]))
        objects.append(o)
    real_walls = [dict(zip(("x", "z", "w", "d"), _xf(side, cw, cd, w))) for w in walls]
    return objects, real_walls

def shop_counter(u=0.85, v=0.15, kind="counter", work=True, id=""):
    return O(kind, u, v, 2, work=work, id=id)

def template(ptype, w, d, pid):
    """Objects for an establishment of the given type and size (cells)."""
    area = (w - 2) * (d - 2)
    n = lambda per: max(1, int(area / per))
    L = []
    if ptype in ("supermarket", "convenience"):
        L += [O("checkout", 0.25, 0.15, -1, work=True, id=pid + "_caixa_1"), O("checkout", 0.6, 0.15, -1, work=True, id=pid + "_caixa_2")]
        L += [O("shelf4" if w >= 12 else "shelf", 0.15 + 0.7 * (k % 2), 0.45 + 0.18 * (k // 2), -2, work=(k == 2)) for k in range(min(8, n(14)))]
        L += [O("fridge", 1.0, 0.6, 3), O("fridge", 1.0, 0.8, 3), O("crate", 0.0, 1.0, 3), O("trash_bin", 0.0, 0.0, 3)]
    elif ptype in ("bakery", "cafe", "ice_cream"):
        L += [O("counter", 0.75, 0.6, 1, work=True, id=pid + "_balcao"), O("display_case", 0.55, 0.65, 0), O("stove" if ptype != "ice_cream" else "fridge", 0.9, 1.0, 3),
              O("fridge", 1.0, 0.85, 3), O("kitchen_sink", 0.75, 1.0, 3)]
        L += [O("table", 0.15 + 0.25 * (k % 2), 0.3 + 0.3 * (k // 2), -2) for k in range(min(4, n(10)))]
        L += [O("chair", 0.05, 0.3 + 0.3 * k, 2) for k in range(min(2, n(14)))] + [O("plant", 0.0, 0.0, 3), O("trash_bin", 0.4, 0.0, 3)]
    elif ptype in ("restaurant", "pizzeria"):
        L += [O("counter3" if w >= 9 else "counter", 0.5, 0.75, 0, work=True, id=pid + "_balcao"), O("stove", 0.8, 1.0, 3, work=True), O("stove", 0.6, 1.0, 3),
              O("fridge", 1.0, 1.0, 3), O("kitchen_sink", 0.4, 1.0, 3)]
        L += [O("table2" if k % 3 == 0 and ptype == "restaurant" else "table", 0.15 + 0.3 * (k % 3), 0.2 + 0.22 * (k // 3), -2) for k in range(min(9, n(7)))]
        L += [O("chair", 0.1 + 0.3 * (k % 3), 0.15 + 0.22 * (k // 3), -2) for k in range(min(6, n(10)))]
        L += [O("plant", 0.0, 0.0, 3), O("plant", 1.0, 0.0, 3), O("trash_bin", 1.0, 0.6, 3)]
    elif ptype == "bar":
        L += [O("bar_counter4" if w >= 10 else "bar_counter", 0.6, 0.85, 1, work=True, id=pid + "_balcao"), O("fridge", 1.0, 1.0, 3), O("kitchen_sink", 0.9, 1.0, 3),
              O("pool_table", 0.25, 0.75, -2), O("arcade", 0.0, 1.0, 3)]
        L += [O("bar_stool", 0.45 + 0.12 * k, 0.65, -2) for k in range(3)]
        L += [O("table", 0.2 + 0.3 * (k % 3), 0.2 + 0.25 * (k // 3), -2) for k in range(min(4, n(12)))]
        L += [O("chair", 0.1 + 0.3 * k, 0.15, -1) for k in range(2)] + [O("trash_bin", 0.0, 0.0, 3)]
    elif ptype == "nightclub":
        L += [O("stage4", 0.5, 1.0, 3, work=True, id=pid + "_palco"), O("bar_counter4", 0.9, 0.5, 2, work=True), O("bar_stool", 0.8, 0.4, -1), O("bar_stool", 0.8, 0.55, -1),
              O("sofa", 0.0, 0.3, 3), O("sofa", 0.0, 0.6, 3), O("table", 0.15, 0.45, 0), O("vending_machine", 0.0, 0.0, 3), O("arcade", 1.0, 0.0, 3)]
    elif ptype == "venue":
        L += [O("stage4", 0.5, 1.0, 3, work=True), O("bar_counter", 0.9, 0.3, 2, work=True), O("bar_stool", 0.75, 0.3, -1)]
    elif ptype in ("pharmacy", "health_post", "vet"):
        L += [O("counter", 0.6, 0.3, 0, work=True, id=pid + "_balcao"), O("shelf", 0.1, 0.8, 3), O("shelf", 0.5, 1.0, 3), O("shelf", 0.9, 1.0, 3),
              O("display_case", 0.0, 0.4, 3), O("chair", 0.9, 0.1, 2), O("chair", 1.0, 0.25, 2), O("plant", 0.0, 0.0, 3), O("trash_bin", 1.0, 0.0, 3)]
        if ptype in ("health_post", "vet"):
            L += [O("exam_table", 0.85, 0.75, 2, work=True), O("desk", 0.75, 0.55, 2), O("sink", 1.0, 0.9, 3)]
    elif ptype in ("butcher", "greengrocer"):
        L += [O("display_case", 0.5, 0.55, 0, work=True, id=pid + "_balcao"), O("display_case", 0.2, 0.55, 0), O("fridge", 1.0, 1.0, 3), O("fridge", 0.8, 1.0, 3),
              O("checkout", 0.85, 0.2, -1, work=True), O("crate", 0.0, 0.0, 3), O("crate", 0.0, 0.3, 3), O("shelf", 0.2, 1.0, 3), O("trash_bin", 0.0, 1.0, 3)]
    elif ptype in ("barber", "salon", "spa"):
        k = min(4, max(2, (w - 3) // 2))
        L += [O("salon_chair", 0.2 + 0.6 * i / max(1, k - 1), 1.0, 3, work=(i == 0)) for i in range(k)]
        L += [O("mirror", 0.1 + 0.6 * i / max(1, k - 1), 1.0, 3) for i in range(min(2, k))]
        L += [O("counter", 0.9, 0.2, 1, work=True, id=pid + "_recepcao"), O("sofa", 0.0, 0.3, 3), O("sink", 1.0, 0.8, 3), O("shelf", 1.0, 0.55, 3),
              O("plant", 0.0, 0.0, 3), O("trash_bin", 0.4, 0.0, 3)]
        if ptype == "spa":
            L += [O("exam_table", 0.3, 0.6, -1), O("exam_table", 0.6, 0.6, -1), O("bathtub", 1.0, 1.0, 3), O("plant", 0.6, 0.0, 3)]
    elif ptype == "gym":
        L += [O("counter", 0.85, 0.1, 1, work=True, id=pid + "_recepcao")]
        L += [O("treadmill", 0.1 + 0.18 * k, 1.0, 3) for k in range(min(4, n(12)))]
        L += [O("exercise_bike", 0.0, 0.3 + 0.15 * k, 3) for k in range(min(3, n(16)))]
        L += [O("weights", 0.5 + 0.2 * k, 0.55, -1) for k in range(min(3, n(18)))]
        L += [O("yoga_mat", 0.85 + 0.1 * k, 0.6, 2) for k in range(min(2, n(20)))]
        L += [O("locker", 1.0, 0.95, 3), O("locker", 1.0, 0.7, 3), O("mirror", 0.6, 1.0, 3), O("vending_machine", 0.0, 0.0, 3), O("trash_bin", 0.3, 0.0, 3)]
    elif ptype == "laundromat":
        L += [O("washer", 0.05 + 0.18 * k, 1.0, 3) for k in range(min(6, w - 3))]
        L += [O("washer", 1.0, 0.4 + 0.25 * k, 3) for k in range(2)]
        L += [O("counter", 0.3, 0.2, 0, work=True, id=pid + "_balcao"), O("chair", 0.0, 0.3, 3), O("chair", 0.0, 0.5, 3), O("vending_machine", 1.0, 0.0, 3), O("clothesline", 0.4, 0.6, -1)]
    elif ptype in ("shop", "clothing_store", "toy_store", "pet_shop", "bookstore", "stationery", "hardware", "electronics_store", "furniture_store"):
        L += [O("checkout" if w >= 9 else "counter", 0.8, 0.15, -1 if w >= 9 else 1, work=True, id=pid + "_caixa")]
        main = {"clothing_store": "clothes_rack", "toy_store": "shelf", "pet_shop": "shelf", "bookstore": "bookshelf", "stationery": "shelf",
                "hardware": "shelf", "electronics_store": "display_case", "furniture_store": "sofa", "shop": "shelf"}[ptype]
        L += [O(main, 0.15 + 0.35 * (k % 3), 0.45 + 0.25 * (k // 3), -2) for k in range(min(6, n(10)))]
        L += [O("shelf" if ptype != "bookstore" else "bookshelf", 0.1 + 0.4 * k, 1.0, 3) for k in range(3)]
        extra = {"clothing_store": ["mirror", "clothes_rack"], "toy_store": ["toy_box", "display_case"], "pet_shop": ["pet_bed", "crate"],
                 "bookstore": ["armchair", "table"], "stationery": ["display_case", "crate"], "hardware": ["crate", "crate"],
                 "electronics_store": ["tv", "computer", "tv"], "furniture_store": ["bed2", "wardrobe", "table2", "armchair", "lamp"], "shop": ["display_case", "crate"]}[ptype]
        L += [O(e, 0.0 if i % 2 == 0 else 1.0, 0.4 + 0.2 * i, 3) for i, e in enumerate(extra)]
        L += [O("plant", 0.0, 0.0, 3), O("trash_bin", 1.0, 0.0, 3)]
    elif ptype == "bank":
        L += [O("counter3", 0.25, 0.6, 0, work=True, id=pid + "_caixa_1"), O("counter3", 0.75, 0.6, 0, work=True, id=pid + "_caixa_2"),
              O("desk", 0.0, 0.3, 3, work=True, id=pid + "_gerente"), O("atm", 0.4, 0.0, 3), O("atm", 0.55, 0.0, 3), O("sofa", 1.0, 0.25, 3),
              O("bookshelf", 0.2, 1.0, 3), O("bookshelf", 0.8, 1.0, 3), O("plant", 0.0, 0.0, 3), O("plant", 1.0, 0.0, 3), O("trash_bin", 1.0, 0.5, 3)]
    elif ptype in ("hospital", "clinic"):
        L += [O("counter", 0.5, 0.35, 0, work=True, id=pid + "_recepcao"), O("exam_table", 0.1, 0.75, 2, work=True, id=pid + "_consultorio_1"),
              O("desk", 0.25, 0.8, 2), O("sink", 0.0, 1.0, 3), O("sofa", 1.0, 0.15, 3), O("chair", 0.8, 0.05, 3), O("plant", 0.0, 0.0, 3), O("trash_bin", 0.6, 0.0, 3)]
        if ptype == "hospital":
            L += [O("hospital_bed", 0.6 + 0.12 * k, 1.0, 3, work=(k == 0)) for k in range(3)] + [O("exam_table", 0.9, 0.7, 2, work=True), O("shelf", 1.0, 0.45, 3),
                  O("vending_machine", 0.3, 0.0, 3), O("chair", 0.9, 0.2, 2)]
        else:
            L += [O("shelf", 1.0, 0.7, 3), O("exam_table", 0.7, 0.8, 1, work=True)]
    elif ptype in ("office_law", "tech", "accounting", "agency", "newsroom", "realestate", "coworking", "callcenter", "transport", "construction", "security", "delivery", "garment"):
        L += [O("counter", 0.2, 0.15, 0, work=True, id=pid + "_recepcao"), O("sofa", 1.0, 0.1, 3)]
        k = min(8, n(8))
        L += [O("desk", 0.2 + 0.2 * (i % 4), 0.45 + 0.25 * (i // 4), -1, work=(i < 3)) for i in range(k)]
        L += [O("computer", 0.25 + 0.2 * (i % 4), 0.45 + 0.25 * (i // 4), -1) for i in range(min(4, k))]
        L += [O("chair", 0.2 + 0.2 * (i % 4), 0.6, -1) for i in range(min(3, k))]
        L += [O("bookshelf", 0.1, 1.0, 3), O("board", 0.6, 1.0, 3), O("fridge", 1.0, 1.0, 3), O("plant", 0.0, 0.0, 3), O("trash_bin", 1.0, 0.5, 3)]
        if ptype == "coworking":
            L += [O("table2", 0.5, 0.75, -2), O("vending_machine", 0.0, 0.6, 3), O("armchair", 1.0, 0.3, 3)]
    elif ptype in ("city_hall", "courthouse", "police", "post_office", "fire_station", "community_center", "condominium", "hotel", "daycare", "library", "museum"):
        L += [O("counter3", 0.5, 0.35, 0, work=True, id=pid + "_balcao"), O("sofa", 1.0, 0.1, 3), O("plant", 0.0, 0.0, 3), O("plant", 1.0, 0.0, 3), O("trash_bin", 0.2, 0.0, 3)]
        if ptype == "library":
            L += [O("bookshelf", 0.05 + 0.18 * k, 1.0, 3) for k in range(min(6, w // 3))] + [O("table2", 0.3, 0.65, -2), O("table2", 0.7, 0.65, -2),
                  O("chair", 0.2, 0.55, -1), O("chair", 0.6, 0.55, -1), O("computer", 0.0, 0.5, 3), O("armchair", 1.0, 0.5, 3)]
        elif ptype == "museum":
            L += [O("display_case", 0.2 + 0.3 * (k % 3), 0.6 + 0.2 * (k // 3), -2) for k in range(min(6, n(12)))] + [O("board", 0.5, 1.0, 3), O("bookshelf", 0.0, 0.7, 3)]
        elif ptype == "hotel":
            L += [O("armchair", 0.8, 0.5, 0), O("armchair", 0.9, 0.5, 0), O("table", 0.85, 0.65, -1), O("bed2", 0.1, 1.0, 3), O("wardrobe", 0.3, 1.0, 3),
                  O("vending_machine", 0.0, 0.5, 3), O("crate", 0.6, 1.0, 3)]
        elif ptype == "daycare":
            L += [O("crib", 0.1 + 0.15 * k, 1.0, 3) for k in range(3)] + [O("toy_box", 0.8, 1.0, 3), O("table", 0.5, 0.6, -2), O("chair", 0.4, 0.6, -1),
                  O("chair", 0.6, 0.6, -1), O("board", 0.6, 1.0, 3), O("toilet", 1.0, 0.8, 3), O("sink", 1.0, 0.65, 3)]
        elif ptype == "fire_station":
            L += [O("locker", 0.0, 0.6, 3), O("locker", 0.0, 0.85, 3), O("bed", 0.7, 1.0, 3), O("bed", 0.85, 1.0, 3), O("table2", 0.5, 0.7, -1), O("crate", 1.0, 0.5, 3)]
        elif ptype == "police":
            L += [O("desk", 0.2, 0.6, -1, work=True), O("desk", 0.7, 0.6, -1), O("computer", 0.3, 0.6, -1), O("locker", 0.0, 1.0, 3), O("board", 0.6, 1.0, 3)]
        elif ptype == "condominium":
            L += [O("armchair", 0.7, 0.6, 1), O("armchair", 0.85, 0.6, 1), O("table", 0.78, 0.75, -1), O("locker", 0.0, 0.8, 3), O("vending_machine", 1.0, 0.9, 3)]
        else:
            L += [O("desk", 0.2, 0.7, -1, work=True), O("desk", 0.6, 0.7, -1), O("chair", 0.2, 0.5, -1), O("bookshelf", 0.1, 1.0, 3), O("board", 0.6, 1.0, 3),
                  O("computer", 0.4, 0.7, -1)]
    elif ptype == "community_center_":
        pass
    elif ptype in ("cinema", "theater"):
        screen = "cinema_screen6" if w >= 12 else "cinema_screen"
        L += [O(screen if ptype == "cinema" else ("stage4" if w >= 10 else "stage"), 0.5, 1.0, 3, work=(ptype == "theater"))]
        L += [O("counter", 0.9, 0.05, 1, work=True, id=pid + "_bilheteria"), O("vending_machine", 0.0, 0.0, 3), O("trash_bin", 0.25, 0.0, 3)]
    elif ptype in ("pool_club",):
        L += [O("counter", 0.2, 0.2, 1, work=True, id=pid + "_recepcao"), O("locker", 1.0, 0.6, 3), O("locker", 1.0, 0.85, 3), O("shower", 0.0, 1.0, 3),
              O("shower", 0.15, 1.0, 3), O("toilet", 0.35, 1.0, 3), O("sink", 0.5, 1.0, 3), O("mirror", 0.6, 1.0, 3), O("bar_counter", 0.5, 0.45, 0, work=True),
              O("bar_stool", 0.4, 0.35, -1), O("bar_stool", 0.6, 0.35, -1), O("vending_machine", 1.0, 0.0, 3), O("plant", 0.0, 0.0, 3)]
    elif ptype == "car_dealer":
        L += [O("desk", 0.85, 0.8, 1, work=True, id=pid + "_vendas"), O("desk", 0.85, 0.5, 1), O("chair", 0.7, 0.8, -1), O("chair", 0.7, 0.5, -1),
              O("display_case", 0.4, 1.0, 3), O("sofa", 1.0, 0.1, 3), O("vending_machine", 0.0, 1.0, 3), O("plant", 0.0, 0.0, 3)]
    elif ptype == "garage":
        L += [O("counter", 0.85, 0.2, 1, work=True, id=pid + "_balcao"), O("shelf", 0.0, 0.5, 3), O("shelf", 0.0, 0.8, 3), O("crate", 0.3, 1.0, 3),
              O("crate", 0.4, 1.0, 3), O("locker", 1.0, 0.8, 3), O("table2", 1.0, 0.55, 3), O("trash_bin", 1.0, 1.0, 3)]
    elif ptype == "gas_station":
        L += [O("checkout", 0.6, 0.3, -1, work=True, id=pid + "_caixa"), O("shelf", 0.2, 0.6, -1), O("shelf", 0.2, 0.9, 3), O("fridge", 1.0, 1.0, 3),
              O("fridge", 1.0, 0.8, 3), O("vending_machine", 0.0, 0.0, 3), O("atm", 0.0, 0.3, 3), O("table", 0.8, 0.6, -1), O("trash_bin", 1.0, 0.0, 3)]
    elif ptype == "mall":
        pass   # laid out by units (see mall_units)
    elif ptype == "factory":
        # production line: benches where people work, stock at the back, lockers by the door
        k = min(8, n(22))
        L += [O("table2", 0.12 + 0.25 * (i % 4), 0.4 + 0.22 * (i // 4), -2, work=True, id=pid + "_bancada_" + str(i + 1)) for i in range(k)]
        L += [O("counter", 0.9, 0.1, 1, work=True, id=pid + "_expedicao"), O("desk", 0.1, 0.1, 2, work=True, id=pid + "_supervisao"), O("computer", 0.2, 0.1, 2)]
        L += [O("crate", 0.05 + 0.1 * i, 1.0, 3) for i in range(min(8, w // 2 - 2))]
        L += [O("shelf4" if w >= 14 else "shelf", 1.0, 0.75, 3), O("shelf", 1.0, 0.5, 3), O("locker", 0.0, 0.35, 3), O("locker", 0.0, 0.6, 3),
              O("vending_machine", 0.0, 0.85, 3), O("trash_bin", 0.5, 0.0, 3), O("board", 0.5, 1.0, 3)]
    elif ptype == "warehouse":
        L += [O("counter", 0.85, 0.12, 1, work=True, id=pid + "_balcao"), O("desk", 0.12, 0.12, 2, work=True), O("computer", 0.22, 0.12, 2)]
        L += [O("shelf4" if w >= 12 else "shelf", 0.2 + 0.6 * (i % 2), 0.4 + 0.2 * (i // 2), -2, work=(i == 0)) for i in range(min(6, n(18)))]
        L += [O("crate", 0.05 + 0.1 * i, 1.0, 3) for i in range(min(8, w // 2 - 2))] + [O("locker", 0.0, 0.5, 3), O("trash_bin", 1.0, 0.0, 3)]
    elif ptype == "internet_cafe":
        k = min(8, n(7))
        L += [O("counter", 0.85, 0.15, 1, work=True, id=pid + "_balcao"), O("vending_machine", 0.0, 0.0, 3), O("fridge", 1.0, 0.4, 3)]
        L += [O("desk", 0.1 + 0.25 * (i % 4), 0.55 + 0.3 * (i // 4), 1, id=pid + "_pc_" + str(i + 1)) for i in range(k)]
        L += [O("computer", 0.15 + 0.25 * (i % 4), 0.6 + 0.3 * (i // 4), 1) for i in range(k)]
        L += [O("arcade", 1.0, 0.8, 3), O("trash_bin", 0.3, 0.0, 3)]
    elif ptype == "pawn_shop":
        L += [O("counter", 0.5, 0.6, 0, work=True, id=pid + "_balcao"), O("display_case", 0.2, 0.75, 0), O("display_case", 0.8, 0.75, 0),
              O("shelf", 0.0, 0.5, 3), O("shelf", 1.0, 0.5, 3), O("locker", 0.5, 1.0, 3), O("tv", 0.2, 1.0, 3), O("crate", 0.85, 1.0, 3), O("trash_bin", 1.0, 0.0, 3)]
    elif ptype == "scrapyard":
        L += [O("counter", 0.85, 0.2, 1, work=True, id=pid + "_balcao"), O("table2", 0.2, 0.6, -1, work=True), O("shelf", 0.0, 0.85, 3)]
        L += [O("crate", 0.1 + 0.12 * i, 1.0, 3) for i in range(min(6, w // 2 - 1))] + [O("locker", 1.0, 0.7, 3), O("trash_bin", 0.4, 0.0, 3)]
    elif ptype == "hideout":
        L += [O("sofa", 0.2, 0.3, 1), O("armchair", 0.45, 0.3, 0), O("tv", 0.3, 0.0, 3), O("table2", 0.7, 0.55, -2), O("chair", 0.6, 0.5, -1), O("chair", 0.8, 0.5, -1),
              O("pool_table", 0.3, 0.7, -2), O("arcade", 0.0, 0.6, 3), O("fridge", 1.0, 0.2, 3), O("locker", 1.0, 0.8, 3), O("bed", 0.05, 1.0, 3)]
        L += [O("crate", 0.4 + 0.1 * i, 1.0, 3) for i in range(min(5, w // 3))] + [O("desk", 0.9, 1.0, 2, id=pid + "_mesa"), O("computer", 0.8, 1.0, 2)]
    elif ptype == "prison":
        L += [O("counter3", 0.5, 0.15, 0, work=True, id=pid + "_recepcao"), O("desk", 0.15, 0.3, 1, work=True), O("computer", 0.25, 0.3, 1), O("locker", 1.0, 0.2, 3)]
        L += [O("bed", 0.04 + 0.13 * i, 1.0, 3, id=pid + "_cela_" + str(i + 1)) for i in range(min(7, (w - 2) // 2))]
        L += [O("toilet", 1.0, 1.0, 3), O("sink", 1.0, 0.85, 3), O("shower", 1.0, 0.7, 3), O("table2", 0.3, 0.6, -2), O("table2", 0.6, 0.6, -2),
              O("chair", 0.25, 0.52, -1), O("chair", 0.55, 0.52, -1), O("weights", 0.0, 0.7, 3), O("bookshelf", 0.0, 0.5, 3), O("stove", 0.85, 0.45, 2, work=True)]
    elif ptype in ("bus_terminal", "airport"):
        k = 3 if ptype == "airport" else 2
        L += [O("counter", 0.15 + 0.3 * i, 1.0, 3, work=True, id=pid + "_guiche_" + str(i + 1)) for i in range(k)]
        L += [O("chair", 0.15 + 0.1 * (i % 6), 0.35 + 0.18 * (i // 6), -2) for i in range(min(18 if ptype == "airport" else 12, n(6)))]
        L += [O("vending_machine", 0.0, 0.0, 3), O("atm", 0.0, 0.3, 3), O("trash_bin", 1.0, 0.0, 3), O("plant", 1.0, 0.5, 3), O("board", 0.9, 1.0, 3),
              O("locker", 0.0, 0.7, 3)]
        if ptype == "airport":
            L += [O("display_case", 0.85, 0.3, 0), O("counter", 0.9, 0.55, 1, work=True, id=pid + "_cafe"), O("sofa", 0.5, 0.1, -1), O("plant", 0.0, 0.5, 3)]
    else:
        L += [O("counter", 0.5, 0.4, 0, work=True, id=pid + "_balcao"), O("plant", 0.0, 0.0, 3), O("trash_bin", 1.0, 0.0, 3)]
    return [o for o in L if o]

# ------------------------------------------------------------------ the solver
class Room:
    def __init__(self, b):
        self.b = b
        self.w, self.d = b["w"], b["d"]
        self.taken = {}
        door = b["door"]
        side, off, width = door["side"], door["offset"], max(1, door["width"])
        self.reserved = set()
        self.door_cells = []
        for k in range(width):
            if side == "W": c, inn = (0, off + k), (1, 0)
            elif side == "N": c, inn = (off + k, self.d - 1), (0, -1)
            elif side == "E": c, inn = (self.w - 1, off + k), (-1, 0)
            else: c, inn = (off + k, 0), (0, 1)
            first = (c[0] + inn[0], c[1] + inn[1])
            self.door_cells.append(first)
            self.reserved.add(first)
            self.reserved.add((first[0] + inn[0], first[1] + inn[1]))
        self.side = side
        self.inward = inn
        self.objects = []

    def inside(self, x, z):
        return 1 <= x <= self.w - 2 and 1 <= z <= self.d - 2

    def free(self, x, z):
        return self.inside(x, z) and (x, z) not in self.taken

    def to_room(self, u, v):
        """Anchor in door space (u: left to right seen from the door, v: depth from the door) -> interior cell coordinates."""
        iw, idd = self.w - 2, self.d - 2
        s = self.side
        if s == "S": fx, fz = u, v
        elif s == "N": fx, fz = 1 - u, 1 - v
        elif s == "W": fx, fz = v, 1 - u
        else: fx, fz = 1 - v, u
        return 1 + fx * (iw - 1), 1 + fz * (idd - 1)

    def connected_ok(self, extra):
        cells = set(extra)
        blocked = lambda x, z: (x, z) in self.taken or (x, z) in cells
        start = self.door_cells[0]
        seen = {start}
        q = collections.deque([start])
        while q:
            x, z = q.popleft()
            for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                n = (x + dx, z + dz)
                if n in seen or not self.inside(*n) or blocked(*n): continue
                seen.add(n)
                q.append(n)
        total = sum(1 for x in range(1, self.w - 1) for z in range(1, self.d - 1) if not blocked(x, z))
        if len(seen) != total: return False
        # every object (placed ones and the new one) keeps a free side cell
        objs = self.objects + [("new", extra)]
        for _, oc in objs:
            ok = False
            for (x, z) in oc:
                for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    n = (x + dx, z + dz)
                    if n in oc: continue
                    if self.inside(*n) and not blocked(*n): ok = True
            if not ok: return False
        return True

    def place(self, o, seed=0):
        base = BASE.get(o.kind, o.kind)
        sw, sd = SIZE[o.kind]
        ax, az = self.to_room(o.u, o.v)
        cands = []
        shapes = [(sw, sd)] + ([(sd, sw)] if sw != sd and o.rotate else [])
        for (w, d) in shapes:
            for x in range(1, self.w - w):
                for z in range(1, self.d - d):
                    cells = [(x + i, z + j) for i in range(w) for j in range(d)]
                    if any(c in self.taken or c in self.reserved for c in cells): continue
                    touch = 0
                    for (cx, cz) in cells:
                        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                            if not self.inside(cx + dx, cz + dz): touch += 1
                    cxm, czm = x + (w - 1) / 2, z + (d - 1) / 2
                    dist = math.hypot(cxm - ax, czm - az)
                    score = o.wall * min(touch, 3) - dist * 1.0 + h01(x, z, seed) * 0.05
                    cands.append((score, x, z, w, d, cells))
        cands.sort(key=lambda c: -c[0])
        for score, x, z, w, d, cells in cands[:400]:
            if self.connected_ok(cells):
                for c in cells: self.taken[c] = base
                self.objects.append((base, set(cells)))
                rec = {"type": base, "x": x, "z": z, "w": w, "d": d}
                if o.id: rec["id"] = o.id
                if o.owner: rec["owner"] = o.owner
                if o.work: rec["work"] = True
                return rec
        return None

def furnish(b, objs, seed=0, log=None):
    room = Room(b)
    out = []
    # The dental clinic has 25 interior cells. Reserve the second treatment
    # station before the waiting room, then bring in the smaller loose pieces.
    if b["placeId"] == "clinica_odonto":
        objs = sorted(objs, key=lambda item: not item.work)
    for o in objs:
        r = room.place(o, seed)
        if r is None:
            if log is not None: log.append(b["placeId"] + ": no room for " + o.kind)
            continue
        out.append(r)
    return out

def rows_layout(b, kind, front_gap=2, back_gap=1, aisle_every=4, col_gap=1, extra=None):
    """Classroom / cinema rows: one desk or seat per cell, rows separated by a free row, a central aisle."""
    room = Room(b)
    out = []
    for o in (extra or []):
        r = room.place(o)
        if r: out.append(r)
    iw, idd = b["w"] - 2, b["d"] - 2
    for z in range(1 + front_gap, b["d"] - 1 - back_gap, 2):
        for x in range(2, b["w"] - 2):
            if (x - 2) % (aisle_every + 1) == aisle_every: continue
            if (x, z) in room.taken or (x, z) in room.reserved: continue
            if room.connected_ok([(x, z)]):
                room.taken[(x, z)] = kind
                room.objects.append((kind, {(x, z)}))
                out.append({"type": kind, "x": x, "z": z, "w": 1, "d": 1})
    return out

# ------------------------------------------------------------------ district builder
class District:
    def __init__(self, id, name, w, d, bus_stop):
        self.id, self.name, self.w, self.d, self.bus = id, name, w, d, bus_stop
        self.ground = []      # zones painted first (yards, lawns, plazas, parking, water...)
        self.walks = set()    # sidewalk cells (clipped against roads)
        self.roads = []
        self.cross = []
        self.late = []        # zones painted after roads (rare)
        self.buildings = []
        self.areas = []
        self.props = []
        self.spawn = (0.5, 0.5)

    def zone(self, kind, x, z, w, d):
        self.ground.append({"kind": kind, "x": x, "z": z, "w": w, "d": d})

    def walk(self, x, z, w, d):
        for i in range(x, x + w):
            for j in range(z, z + d):
                if 0 <= i < self.w and 0 <= j < self.d: self.walks.add((i, j))

    def hstreet(self, z, x0, x1, walk_s=2, walk_n=2, width=4):
        self.walk(x0, z - walk_s, x1 - x0, walk_s)
        self.walk(x0, z + width, x1 - x0, walk_n)
        self.roads.append({"kind": "road", "x": x0, "z": z, "w": x1 - x0, "d": width})

    def vstreet(self, x, z0, z1, walk_w=2, walk_e=2, width=4):
        self.walk(x - walk_w, z0, walk_w, z1 - z0)
        self.walk(x + width, z0, walk_e, z1 - z0)
        self.roads.append({"kind": "road", "x": x, "z": z0, "w": width, "d": z1 - z0})

    def crossing(self, x, z, w=4, d=4, sw=2, sn=None):
        """Crosswalks around the intersection of a vertical road at x (width w) and a horizontal road at z (depth d),
        drawn only where they lie on road."""
        sn = sw if sn is None else sn
        road = set()
        for r in self.roads:
            for i in range(r["x"], r["x"] + r["w"]):
                for j in range(r["z"], r["z"] + r["d"]): road.add((i, j))
        for c in ((x, z - sw, w, sw), (x, z + d, w, sn), (x - 2, z, 2, d), (x + w, z, 2, d)):
            if all((i, j) in road for i in range(c[0], c[0] + c[2]) for j in range(c[1], c[1] + c[3])):
                self.cross.append({"kind": "crosswalk", "x": c[0], "z": c[1], "w": c[2], "d": c[3]})

    def zebra(self, x, z, w, d):
        self.cross.append({"kind": "crosswalk", "x": x, "z": z, "w": w, "d": d})

    def building(self, pid, x, z, w, d, door="S", off=None, dw=1, height=3.0, wall="#F2E3C6", roof="#C8553D", floor="#D9C3A5",
                 trim="#FFFFFF", roofType="flat", sign="", floors=1, style="", objects=None, units=None, floorHeight=0):
        if pid not in places: raise SystemExit("unknown place " + pid)
        if off is None: off = ((w if door in "SN" else d) - dw) // 2
        b = {"placeId": pid, "x": x, "z": z, "w": w, "d": d, "door": {"side": door, "offset": off, "width": dw}, "height": height,
             "wall": wall, "roof": roof, "floor": floor, "trim": trim, "roofType": roofType}
        if sign: b["sign"] = sign
        if floors > 1: b["floors"] = floors
        if floorHeight: b["floorHeight"] = floorHeight
        if style: b["style"] = style
        if units: b["units"] = units
        b["objects"] = objects if objects is not None else []
        self.buildings.append(b)
        return b

    def area(self, pid, x, z, w, d):
        if pid not in places: raise SystemExit("unknown place " + pid)
        self.areas.append({"placeId": pid, "x": x, "z": z, "w": w, "d": d})

    def prop(self, type, x, z, rot=0, solid=True, id="", placeId="", radius=0, radiusX=0):
        p = {"type": type, "x": x, "z": z, "rot": rot, "solid": solid}
        if radius: p["radius"] = radius
        if radiusX: p["radiusX"] = radiusX
        if id: p["id"] = id
        if placeId: p["placeId"] = placeId
        self.props.append(p)

    def sidewalk_rects(self):
        road = set()
        for r in self.roads + self.cross:
            for i in range(r["x"], r["x"] + r["w"]):
                for j in range(r["z"], r["z"] + r["d"]): road.add((i, j))
        cells = self.walks - road
        used = set()
        rects = []
        for j in range(self.d):
            for i in range(self.w):
                if (i, j) not in cells or (i, j) in used: continue
                w = 1
                while (i + w, j) in cells and (i + w, j) not in used: w += 1
                d = 1
                while all((i + k, j + d) in cells and (i + k, j + d) not in used for k in range(w)): d += 1
                for a in range(w):
                    for c in range(d): used.add((i + a, j + c))
                rects.append({"kind": "sidewalk", "x": i, "z": j, "w": w, "d": d})
        return rects

    def park_cars(self):
        """Cars standing on a street are parked along the kerb, all on the same side of that street, so the other
        lane stays free for the traffic. They face the way their lane runs (keep right)."""
        for r in self.roads:
            horiz = r["w"] >= r["d"]
            lo, width = (r["z"], r["d"]) if horiz else (r["x"], r["w"])
            cars = [p for p in self.props if p["type"] == "car"
                    and r["x"] - 0.5 <= p["x"] <= r["x"] + r["w"] + 0.5 and r["z"] - 0.5 <= p["z"] <= r["z"] + r["d"] + 0.5]
            if not cars: continue
            across = "z" if horiz else "x"
            high = sum(1 for p in cars if p[across] - lo >= width / 2) * 2 >= len(cars)
            for p in cars:
                p[across] = lo + width - 1.0 if high else lo + 1.0
                # +X lanes run along the low-z kerb and +Z lanes along the high-x kerb
                if horiz: p["rot"] = 270 if high else 90
                else: p["rot"] = 0 if high else 180

    def to_json(self):
        self.park_cars()
        zones = self.ground + self.sidewalk_rects() + self.roads + self.cross + self.late
        return {"id": self.id, "name": self.name, "busStop": self.bus, "width": self.w, "depth": self.d, "zones": zones,
                "buildings": self.buildings, "areas": self.areas, "props": self.props, "spawnX": self.spawn[0], "spawnZ": self.spawn[1]}

# ------------------------------------------------------------------ validation (mirrors WorldMap)
BLOCKING = {"water", "pool", "airfield", "runway", "taxiway", "apron", "sea", "shallows"}

def validate(dj):
    W, D = dj["width"], dj["depth"]
    cost = [[12] * D for _ in range(W)]
    for z in dj["zones"]:
        c = 0 if z["kind"] in BLOCKING else 10
        for i in range(z["x"], z["x"] + z["w"]):
            for j in range(z["z"], z["z"] + z["d"]):
                assert 0 <= i < W and 0 <= j < D, (dj["id"], z)
                cost[i][j] = c
    owner = {}
    for b in dj["buildings"]:
        for i in range(b["x"], b["x"] + b["w"]):
            for j in range(b["z"], b["z"] + b["d"]):
                assert 0 <= i < W and 0 <= j < D, (dj["id"], b["placeId"], "leaves map")
                assert (i, j) not in owner, (dj["id"], b["placeId"], "overlaps", owner[(i, j)])
                owner[(i, j)] = b["placeId"]
                edge = i in (b["x"], b["x"] + b["w"] - 1) or j in (b["z"], b["z"] + b["d"] - 1)
                cost[i][j] = 0 if edge else 10
        s, off, dw = b["door"]["side"], b["door"]["offset"], b["door"]["width"]
        for k in range(max(1, dw)):
            if s == "W": c, o = (b["x"], b["z"] + off + k), (-1, 0)
            elif s == "N": c, o = (b["x"] + off + k, b["z"] + b["d"] - 1), (0, 1)
            elif s == "E": c, o = (b["x"] + b["w"] - 1, b["z"] + off + k), (1, 0)
            else: c, o = (b["x"] + off + k, b["z"]), (0, -1)
            cost[c[0]][c[1]] = 8
        for o in b["objects"] + b.get("walls", []):
            if o.get("type") == "rug": continue
            for i in range(o["x"], o["x"] + o["w"]):
                for j in range(o["z"], o["z"] + o["d"]):
                    cost[b["x"] + i][b["z"] + j] = 0
    for p in dj["props"]:
        if p["solid"]:
            px, pz = int(math.floor(p["x"])), int(math.floor(p["z"]))
            cost[px][pz] = 0
            rz = p.get("radius", 0); rx = p.get("radiusX", 0) or rz
            if rz:      # wide props (a fountain's basin, a pond) block an oval of cells, as WorldMap does
                for i in range(px - int(math.ceil(rx)), px + int(math.ceil(rx)) + 1):
                    for j in range(pz - int(math.ceil(rz)), pz + int(math.ceil(rz)) + 1):
                        if 0 <= i < len(cost) and 0 <= j < len(cost[0]) and ((i + 0.5 - p["x"]) / rx) ** 2 + ((j + 0.5 - p["z"]) / rz) ** 2 <= 1: cost[i][j] = 0
        assert (int(p["x"]), int(p["z"])) not in owner, (dj["id"], "prop inside", owner.get((int(p["x"]), int(p["z"]))), p)
    for b in dj["buildings"]:
        s, off, dw = b["door"]["side"], b["door"]["offset"], b["door"]["width"]
        if s == "W": c = (b["x"] - 1, b["z"] + off)
        elif s == "N": c = (b["x"] + off, b["z"] + b["d"])
        elif s == "E": c = (b["x"] + b["w"], b["z"] + off)
        else: c = (b["x"] + off, b["z"] - 1)
        assert 0 <= c[0] < W and 0 <= c[1] < D and cost[c[0]][c[1]] > 0 and c not in owner, (dj["id"], b["placeId"], "door opens on nothing", c)
        for z in dj["zones"]:
            if z["kind"] in ("yard", "dirt", "lawn", "path", "sand"): continue
            ov = b["x"] < z["x"] + z["w"] and z["x"] < b["x"] + b["w"] and b["z"] < z["z"] + z["d"] and z["z"] < b["z"] + b["d"]
            assert not ov, (dj["id"], b["placeId"], "stands on", z)
        for a in dj["areas"]:
            ov = b["x"] < a["x"] + a["w"] and a["x"] < b["x"] + b["w"] and b["z"] < a["z"] + a["d"] and a["z"] < b["z"] + b["d"]
            assert not ov, (dj["id"], b["placeId"], "overlaps area", a["placeId"])
    sx, sz = int(dj["spawnX"]), int(dj["spawnZ"])
    assert cost[sx][sz] > 0, (dj["id"], "spawn blocked")
    seen = {(sx, sz)}
    q = collections.deque([(sx, sz)])
    while q:
        x, z = q.popleft()
        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + dx, z + dz)
            if 0 <= n[0] < W and 0 <= n[1] < D and n not in seen and cost[n[0]][n[1]] > 0:
                seen.add(n)
                q.append(n)
    cut = [(x, z) for x in range(W) for z in range(D) if cost[x][z] > 0 and (x, z) not in seen]
    assert not cut, (dj["id"], "cut off cells", cut[:20], len(cut))
    return True
