using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// What a surface is made of. Every kind except <see cref="Flat"/> gets a small procedural texture painted
    /// around the requested color (see <see cref="ProcTextures"/>), so the average color of the surface is unchanged.
    /// </summary>
    public enum SurfaceKind
    {
        Flat = 0,
        Grass, Asphalt, Paving, PlazaTiles, Dirt, Concrete, Stone,
        Plaster, Brick, Siding, RoofTile, Wood, Planks, FloorTiles, Glass,
        ConcretePanel, Stucco, MetalPanel, RoofGravel, Loam, Bedding, Hide, Canopy, Parquet, Terrazzo, Weave, Snow
    }

    /// <summary>
    /// Shared materials keyed by color (and optionally by surface kind). All of them are plain URP/Lit clones of
    /// Resources/Materials/OpwnLit, so they share one shader variant and are cheap for the SRP batcher.
    /// Works in URP and in the built-in pipeline.
    /// </summary>
    public static class MaterialCache
    {
        struct Info
        {
            public Color color;
            public SurfaceKind kind;
        }

        static readonly Dictionary<int, Material> Lit = new Dictionary<int, Material>();
        static readonly Dictionary<long, Material> Textured = new Dictionary<long, Material>();
        static readonly Dictionary<int, Material> Transparent = new Dictionary<int, Material>();
        static readonly Dictionary<Material, Info> Infos = new Dictionary<Material, Info>();
        static readonly List<Texture2D> Textures = new List<Texture2D>();
        static readonly Dictionary<SurfaceKind, Texture2D> SharedTextures = new Dictionary<SurfaceKind, Texture2D>();
        static Material baseMaterial;
        static Shader baseShader;
        static Material blobShadow, contactShadow;
        static Texture2D softDisc, softEdge;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        /// <summary>Parses "#RRGGBB" / "#RRGGBBAA" (the leading '#' is optional). Returns the fallback when invalid.</summary>
        public static Color Hex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            int start = hex[0] == '#' ? 1 : 0;
            int len = hex.Length - start;
            if (len != 6 && len != 8) return fallback;
            int r = Byte(hex, start), g = Byte(hex, start + 2), b = Byte(hex, start + 4);
            int a = len == 8 ? Byte(hex, start + 6) : 255;
            if (r < 0 || g < 0 || b < 0 || a < 0) return fallback;
            return new Color32((byte)r, (byte)g, (byte)b, (byte)a);
        }

        public static Color Hex(string hex) => Hex(hex, Color.magenta);

        static int Byte(string s, int i)
        {
            int hi = Nibble(s[i]), lo = Nibble(s[i + 1]);
            return hi < 0 || lo < 0 ? -1 : hi * 16 + lo;
        }

        static int Nibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        /// <summary>Color as a stable 32-bit key (RGBA, 8 bits each).</summary>
        public static int Key(Color color)
        {
            Color32 c = color;
            return (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
        }

        static string HexName(Color color)
        {
            Color32 c = color;
            return c.r.ToString("X2") + c.g.ToString("X2") + c.b.ToString("X2");
        }

        /// <summary>True when a scriptable render pipeline (URP) is active. Isolated: not available in every runtime.</summary>
        static bool UsingRenderPipeline()
        {
            try { return GraphicsSettings.currentRenderPipeline != null; }
            catch { return false; }
        }

        static void EnsureBase()
        {
            if (baseMaterial != null || baseShader != null) return;
            baseMaterial = Resources.Load<Material>("Materials/OpwnLit");
            if (baseMaterial != null) return;
            if (UsingRenderPipeline()) baseShader = Shader.Find("Universal Render Pipeline/Lit");
            if (baseShader == null) baseShader = Shader.Find("Standard");
            if (baseShader == null) baseShader = Shader.Find("Diffuse");
            if (baseShader == null) baseShader = Shader.Find("Sprites/Default");
        }

        /// <summary>
        /// New, uncached lit material (the caller owns and destroys it). The texture is optional; tiling comes from
        /// the mesh UVs, never from the material.
        /// </summary>
        public static Material NewLit(string name, Color color, Texture texture = null)
        {
            EnsureBase();
            var m = baseMaterial != null ? new Material(baseMaterial) : new Material(baseShader);
            m.name = name;
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, 0.08f);
            if (m.HasProperty(GlossinessId)) m.SetFloat(GlossinessId, 0.08f);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, 0f);
            if (texture != null)
            {
                // URP/Lit samples _BaseMap, the built-in shaders _MainTex: set whichever exists.
                if (m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, texture);
                if (m.HasProperty(MainTexId)) m.SetTexture(MainTexId, texture);
            }
            return m;
        }

        /// <summary>Opaque lit material for a color (shared instance: do not modify).</summary>
        public static Material Get(Color color)
        {
            int key = Key(color);
            if (Lit.TryGetValue(key, out var m) && m != null) return m;
            m = NewLit("Opwn_" + HexName(color), color);
            m.enableInstancing = true;   // only matters where the SRP batcher is off (unit meshes repeat a lot)
            Lit[key] = m;
            Infos[m] = new Info { color = color, kind = SurfaceKind.Flat };
            return m;
        }

        internal static Material CarPaint(Color color)
        {
            if (!GraphicsQuality.SurfaceTextures) return Get(color);
            long key = (1L<<60) | (uint)Key(color);
            if (Textured.TryGetValue(key,out var cached) && cached != null) return cached;
            var paint = NewLit("Enamel_"+HexName(color),color);
            if (paint.HasProperty(SmoothnessId)) paint.SetFloat(SmoothnessId,.68f);
            if (paint.HasProperty(GlossinessId)) paint.SetFloat(GlossinessId,.68f);
            if (paint.HasProperty(MetallicId)) paint.SetFloat(MetallicId,.31f);
            Textured[key]=paint;
            return paint;
        }

        public static Material Get(string hex) => Get(Hex(hex));

        static int wetLevel;

        public static void SetWetness(float value)
        {
            int level = Mathf.RoundToInt(Mathf.Clamp01(value) * 16);
            if (level == wetLevel) return;
            wetLevel = level;
            foreach (var m in Textured.Values)
                if (m != null && Infos.TryGetValue(m, out var info)) ApplyWetness(m, info.kind, info.color);
        }

        static void ApplyWetness(Material m, SurfaceKind kind, Color color)
        {
            if (kind != SurfaceKind.Asphalt && kind != SurfaceKind.Paving && kind != SurfaceKind.PlazaTiles) return;
            float wet = wetLevel / 16f;
            var tint = Shade(ProcTextures.Tint(kind, color), 1 - .29f * wet);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, tint);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, tint);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, .08f + wet * .65f);
        }

        /// <summary>
        /// Opaque lit material of a surface kind painted around <paramref name="color"/> (shared instance: do not modify).
        /// The texture repeats every <see cref="ProcTextures.TileMeters"/> meters once the object is baked by
        /// <see cref="MeshCombiner"/> (which rewrites the UVs in world meters); on an unbaked unit mesh it shows once per face.
        /// Falls back to the flat color if the texture cannot be created.
        /// </summary>
        public static Material Get(Color color, SurfaceKind kind)
        {
            if (kind == SurfaceKind.Flat || !GraphicsQuality.SurfaceTextures) return Get(color);
            long key = ((long)kind << 32) | (uint)Key(color);
            if (Textured.TryGetValue(key, out var m) && m != null) return m;
            // One texture per kind, shared by every color of that kind: the material color carries the tint. Districts
            // use a few hundred kind/color pairs, so this keeps texture memory flat however many colors are used.
            if (!SharedTextures.TryGetValue(kind, out var texture) || texture == null)
            {
                texture = null;
                try { texture = ProcTextures.CreateShared(kind); }
                catch (System.Exception e) { Debug.LogWarning("[OpwnWorld] Textura procedural indisponível (" + kind + "): " + e.Message); }
                if (texture == null) return Get(color);
                SharedTextures[kind] = texture;
                Textures.Add(texture);
            }
            m = NewLit("Opwn_" + kind + "_" + HexName(color), ProcTextures.Tint(kind, color), texture);
            float gloss=kind==SurfaceKind.Glass?.73f:kind==SurfaceKind.MetalPanel?.38f:
                kind==SurfaceKind.Parquet?.27f:kind==SurfaceKind.Terrazzo?.31f:kind==SurfaceKind.Wood?.17f:kind==SurfaceKind.FloorTiles?.34f:.08f;
            if(m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId,gloss);
            if(m.HasProperty(GlossinessId)) m.SetFloat(GlossinessId,gloss);
            if(kind==SurfaceKind.MetalPanel && m.HasProperty(MetallicId)) m.SetFloat(MetallicId,.22f);
            Textured[key] = m;
            Infos[m] = new Info { color = color, kind = kind };
            if (wetLevel > 0) ApplyWetness(m, kind, color);
            return m;
        }

        /// <summary>Color and surface kind of a material created by this cache (false for any other material).</summary>
        public static bool TryGetInfo(Material material, out Color color, out SurfaceKind kind)
        {
            if (material != null && Infos.TryGetValue(material, out var info))
            {
                color = info.color;
                kind = info.kind;
                return true;
            }
            color = Color.white;
            kind = SurfaceKind.Flat;
            return false;
        }

        /// <summary>Unlit alpha-blended material (uses the always-included "Sprites/Default" shader). Falls back to opaque.</summary>
        public static Material GetTransparent(Color color)
        {
            int key = Key(color);
            if (Transparent.TryGetValue(key, out var m) && m != null) return m;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return Get(new Color(color.r, color.g, color.b, 1f));
            m = new Material(shader) { name = "OpwnT_" + HexName(color), color = color };
            Transparent[key] = m;
            return m;
        }

        /// <summary>Soft dark disc drawn under characters.</summary>
        public static Material BlobShadow
        {
            get
            {
                if (blobShadow != null) return blobShadow;
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) { blobShadow = Get(new Color(0.25f, 0.28f, 0.25f)); return blobShadow; }
                blobShadow = new Material(shader) { name = "OpwnBlobShadow", color = new Color(0f, 0f, 0f, 0.28f), mainTexture = SoftDisc };
                return blobShadow;
            }
        }

        /// <summary>
        /// Soft dark strip for the ground next to walls (a cheap stand-in for ambient occlusion): opaque-ish along
        /// v = 0 of the quad and fading to nothing at v = 1. Null when the unlit shader is missing (then skip the strip).
        /// </summary>
        public static Material ContactShadow
        {
            get
            {
                if (contactShadow != null) return contactShadow;
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) return null;
                contactShadow = new Material(shader) { name = "OpwnContactShadow", color = new Color(0f, 0f, 0f, 0.30f), mainTexture = SoftEdge };
                return contactShadow;
            }
        }

        /// <summary>
        /// New unlit, alpha-blended material for "lights on" overlays; the caller owns it (one per world, its alpha
        /// follows the time of day). Null when the unlit shader is missing: then there simply is no night glow.
        /// </summary>
        public static Material NewGlow(Color color, Texture texture)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var m = new Material(shader) { name = texture != null ? "OpwnGlowSoft" : "OpwnGlow", color = new Color(color.r, color.g, color.b, 0f) };
            if (texture != null) m.mainTexture = texture;
            return m;
        }

        /// <summary>White radial-falloff texture (alpha 1 in the center, 0 at the edge).</summary>
        public static Texture2D SoftDisc
        {
            get
            {
                if (softDisc != null) return softDisc;
                const int size = 32;
                softDisc = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "OpwnSoftDisc", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[size * size];
                float c = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                softDisc.SetPixels32(px);
                softDisc.Apply(false, true);
                return softDisc;
            }
        }

        /// <summary>White texture whose alpha falls smoothly from 1 (v = 0) to 0 (v = 1).</summary>
        static Texture2D SoftEdge
        {
            get
            {
                if (softEdge != null) return softEdge;
                const int w = 4, h = 32;
                softEdge = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "OpwnSoftEdge", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float a = 1f - y / (float)(h - 1);
                    a = a * a * (3f - 2f * a);
                    for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                softEdge.SetPixels32(px);
                softEdge.Apply(false, true);
                return softEdge;
            }
        }

        public static Color Shade(Color c, float factor) => new Color(Mathf.Clamp01(c.r * factor), Mathf.Clamp01(c.g * factor), Mathf.Clamp01(c.b * factor), c.a);

        public static int Count => Lit.Count + Textured.Count + Transparent.Count;

        /// <summary>Number of generated surface textures currently alive.</summary>
        public static int TextureCount => Textures.Count;

        /// <summary>Destroys cached materials and textures (call when tearing everything down; nothing may still use them).</summary>
        public static void Clear()
        {
            foreach (var m in Lit.Values) if (m != null) Object.Destroy(m);
            foreach (var m in Textured.Values) if (m != null) Object.Destroy(m);
            foreach (var m in Transparent.Values) if (m != null) Object.Destroy(m);
            foreach (var t in Textures) if (t != null) Object.Destroy(t);
            Lit.Clear();
            Textured.Clear();
            Transparent.Clear();
            Infos.Clear();
            Textures.Clear();
            SharedTextures.Clear();
            if (blobShadow != null) Object.Destroy(blobShadow);
            if (contactShadow != null) Object.Destroy(contactShadow);
            blobShadow = null;
            contactShadow = null;
            baseMaterial = null;
            baseShader = null;
        }
    }
}
