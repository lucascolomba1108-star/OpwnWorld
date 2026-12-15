using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The only place where furniture and decoration ask for materials: one function per kind of surface. Today they
    /// are all flat colours from <see cref="MaterialCache"/>; to give a kind a texture, change its function here.
    /// </summary>
    internal static class Surfaces
    {
        public static Material Wood(Color c) => MaterialCache.Get(c);
        public static Material Fabric(Color c) => MaterialCache.Get(c);
        public static Material Metal(Color c) => MaterialCache.Get(c);
        public static Material Plastic(Color c) => MaterialCache.Get(c);
        public static Material Ceramic(Color c) => MaterialCache.Get(c);
        public static Material Paper(Color c) => MaterialCache.Get(c);
        public static Material Leaf(Color c) => MaterialCache.Get(c);
        public static Material Food(Color c) => MaterialCache.Get(c);
        /// <summary>Screens, lamps and other things that should read as lit.</summary>
        public static Material Glow(Color c) => MaterialCache.Get(c);
        /// <summary>See-through glass (alpha-blended, unlit).</summary>
        public static Material Glass(Color c, float alpha = 0.3f) => MaterialCache.GetTransparent(new Color(c.r, c.g, c.b, alpha));
        /// <summary>Opaque glass (mirrors, dark screens, oven windows).</summary>
        public static Material SolidGlass(Color c) => MaterialCache.Get(c);
    }

    /// <summary>Shared colours for furniture and decoration.</summary>
    internal static class Pal
    {
        static Color H(string hex) => MaterialCache.Hex(hex);

        public static readonly Color Oak = H("#C99B6B"), Pine = H("#DDB98F"), Walnut = H("#9C6F4A"), Dark = H("#7A5236"), Honey = H("#D9A55C"), Ash = H("#B9A894");
        public static readonly Color[] Woods = { Oak, Pine, Walnut, Honey, Ash };
        public static readonly Color White = H("#F5F2EA"), Cream = H("#EDE7DA"), Appliance = H("#EEF2F4"), Linen = H("#F8F5EE"), Paper = H("#FBF8F0");
        public static readonly Color Steel = H("#B8C0CA"), Chrome = H("#D5DBE2"), Iron = H("#6B7280"), Black = H("#3D4148"), Brass = H("#D9B45A"), Rubber = H("#2E3033");
        public static readonly Color Screen = H("#2B3440"), ScreenGlow = H("#8FD3F0"), Warm = H("#FFE9A8"), GlassBlue = H("#BFE4F0"), Mirror = H("#CFE6EE");
        public static readonly Color Red = H("#EF6F6C"), Orange = H("#F2A65A"), Yellow = H("#F7D460"), Green = H("#7CC68D"), Teal = H("#5BB5C5"), Blue = H("#5C8DD6"), Purple = H("#9B7EDE"), Pink = H("#F29BC1");
        public static readonly Color[] Accents = { Red, Orange, Yellow, Green, Teal, Blue, Purple, Pink };
        public static readonly Color[] Fabrics =
        {
            H("#86B6B0"), H("#E8B4A0"), H("#A9B8D6"), H("#D8C7A0"), H("#B7A7D6"), H("#E3A8B8"), H("#9FC49A"), H("#E6C36A"), H("#7F94B8"), H("#C98B7A")
        };
        public static readonly Color[] Books =
        {
            H("#C8553D"), H("#3E6FA8"), H("#E0B24A"), H("#5E9E6B"), H("#8A5FA8"), H("#D9784A"), H("#3F7F86"), H("#B8496B"), H("#EDE7DA"), H("#56607A"), H("#7CC68D"), H("#F29BC1")
        };
        public static readonly Color[] Leaves = { H("#6FB07C"), H("#8CCB8A"), H("#5E9E6B"), H("#A3D59A"), H("#4F8F62") };
        public static readonly Color[] Pots = { H("#C9785A"), H("#F5F2EA"), H("#5C8DD6"), H("#E6C36A"), H("#86B6B0"), H("#3D4148") };
        public static readonly Color Soil = H("#6B4E3A"), Terracotta = H("#C9785A"), Board = H("#3F6B58"), Cardboard = H("#C9A77C"), Tile = H("#BFE0EA"), TileLight = H("#DDEEF2");
        public static readonly Color[] Fruits = { H("#F2913D"), H("#E2483F"), H("#9CCB4A"), H("#F7D460"), H("#8E5BB5"), H("#F4B6A0") };

        public static Color Shade(Color c, float f) => MaterialCache.Shade(c, f);
        public static Color Mix(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1f);
    }

    /// <summary>
    /// Builder context for one piece of furniture or one decorated room: a current frame (position + rotation), a seeded
    /// random source, and terse "add a part" calls that go into a <see cref="MeshBatch"/>.
    /// Conventions: +Y up; the front of a piece is -Z (it faces the camera), its back +Z. Unless noted, the position
    /// of a part is the centre of its base (it stands on that point), and an optional rotation pivots around that point.
    /// </summary>
    internal sealed class Kit
    {
        public readonly MeshBatch batch;
        readonly float seedX, seedZ;
        Vector3 fp = Vector3.zero;
        Quaternion fr = Quaternion.identity;
        /// <summary>When false, parts are added to renderers that do not cast shadows (flat things on the floor).</summary>
        public bool shadows = true;

        public Kit(MeshBatch batch, float seedX, float seedZ)
        {
            this.batch = batch; this.seedX = seedX; this.seedZ = seedZ;
        }

        // ------------------------------------------------------------------ seeded variety

        public float Rnd(int salt) => Prims.Hash(seedX, seedZ, salt);
        public float Range(int salt, float a, float b) => a + (b - a) * Rnd(salt);
        public int Int(int salt, int n) => n <= 1 ? 0 : Mathf.Min(n - 1, (int)(Rnd(salt) * n));
        public bool Chance(int salt, float p) => Rnd(salt) < p;
        public Color Pick(Color[] list, int salt) => list[Int(salt, list.Length)];

        // ------------------------------------------------------------------ frames

        public struct Scope : IDisposable
        {
            readonly Kit kit; readonly Vector3 p; readonly Quaternion r;
            public Scope(Kit kit) { this.kit = kit; p = kit.fp; r = kit.fr; }
            public void Dispose() { kit.fp = p; kit.fr = r; }
        }

        /// <summary>Enters a child frame at <paramref name="position"/>, turned <paramref name="yaw"/> degrees around +Y. Dispose to leave.</summary>
        public Scope At(Vector3 position, float yaw = 0f) => At(position, Quaternion.Euler(0f, yaw, 0f));

        public Scope At(Vector3 position, Quaternion rotation)
        {
            var s = new Scope(this);
            fp = fp + fr * position;
            fr = fr * rotation;
            return s;
        }

        // ------------------------------------------------------------------ helpers

        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        public static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);
        public static Quaternion Pitch(float degrees) => Quaternion.Euler(degrees, 0f, 0f);
        public static Quaternion Roll(float degrees) => Quaternion.Euler(0f, 0f, degrees);
        public static Quaternion Rot(float x, float y, float z) => Quaternion.Euler(x, y, z);
        /// <summary>Rotation that lays an upright part on its back so its top points to the front (-Z).</summary>
        public static readonly Quaternion ToFront = Quaternion.Euler(-90f, 0f, 0f);
        /// <summary>Rotation that stands a flat ring (axis +Y) up so its axis points to the front/back (it lies in the XY plane).</summary>
        public static readonly Quaternion Upright = Quaternion.Euler(90f, 0f, 0f);

        /// <summary>Lathe profile from (radius, y) pairs.</summary>
        public static Vector2[] Prof(params float[] ry)
        {
            var p = new Vector2[ry.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(ry[i * 2], ry[i * 2 + 1]);
            return p;
        }

        static Quaternion Fix(Quaternion q) => q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : q;

        /// <summary>Rotation taking +Y to <paramref name="dir"/>.</summary>
        public static Quaternion FromUp(Vector3 dir)
        {
            float len = dir.magnitude;
            if (len < 1e-6f) return Quaternion.identity;
            dir /= len;
            if (dir.y > 0.99999f) return Quaternion.identity;
            if (dir.y < -0.99999f) return Quaternion.AngleAxis(180f, Vector3.right);
            Vector3 axis = Vector3.Cross(Vector3.up, dir).normalized;
            return Quaternion.AngleAxis(Mathf.Acos(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg, axis);
        }

        void Put(Geo geo, Material m, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            batch.Add(geo, m, fp + fr * position, fr * rotation, scale, shadows);
        }

        // ------------------------------------------------------------------ parts

        /// <summary>Sharp box standing on <paramref name="b"/>.</summary>
        public void Box(Vector3 b, float sx, float h, float sz, Material m, Quaternion rot = default)
        {
            rot = Fix(rot);
            Put(DetailMeshes.BoxGeo(), m, b + rot * new Vector3(0f, h * 0.5f, 0f), rot, new Vector3(sx, h, sz));
        }

        /// <summary>Sharp box without bottom and back faces (books, products).</summary>
        public void OBox(Vector3 b, float sx, float h, float sz, Material m, Quaternion rot = default)
        {
            rot = Fix(rot);
            Put(DetailMeshes.OpenBoxGeo(), m, b + rot * new Vector3(0f, h * 0.5f, 0f), rot, new Vector3(sx, h, sz));
        }

        /// <summary>Box with all edges rounded by <paramref name="r"/>.</summary>
        public void RBox(Vector3 b, float sx, float h, float sz, float r, Material m, int k = 1, Quaternion rot = default)
        {
            rot = Fix(rot);
            Put(DetailMeshes.RoundedBoxGeo(sx, h, sz, r, k), m, b + rot * new Vector3(0f, h * 0.5f, 0f), rot, Vector3.one);
        }

        /// <summary>Sharp box centred on <paramref name="c"/>.</summary>
        public void BoxAt(Vector3 c, float sx, float sy, float sz, Material m, Quaternion rot = default)
        {
            Put(DetailMeshes.BoxGeo(), m, c, Fix(rot), new Vector3(sx, sy, sz));
        }

        /// <summary>Rounded box centred on <paramref name="c"/>.</summary>
        public void RBoxAt(Vector3 c, float sx, float sy, float sz, float r, Material m, int k = 1, Quaternion rot = default)
        {
            Put(DetailMeshes.RoundedBoxGeo(sx, sy, sz, r, k), m, c, Fix(rot), Vector3.one);
        }

        /// <summary>Cushion centred on <paramref name="c"/> (rotate it to stand it up).</summary>
        public void CushionAt(Vector3 c, float sx, float sy, float sz, Material m, float profile = 0.5f, float plan = 0.3f, Quaternion rot = default, int lon = 12, int lat = 6)
        {
            Put(DetailMeshes.CushionGeo(sx, sy, sz, profile, plan, lon, lat), m, c, Fix(rot), Vector3.one);
        }

        /// <summary>Plate with rounded plan corners (<paramref name="cr"/>) and a soft top edge (<paramref name="bevel"/>).</summary>
        public void Slab(Vector3 b, float sx, float h, float sz, float cr, float bevel, Material m, Quaternion rot = default, int cs = 3, bool bottom = false)
        {
            Put(DetailMeshes.SlabGeo(sx, h, sz, cr, bevel, cs, 1, bottom, bottom), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>
        /// Rounded panel on a vertical surface facing the front: centred on (c.x, c.y), its back at z = c.z and
        /// <paramref name="thick"/> sticking out towards -Z, with a soft front edge.
        /// </summary>
        public void Panel(Vector3 c, float sx, float sy, float thick, float cr, float bevel, Material m, int cs = 3)
        {
            Put(DetailMeshes.SlabGeo(sx, thick, sy, cr, bevel, cs), m, c, ToFront, Vector3.one);
        }

        /// <summary>Upright smooth cylinder (or cone frustum when <paramref name="rTop"/> is given).</summary>
        public void Cyl(Vector3 b, float r, float h, Material m, int sides = 10, float rTop = -1f, Quaternion rot = default, bool bottom = false)
        {
            Put(DetailMeshes.TaperedCylinderGeo(r, rTop < 0f ? r : rTop, h, sides, bottom, true), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>Straight round bar from <paramref name="a"/> to <paramref name="b"/> (radius r at a, rEnd at b).</summary>
        public void Rod(Vector3 a, Vector3 b, float r, Material m, int sides = 6, float rEnd = -1f, bool capA = true, bool capB = true)
        {
            float len = (b - a).magnitude;
            if (len < 1e-5f) return;
            Put(DetailMeshes.TaperedCylinderGeo(r, rEnd < 0f ? r : rEnd, len, sides, capA, capB), m, a, FromUp(b - a), Vector3.one);
        }

        public void Capsule(Vector3 b, float r, float h, Material m, int sides = 8, Quaternion rot = default)
        {
            Put(DetailMeshes.CapsuleGeo(r, h, sides, 2), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>Round bar with round ends between two points.</summary>
        public void Pill(Vector3 a, Vector3 b, float r, Material m, int sides = 8)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f) return;
            d /= len;
            Put(DetailMeshes.CapsuleGeo(r, len + r * 2f, sides, 2), m, a - d * r, FromUp(d), Vector3.one);
        }

        public void Lathe(Vector3 b, Vector2[] profile, Material m, int sides = 12, Quaternion rot = default, float crease = 35f)
        {
            Put(DetailMeshes.LatheGeo(profile, sides, crease), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>Lathed shape squashed/stretched per axis (oval bowls, toilet seats).</summary>
        public void LatheScaled(Vector3 b, Vector2[] profile, Vector3 scale, Material m, int sides = 12, Quaternion rot = default)
        {
            Put(DetailMeshes.LatheGeo(profile, sides, 35f), m, b, Fix(rot), scale);
        }

        /// <summary>Ellipsoid centred on <paramref name="c"/> (diameters).</summary>
        public void Ball(Vector3 c, float dx, float dy, float dz, Material m, int lon = 10, int lat = 6, Quaternion rot = default)
        {
            Put(DetailMeshes.SphereGeo(lon, lat), m, c, Fix(rot), new Vector3(dx, dy, dz));
        }

        public void Ball(Vector3 c, float d, Material m, int lon = 10, int lat = 6) => Ball(c, d, d, d, m, lon, lat);

        /// <summary>Soft cushion standing on <paramref name="b"/>.</summary>
        public void Cushion(Vector3 b, float sx, float h, float sz, Material m, float profile = 0.5f, float plan = 0.3f, Quaternion rot = default, int lon = 12, int lat = 6)
        {
            rot = Fix(rot);
            Put(DetailMeshes.CushionGeo(sx, h, sz, profile, plan, lon, lat), m, b + rot * new Vector3(0f, h * 0.5f, 0f), rot, Vector3.one);
        }

        /// <summary>Ring around +Y (rotate it to stand up), centred on <paramref name="c"/>.</summary>
        public void Torus(Vector3 c, float ring, float tube, Material m, Quaternion rot = default, float arc = 360f, int ringSegs = 14, int tubeSegs = 6)
        {
            Put(DetailMeshes.TorusGeo(ring, tube, ringSegs, tubeSegs, arc), m, c, Fix(rot), Vector3.one);
        }

        /// <summary>Hollow cylinder standing on <paramref name="b"/>.</summary>
        public void Pipe(Vector3 b, float outer, float inner, float h, Material m, int sides = 12, Quaternion rot = default)
        {
            Put(DetailMeshes.PipeGeo(outer, inner, h, sides), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>Round tube through the given points (frame space); corners are filleted by <paramref name="bend"/>.</summary>
        public void Tube(float r, Material m, float bend, params Vector3[] path)
        {
            var pts = bend > 0f ? DetailMeshes.RoundPath(path, bend, 3) : path;
            Put(DetailMeshes.TubeGeo(pts, r, 6, true), m, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>Cloth lying on a top at <paramref name="top"/> and hanging <paramref name="drop"/> over its edges.</summary>
        public void Drape(Vector3 top, float sx, float sz, float drop, Material m, float cr = 0.05f, int ripples = 10, float depth = 0.02f, float flare = 0.01f, Quaternion rot = default, float spacing = 0.09f)
        {
            Put(DetailMeshes.DrapeGeo(sx, sz, drop, cr, ripples, depth, flare, spacing, 2), m, top, Fix(rot), Vector3.one);
        }

        /// <summary>Hanging cloth; <paramref name="top"/> is the middle of its top edge, it spans X and hangs down.</summary>
        public void Cloth(Vector3 top, float width, float height, Material m, int folds = 4, float depth = 0.03f, float gather = 0f, Quaternion rot = default)
        {
            Put(DetailMeshes.ClothGeo(width, height, folds, depth, gather, 3), m, top, Fix(rot), Vector3.one);
        }

        /// <summary>Leaf growing from <paramref name="b"/> towards local +Z of <paramref name="rot"/>.</summary>
        public void Leaf(Vector3 b, float length, float width, Material m, Quaternion rot, float arch = 0.25f, float fold = 0.25f)
        {
            Put(DetailMeshes.LeafGeo(length, width, arch, fold, 3), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>Inside of an open box (inner walls + floor); <paramref name="top"/> is the centre of its opening.</summary>
        public void Basin(Vector3 top, float sx, float depth, float sz, Material m, Quaternion rot = default)
        {
            rot = Fix(rot);
            Put(DetailMeshes.BasinGeo(), m, top - rot * new Vector3(0f, depth * 0.5f, 0f), rot, new Vector3(sx, depth, sz));
        }

        /// <summary>Extruded polygon (outline in XZ) standing on <paramref name="b"/>.</summary>
        public void Poly(Vector3 b, Vector2[] outline, float h, float bevel, Material m, Quaternion rot = default, bool bottom = true)
        {
            Put(DetailMeshes.ExtrudeGeo(outline, h, bevel, 1, bottom, false, 40f), m, b, Fix(rot), Vector3.one);
        }

        /// <summary>Outer walls and rim of an open box standing on <paramref name="b"/> (no inside: add a <see cref="Basin"/>).</summary>
        public void Shell(Vector3 b, float sx, float h, float sz, float wall, Material m, Quaternion rot = default)
        {
            Put(DetailMeshes.ShellGeo(sx, h, sz, wall), m, b, Fix(rot), Vector3.one);
        }

        static readonly Quaternion SideProfile = Quaternion.AngleAxis(240f, new Vector3(1f, 1f, 1f));

        /// <summary>
        /// Side profile extruded along +X: <paramref name="zy"/> holds (z, y) points relative to <paramref name="origin"/>,
        /// and the solid spans x from origin.x to origin.x + <paramref name="width"/>. For hoods, garments, bench ends.
        /// </summary>
        public void PolyX(Vector3 origin, Vector2[] zy, float width, float bevel, Material m)
        {
            Put(DetailMeshes.ExtrudeGeo(zy, width, bevel, 1, true, bevel > 0f, 40f), m, origin, SideProfile, Vector3.one);
        }

        public struct TextItem { public string text; public Vector3 position; public Quaternion rotation; public float height; public Color color; }
        public readonly List<TextItem> texts = new List<TextItem>();

        /// <summary>World-space text facing the front (-Z) of the current frame; created by <see cref="FlushTexts"/>.</summary>
        public void Text(string text, Vector3 pos, float height, Color color, Quaternion rot = default)
        {
            texts.Add(new TextItem { text = text, position = fp + fr * pos, rotation = fr * Fix(rot), height = height, color = color });
        }

        /// <summary>Creates the queued texts under <paramref name="root"/> (nothing happens on devices without a font).</summary>
        public void FlushTexts(Transform root)
        {
            for (int i = 0; i < texts.Count; i++)
                Prims.Text(root, "Text", texts[i].text, texts[i].position, texts[i].rotation, texts[i].height, texts[i].color);
            texts.Clear();
        }

        /// <summary>Open-topped container: outer shell, rim and inside. <paramref name="b"/> is the centre of its base.</summary>
        public void Crate(Vector3 b, float sx, float h, float sz, float wall, Material m, Material inside, Quaternion rot = default)
        {
            rot = Fix(rot);
            Put(DetailMeshes.ShellGeo(sx, h, sz, wall), m, b, rot, Vector3.one);
            float depth = Mathf.Max(0.005f, h - wall);
            Put(DetailMeshes.BasinGeo(), inside, b + rot * new Vector3(0f, h - depth * 0.5f, 0f), rot, new Vector3(sx - wall * 2f, depth, sz - wall * 2f));
        }
    }
}
