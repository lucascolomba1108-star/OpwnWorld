using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// A tiny palette texture: every flat color used by baked geometry gets a 4x4 pixel cell, and all those surfaces
    /// share ONE lit material (the UVs of a face all point at the center of its cell, so there is no filtering,
    /// no mip-mapping and no bleeding involved). This is what lets a chunk of the district draw in one call per
    /// surface texture instead of one per color.
    /// </summary>
    public sealed class ColorAtlas
    {
        const int Size = 128, Cell = 4, PerRow = Size / Cell, Capacity = PerRow * PerRow;

        readonly Dictionary<int, int> cells = new Dictionary<int, int>();
        Color32[] pixels;
        Texture2D texture;
        Material material;
        bool dirty;

        public int Count => cells.Count;

        /// <summary>The shared material (created on first use). Call <see cref="Apply"/> after adding colors.</summary>
        public Material Material
        {
            get
            {
                Ensure();
                return material;
            }
        }

        void Ensure()
        {
            if (texture != null) return;
            pixels = new Color32[Size * Size];
            var grey = new Color32(128, 128, 128, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = grey;
            texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "OpwnColorAtlas", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, anisoLevel = 0 };
            material = MaterialCache.NewLit("OpwnColorAtlas", Color.white, texture);
            dirty = true;
        }

        /// <summary>UV of the cell holding this color (alpha is ignored), adding the color when it is new.</summary>
        public Vector2 Uv(Color color)
        {
            Ensure();
            Color32 c = color;
            c.a = 255;
            int key = (c.r << 16) | (c.g << 8) | c.b;
            if (!cells.TryGetValue(key, out int index))
            {
                if (cells.Count < Capacity)
                {
                    index = cells.Count;
                    int px = (index % PerRow) * Cell, py = (index / PerRow) * Cell;
                    for (int y = 0; y < Cell; y++)
                        for (int x = 0; x < Cell; x++)
                            pixels[(py + y) * Size + px + x] = c;
                    dirty = true;
                }
                else index = Nearest(c);   // atlas full: reuse the closest color instead of failing
                cells[key] = index;
            }
            return new Vector2(((index % PerRow) + 0.5f) * Cell / Size, ((index / PerRow) + 0.5f) * Cell / Size);
        }

        int Nearest(Color32 c)
        {
            int best = 0, bestDist = int.MaxValue;
            for (int i = 0; i < Capacity; i++)
            {
                var p = pixels[(i / PerRow) * Cell * Size + (i % PerRow) * Cell];
                int dr = p.r - c.r, dg = p.g - c.g, db = p.b - c.b;
                int d = dr * dr + dg * dg + db * db;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        /// <summary>Uploads newly added colors to the GPU (cheap: 64 KB).</summary>
        public void Apply()
        {
            if (!dirty || texture == null) return;
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            dirty = false;
        }

        public void Destroy()
        {
            if (material != null) Object.Destroy(material);
            if (texture != null) Object.Destroy(texture);
            material = null;
            texture = null;
            cells.Clear();
        }
    }
}
