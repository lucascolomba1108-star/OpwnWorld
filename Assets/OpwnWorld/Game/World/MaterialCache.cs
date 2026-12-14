using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Shared materials keyed by color. Everything in the world is flat-colored low poly, so a few dozen
    /// materials cover the whole scene (cheap for the SRP batcher / static batching on mobile).
    /// Works in URP and in the built-in pipeline.
    /// </summary>
    public static class MaterialCache
    {
        static readonly Dictionary<int, Material> Lit = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> Transparent = new Dictionary<int, Material>();
        static Material baseMaterial;
        static Shader baseShader;
        static Material blobShadow;
        static Texture2D softDisc;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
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

        static int Key(Color color)
        {
            Color32 c = color;
            return (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
        }

        static void EnsureBase()
        {
            if (baseMaterial != null || baseShader != null) return;
            baseMaterial = Resources.Load<Material>("Materials/OpwnLit");
            if (baseMaterial != null) return;
            if (GraphicsSettings.currentRenderPipeline != null) baseShader = Shader.Find("Universal Render Pipeline/Lit");
            if (baseShader == null) baseShader = Shader.Find("Standard");
            if (baseShader == null) baseShader = Shader.Find("Diffuse");
            if (baseShader == null) baseShader = Shader.Find("Sprites/Default");
        }

        /// <summary>Opaque lit material for a color (shared instance: do not modify).</summary>
        public static Material Get(Color color)
        {
            int key = Key(color);
            if (Lit.TryGetValue(key, out var m) && m != null) return m;
            EnsureBase();
            m = baseMaterial != null ? new Material(baseMaterial) : new Material(baseShader);
            m.name = "Opwn_" + ColorUtility.ToHtmlStringRGB(color);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, 0.08f);
            if (m.HasProperty(GlossinessId)) m.SetFloat(GlossinessId, 0.08f);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, 0f);
            m.enableInstancing = true;
            Lit[key] = m;
            return m;
        }

        public static Material Get(string hex) => Get(Hex(hex));

        /// <summary>Unlit alpha-blended material (uses the always-included "Sprites/Default" shader). Falls back to opaque.</summary>
        public static Material GetTransparent(Color color)
        {
            int key = Key(color);
            if (Transparent.TryGetValue(key, out var m) && m != null) return m;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return Get(new Color(color.r, color.g, color.b, 1f));
            m = new Material(shader) { name = "OpwnT_" + ColorUtility.ToHtmlStringRGBA(color), color = color };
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

        public static Color Shade(Color c, float factor) => new Color(Mathf.Clamp01(c.r * factor), Mathf.Clamp01(c.g * factor), Mathf.Clamp01(c.b * factor), c.a);

        public static int Count => Lit.Count + Transparent.Count;

        /// <summary>Destroys cached materials (call when tearing the world down, e.g. before rebuilding it).</summary>
        public static void Clear()
        {
            foreach (var m in Lit.Values) if (m != null) Object.Destroy(m);
            foreach (var m in Transparent.Values) if (m != null) Object.Destroy(m);
            Lit.Clear();
            Transparent.Clear();
            if (blobShadow != null) Object.Destroy(blobShadow);
            blobShadow = null;
            baseMaterial = null;
            baseShader = null;
        }
    }
}
