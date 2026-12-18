"""Supplement residential and public rooms without changing existing object IDs or door clearances."""
from world_gen import Room, SIZE, BASE


def arrange(building, use):
    b = building
    w, d = b["w"], b["d"]
    if b.get("units") or (use == "home" and (w-2)*(d-2) < 74):
        return
    room = Room(b)
    for wall in b.get("walls", []):
        for x in range(wall["x"], wall["x"]+wall["w"]):
            for z in range(wall["z"], wall["z"]+wall["d"]):
                room.taken[x, z] = "wall"
    for item in b["objects"]:
        cells = {(item["x"] + dx, item["z"] + dz)
                 for dx in range(item["w"]) for dz in range(item["d"])}
        room.objects.append((item["type"], cells))
        room.taken.update(dict.fromkeys(cells, item["type"]))
    # The same recesses as CourtyardPlan. Preserve the path from the secondary entrance.
    if b["placeId"] in ("casa_shows", "g_lago_library_1"):
        x0 = 6 if use == "venue" else 10
        for x in range(x0 - 1, x0 + 5):
            for z in range(d - 5, d):
                room.taken[x, z] = "courtyard"
        for x in (x0 + 1, x0 + 2):
            for z in (d - 6, d - 7):
                room.reserved.add((x, z))
    if b["placeId"] == "shopping":
        return  # the mall has a fitted floor plan with internal shop dividers

    def put(kind, x, z, reach=1):
        """Fit a piece close to its group, never send it to another corner."""
        width, depth = SIZE[kind]
        candidates = [(abs(i-x) + abs(j-z), i, j)
                      for i in range(x-reach, x+reach+1)
                      for j in range(z-reach, z+reach+1)]
        for dist, i, j in sorted(candidates):
            if dist > reach:
                break
            cells = {(i+dx, j+dz) for dx in range(width) for dz in range(depth)}
            if any(not room.free(*cell) or cell in room.reserved for cell in cells):
                continue
            if not room.connected_ok(cells):
                continue
            model = BASE.get(kind, kind)
            room.objects.append((model, cells))
            room.taken.update(dict.fromkeys(cells, model))
            b["objects"].append(dict(type=model, x=i, z=j, w=width, d=depth))
            return True
        return False

    def lounge(x, z):
        if put("sofa", x, z, 0):
            put("lamp", x-1, z)
            put("armchair", x+2, z-1)
            put("plant", x+3, z)

    if use == "home":
        # Extend groups in their own room, never through an internal partition.
        anchors = list(b["objects"])
        large = (w-2)*(d-2) >= 115
        for item in anchors:
            x, z = item["x"], item["z"]
            kind = item["type"]
            if kind == "bed":
                if not any(o["type"] == "nightstand" and abs(x-o["x"])+abs(z-o["z"]) < 3 for o in anchors):
                    put("nightstand", x-1, z+item["d"]-1, 0) or put("nightstand", x+item["w"], z+item["d"]-1, 0)
                if large:
                    put("plant", x-1, z, 0) or put("lamp", x+item["w"], z, 0)
            elif kind == "sofa":
                put("lamp", x-1, z, 0) or put("plant", x+item["w"], z, 0)
            elif kind == "desk":
                put("bookshelf", x+1, z, 0) or put("lamp", x-1, z, 0)
            elif kind == "tv" and large:
                put("bookshelf", x-2, z, 0) or put("plant", x+1, z, 0)
            elif kind == "armchair" and large:
                put("lamp", x+1, z, 0)
            elif kind == "kitchen_sink" and large:
                put("counter", x-2, z, 0) or put("counter", x+1, z, 0)
        return
    if use == "farm":
        for z in (d-2, d-5):
            for x in (1, 4, w-6, w-3):
                put("shelf", x, z)
        for x in (1, 3, w-5, w-3):
            for z in (3, 4):
                put("crate", x, z)
        put("locker", 5, 1)
        put("desk", w-6, 1)
        put("computer", w-5, 1)
        put("board", 7, d-2)
        put("chair", w-6, 2)
        put("sink", 1, 6)
    elif use == "venue":
        for z in (2, 4, 6):
            for x in (2, 4):
                put("cinema_seat", x, z, 0)
        for z in (3, 5):
            put("bar_stool", w-3, z)
        lounge(11, 9)
        put("vending_machine", 10, 1)
        put("locker", 2, 1)
        put("plant", 1, 7)
        put("plant", 5, 7)
    elif use == "jewelry":
        for x in (1, w-3):
            for z in range(2, d-1, 3):
                put("display_case", x, z)
        for x in (2, w-3):
            put("mirror", x, d-2)
        put("armchair", w//2-1, d-3)
        put("armchair", w//2+1, d-3)
        put("lamp", w//2, d-2)
    elif use in ("parliament", "courthouse", "city_hall"):
        if use == "parliament":
            put("teacher_desk", w//2-1, d-2)
            for x in (1, 3, w-5, w-3):
                for z in (2, 4, 6):
                    put("chair", x, z, 0)
            put("board", 1, d-2)
        else:
            put("computer", w-2, d-2)
            put("locker", 1, d-2)
        for x in (1, w-3):
            put("bookshelf", x, d-2)
            put("plant", x, 1)
        lounge(2, d//2)
    elif use in ("palace", "hotel", "condominium"):
        lounge(2, d//2)
        lounge(w-5, d//2)
        for x in (1, w-4):
            put("bookshelf", x, d-2)
            put("display_case", x, 1)
            put("mirror", x+2, 1)
            put("plant", x, d-4)
        if use == "hotel":
            put("computer", w//2+2, d//2)
            put("locker", w//2-3, d-2)
            put("nightstand", 2, d-2)
        if use == "palace":
            put("table2", w//2-1, 3)
            for x in (w//2-3, w//2+2):
                put("armchair", x, 3)
                put("lamp", x, 1)
    elif use in ("central_bank", "bank"):
        for x in (2, w-4):
            put("atm", x, 1)
            put("desk", x, d-3)
            put("computer", x+1, d-3)
            put("chair", x, d-4)
            put("plant", x, d-2)
        put("board", w//2-1, d-2)
        lounge(2, d//2)
    elif use in ("airport", "bus_terminal"):
        for x in range(2, w-2, 8):
            for dx in range(3):
                put("chair", x+dx, d//2-2, 0)
            put("board", x, d-2)
            put("plant", x+3, d//2-2)
            put("vending_machine", x, 1)
            put("locker", x+2, 1)
    elif use in ("hospital", "health_post", "clinic", "vet", "pharmacy"):
        if (w-2)*(d-2) >= 55:
            put("computer", w//2-2, 3)
            put("locker", 1, d-2)
            for x in (w-4, w-3, w-2):
                put("chair", x, 1, 0)
            put("plant", w-2, 3)
            put("sink", 1, d//2)
    elif use in ("prison", "fire_station", "police", "garage", "factory", "warehouse", "scrapyard"):
        for x in range(2, w-3, 5):
            put("locker", x, d-2)
            if use == "prison":
                put("table2", x, d//2-1)
                put("chair", x, d//2-2)
                put("chair", x+1, d//2)
            else:
                put("shelf", x, 1)
                put("crate", x, d//2)
        put("sink", 1, 1)
        put("board", 2, d-2)
    elif use in ("museum", "library", "community_center", "college", "school", "private_school"):
        for x in (1, w-3):
            put("display_case" if use=="museum" else "bookshelf", x, d-2)
            put("plant", x, 1)
        if use in ("library", "community_center", "museum"):
            lounge(2, d//2)
            put("lamp", w-2, d//2-1)
    elif use in ("supermarket", "car_dealer", "nightclub", "shop", "clothing_store"):
        for x in (1, w-3):
            if use == "nightclub":
                lounge(x, d//2)
                put("bar_stool", x, d-3)
            else:
                put("clothes_rack" if use=="clothing_store" else "display_case", x, d-2)
                put("shelf", x, d//2)
                put("plant", x, 1)


def service_court(b, use):
    """Try a 4 m service court. Commit only when all workstations and routes fit."""
    w, d = b["w"], b["d"]
    if (b["door"]["side"] != "S" or b.get("floors", 1) > 1 or w < 12 or d < 10
            or b.get("walls") or b.get("units") or b.get("courtyardLeft")
            or b["placeId"] in ("casa_shows", "g_lago_library_1")):
        return
    if use in ("factory", "warehouse", "supermarket", "car_dealer"):
        candidates = sorted(range(5, w-8), key=lambda i: abs(2*i+4-w)) + [w-4]
    elif use in ("library", "community_center", "museum", "fire_station", "transport"):
        candidates = [w-4]
    else:
        return
    for left in candidates:
        room = Room(b)
        room.reserved.update((x, z) for x in (left+1, left+2) for z in (d-6, d-7))
        for x in range(left-1, left+5):
            for z in range(d-5, d):
                room.taken[x, z] = "courtyard"
        def cells(o, x, z):
            return {(x+i, z+j) for i in range(o["w"]) for j in range(o["d"])}
        move = []
        for o in b["objects"]:
            area = cells(o, o["x"], o["z"])
            if room.taken.keys() & area or room.reserved & area:
                move.append(o)
            else:
                room.objects.append((o["type"], area))
                room.taken.update(dict.fromkeys(area, o["type"]))
        if len(move) > 5:
            continue
        placed = []
        for o in sorted(move, key=lambda o: -o["w"]*o["d"]):
            positions = sorted((abs(i-o["x"])+abs(j-o["z"]), i, j)
                               for i in range(1, w-o["w"]) for j in range(1, d-o["d"]))
            for _, x, z in positions:
                area = cells(o, x, z)
                if room.taken.keys() & area or room.reserved & area or not room.connected_ok(area):
                    continue
                room.objects.append((o["type"], area))
                room.taken.update(dict.fromkeys(area, o["type"]))
                placed.append((o, x, z))
                break
            else:
                break
        if len(placed) == len(move) and room.objects and room.connected_ok(room.objects[0][1]):
            for o, x, z in placed:
                o.update(x=x, z=z)
            b["courtyardLeft"] = left
            return
