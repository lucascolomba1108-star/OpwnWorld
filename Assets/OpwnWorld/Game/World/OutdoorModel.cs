using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>What a surface is made of. Each kind goes through its own material function so textured materials can be swapped in later.</summary>
    public enum OutdoorSurface { Bark, Foliage, Metal, PaintedMetal, Glass, Rubber, Plastic, Stone, Water, Wood, Fabric, Ground, Lamp, Hide, Canopy, CarPaint }

    /// <summary>Cheap ambient motion applied to a pivot under a prop's <c>Dynamic</c> child (see <see cref="OutdoorAmbient"/>).</summary>
    public enum OutdoorMotion { None, Sway, Rustle, Water, Swing, Flutter, Flame, CircularWater }

    /// <summary>Material lookup for outdoor props: one small function per surface kind, all backed by <see cref="MaterialCache"/> for now.</summary>
    public static class OutdoorMaterials
    {
        public static Material For(OutdoorSurface surface, Color color)
        {
            switch (surface)
            {
                case OutdoorSurface.CarPaint: return MaterialCache.CarPaint(color);
                case OutdoorSurface.Hide: return MaterialCache.Get(color, SurfaceKind.Hide);
                case OutdoorSurface.Canopy: return MaterialCache.Get(color, SurfaceKind.Canopy);
                case OutdoorSurface.Bark: return Bark(color);
                case OutdoorSurface.Foliage: return Foliage(color);
                case OutdoorSurface.Metal: return Metal(color);
                case OutdoorSurface.PaintedMetal: return PaintedMetal(color);
                case OutdoorSurface.Glass: return Glass(color);
                case OutdoorSurface.Rubber: return Rubber(color);
                case OutdoorSurface.Plastic: return Plastic(color);
                case OutdoorSurface.Stone: return Stone(color);
                case OutdoorSurface.Water: return Water(color);
                case OutdoorSurface.Wood: return Wood(color);
                case OutdoorSurface.Fabric: return Fabric(color);
                case OutdoorSurface.Lamp: return Lamp(color);
                default: return Ground(color);
            }
        }

        static Material Bark(Color c) => MaterialCache.Get(c, SurfaceKind.Wood);
        static Material Foliage(Color c) => MaterialCache.Get(c);
        static Material Metal(Color c) => MaterialCache.Get(c);
        static Material PaintedMetal(Color c) => MaterialCache.Get(c);
        static Material Glass(Color c) => MaterialCache.Get(c, SurfaceKind.Glass);
        static Material Rubber(Color c) => MaterialCache.Get(c);
        static Material Plastic(Color c) => MaterialCache.Get(c);
        static Material Stone(Color c) => MaterialCache.Get(c);
        static Material Water(Color c) => MaterialCache.GetTransparent(new Color(c.r,c.g,c.b,.79f));
        static Material Wood(Color c) => MaterialCache.Get(c);
        static Material Fabric(Color c) => MaterialCache.Get(c,SurfaceKind.Weave);
        /// <summary>Paint, decals, soil, petals: flat things lying on the ground (never cast shadows).</summary>
        static Material Ground(Color c) => MaterialCache.Get(c);
        /// <summary>Lantern glass and lenses: the surfaces night lighting switches on.</summary>
        static Material Lamp(Color c) => MaterialCache.Get(c);

        /// <summary>True for surfaces that should not cast shadows (flat decals, water).</summary>
        public static bool CastsShadow(OutdoorSurface surface) => surface != OutdoorSurface.Ground && surface != OutdoorSurface.Water;
    }

    /// <summary>
    /// A baked prop: a handful of meshes (one per surface/tint/motion group) shared by every instance.
    /// Instances differ by transform and by the palette handed to <see cref="Spawn"/>.
    /// </summary>
    public sealed class OutdoorModel
    {
        public struct Part
        {
            public Mesh mesh;
            public OutdoorSurface surface;
            /// <summary>Index into the palette given when spawning.</summary>
            public int tint;
            /// <summary>0 = static; 1.. = moving group with its own pivot under "Dynamic".</summary>
            public int group;
            public int triangles;
        }

        public string name;
        public Part[] parts;
        public Color[] palette;
        public int triangles;
        // Indexed by group (entry 0 is unused).
        public Vector3[] pivots;
        public OutdoorMotion[] motions;
        public float[] amounts;

        static readonly Dictionary<string, OutdoorModel> Models = new Dictionary<string, OutdoorModel>();

        /// <summary>Models baked so far (diagnostics and triangle accounting).</summary>
        public static IEnumerable<OutdoorModel> All => Models.Values;

        public static bool TryGet(string key, out OutdoorModel model)
        {
            if (Models.TryGetValue(key, out model) && model.Alive) return true;
            model = null;
            return false;
        }

        internal static void Store(string key, OutdoorModel model) => Models[key] = model;

        /// <summary>False when Unity destroyed the meshes (e.g. play mode restarted without a domain reload).</summary>
        public bool Alive
        {
            get
            {
                for (int i = 0; i < parts.Length; i++) if (parts[i].mesh == null) return false;
                return true;
            }
        }

        public static void ClearCache()
        {
            foreach (var model in Models.Values)
                for (int i = 0; i < model.parts.Length; i++)
                    if (model.parts[i].mesh != null) Object.Destroy(model.parts[i].mesh);
            Models.Clear();
        }

        /// <summary>Child with this name directly under <paramref name="parent"/>, created when missing.</summary>
        public static Transform Child(Transform parent, string childName)
        {
            var found = parent.Find(childName);
            if (found != null) return found;
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>
        /// Instantiates the model under <paramref name="root"/>: non-moving parts go under its "Static" child, moving groups
        /// under "Dynamic" (one pivot each, registered with <see cref="OutdoorAmbient"/>).
        /// Returns the renderers in part order (handy to grab e.g. a lantern glass).
        /// </summary>
        public MeshRenderer[] Spawn(Transform root, Color[] colors = null, float scale = 1f, float yawDeg = 0f, float phase = 0f)
        {
            return Spawn(root, colors, Vector3.zero, scale, yawDeg, phase);
        }

        public MeshRenderer[] Spawn(Transform root, Color[] colors, Vector3 localPosition, float scale, float yawDeg, float phase = 0f)
        {
            if (colors == null) colors = palette;
            bool plain = scale == 1f && yawDeg == 0f && localPosition.x == 0f && localPosition.y == 0f && localPosition.z == 0f;
            Transform staticHolder = null, dynamicHolder = null;
            Transform[] pivotTransforms = null;
            var renderers = new MeshRenderer[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                Transform parent;
                Vector3 offset = Vector3.zero;
                // Where nothing sways (the low tier), a moving group is just more static geometry: it joins the chunk's
                // merged meshes instead of costing a draw call of its own. Groups without motion stay apart on purpose
                // (a lantern glass that is swapped at night).
                bool still = part.group == 0 || (!GraphicsQuality.AmbientMotion && motions[part.group] != OutdoorMotion.None);
                if (still)
                {
                    if (staticHolder == null) staticHolder = Holder(Child(root, "Static"), plain, localPosition, scale, yawDeg);
                    parent = staticHolder;
                }
                else
                {
                    if (dynamicHolder == null) dynamicHolder = Holder(Child(root, "Dynamic"), plain, localPosition, scale, yawDeg);
                    if (pivotTransforms == null) pivotTransforms = new Transform[pivots.Length];
                    if (pivotTransforms[part.group] == null)
                    {
                        var pivot = new GameObject(name + "_g" + part.group).transform;
                        pivot.SetParent(dynamicHolder, false);
                        pivot.localPosition = pivots[part.group];
                        pivotTransforms[part.group] = pivot;
                        OutdoorAmbient.Register(pivot, motions[part.group], amounts[part.group], phase + part.group * 1.7f);
                    }
                    parent = pivotTransforms[part.group];
                    offset = -pivots[part.group];
                }
                Color color = part.tint < colors.Length ? colors[part.tint] : (part.tint < palette.Length ? palette[part.tint] : Color.magenta);
                var go = OutdoorMeshes.Spawn(parent, part.surface.ToString(), part.mesh, OutdoorMaterials.For(part.surface, color), offset);
                var renderer = go.GetComponent<MeshRenderer>();
                if (!OutdoorMaterials.CastsShadow(part.surface)) renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderers[i] = renderer;
            }
            return renderers;
        }

        Transform Holder(Transform under, bool plain, Vector3 localPosition, float scale, float yawDeg)
        {
            if (plain) return under;
            var holder = new GameObject(name).transform;
            holder.SetParent(under, false);
            holder.localPosition = localPosition;
            if (yawDeg != 0f) holder.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            if (scale != 1f) holder.localScale = new Vector3(scale, scale, scale);
            return holder;
        }

        /// <summary>Index of the first part with this surface and tint, or -1.</summary>
        public int PartIndex(OutdoorSurface surface, int tint)
        {
            for (int i = 0; i < parts.Length; i++) if (parts[i].surface == surface && parts[i].tint == tint) return i;
            return -1;
        }
    }

    /// <summary>
    /// Authoring helper: pick a surface/tint with <see cref="Use"/>, add shapes in model space, then <see cref="Bake"/> into a cached
    /// <see cref="OutdoorModel"/>. Shapes of the same surface, tint and group end up in a single mesh.
    /// </summary>
    public sealed class OutdoorSculpt
    {
        readonly List<OutdoorMeshes.Builder> builders = new List<OutdoorMeshes.Builder>();
        readonly List<OutdoorModel.Part> meta = new List<OutdoorModel.Part>();
        readonly List<Matrix4x4> frames = new List<Matrix4x4>();
        readonly List<Vector3> pivots = new List<Vector3> { Vector3.zero };
        readonly List<OutdoorMotion> motions = new List<OutdoorMotion> { OutdoorMotion.None };
        readonly List<float> amounts = new List<float> { 0f };
        readonly List<Vector3> scratch = new List<Vector3>(32);
        Matrix4x4 frame = Matrix4x4.identity;
        Color[] palette = new Color[0];
        OutdoorMeshes.Builder cur;

        /// <summary>Current mesh builder, for custom geometry (set its transform with <see cref="Xf(Vector3)"/> first).</summary>
        public OutdoorMeshes.Builder B => cur;

        /// <summary>Default colours, by tint index.</summary>
        public OutdoorSculpt Palette(params Color[] colors) { palette = colors; return this; }

        /// <summary>Selects the part (surface kind + palette index + motion group) that the next shapes are added to.</summary>
        public OutdoorSculpt Use(OutdoorSurface surface, int tint, int group = 0)
        {
            for (int i = 0; i < meta.Count; i++)
                if (meta[i].surface == surface && meta[i].tint == tint && meta[i].group == group) { cur = builders[i]; return this; }
            meta.Add(new OutdoorModel.Part { surface = surface, tint = tint, group = group });
            cur = new OutdoorMeshes.Builder();
            builders.Add(cur);
            return this;
        }

        /// <summary>Declares a moving group: its parts are parented to a pivot at <paramref name="pivot"/> under "Dynamic".</summary>
        public int Group(Vector3 pivot, OutdoorMotion motion, float amount)
        {
            pivots.Add(frame.MultiplyPoint3x4(pivot));
            motions.Add(motion);
            amounts.Add(amount);
            return pivots.Count - 1;
        }

        // ------------------------------------------------------------------ frames

        /// <summary>Nests a local frame (sub-assembly); everything until <see cref="Pop"/> is built inside it. Negative scale mirrors.</summary>
        public void Push(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            frames.Add(frame);
            frame = frame * Matrix4x4.TRS(position, rotation, scale);
        }

        public void Push(Vector3 position) => Push(position, Quaternion.identity, Vector3.one);
        public void Push(Vector3 position, float yawDeg) => Push(position, Quaternion.Euler(0f, yawDeg, 0f), Vector3.one);

        public void Pop()
        {
            frame = frames[frames.Count - 1];
            frames.RemoveAt(frames.Count - 1);
        }

        /// <summary>Sets the transform of the current builder inside the current frame.</summary>
        public OutdoorMeshes.Builder Xf(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            cur.Transform = frame * Matrix4x4.TRS(position, rotation, scale);
            return cur;
        }

        public OutdoorMeshes.Builder Xf(Vector3 position, Quaternion rotation) => Xf(position, rotation, Vector3.one);
        public OutdoorMeshes.Builder Xf(Vector3 position) => Xf(position, Quaternion.identity, Vector3.one);
        public OutdoorMeshes.Builder Xf() => Xf(Vector3.zero, Quaternion.identity, Vector3.one);

        /// <summary>Rotation taking the local Y axis onto <paramref name="direction"/>.</summary>
        public static Quaternion Along(Vector3 direction) => Quaternion.FromToRotation(Vector3.up, direction);

        // ------------------------------------------------------------------ shapes (all in model space of the current frame)

        public void Box(Vector3 center, Vector3 size) => OutdoorMeshes.Box(Xf(center), size);
        public void Box(Vector3 center, Vector3 size, Quaternion rotation) => OutdoorMeshes.Box(Xf(center, rotation), size);

        public void RBox(Vector3 center, Vector3 size, float radius, int segments = 1) => OutdoorMeshes.RoundedBox(Xf(center), size, radius, segments);
        public void RBox(Vector3 center, Vector3 size, float radius, Quaternion rotation, int segments = 1) => OutdoorMeshes.RoundedBox(Xf(center, rotation), size, radius, segments);

        /// <summary>Upright capped cylinder standing on <paramref name="baseCenter"/>.</summary>
        public void Cyl(Vector3 baseCenter, float radius, float height, int sides = 12) => OutdoorMeshes.Cylinder(Xf(baseCenter), radius, radius, height, sides);

        /// <summary>Upright capped cone frustum standing on <paramref name="baseCenter"/>.</summary>
        public void Cone(Vector3 baseCenter, float bottomRadius, float topRadius, float height, int sides = 12) => OutdoorMeshes.Cylinder(Xf(baseCenter), bottomRadius, topRadius, height, sides);

        /// <summary>Capped cylinder centered at <paramref name="center"/> with its axis along <paramref name="axis"/> (wheels, drums, lenses).</summary>
        public void Drum(Vector3 center, Vector3 axis, float radius, float length, int sides = 12)
        {
            axis = axis.normalized;
            OutdoorMeshes.Cylinder(Xf(center - axis * (length * 0.5f), Along(axis)), radius, radius, length, sides);
        }

        public void Rod(Vector3 from, Vector3 to, float radius, int sides = 6, bool caps = true) { Xf(); OutdoorMeshes.Rod(cur, from, to, radius, radius, sides, caps); }
        public void Rod(Vector3 from, Vector3 to, float r0, float r1, int sides, bool caps = true) { Xf(); OutdoorMeshes.Rod(cur, from, to, r0, r1, sides, caps); }

        public void Tube(IList<Vector3> points, float r0, float r1, int sides = 6, bool caps = true) { Xf(); OutdoorMeshes.Tube(cur, points, r0, r1, sides, caps); }
        public void Tube(IList<Vector3> points, IList<float> radii, int sides, bool caps = true) { Xf(); OutdoorMeshes.Tube(cur, points, 0f, 0f, sides, caps, radii); }

        /// <summary>Pipe through the given points, rounded with a Catmull-Rom spline.</summary>
        public void Pipe(float radius, int sides, int smooth, params Vector3[] points)
        {
            scratch.Clear();
            Smooth(scratch, points, smooth);
            Xf(); OutdoorMeshes.Tube(cur, scratch, radius, radius, sides);
        }

        /// <summary>Catmull-Rom resampling of a polyline (<paramref name="perSegment"/> points per span).</summary>
        public static void Smooth(List<Vector3> into, IList<Vector3> points, int perSegment)
        {
            int n = points.Count;
            if (perSegment <= 1 || n < 3) { for (int i = 0; i < n; i++) into.Add(points[i]); return; }
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = points[Mathf.Max(i - 1, 0)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(i + 2, n - 1)];
                for (int k = 0; k < perSegment; k++)
                {
                    float f = k / (float)perSegment, f2 = f * f, f3 = f2 * f;
                    into.Add(0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (3f * p1 - p0 - 3f * p2 + p3) * f3));
                }
            }
            into.Add(points[n - 1]);
        }

        public void Lathe(Vector3 origin, IList<Vector2> profile, int sides, float creaseDeg = 35f) => OutdoorMeshes.Lathe(Xf(origin), profile, sides, creaseDeg);

        public void Lathe(Vector3 origin, Quaternion rotation, IList<Vector2> profile, int sides, float creaseDeg = 35f, float sweepDeg = 360f, bool doubleSided = false) =>
            OutdoorMeshes.Lathe(Xf(origin, rotation), profile, sides, creaseDeg, sweepDeg, doubleSided);

        public void Ball(Vector3 center, float radius, int frequency = 2) => OutdoorMeshes.Sphere(Xf(center, Quaternion.identity, new Vector3(radius, radius, radius)), frequency);
        public void Ball(Vector3 center, Vector3 radii, int frequency = 2) => OutdoorMeshes.Sphere(Xf(center, Quaternion.identity, radii), frequency);
        public void Ball(Vector3 center, Vector3 radii, Quaternion rotation, int frequency = 2) => OutdoorMeshes.Sphere(Xf(center, rotation, radii), frequency);

        public void Blob(Vector3 center, Vector3 radii, int frequency, float lumpiness, int seed, float flatBottom = 0f) =>
            OutdoorMeshes.Blob(Xf(center), frequency, radii, lumpiness, seed, 1f, flatBottom);

        public void Blob(Vector3 center, Vector3 radii, Quaternion rotation, int frequency, float lumpiness, int seed, float flatBottom = 0f) =>
            OutdoorMeshes.Blob(Xf(center, rotation), frequency, radii, lumpiness, seed, 1f, flatBottom);

        public void Capsule(Vector3 baseCenter, Quaternion rotation, float radius, float height, int sides = 10) => OutdoorMeshes.Capsule(Xf(baseCenter, rotation), radius, height, sides);

        public void Torus(Vector3 center, Quaternion rotation, float ringRadius, float tubeRadius, int sides, int tubeSides, float flatten = 1f) =>
            OutdoorMeshes.Torus(Xf(center, rotation), ringRadius, tubeRadius, sides, tubeSides, flatten);

        /// <summary>Outline in the local XY plane of <paramref name="rotation"/>, extruded along its Z, centered at <paramref name="center"/>.</summary>
        public void Extrude(Vector3 center, Quaternion rotation, IList<Vector2> outline, float depth, float creaseDeg = 30f) =>
            OutdoorMeshes.Extrude(Xf(center, rotation), outline, depth, creaseDeg);

        public void Loft(IList<Vector3[]> rings, bool capStart = true, bool capEnd = true) { Xf(); OutdoorMeshes.Loft(cur, rings, capStart, capEnd); }

        public void Disc(Vector3 center, float radius, int sides = 16) => OutdoorMeshes.Disc(Xf(center), radius, sides);
        public void Ring(Vector3 center, float innerRadius, float outerRadius, int sides = 16) => OutdoorMeshes.Ring(Xf(center), innerRadius, outerRadius, sides);

        /// <summary>Flat rectangle facing up (decals, paint, puddles).</summary>
        public void Flat(Vector3 center, float sizeX, float sizeZ, float yawDeg = 0f) => OutdoorMeshes.QuadUp(Xf(center, Quaternion.Euler(0f, yawDeg, 0f)), sizeX, sizeZ);

        public void Ripple(Vector3 center, float radius, int sides, int rings, float waveHeight, int spiralArms = 0) => OutdoorMeshes.RippleDisc(Xf(center), radius, sides, rings, waveHeight, spiralArms);

        public int TriangleCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < builders.Count; i++) total += builders[i].TriangleCount;
                return total;
            }
        }

        /// <summary>Turns everything added so far into a cached model.</summary>
        public OutdoorModel Bake(string key)
        {
            var parts = new List<OutdoorModel.Part>();
            int total = 0;
            for (int i = 0; i < builders.Count; i++)
            {
                if (builders[i].TriangleCount == 0) continue;
                var part = meta[i];
                part.mesh = builders[i].ToMesh(key + "_" + part.surface + part.tint + (part.group > 0 ? "_g" + part.group : ""));
                part.triangles = builders[i].TriangleCount;
                total += part.triangles;
                parts.Add(part);
            }
            var model = new OutdoorModel
            {
                name = key, parts = parts.ToArray(), palette = palette, triangles = total,
                pivots = pivots.ToArray(), motions = motions.ToArray(), amounts = amounts.ToArray()
            };
            OutdoorModel.Store(key, model);
            return model;
        }
    }
}
