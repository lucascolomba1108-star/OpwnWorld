using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Builds the whole 3D district from layout data, using only procedural low-poly geometry.
    /// Conventions: 1 unit = 1 m; cell (x,z) covers [x,x+1) x [z,z+1); ground at y = 0.
    /// The camera looks towards +x,+z, so the south (-z) and west (-x) faces are the visible ones.
    /// </summary>
    public static class WorldBuilder
    {
        public const float WallThickness = 0.25f;
        public const float DoorHeight = 2.05f;
        public const float GroundMargin = 14f;
        /// <summary>Merge non-moving geometry into static batches after building (recommended on mobile).</summary>
        public static bool CombineStatic = true;

        static readonly Color Grass = MaterialCache.Hex("#B4DBA2");
        static readonly Color GrassOuter = MaterialCache.Hex("#A5CF98");
        static readonly Color Road = MaterialCache.Hex("#8A93A1");
        static readonly Color RoadMark = MaterialCache.Hex("#F4F1E6");
        static readonly Color Sidewalk = MaterialCache.Hex("#E3DED2");
        static readonly Color Plaza = MaterialCache.Hex("#EDDDBB");
        static readonly Color PlazaTrim = MaterialCache.Hex("#DCC79E");
        static readonly Color Yard = MaterialCache.Hex("#C6E4B0");
        static readonly Color Dirt = MaterialCache.Hex("#D8BE96");
        static readonly Color Parking = MaterialCache.Hex("#A2AAB6");
        static readonly Color Glass = MaterialCache.Hex("#BFE4F0");
        static readonly Color Wood = MaterialCache.Hex("#C99B6B");
        static readonly Color WoodDark = MaterialCache.Hex("#9C6F4A");
        static readonly Color WoodLight = MaterialCache.Hex("#DDB98F");
        static readonly Color Metal = MaterialCache.Hex("#6B7280");
        static readonly Color MetalDark = MaterialCache.Hex("#3D4148");
        static readonly Color White = MaterialCache.Hex("#F5F2EA");
        static readonly Color Cream = MaterialCache.Hex("#EDE7DA");
        static readonly Color[] Greens = { MaterialCache.Hex("#8CCB8A"), MaterialCache.Hex("#77BD83"), MaterialCache.Hex("#A3D59A"), MaterialCache.Hex("#6FB07C") };
        static readonly Color[] Accents = { MaterialCache.Hex("#EF6F6C"), MaterialCache.Hex("#F2A65A"), MaterialCache.Hex("#F7D460"), MaterialCache.Hex("#7CC68D"), MaterialCache.Hex("#5BB5C5"), MaterialCache.Hex("#5C8DD6"), MaterialCache.Hex("#9B7EDE"), MaterialCache.Hex("#F29BC1") };
        static readonly Color[] CarColors = { MaterialCache.Hex("#EF6F6C"), MaterialCache.Hex("#5C8DD6"), MaterialCache.Hex("#F7D460"), MaterialCache.Hex("#F4F1E6"), MaterialCache.Hex("#7CC68D") };

        public static WorldView Build(WorldLayoutDef layout, ContentDatabase content, Transform parent)
        {
            var view = new WorldView();
            view.root = Prims.Empty(parent, "World", Vector3.zero).transform;
            view.staticRoot = Prims.Empty(view.root, "Static", Vector3.zero).transform;
            view.dynamicRoot = Prims.Empty(view.root, "Dynamic", Vector3.zero).transform;
            view.bounds = new Bounds(new Vector3(layout.width * 0.5f, 0f, layout.depth * 0.5f), new Vector3(layout.width, 20f, layout.depth));

            BuildGround(layout, view);
            BuildZones(layout, view);

            var buildingsStatic = Prims.Empty(view.staticRoot, "Buildings", Vector3.zero).transform;
            var buildingsDynamic = Prims.Empty(view.dynamicRoot, "Buildings", Vector3.zero).transform;
            foreach (var b in layout.buildings) BuildBuilding(view, b, content, buildingsStatic, buildingsDynamic);

            foreach (var a in layout.areas) view.areas[a.placeId] = new Rect(a.x, a.z, a.w, a.d);

            var props = Prims.Empty(view.staticRoot, "Props", Vector3.zero).transform;
            foreach (var p in layout.props) BuildProp(view, p, props);

            if (CombineStatic) Prims.CombineStatic(view.staticRoot.gameObject);
            return view;
        }

        // ------------------------------------------------------------------ ground and zones

        static void NoShadowCast(GameObject go)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildGround(WorldLayoutDef layout, WorldView view)
        {
            float w = layout.width, d = layout.depth, m = GroundMargin;
            var ground = Prims.Empty(view.staticRoot, "GroundVisual", Vector3.zero).transform;
            NoShadowCast(Prims.Cube(ground, "Outer", new Vector3(w * 0.5f, -0.27f, d * 0.5f), new Vector3(w + m * 2f, 0.5f, d + m * 2f), GrassOuter));
            NoShadowCast(Prims.Cube(ground, "Map", new Vector3(w * 0.5f, -0.05f, d * 0.5f), new Vector3(w, 0.1f, d), Grass));

            // Dedicated collider for "tap on the ground" (kept out of the static batch tree, no Interactable).
            var col = Prims.Empty(view.root, "Ground", Vector3.zero);
            var box = col.AddComponent<BoxCollider>();
            box.center = new Vector3(w * 0.5f, -0.5f, d * 0.5f);
            box.size = new Vector3(w + m * 2f, 1f, d + m * 2f);
            view.groundCollider = box;
        }

        static bool IsRoadLike(string kind) => kind == "road" || kind == "crosswalk";

        static bool InsideOtherRoad(WorldLayoutDef layout, ZoneDef self, float x, float z)
        {
            foreach (var o in layout.zones)
            {
                if (o == self || !IsRoadLike(o.kind)) continue;
                if (x >= o.x && x <= o.x + o.w && z >= o.z && z <= o.z + o.d) return true;
            }
            return false;
        }

        static void BuildZones(WorldLayoutDef layout, WorldView view)
        {
            var zones = Prims.Empty(view.staticRoot, "Zones", Vector3.zero).transform;
            for (int i = 0; i < layout.zones.Count; i++)
            {
                var z = layout.zones[i];
                if (z.w <= 0 || z.d <= 0) continue;
                Color color; float top;
                switch (z.kind)
                {
                    case "road": color = Road; top = 0.02f; break;
                    case "crosswalk": color = Road; top = 0.022f; break;
                    case "parking": color = Parking; top = 0.02f; break;
                    case "sidewalk": color = Sidewalk; top = 0.06f; break;
                    case "plaza": color = Plaza; top = 0.05f; break;
                    case "yard": color = Yard; top = 0.03f; break;
                    case "dirt": color = Dirt; top = 0.03f; break;
                    default: color = Yard; top = 0.03f; break;
                }
                top += i * 0.0004f;   // later zones win where rectangles overlap
                float cx = z.x + z.w * 0.5f, cz = z.z + z.d * 0.5f;
                NoShadowCast(Prims.Cube(zones, z.kind, new Vector3(cx, top * 0.5f, cz), new Vector3(z.w, top, z.d), color));
                bool alongX = z.w >= z.d;
                float len = alongX ? z.w : z.d, wid = alongX ? z.d : z.w;
                float markY = top + 0.003f;

                if (z.kind == "road" && wid >= 3f)
                {
                    // Dashed center line, skipped over intersections and crosswalks.
                    for (float s = 1.1f; s < len - 0.5f; s += 2.2f)
                    {
                        float px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
                        if (InsideOtherRoad(layout, z, px, pz)) continue;
                        NoShadowCast(Prims.Cube(zones, "lane", new Vector3(px, markY, pz), alongX ? new Vector3(1f, 0.006f, 0.12f) : new Vector3(0.12f, 0.006f, 1f), RoadMark));
                    }
                }
                else if (z.kind == "crosswalk")
                {
                    int n = Mathf.Max(1, Mathf.FloorToInt(len / 0.8f));
                    float step = len / n;
                    for (int k = 0; k < n; k++)
                    {
                        float s = (k + 0.5f) * step;
                        float px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
                        NoShadowCast(Prims.Cube(zones, "stripe", new Vector3(px, markY, pz),
                            alongX ? new Vector3(step * 0.5f, 0.006f, wid - 0.2f) : new Vector3(wid - 0.2f, 0.006f, step * 0.5f), RoadMark));
                    }
                }
                else if (z.kind == "parking")
                {
                    for (float s = 0f; s <= len + 0.01f; s += 2.5f)
                    {
                        float px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
                        NoShadowCast(Prims.Cube(zones, "stall", new Vector3(px, markY, pz),
                            alongX ? new Vector3(0.1f, 0.006f, wid - 0.3f) : new Vector3(wid - 0.3f, 0.006f, 0.1f), RoadMark));
                    }
                }
                else if (z.kind == "plaza" && z.w >= 3 && z.d >= 3)
                {
                    float y = top + 0.003f, t = 0.18f;
                    NoShadowCast(Prims.Cube(zones, "trim", new Vector3(cx, y, z.z + t * 0.5f), new Vector3(z.w, 0.006f, t), PlazaTrim));
                    NoShadowCast(Prims.Cube(zones, "trim", new Vector3(cx, y, z.z + z.d - t * 0.5f), new Vector3(z.w, 0.006f, t), PlazaTrim));
                    NoShadowCast(Prims.Cube(zones, "trim", new Vector3(z.x + t * 0.5f, y, cz), new Vector3(t, 0.006f, z.d), PlazaTrim));
                    NoShadowCast(Prims.Cube(zones, "trim", new Vector3(z.x + z.w - t * 0.5f, y, cz), new Vector3(t, 0.006f, z.d), PlazaTrim));
                }
            }
        }

        // ------------------------------------------------------------------ buildings

        static bool IsCommercial(string type) => type != "home" && type != "school" && !string.IsNullOrEmpty(type);

        static void BuildBuilding(WorldView view, BuildingDef b, ContentDatabase content, Transform staticParent, Transform dynamicParent)
        {
            Color wall = MaterialCache.Hex(b.wall, Cream), roofColor = MaterialCache.Hex(b.roof, Accents[0]);
            Color floorColor = MaterialCache.Hex(b.floor, WoodLight), trim = MaterialCache.Hex(b.trim, White);
            float H = Mathf.Max(2.3f, b.height), T = WallThickness;
            float x0 = b.x, z0 = b.z, x1 = b.x + b.w, z1 = b.z + b.d;
            float wx0 = x0 + 0.5f, wx1 = x1 - 0.5f, wz0 = z0 + 0.5f, wz1 = z1 - 0.5f;   // wall center lines
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            string placeType = content != null && content.places.TryGetValue(b.placeId, out var placeDef) ? placeDef.type : "";
            bool commercial = IsCommercial(placeType);

            var dyn = Prims.Empty(dynamicParent, "B_" + b.placeId, Vector3.zero);
            var stat = Prims.Empty(staticParent, "B_" + b.placeId, Vector3.zero).transform;
            var bv = dyn.AddComponent<BuildingView>();
            bv.placeId = b.placeId;
            bv.def = b;
            bv.footprint = new Rect(x0, z0, b.w, b.d);
            bv.wallHeight = H;
            var details = new List<GameObject>();

            // Plinth and interior floor.
            Prims.Cube(stat, "Plinth", new Vector3(cx, 0.015f, cz), new Vector3(b.w - 0.5f, 0.03f, b.d - 0.5f), MaterialCache.Shade(wall, 0.82f));
            NoShadowCast(Prims.Cube(stat, "Floor", new Vector3(cx, 0.0225f, cz), new Vector3(wx1 - wx0 - T, 0.045f, wz1 - wz0 - T), floorColor));

            // Door span along its wall.
            string side = string.IsNullOrEmpty(b.door.side) ? "S" : b.door.side.ToUpperInvariant();
            bool doorOnX = side == "S" || side == "N";          // wall runs along X
            float g0 = (doorOnX ? x0 : z0) + b.door.offset;
            float g1 = g0 + Mathf.Max(1, b.door.width);
            float doorMid = (g0 + g1) * 0.5f;

            var pivotS = Prims.Empty(dyn.transform, "WallS", Vector3.zero).transform;
            var pivotW = Prims.Empty(dyn.transform, "WallW", Vector3.zero).transform;
            var detailRoot = Prims.Empty(dyn.transform, "Details", Vector3.zero).transform;
            details.Add(detailRoot.gameObject);

            WallRun(pivotS, detailRoot, true, wz0, wx0 - T * 0.5f, wx1 + T * 0.5f, H, wall, trim, side == "S", g0, g1, -1f);
            WallRun(pivotW, detailRoot, false, wx0, wz0 - T * 0.5f, wz1 + T * 0.5f, H, wall, trim, side == "W", g0, g1, -1f);
            WallRun(stat, stat, true, wz1, wx0 - T * 0.5f, wx1 + T * 0.5f, H, wall, trim, side == "N", g0, g1, 1f);
            WallRun(stat, stat, false, wx1, wz0 - T * 0.5f, wz1 + T * 0.5f, H, wall, trim, side == "E", g0, g1, 1f);

            // Windows on the two visible faces.
            Windows(detailRoot, true, wz0, b.x, b.w, side == "S", g0, g1, H, trim, commercial);
            Windows(detailRoot, false, wx0, b.z, b.d, side == "W", g0, g1, H, trim, commercial);

            // Door mat (and awning for shops) outside the door.
            Vector3 outDir = side == "S" ? Vector3.back : side == "N" ? Vector3.forward : side == "W" ? Vector3.left : Vector3.right;
            float doorLine = side == "S" ? wz0 : side == "N" ? wz1 : side == "W" ? wx0 : wx1;
            Vector3 doorCenter = doorOnX ? new Vector3(doorMid, 0f, doorLine) : new Vector3(doorLine, 0f, doorMid);
            float doorWidth = g1 - g0;
            Vector3 matPos = doorCenter + outDir * 0.55f + Vector3.up * 0.075f;
            NoShadowCast(Prims.Cube(stat, "Mat", matPos, doorOnX ? new Vector3(doorWidth * 0.85f, 0.02f, 0.6f) : new Vector3(0.6f, 0.02f, doorWidth * 0.85f), MaterialCache.Shade(roofColor, 0.95f)));
            bool doorVisible = side == "S" || side == "W";
            if (commercial && doorVisible && H >= 2.5f)
            {
                var awning = Prims.Cube(detailRoot, "Awning", doorCenter + outDir * 0.55f + Vector3.up * 2.22f,
                    doorOnX ? new Vector3(doorWidth + 1.2f, 0.07f, 0.9f) : new Vector3(0.9f, 0.07f, doorWidth + 1.2f), roofColor);
                awning.transform.localRotation = side == "S" ? Quaternion.Euler(-12f, 0f, 0f) : Quaternion.Euler(0f, 0f, 12f);
            }

            // Sign: on the door wall when it is visible, otherwise on the south wall.
            if (!string.IsNullOrEmpty(b.sign))
            {
                bool onSouth = side != "W";
                float along = onSouth ? (side == "S" ? doorMid : cx) : doorMid;
                float runLen = onSouth ? b.w - 1f : b.d - 1f;
                float boardLen = Mathf.Clamp(b.sign.Length * 0.2f + 0.5f, 1.2f, Mathf.Max(1.2f, runLen - 0.4f));
                along = Mathf.Clamp(along, (onSouth ? x0 : z0) + 0.6f + boardLen * 0.5f, (onSouth ? x1 : z1) - 0.6f - boardLen * 0.5f);
                float y = Mathf.Min(H - 0.3f, 2.62f);
                float face = (onSouth ? wz0 : wx0) - T * 0.5f - 0.05f;
                Vector3 boardPos = onSouth ? new Vector3(along, y, face) : new Vector3(face, y, along);
                Prims.Cube(detailRoot, "SignBoard", boardPos, onSouth ? new Vector3(boardLen, 0.46f, 0.08f) : new Vector3(0.08f, 0.46f, boardLen), MaterialCache.Shade(roofColor, 0.78f));
                Vector3 textPos = boardPos + (onSouth ? Vector3.back : Vector3.left) * 0.05f;
                Prims.Text(detailRoot, "SignText", b.sign, textPos, onSouth ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f), 0.3f, Color.white);
            }

            // Roof (separate so it can shrink away).
            var roof = Prims.Empty(dyn.transform, "Roof", new Vector3(cx, H, cz)).transform;
            float roofTop;
            if (b.roofType == "flat")
            {
                float rw = b.w - 0.55f, rd = b.d - 0.55f;
                Prims.Cube(roof, "Slab", new Vector3(0f, 0.09f, 0f), new Vector3(rw, 0.18f, rd), roofColor);
                Prims.Cube(roof, "ParapetS", new Vector3(0f, 0.3f, -rd * 0.5f + 0.08f), new Vector3(rw, 0.28f, 0.16f), trim);
                Prims.Cube(roof, "ParapetN", new Vector3(0f, 0.3f, rd * 0.5f - 0.08f), new Vector3(rw, 0.28f, 0.16f), trim);
                Prims.Cube(roof, "ParapetW", new Vector3(-rw * 0.5f + 0.08f, 0.3f, 0f), new Vector3(0.16f, 0.28f, rd), trim);
                Prims.Cube(roof, "ParapetE", new Vector3(rw * 0.5f - 0.08f, 0.3f, 0f), new Vector3(0.16f, 0.28f, rd), trim);
                if (b.w >= 5 && b.d >= 5) Prims.Cube(roof, "Unit", new Vector3(rw * 0.22f, 0.42f, rd * 0.18f), new Vector3(1.1f, 0.5f, 0.8f), Metal);
                roofTop = 0.45f;
            }
            else
            {
                float rw = b.w - 0.15f, rd = b.d - 0.15f;
                bool ridgeX = b.w >= b.d;
                float rh = Mathf.Clamp(Mathf.Min(rw, rd) * 0.32f, 0.8f, 1.9f);
                Prims.Cube(roof, "Eave", new Vector3(0f, 0.04f, 0f), new Vector3(rw, 0.08f, rd), trim);
                Prims.GableRoof(roof, "Gable", new Vector3(0f, 0.08f, 0f), rw - 0.06f, rd - 0.06f, rh, ridgeX, roofColor);
                roofTop = rh + 0.08f;
            }
            bv.roof = roof;
            bv.southParts = new[] { pivotS };
            bv.westParts = new[] { pivotW };
            bv.details = details.ToArray();

            // Door approach points.
            bv.doorOutside = doorCenter + outDir * 1.0f;
            bv.doorInside = doorCenter - outDir * 1.0f;

            // Tap target for the whole establishment.
            var box = dyn.AddComponent<BoxCollider>();
            float boxH = H + roofTop * 0.6f;
            box.center = new Vector3(cx, boxH * 0.5f, cz);
            box.size = new Vector3(b.w - 0.7f, boxH, b.d - 0.7f);
            bv.footprintCollider = box;
            var it = dyn.AddComponent<Interactable>();
            it.kind = InteractableKind.Place;
            it.placeId = b.placeId;
            it.focusPoint = bv.doorOutside;
            bv.interactable = it;
            view.interactables.Add(it);
            view.placeInteractables.Add(it);

            // Furniture.
            foreach (var o in b.objects) BuildObject(view, b, o, stat, roofColor);

            view.buildings[b.placeId] = bv;
            view.buildingList.Add(bv);
            bv.SetCutaway(false, true);
        }

        /// <summary>
        /// One wall. alongX: runs along X at z = line (otherwise along Z at x = line), from a to b.
        /// When it has the door, a gap [g0,g1] is left and a lintel is added to <paramref name="detailParent"/>.
        /// outward: -1 when the outside is towards -z/-x, +1 towards +z/+x.
        /// </summary>
        static void WallRun(Transform parent, Transform detailParent, bool alongX, float line, float a, float b, float H, Color wall, Color trim,
            bool hasDoor, float g0, float g1, float outward)
        {
            float T = WallThickness;
            if (!hasDoor) { WallSegment(parent, alongX, line, a, b, 0f, H, wall, outward); return; }
            g0 = Mathf.Clamp(g0, a + 0.05f, b - 0.1f);
            g1 = Mathf.Clamp(g1, g0 + 0.1f, b - 0.05f);
            WallSegment(parent, alongX, line, a, g0, 0f, H, wall, outward);
            WallSegment(parent, alongX, line, g1, b, 0f, H, wall, outward);
            float mid = (g0 + g1) * 0.5f, len = g1 - g0;
            if (H - DoorHeight > 0.12f)
            {
                float y = (DoorHeight + H) * 0.5f;
                Prims.Cube(detailParent, "Lintel", alongX ? new Vector3(mid, y, line) : new Vector3(line, y, mid),
                    alongX ? new Vector3(len, H - DoorHeight, T) : new Vector3(T, H - DoorHeight, len), wall);
            }
            // Door frame.
            float fy = DoorHeight * 0.5f, ft = T + 0.07f;
            Prims.Cube(detailParent, "FrameA", alongX ? new Vector3(g0 + 0.04f, fy, line) : new Vector3(line, fy, g0 + 0.04f), alongX ? new Vector3(0.08f, DoorHeight, ft) : new Vector3(ft, DoorHeight, 0.08f), trim);
            Prims.Cube(detailParent, "FrameB", alongX ? new Vector3(g1 - 0.04f, fy, line) : new Vector3(line, fy, g1 - 0.04f), alongX ? new Vector3(0.08f, DoorHeight, ft) : new Vector3(ft, DoorHeight, 0.08f), trim);
            Prims.Cube(detailParent, "FrameTop", alongX ? new Vector3(mid, DoorHeight + 0.04f, line) : new Vector3(line, DoorHeight + 0.04f, mid), alongX ? new Vector3(len, 0.08f, ft) : new Vector3(ft, 0.08f, len), trim);
        }

        static void WallSegment(Transform parent, bool alongX, float line, float a, float b, float y0, float y1, Color wall, float outward)
        {
            float len = b - a;
            if (len < 0.02f) return;
            float T = WallThickness, mid = (a + b) * 0.5f, cy = (y0 + y1) * 0.5f, h = y1 - y0;
            Prims.Cube(parent, "Wall", alongX ? new Vector3(mid, cy, line) : new Vector3(line, cy, mid), alongX ? new Vector3(len, h, T) : new Vector3(T, h, len), wall);
            // Darker base band on the outside face.
            float off = outward * (T * 0.5f + 0.01f);
            Prims.Cube(parent, "Band", alongX ? new Vector3(mid, 0.14f, line + off) : new Vector3(line + off, 0.14f, mid),
                alongX ? new Vector3(len, 0.28f, 0.04f) : new Vector3(0.04f, 0.28f, len), MaterialCache.Shade(wall, 0.84f));
        }

        static void Windows(Transform parent, bool alongX, float line, int origin, int cells, bool hasDoor, float g0, float g1, float H, Color trim, bool commercial)
        {
            if (H < 2.3f || cells < 4) return;
            float T = WallThickness;
            float w = commercial ? 1.15f : 0.72f, h = commercial ? 1.05f : 0.72f, cy = commercial ? 1.32f : 1.5f;
            for (int i = 1; i <= cells - 2; i++)
            {
                if ((i - 1) % 2 != 0) continue;
                float c = origin + i + 0.5f;
                if (hasDoor && c + w * 0.5f > g0 - 0.35f && c - w * 0.5f < g1 + 0.35f) continue;
                if (c + w * 0.5f > origin + cells - 0.9f) continue;
                Prims.Cube(parent, "WinFrame", alongX ? new Vector3(c, cy, line) : new Vector3(line, cy, c), alongX ? new Vector3(w + 0.14f, h + 0.14f, T + 0.05f) : new Vector3(T + 0.05f, h + 0.14f, w + 0.14f), trim);
                Prims.Cube(parent, "WinGlass", alongX ? new Vector3(c, cy, line) : new Vector3(line, cy, c), alongX ? new Vector3(w, h, T + 0.09f) : new Vector3(T + 0.09f, h, w), Glass);
            }
        }

        // ------------------------------------------------------------------ furniture

        static float ObjectHeight(string type)
        {
            switch (type)
            {
                case "bed": return 0.75f;
                case "fridge": return 1.8f;
                case "table": return 0.85f;
                case "shower": return 2.0f;
                case "sofa": return 0.9f;
                case "desk": return 1.1f;
                case "stove": return 1.05f;
                case "shelf": return 1.6f;
                case "checkout": return 1.2f;
                case "counter": return 1.15f;
                case "board": return 2.1f;
                case "bookshelf": return 1.9f;
                default: return 0.7f;
            }
        }

        static void BuildObject(WorldView view, BuildingDef b, ObjectDef o, Transform parent, Color accent)
        {
            float w = Mathf.Max(1, o.w), d = Mathf.Max(1, o.d);
            var center = new Vector3(b.x + o.x + w * 0.5f, 0.045f, b.z + o.z + d * 0.5f);
            var root = Prims.Empty(parent, "obj_" + o.type + (string.IsNullOrEmpty(o.id) ? "" : "_" + o.id), center);
            var t = root.transform;
            bool alongX = w >= d;
            float L = Mathf.Max(w, d), S = Mathf.Min(w, d);
            float hash = Prims.Hash(center.x, center.z, 7);

            switch (o.type)
            {
                case "bed":
                {
                    // Built with its length along local Z (head at +Z); rotated so the head points north or east.
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = S - 0.16f, Z = L - 0.14f;
                    Color blanket = o.owner == "player" ? Accents[5] : Accents[(int)(hash * 4f) % 4];
                    Prims.Cube(g, "Frame", new Vector3(0f, 0.17f, 0f), new Vector3(X, 0.34f, Z), Wood);
                    Prims.Cube(g, "Mattress", new Vector3(0f, 0.4f, 0f), new Vector3(X - 0.08f, 0.14f, Z - 0.08f), White);
                    Prims.Cube(g, "Blanket", new Vector3(0f, 0.475f, -Z * 0.15f), new Vector3(X - 0.04f, 0.05f, Z * 0.62f), blanket);
                    Prims.Cube(g, "Pillow", new Vector3(0f, 0.52f, Z * 0.5f - 0.32f), new Vector3(X * 0.62f, 0.1f, 0.3f), Cream);
                    Prims.Cube(g, "Head", new Vector3(0f, 0.45f, Z * 0.5f - 0.04f), new Vector3(X, 0.9f, 0.08f), WoodDark);
                    break;
                }
                case "fridge":
                {
                    float bw = Mathf.Min(w, 0.95f) - 0.2f, bd = Mathf.Min(d, 0.95f) - 0.22f;
                    Prims.Cube(t, "Body", new Vector3(0f, 0.9f, 0f), new Vector3(bw, 1.8f, bd), MaterialCache.Hex("#EEF2F4"));
                    Prims.Cube(t, "Split", new Vector3(0f, 1.2f, -bd * 0.5f - 0.005f), new Vector3(bw, 0.02f, 0.02f), Metal);
                    Prims.Cube(t, "HandleTop", new Vector3(bw * 0.32f, 1.5f, -bd * 0.5f - 0.02f), new Vector3(0.04f, 0.32f, 0.04f), Metal);
                    Prims.Cube(t, "HandleLow", new Vector3(bw * 0.32f, 0.85f, -bd * 0.5f - 0.02f), new Vector3(0.04f, 0.4f, 0.04f), Metal);
                    break;
                }
                case "table":
                {
                    float tw = w - 0.24f, td = d - 0.24f;
                    Prims.Cube(t, "Top", new Vector3(0f, 0.74f, 0f), new Vector3(tw, 0.07f, td), WoodLight);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Prims.Cube(t, "Leg", new Vector3(sx * (tw * 0.5f - 0.08f), 0.35f, sz * (td * 0.5f - 0.08f)), new Vector3(0.08f, 0.7f, 0.08f), Wood);
                    Prims.Sphere(t, "Bowl", new Vector3(0f, 0.82f, 0f), new Vector3(0.28f, 0.14f, 0.28f), Accents[1]);
                    break;
                }
                case "shower":
                {
                    Color tile = MaterialCache.Hex("#BFE0EA");
                    Prims.Cube(t, "Tray", new Vector3(0f, 0.04f, 0f), new Vector3(w - 0.12f, 0.08f, d - 0.12f), MaterialCache.Hex("#DDEEF2"));
                    Prims.Cube(t, "TileN", new Vector3(0f, 1.0f, d * 0.5f - 0.1f), new Vector3(w - 0.12f, 2.0f, 0.06f), tile);
                    Prims.Cube(t, "TileE", new Vector3(w * 0.5f - 0.1f, 1.0f, 0f), new Vector3(0.06f, 2.0f, d - 0.12f), tile);
                    Prims.Cylinder(t, "Pipe", new Vector3(w * 0.5f - 0.2f, 1.0f, d * 0.5f - 0.2f), 0.05f, 2.0f, Metal, false, 6);
                    Prims.Cube(t, "Head", new Vector3(w * 0.5f - 0.36f, 1.96f, d * 0.5f - 0.36f), new Vector3(0.22f, 0.05f, 0.22f), Metal);
                    break;
                }
                case "sofa":
                {
                    // Length along local X, backrest at +Z; rotated so the back is to the north or east.
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.16f, Z = S - 0.16f;
                    Color fabric = MaterialCache.Hex("#86B6B0");
                    Prims.Cube(g, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(X, 0.4f, Z), fabric);
                    Prims.Cube(g, "Back", new Vector3(0f, 0.55f, Z * 0.5f - 0.1f), new Vector3(X, 0.6f, 0.2f), MaterialCache.Shade(fabric, 0.9f));
                    Prims.Cube(g, "ArmL", new Vector3(-X * 0.5f + 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.36f, Z), MaterialCache.Shade(fabric, 0.9f));
                    Prims.Cube(g, "ArmR", new Vector3(X * 0.5f - 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.36f, Z), MaterialCache.Shade(fabric, 0.9f));
                    Prims.Cube(g, "Cushion", new Vector3(0f, 0.43f, -0.06f), new Vector3(X - 0.44f, 0.08f, Z - 0.3f), MaterialCache.Shade(fabric, 1.1f));
                    break;
                }
                case "desk":
                {
                    float tw = w - 0.18f, td = d - 0.3f;
                    Prims.Cube(t, "Top", new Vector3(0f, 0.7f, 0.08f), new Vector3(tw, 0.06f, td), WoodLight);
                    Prims.Cube(t, "SideL", new Vector3(-tw * 0.5f + 0.04f, 0.34f, 0.08f), new Vector3(0.06f, 0.68f, td - 0.06f), Wood);
                    Prims.Cube(t, "SideR", new Vector3(tw * 0.5f - 0.04f, 0.34f, 0.08f), new Vector3(0.06f, 0.68f, td - 0.06f), Wood);
                    Prims.Cube(t, "Book", new Vector3(-tw * 0.18f, 0.755f, 0.05f), new Vector3(0.26f, 0.05f, 0.34f), Accents[(int)(hash * 8f) % 8]);
                    Prims.Cube(t, "Stool", new Vector3(0f, 0.22f, -d * 0.5f + 0.2f), new Vector3(0.34f, 0.44f, 0.3f), Accents[(int)(hash * 5f + 3f) % 8]);
                    break;
                }
                case "stove":
                {
                    float bw = w - 0.18f, bd = d - 0.18f;
                    Prims.Cube(t, "Body", new Vector3(0f, 0.43f, 0f), new Vector3(bw, 0.86f, bd), MaterialCache.Hex("#F1F1EE"));
                    Prims.Cube(t, "Plate", new Vector3(0f, 0.875f, 0f), new Vector3(bw, 0.03f, bd), MetalDark);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Prims.Cylinder(t, "Burner", new Vector3(sx * bw * 0.22f, 0.9f, sz * bd * 0.22f), 0.2f, 0.02f, MaterialCache.Hex("#2E3033"), false, 8);
                    Prims.Cube(t, "Oven", new Vector3(0f, 0.4f, -bd * 0.5f - 0.01f), new Vector3(bw - 0.2f, 0.45f, 0.02f), MaterialCache.Hex("#5A5F66"));
                    Prims.Cylinder(t, "Pot", new Vector3(bw * 0.22f, 0.98f, bd * 0.22f), 0.22f, 0.14f, MaterialCache.Hex("#C9CED6"), false, 8);
                    break;
                }
                case "shelf":
                {
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.12f, Z = Mathf.Min(S - 0.3f, 0.7f);
                    Prims.Cube(g, "Base", new Vector3(0f, 0.1f, 0f), new Vector3(X, 0.2f, Z), MaterialCache.Hex("#8E99A8"));
                    Prims.Cube(g, "Back", new Vector3(0f, 0.85f, 0f), new Vector3(X, 1.5f, 0.06f), MaterialCache.Hex("#C9D1DB"));
                    float[] levels = { 0.2f, 0.62f, 1.07f };
                    for (int lv = 0; lv < levels.Length; lv++)
                    {
                        if (lv > 0) Prims.Cube(g, "Board", new Vector3(0f, levels[lv] - 0.02f, 0f), new Vector3(X, 0.04f, Z), MaterialCache.Hex("#E8ECF1"));
                        int n = Mathf.Max(1, Mathf.RoundToInt(X / 0.66f));
                        float step = X / n;
                        for (int k = 0; k < n; k++)
                        {
                            float px = -X * 0.5f + (k + 0.5f) * step;
                            float hh = 0.2f + Prims.Hash(center.x + k, center.z + lv, 3) * 0.12f;
                            Color c = Accents[(int)(Prims.Hash(center.x + k * 1.7f, center.z + lv * 2.3f, 5) * 8f) % 8];
                            Prims.Cube(g, "Goods", new Vector3(px, levels[lv] + hh * 0.5f, 0f), new Vector3(step - 0.14f, hh, Z - 0.12f), c);
                        }
                    }
                    break;
                }
                case "checkout":
                {
                    float bw = w - 0.34f, bd = d - 0.2f;
                    Prims.Cube(t, "Counter", new Vector3(0f, 0.45f, 0f), new Vector3(bw, 0.9f, bd), MaterialCache.Hex("#E7E2D8"));
                    Prims.Cube(t, "Belt", new Vector3(0f, 0.91f, -0.05f), new Vector3(bw - 0.12f, 0.02f, bd - 0.3f), MetalDark);
                    Prims.Cube(t, "Register", new Vector3(0f, 1.04f, bd * 0.5f - 0.2f), new Vector3(0.32f, 0.24f, 0.28f), MaterialCache.Hex("#5C6470"));
                    Prims.Cylinder(t, "Pole", new Vector3(bw * 0.5f - 0.06f, 1.3f, bd * 0.5f - 0.08f), 0.05f, 0.8f, Metal, false, 6);
                    Prims.Cube(t, "Lane", new Vector3(bw * 0.5f - 0.06f, 1.78f, bd * 0.5f - 0.08f), new Vector3(0.3f, 0.22f, 0.06f), accent);
                    break;
                }
                case "counter":
                {
                    Prims.Cube(t, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(w - 0.12f, 1.0f, d - 0.34f), Wood);
                    Prims.Cube(t, "Top", new Vector3(0f, 1.025f, 0f), new Vector3(w - 0.04f, 0.05f, d - 0.24f), MaterialCache.Hex("#F3EDE2"));
                    Prims.Cube(t, "Register", new Vector3(w * 0.5f - 0.45f, 1.16f, 0f), new Vector3(0.32f, 0.22f, 0.28f), MaterialCache.Hex("#5C6470"));
                    Prims.Sphere(t, "Jar", new Vector3(-w * 0.5f + 0.4f, 1.17f, 0f), new Vector3(0.22f, 0.26f, 0.22f), Accents[(int)(hash * 8f) % 8]);
                    break;
                }
                case "board":
                {
                    // Hangs on the far edge of its cells (north when wide, east when deep), facing the camera.
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.1f, edge = S * 0.5f;
                    Prims.Cube(g, "Frame", new Vector3(0f, 1.5f, edge - 0.06f), new Vector3(X, 1.12f, 0.06f), Wood);
                    Prims.Cube(g, "Surface", new Vector3(0f, 1.5f, edge - 0.1f), new Vector3(X - 0.16f, 0.96f, 0.04f), MaterialCache.Hex("#3F6B58"));
                    Prims.Cube(g, "Tray", new Vector3(0f, 0.97f, edge - 0.14f), new Vector3(X - 0.3f, 0.04f, 0.1f), Wood);
                    break;
                }
                case "bookshelf":
                {
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.12f, edge = S * 0.5f;
                    Prims.Cube(g, "Body", new Vector3(0f, 0.95f, edge - 0.24f), new Vector3(X, 1.9f, 0.36f), WoodDark);
                    float[] rows = { 0.32f, 0.77f, 1.22f, 1.67f };
                    for (int r = 0; r < rows.Length; r++)
                    {
                        Color c = Accents[(int)(Prims.Hash(center.x + r * 3.1f, center.z, 11) * 8f) % 8];
                        Prims.Cube(g, "Books", new Vector3(0f, rows[r], edge - 0.28f), new Vector3(X - 0.16f, 0.3f, 0.36f), c);
                    }
                    break;
                }
                default:
                    Prims.Cube(t, "Crate", new Vector3(0f, 0.3f, 0f), new Vector3(w - 0.24f, 0.6f, d - 0.24f), MaterialCache.Hex("#C9B79C"));
                    break;
            }

            float oh = ObjectHeight(o.type);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, oh * 0.5f, 0f);
            box.size = new Vector3(w - 0.05f, oh, d - 0.05f);
            var it = root.AddComponent<Interactable>();
            it.kind = InteractableKind.Object;
            it.placeId = b.placeId;
            it.objectType = o.type ?? "";
            it.objectId = o.id ?? "";
            it.objectOwner = o.owner ?? "";
            it.focusPoint = new Vector3(center.x, 0f, center.z);
            view.interactables.Add(it);
            view.objectInteractables.Add(it);
        }

        // ------------------------------------------------------------------ props

        static void BuildProp(WorldView view, PropDef p, Transform parent)
        {
            var root = Prims.Empty(parent, "prop_" + p.type + (string.IsNullOrEmpty(p.id) ? "" : "_" + p.id), new Vector3(p.x, 0f, p.z));
            var t = root.transform;
            if (p.rot != 0f) t.localRotation = Quaternion.Euler(0f, p.rot, 0f);
            float h = Prims.Hash(p.x, p.z, 1), h2 = Prims.Hash(p.x, p.z, 2);
            Vector3 colCenter = new Vector3(0f, 0.75f, 0f), colSize = new Vector3(1.2f, 1.5f, 1.2f);

            switch (p.type)
            {
                case "tree":
                {
                    float s = 0.85f + 0.4f * h;
                    Color g1 = Greens[(int)(h2 * 4f) % 4], g2 = Greens[((int)(h2 * 4f) + 2) % 4];
                    Prims.Cylinder(t, "Trunk", new Vector3(0f, 0.6f * s, 0f), 0.28f * s, 1.2f * s, MaterialCache.Hex("#9A7B5B"), false, 6);
                    if (h > 0.62f)
                    {
                        Prims.Cone(t, "Crown", new Vector3(0f, 0.95f * s, 0f), 1.75f * s, 1.5f * s, g1);
                        Prims.Cone(t, "Top", new Vector3(0f, 1.85f * s, 0f), 1.25f * s, 1.3f * s, g2);
                    }
                    else
                    {
                        Prims.Sphere(t, "Crown", new Vector3(0f, 1.85f * s, 0f), new Vector3(1.7f, 1.45f, 1.7f) * s, g1);
                        Prims.Sphere(t, "Puff", new Vector3(0.36f * s, 2.45f * s, -0.16f * s), new Vector3(1.1f, 0.95f, 1.1f) * s, g2);
                    }
                    colCenter = new Vector3(0f, 1.4f * s, 0f); colSize = new Vector3(1.4f * s, 2.8f * s, 1.4f * s);
                    break;
                }
                case "bench":
                    Prims.Cube(t, "Seat", new Vector3(0f, 0.42f, 0f), new Vector3(1.5f, 0.07f, 0.45f), Wood);
                    Prims.Cube(t, "Back", new Vector3(0f, 0.74f, 0.2f), new Vector3(1.5f, 0.38f, 0.06f), Wood);
                    Prims.Cube(t, "LegL", new Vector3(-0.6f, 0.2f, 0f), new Vector3(0.08f, 0.4f, 0.4f), Metal);
                    Prims.Cube(t, "LegR", new Vector3(0.6f, 0.2f, 0f), new Vector3(0.08f, 0.4f, 0.4f), Metal);
                    colCenter = new Vector3(0f, 0.5f, 0.05f); colSize = new Vector3(1.6f, 1.0f, 0.7f);
                    break;
                case "lamp":
                    Prims.Cylinder(t, "Base", new Vector3(0f, 0.08f, 0f), 0.26f, 0.16f, MetalDark, false, 8);
                    Prims.Cylinder(t, "Pole", new Vector3(0f, 1.5f, 0f), 0.09f, 3.0f, Metal, false, 6);
                    Prims.Sphere(t, "Light", new Vector3(0f, 3.08f, 0f), new Vector3(0.36f, 0.32f, 0.36f), MaterialCache.Hex("#FFE9A8"));
                    colCenter = new Vector3(0f, 1.6f, 0f); colSize = new Vector3(0.5f, 3.2f, 0.5f);
                    break;
                case "playground":
                {
                    Color blue = Accents[5], red = Accents[0], yellow = Accents[2], orange = Accents[1];
                    // Swing set.
                    Prims.Cube(t, "SwingBar", new Vector3(-0.6f, 2.1f, 0f), new Vector3(2.1f, 0.08f, 0.08f), red);
                    Prims.Cube(t, "SwingPostL", new Vector3(-1.6f, 1.05f, 0f), new Vector3(0.09f, 2.1f, 0.09f), blue);
                    Prims.Cube(t, "SwingPostR", new Vector3(0.4f, 1.05f, 0f), new Vector3(0.09f, 2.1f, 0.09f), blue);
                    for (int k = 0; k < 2; k++)
                    {
                        float sx = -1.1f + k * 0.95f;
                        Prims.Cube(t, "Seat", new Vector3(sx, 0.5f, 0f), new Vector3(0.42f, 0.05f, 0.2f), yellow);
                        Prims.Cube(t, "RopeA", new Vector3(sx - 0.18f, 1.3f, 0f), new Vector3(0.025f, 1.6f, 0.025f), Metal);
                        Prims.Cube(t, "RopeB", new Vector3(sx + 0.18f, 1.3f, 0f), new Vector3(0.025f, 1.6f, 0.025f), Metal);
                    }
                    // Slide.
                    Prims.Cube(t, "Deck", new Vector3(1.4f, 1.0f, 0.55f), new Vector3(0.8f, 0.08f, 0.8f), orange);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Prims.Cube(t, "DeckPost", new Vector3(1.4f + sx * 0.35f, 0.5f, 0.55f + sz * 0.35f), new Vector3(0.08f, 1.0f, 0.08f), blue);
                    var chute = Prims.Cube(t, "Chute", new Vector3(1.4f, 0.55f, -0.7f), new Vector3(0.6f, 0.06f, 1.95f), yellow);
                    chute.transform.localRotation = Quaternion.Euler(-27.5f, 0f, 0f);
                    // Sandbox.
                    Prims.Cube(t, "Sand", new Vector3(-0.5f, 0.06f, -1.35f), new Vector3(1.7f, 0.12f, 1.0f), MaterialCache.Hex("#EBD9A8"));
                    colCenter = new Vector3(0f, 1.1f, -0.3f); colSize = new Vector3(4.0f, 2.2f, 3.2f);
                    break;
                }
                case "fountain":
                {
                    Color stone = MaterialCache.Hex("#D9D4C7"), water = MaterialCache.Hex("#9FD6E8");
                    Prims.Cylinder(t, "Basin", new Vector3(0f, 0.25f, 0f), 2.8f, 0.5f, stone, false, 8);
                    Prims.Cylinder(t, "Water", new Vector3(0f, 0.47f, 0f), 2.4f, 0.1f, water, false, 8);
                    Prims.Cylinder(t, "Column", new Vector3(0f, 0.85f, 0f), 0.35f, 1.0f, stone, false, 8);
                    Prims.Cylinder(t, "Bowl", new Vector3(0f, 1.32f, 0f), 1.0f, 0.14f, stone, false, 8);
                    Prims.Cylinder(t, "BowlWater", new Vector3(0f, 1.38f, 0f), 0.8f, 0.06f, water, false, 8);
                    Prims.Sphere(t, "Jet", new Vector3(0f, 1.56f, 0f), new Vector3(0.2f, 0.36f, 0.2f), MaterialCache.Hex("#CFEFF8"));
                    colCenter = new Vector3(0f, 0.8f, 0f); colSize = new Vector3(2.9f, 1.6f, 2.9f);
                    break;
                }
                case "busstop":
                {
                    Color blue = Accents[5];
                    Prims.Cube(t, "Roof", new Vector3(0f, 2.3f, 0f), new Vector3(2.6f, 0.1f, 1.2f), blue);
                    Prims.Cube(t, "PostL", new Vector3(-1.2f, 1.15f, 0.5f), new Vector3(0.08f, 2.3f, 0.08f), Metal);
                    Prims.Cube(t, "PostR", new Vector3(1.2f, 1.15f, 0.5f), new Vector3(0.08f, 2.3f, 0.08f), Metal);
                    Prims.Cube(t, "Panel", new Vector3(0f, 1.3f, 0.52f), new Vector3(2.4f, 1.6f, 0.05f), MaterialCache.Hex("#CFE8F2"));
                    Prims.Cube(t, "Bench", new Vector3(0f, 0.45f, 0.25f), new Vector3(1.8f, 0.07f, 0.4f), Wood);
                    Prims.Cube(t, "BenchLegL", new Vector3(-0.75f, 0.21f, 0.25f), new Vector3(0.07f, 0.42f, 0.36f), Metal);
                    Prims.Cube(t, "BenchLegR", new Vector3(0.75f, 0.21f, 0.25f), new Vector3(0.07f, 0.42f, 0.36f), Metal);
                    Prims.Cylinder(t, "SignPole", new Vector3(1.65f, 1.3f, -0.3f), 0.07f, 2.6f, Metal, false, 6);
                    Prims.Cube(t, "Sign", new Vector3(1.65f, 2.4f, -0.3f), new Vector3(0.46f, 0.46f, 0.05f), MaterialCache.Hex("#3B82C4"));
                    Prims.Cube(t, "SignMark", new Vector3(1.65f, 2.4f, -0.33f), new Vector3(0.26f, 0.16f, 0.02f), White);
                    colCenter = new Vector3(0.2f, 1.25f, 0.1f); colSize = new Vector3(3.2f, 2.5f, 1.5f);
                    break;
                }
                case "bush":
                    Prims.Sphere(t, "Bush", new Vector3(0f, 0.3f, 0f), new Vector3(0.95f, 0.62f, 0.95f) * (0.85f + h * 0.3f), Greens[(int)(h2 * 4f) % 4]);
                    Prims.Sphere(t, "Bush2", new Vector3(0.3f, 0.25f, 0.2f), new Vector3(0.6f, 0.5f, 0.6f), Greens[((int)(h2 * 4f) + 1) % 4]);
                    colCenter = new Vector3(0f, 0.35f, 0f); colSize = new Vector3(1.1f, 0.7f, 1.1f);
                    break;
                case "car":
                {
                    Color body = CarColors[(int)(h * CarColors.Length) % CarColors.Length];
                    Prims.Cube(t, "Body", new Vector3(0f, 0.52f, 0f), new Vector3(1.7f, 0.5f, 3.9f), body);
                    Prims.Cube(t, "Cabin", new Vector3(0f, 1.0f, -0.15f), new Vector3(1.5f, 0.46f, 2.0f), Glass);
                    Prims.Cube(t, "Roof", new Vector3(0f, 1.26f, -0.15f), new Vector3(1.54f, 0.07f, 2.04f), body);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            var wheel = Prims.Cylinder(t, "Wheel", new Vector3(sx * 0.82f, 0.32f, sz * 1.22f), 0.64f, 0.26f, MaterialCache.Hex("#2E3033"), false, 10);
                            wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        }
                    Prims.Cube(t, "LightL", new Vector3(-0.55f, 0.58f, 1.96f), new Vector3(0.3f, 0.14f, 0.04f), MaterialCache.Hex("#FFE9A8"));
                    Prims.Cube(t, "LightR", new Vector3(0.55f, 0.58f, 1.96f), new Vector3(0.3f, 0.14f, 0.04f), MaterialCache.Hex("#FFE9A8"));
                    colCenter = new Vector3(0f, 0.7f, 0f); colSize = new Vector3(1.8f, 1.4f, 4.0f);
                    break;
                }
                case "flower":
                {
                    Color[] petals = { Accents[7], Accents[2], Accents[0], White, Accents[6] };
                    NoShadowCast(Prims.Cylinder(t, "Patch", new Vector3(0f, 0.05f, 0f), 1.0f, 0.1f, Greens[0], false, 8));
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * 1.2566f + h * 6.28f, r = 0.16f + Prims.Hash(p.x + k, p.z, 9) * 0.2f;
                        Prims.Sphere(t, "Flower", new Vector3(Mathf.Cos(a) * r, 0.17f, Mathf.Sin(a) * r), new Vector3(0.15f, 0.13f, 0.15f), petals[(k + (int)(h2 * 5f)) % 5]);
                    }
                    colCenter = new Vector3(0f, 0.15f, 0f); colSize = new Vector3(1.0f, 0.3f, 1.0f);
                    break;
                }
                default:
                    Prims.Cube(t, "Prop", new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), MaterialCache.Hex("#C9B79C"));
                    break;
            }

            if (string.IsNullOrEmpty(p.placeId)) return;
            var box = root.AddComponent<BoxCollider>();
            box.center = colCenter;
            box.size = colSize;
            var it = root.AddComponent<Interactable>();
            it.kind = InteractableKind.Object;
            it.placeId = p.placeId;
            it.objectType = p.type ?? "";
            it.objectId = p.id ?? "";
            it.focusPoint = new Vector3(p.x, 0f, p.z);
            view.interactables.Add(it);
            view.objectInteractables.Add(it);
        }
    }
}
