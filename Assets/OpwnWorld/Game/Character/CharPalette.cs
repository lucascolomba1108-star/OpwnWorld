using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// One tiny generated texture colours every character. Each row is a colour ramp (dark on the left, light on the
    /// right); a vertex picks a row with its v coordinate and a shade with u. This keeps all characters on a single
    /// shared material while still allowing soft baked shading, blush and iris gradients (stock URP/Lit ignores
    /// vertex colours, so the palette goes through _BaseMap).
    /// </summary>
    public static class CharPalette
    {
        public const int RampWidth = 16;
        public const int MaxRows = 4096;
        /// <summary>Rows of one pattern band (see <see cref="Band"/>).</summary>
        public const int BandRows = 32;

        static Texture2D texture;
        static Color32[] pixels;
        static readonly Dictionary<long, int> Rows = new Dictionary<long, int>();
        static int rowCount;
        static bool dirty;
        static Material material;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        public static int RowCount => rowCount;

        /// <summary>v coordinate of the centre of a row.</summary>
        public static float RowV(int row) => (Mathf.Clamp(row, 0, MaxRows - 1) + 0.5f) / MaxRows;

        /// <summary>u coordinate for a shade in [0,1] (0.75 is the authored colour of a <see cref="Tone"/> row).</summary>
        public static float ShadeU(float shade) => (0.5f + Mathf.Clamp01(shade) * (RampWidth - 1)) / RampWidth;

        static long Key(Color32 a, Color32 b, int kind)
        {
            long ka = (a.r << 16) | (a.g << 8) | a.b, kb = (b.r << 16) | (b.g << 8) | b.b;
            return (ka << 32) | (kb << 8) | (byte)kind;
        }

        static void Ensure()
        {
            if (pixels == null)
            {
                pixels = new Color32[RampWidth * MaxRows];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                dirty = true;
            }
        }

        static int NewRow(long key)
        {
            Ensure();
            if (rowCount >= MaxRows) return MaxRows - 1;   // palette exhausted: reuse the last row rather than fail
            Rows[key] = rowCount;
            return rowCount++;
        }

        /// <summary>
        /// Shading ramp for a surface colour: a cooler, darker tone at shade 0, the colour itself at 0.75 and a
        /// slightly lifted highlight at 1.
        /// </summary>
        public static int Tone(Color color, bool skin = false)
        {
            Color32 c32 = color;
            long key = Key(c32, c32, skin ? 3 : 1);
            if (Rows.TryGetValue(key, out int row)) return row;
            row = NewRow(key);
            FillTone(row, color, skin);
            dirty = true;
            return row;
        }

        static void FillTone(int row, Color color, bool skin = false)
        {
            var dark = new Color(color.r * 0.52f, color.g * 0.49f, color.b * 0.58f, 1f);
            var light = Color.Lerp(color, Color.white, 0.22f);
            for (int x = 0; x < RampWidth; x++)
            {
                float t = x / (float)(RampWidth - 1);
                Color c = t <= 0.75f ? Color.Lerp(dark, color, t / 0.75f) : Color.Lerp(color, light, (t - 0.75f) / 0.25f);
                if (skin)
                {
                    // Warmer half-tones around the nose, ears and jaw, with a softer specular highlight.
                    float warmth = 1f - Mathf.Abs(t * 2f - 1f);
                    c.r *= 1f + .055f * warmth;
                    c.b *= 1f - .085f * warmth;
                    if (t > .75f) c = Color.Lerp(color, light, (t - .75f) * 2.8f);
                }
                c.a = 1f;
                pixels[row * RampWidth + x] = c;
            }
        }

        static float Jitter(int i, int seed)
        {
            uint h = (uint)(i * 374761393 + seed * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f - 0.5f;
        }

        static Color Scale(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);

        /// <summary>
        /// A fabric pattern: <see cref="BandRows"/> consecutive tone rows whose colour changes from row to row. A mesh
        /// maps the band along its height (see MeshBuilder.SetBand), which gives knit ribbing, stripes, colour blocks,
        /// dye gradients, faded denim or lighter hair tips while everything stays on the single palette material.
        /// Patterns: 1 knit, 2 thin stripes, 3 wide stripes, 4 ombre, 5 denim, 6 colour block, 7 hair, 8 fine weave,
        /// 9 check lines, 10 double stripe. Returns the first row, or -1 when the palette is full or the pattern is 0.
        /// </summary>
        public static int Band(Color color, int pattern, Color second)
        {
            if (pattern <= 0) return -1;
            // Ignore the secondary dye for patterns that do not sample it.
            if (pattern == 1 || pattern == 5 || pattern == 7 || pattern == 8 || pattern == 9) second = color;
            Color32 a = color, b = second;
            long key = Key(a, b, 100 + pattern);
            if (Rows.TryGetValue(key, out int first)) return first;
            Ensure();
            // Leave space for new skin and eye shades even after a long wardrobe session.
            if (rowCount + BandRows > MaxRows - 256) return -1;
            first = rowCount;
            Rows[key] = first;
            rowCount += BandRows;
            for (int i = 0; i < BandRows; i++)
            {
                float t = i / (float)(BandRows - 1);   // 0 = bottom of the garment
                Color c = color;
                switch (pattern)
                {
                    case 1: c = Scale(color, (i < 2 ? 0.88f : 1f) * (1f + Jitter(i, 1) * 0.03f + ((i & 1) == 0 ? 0.012f : -0.012f))); break;
                    case 2: c = (i / 2) % 2 == 0 ? Scale(color, 1f + Jitter(i, 2) * 0.05f) : second; break;
                    case 3: c = (i / 5) % 2 == 0 ? Scale(color, 1f + Jitter(i, 3) * 0.05f) : second; break;
                    case 4: c = Scale(Color.Lerp(second, color, Mathf.SmoothStep(0f, 1f, t)), 1f + Jitter(i, 4) * 0.05f); break;
                    case 5:
                    {
                        float wear = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.25f) / 0.6f));
                        // Washed thighs and knees, darker hem and waistband, only a faint weave between rows.
                        float edge = i < 2 || i > BandRows - 3 ? 0.84f : 1f;
                        c = Scale(Color.Lerp(color, Color.white, 0.30f * wear * wear), edge * (1f + Jitter(i, 5) * 0.045f));
                        break;
                    }
                    case 6: c = i >= 21 ? second : i == 20 ? Color.Lerp(second, Color.white, 0.8f) : Scale(color, 1f + Jitter(i, 6) * 0.06f); break;
                    case 10: c = i == 10 || i == 13 || i == 14 ? second : Scale(color, 1f + Jitter(i, 10) * 0.06f); break;
                    case 7: c = Scale(color, 0.22f * Mathf.Max(0f, 1f - Mathf.Abs(t - 0.38f) * 7f) + Mathf.Lerp(1.24f, 0.78f, Mathf.SmoothStep(0f, 1f, t)) + Jitter(i, 7) * 0.07f); break;
                    case 8: c = Scale(color, 1f + Jitter(i, 8) * 0.022f + 0.05f * (t - 0.5f)); break;
                    case 9: c = i % 8 == 0 ? second : i % 8 == 1 ? Scale(color, 0.84f) : Scale(color, 1f + Jitter(i, 9) * 0.05f); break;
                }
                c.a = 1f;
                FillTone(first + i, c);
            }
            dirty = true;
            return first;
        }

        /// <summary>Linear ramp between two colours (shade 0 = <paramref name="from"/>, 1 = <paramref name="to"/>).</summary>
        public static int Blend(Color from, Color to)
        {
            Color32 a = from, b = to;
            long key = Key(a, b, 2);
            if (Rows.TryGetValue(key, out int row)) return row;
            row = NewRow(key);
            for (int x = 0; x < RampWidth; x++)
            {
                Color c = Color.Lerp(from, to, x / (float)(RampWidth - 1));
                c.a = 1f;
                pixels[row * RampWidth + x] = c;
            }
            dirty = true;
            return row;
        }

        /// <summary>The palette texture (uploads pending rows).</summary>
        public static Texture2D Texture
        {
            get
            {
                Ensure();
                if (texture == null)
                {
                    texture = new Texture2D(RampWidth, MaxRows, TextureFormat.RGBA32, false)
                    {
                        name = "OpwnCharacterPalette",
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    dirty = true;
                }
                if (dirty)
                {
                    texture.SetPixels32(pixels);
                    texture.Apply(false, false);
                    dirty = false;
                }
                return texture;
            }
        }

        /// <summary>Uploads rows registered since the last call. Call after building meshes.</summary>
        public static void Flush()
        {
            if (dirty || texture == null) { var unused = Texture; }
        }

        /// <summary>The single material shared by every character part.</summary>
        public static Material Material
        {
            get
            {
                if (material != null) { Flush(); return material; }
                // Clone the project's lit material so characters follow the same pipeline setup as the world.
                material = new Material(MaterialCache.Get(Color.white)) { name = "OpwnCharacter" };
                var tex = Texture;
                material.mainTexture = tex;
                if (material.HasProperty(BaseMapId)) material.SetTexture(BaseMapId, tex);
                if (material.HasProperty(MainTexId)) material.SetTexture(MainTexId, tex);
                return material;
            }
        }
    }

    /// <summary>64-bit key identifying a generated mesh by the parameters that shape and colour it.</summary>
    public struct MeshKey
    {
        ulong h;

        public static MeshKey Begin(int part)
        {
            var k = new MeshKey { h = 14695981039346656037UL };
            return k.Add(part);
        }

        public MeshKey Add(int value)
        {
            unchecked
            {
                uint v = (uint)value;
                for (int i = 0; i < 4; i++)
                {
                    h ^= (v >> (i * 8)) & 0xFF;
                    h *= 1099511628211UL;
                }
            }
            return this;
        }

        public MeshKey Add(bool value) => Add(value ? 1 : 0);
        public MeshKey Add(float value) => Add(Mathf.RoundToInt(value * 10000f));
        public long Value => unchecked((long)h);
    }

    /// <summary>
    /// Reference-counted store of generated meshes. Characters with the same shape parameters share the same Mesh
    /// objects; a mesh is destroyed when its last user releases it.
    /// </summary>
    public static class CharMeshCache
    {
        class Entry
        {
            public Mesh mesh;
            public int refs;
        }

        static readonly Dictionary<long, Entry> Map = new Dictionary<long, Entry>();

        public static int Count => Map.Count;

        /// <summary>Returns the cached mesh and takes a reference, or null when it has to be built.</summary>
        public static Mesh Acquire(long key)
        {
            if (Map.TryGetValue(key, out var e))
            {
                if (e.mesh != null) { e.refs++; return e.mesh; }
                Map.Remove(key);
            }
            return null;
        }

        /// <summary>Registers a freshly built mesh with one reference.</summary>
        public static Mesh Store(long key, Mesh mesh)
        {
            Map[key] = new Entry { mesh = mesh, refs = 1 };
            return mesh;
        }

        public static void Release(long key)
        {
            if (!Map.TryGetValue(key, out var e)) return;
            if (--e.refs > 0) return;
            Map.Remove(key);
            if (e.mesh != null) Object.Destroy(e.mesh);
        }
    }
}
