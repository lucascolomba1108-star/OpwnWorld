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
        public const int MaxRows = 256;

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
            return (ka << 28) ^ (kb << 4) ^ (long)kind;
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
        public static int Tone(Color color)
        {
            Color32 c32 = color;
            long key = Key(c32, c32, 1);
            if (Rows.TryGetValue(key, out int row)) return row;
            row = NewRow(key);
            var dark = new Color(color.r * 0.52f, color.g * 0.49f, color.b * 0.58f, 1f);
            var light = Color.Lerp(color, Color.white, 0.22f);
            for (int x = 0; x < RampWidth; x++)
            {
                float t = x / (float)(RampWidth - 1);
                Color c = t <= 0.75f ? Color.Lerp(dark, color, t / 0.75f) : Color.Lerp(color, light, (t - 0.75f) / 0.25f);
                c.a = 1f;
                pixels[row * RampWidth + x] = c;
            }
            dirty = true;
            return row;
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
