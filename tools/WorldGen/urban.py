"""Infill plan. All coordinates use the same metre grid as city.py."""
# Keep existing place keys so leases, employees and club records survive a move.
# sector, display name, footprint, avenue (south edges are the low-z edges)
VENUES = {
    "quadra_gh_2": ("pobre", "Estádio Riverside", 307, 442, 40, 26, 436),
    "quadra_lago": ("lago", "Arena Lakeside", 12, 51, 42, 24, 44),
    "quadra_vila": ("vila", "Estádio de Coral Bay", 163, 227, 36, 26, 256),
    "arena_sp": ("chales", "Estádio de Silverpine", 66, 92, 38, 28, 84),
    "campo_wc": ("vilarejo", "Estádio de Willow Creek", 11, 92, 32, 28, 124),
}

# Rehouse the same households in the same neighbourhood. Give the library the
# former Lakeside court. Redistribute duplicate services to underserved blocks.
MOVES = {
    "g_lago_library_1": (12,84), "g_lago_bank_1": (43,118),
    "g_pobre_gym_1": (284,498), "casa_rv_10": (337,422), "casa_rv_9": (369,442),
    "g_vila_casa_55": (174,212), "g_vila_casa_56": (133,212),
    "g_vila_casa_58": (191,193), "g_vila_casa_59": (191,181),
    "g_chales_casa_16": (93,71), "g_chales_casa_19": (93,22),
    "g_chales_casa_17": (64,22), "g_chales_casa_18": (114,23),
    "g_vilarejo_casa_15": (64,21),
    "g_medio_bakery_1": (489,529,"gangue"), "g_nobre_pharmacy_1": (566,530,"gangue"),
    "g_comercial_pharmacy_1": (146,389,"industrial"), "g_nobre_bakery_1": (147,526,"industrial"),
}


def plan(d, places, create):
    zones, areas, props = d["zones"], d["areas"], d["props"]

    def inside(g, x, z, w, h):
        return x <= g["x"] < x+w and z <= g["z"] < z+h

    def clear(x, z, w, h):
        for q in props[:]:
            if inside(q,x,z,w,h):
                assert not q.get("placeId"), q
                props.remove(q)

    def rect(x,z,w,h):
        return dict(x=x,z=z,w=w,d=h)

    corridors = []

    def transit(pid, sector, label, cx, road_z, north=False):
        road = next(r for r in zones if r["kind"]=="road" and r["z"]==road_z
                    and r["x"] <= cx < r["x"]+r["w"] and r["w"]>r["d"])
        corridors.append(road)
        z = road_z-2 if north else road_z+road["d"]
        # The shelter is offset from the crossing, leaving the gate axis free.
        for offset in (5,-8,9,-12,13,-16):
            x = cx+offset
            if not all(any(g["kind"]=="sidewalk" and inside(dict(x=i,z=j),g["x"],g["z"],g["w"],g["d"])
                           for g in zones) for i in range(x,x+3) for j in (z,z+1)):
                continue
            if any(a["x"]<x+3 and a["x"]+a["w"]>x and a["z"]<z+2 and a["z"]+a["d"]>z for a in areas):
                continue
            if any(q.get("placeId") and inside(q,x,z,3,2) for q in props):
                continue
            break
        else:
            raise ValueError("No shelter site for "+pid)
        clear(x,z,3,2)
        key = create("bus_"+pid,"Ponto · "+label,"bus_stop",sector)
        areas.append(dict(placeId=key,**rect(x,z,3,2)))
        props.append(dict(type="busstop",id="busstop_"+key,placeId=key,x=x+1.5,
                          z=z+(.5 if north else 1.5),rot=0 if north else 180,solid=True))
        if not any(g["kind"]=="crosswalk" and g["x"]<cx+2 and g["x"]+g["w"]>cx-2
                   and g["z"]==road_z for g in zones):
            zones.append(dict(kind="crosswalk",**rect(cx-1,road_z,2,road["d"])))

    if d["id"]=="neve":
        areas.append(dict(placeId="arena_sp"))
    for a in areas[:]:
        pid = a["placeId"]
        if pid not in VENUES:
            continue
        sector,name,x,z,w,h,road = VENUES[pid]
        if pid=="arena_sp":
            create(pid,name,"stadium",sector)
        else:
            places[pid].update(name=name,district=sector)
            hoops = [q for q in props if q["type"]=="hoop" and inside(q,a["x"],a["z"],a["w"],a["d"])]
            assert len(hoops)==2
            if pid=="quadra_gh_2":
                key = create("quadra_jardins","Quadra dos Jardins","sports_court","nobre")
                areas.append({**a,"placeId":key})
                hoops[0].update(placeId=key,id="hoop_"+key)
            else:
                for q in hoops: props.remove(q)
                zones.remove(dict(kind="court",**rect(a["x"],a["z"],a["w"],a["d"])))
        clear(x,z,w,h)
        a.update(rect(x,z,w,h))
        zones.append(dict(kind="plaza",**rect(x,z,w,h)))
        cx=x+w//2
        props.append(dict(type="flagpole",x=cx-3.5,z=z+(h-1.5 if road>z else 1.5),rot=180 if road>z else 0,solid=True,id="gate_"+pid,placeId=pid))
        transit(pid,sector,name,cx,road,road>z)

    for b in d["buildings"]:
        key = b["placeId"]
        if key not in MOVES:
            continue
        x,z,*sector = MOVES[key]
        clear(x-1,z-1,b["w"]+2,b["d"]+2)
        b.update(x=x,z=z)
        if sector: places[key]["district"]=sector[0]
    if d["id"]=="cidade":
        transit("civico","comercial","Prefeitura",229,240)
        transit("shopping","nobre","Shopping Golden Hills",445,193)

        # Keep the full width of the public entrances clear, including the second door leaf.
        for q in props:
            if q["type"]=="flagpole" and (q["x"],q["z"])==(229.5,246.5):
                q["x"]=224.5
            if q["type"]=="tree_ornamental" and (q["x"],q["z"])==(444.5,198.5):
                q["x"]=439.5

    # Avoid hiding the pig pen at Oak Hollow when the player orbits the barn.
    if d["id"]=="campo":
        for q in props:
            if q["type"]=="tree_mango" and (q["x"],q["z"])==(27.5,155.5):
                q["x"]=36.5

    # A single parked car closes a whole simulated lane. Reserve both directions
    # on event corridors, and leave a clear sight line at all zebra crossings.
    stripes = [g for g in zones if g["kind"]=="crosswalk"]
    def parked(q):
        if q["type"]!="car" or q.get("placeId"): return False
        if any(inside(q,r["x"],r["z"],r["w"],r["d"]) for r in corridors): return True
        return any(inside(q,c["x"]-2,c["z"]-2,c["w"]+4,c["d"]+4) for c in stripes)
    props[:] = [q for q in props if not parked(q)]
