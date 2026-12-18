using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Small tileable surface textures generated in code (no image assets). Each <see cref="SurfaceKind"/> has one
    /// brightness pattern whose mean is exactly 1 plus a slight warm/cool pattern whose mean is 0; a texture is that
    /// pattern multiplied by a base color, so a surface keeps its flat color on average and far away (mip maps),
    /// and only gains detail up close.
    /// </summary>
    public static class ProcTextures
    {
        class Pattern
        {
            public int size;
            public float[] lum;   // multiplier around 1 (mean 1)
            public float[] hue;   // -1 (cooler) .. +1 (warmer), mean 0
        }

        static readonly Dictionary<SurfaceKind, Pattern> Patterns = new Dictionary<SurfaceKind, Pattern>();
        // Tinting only needs the normalization factor once the shared texture is uploaded.
        static readonly Dictionary<SurfaceKind, float> Peaks = new Dictionary<SurfaceKind, float>();
        static byte[] gammaLut;

        /// <summary>World size in meters of one texture repeat; 0 = the texture is stretched once over each face (mesh UVs kept).</summary>
        public static float TileMeters(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Snow: return 5f;
                case SurfaceKind.Grass: return 4f;
                case SurfaceKind.Asphalt: return 4f;
                case SurfaceKind.Paving: return 2f;
                case SurfaceKind.PlazaTiles: return 2f;
                case SurfaceKind.Dirt: return 3f;
                case SurfaceKind.Hide: return .87f;
                case SurfaceKind.Canopy: return 1.25f;
                case SurfaceKind.Loam: return 1.55f;
                case SurfaceKind.Bedding: return 1.9f;
                case SurfaceKind.Concrete: return 2f;
                case SurfaceKind.Stone: return 1f;
                case SurfaceKind.Plaster: return 3f;
                case SurfaceKind.Brick: return 1f;
                case SurfaceKind.Siding: return 1f;
                case SurfaceKind.RoofTile: return 1f;
                case SurfaceKind.Wood: return 1f;
                case SurfaceKind.Weave: return .7f;
                case SurfaceKind.Terrazzo: return 1.2f;
                case SurfaceKind.Parquet:
                case SurfaceKind.Planks: return 2f;
                case SurfaceKind.FloorTiles: return 1f;
                case SurfaceKind.ConcretePanel: return 3f;
                case SurfaceKind.Stucco: return 2f;
                case SurfaceKind.MetalPanel: return 2f;
                case SurfaceKind.RoofGravel: return 2f;
                default: return 0f;
            }
        }

        /// <summary>True when lighting is computed in linear space (the project default). Isolated: engine setting.</summary>
        static bool LinearColorSpace()
        {
            try { return QualitySettings.activeColorSpace == ColorSpace.Linear; }
            catch { return true; }
        }

        static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        static float ToGamma(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;

        /// <summary>Creates the texture of a surface kind tinted with a color (sRGB, mip-mapped, repeating). The caller owns it.</summary>
        public static Texture2D Create(SurfaceKind kind, Color baseColor)
        {
            var p = GetPattern(kind);
            int n = p.size;
            bool linear = LinearColorSpace();
            float r = baseColor.r, g = baseColor.g, b = baseColor.b;
            if (linear) { r = ToLinear(r); g = ToLinear(g); b = ToLinear(b); }
            EnsureGammaLut();
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float l = p.lum[i], h = p.hue[i] * 0.05f;
                px[i] = new Color32(Encode(r * l * (1f + h), linear), Encode(g * l * (1f + h * 0.2f), linear), Encode(b * l * (1f - h), linear), 255);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "Opwn_" + kind,
                wrapMode = TileMeters(kind) > 0f ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = GraphicsQuality.Tier == QualityTier.High ? 8 : 4
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);   // build mip maps and release the CPU copy
            return tex;
        }

        /// <summary>
        /// The texture of a surface kind without any color: the pattern divided by its brightest value (so it fits in
        /// 8 bits). Multiplied by <see cref="Tint"/> on the material it gives exactly the texture <see cref="Create"/>
        /// paints for that color, so every color of a kind shares one texture (sRGB, mip-mapped). The caller owns it.
        /// </summary>
        public static Texture2D CreateShared(SurfaceKind kind)
        {
            var p = GetPattern(kind);
            int n = p.size;
            bool linear = LinearColorSpace();
            EnsureGammaLut();
            float inv = 1f / Peak(kind);
            Patterns.Remove(kind);
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float l = p.lum[i] * inv, h = p.hue[i] * 0.05f;
                px[i] = new Color32(Encode(l * (1f + h), linear), Encode(l * (1f + h * 0.2f), linear), Encode(l * (1f - h), linear), 255);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "Opwn_" + kind,
                wrapMode = TileMeters(kind) > 0f ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = GraphicsQuality.Tier == QualityTier.High ? 8 : 4
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);   // build mip maps and release the CPU copy
            return tex;
        }

        /// <summary>Material color that turns the shared texture of a kind into the one painted around <paramref name="color"/>.</summary>
        public static Color Tint(SurfaceKind kind, Color color)
        {
            float peak = Peak(kind);
            if (!LinearColorSpace()) return new Color(color.r * peak, color.g * peak, color.b * peak, 1f);
            // Lighting happens in linear space: scale the linear color, then express it again as the (gamma) material color.
            return new Color(ToGamma(ToLinear(color.r) * peak), ToGamma(ToLinear(color.g) * peak), ToGamma(ToLinear(color.b) * peak), 1f);
        }

        /// <summary>Brightest channel value of a kind's pattern (warm/cool shift included); 1 or more.</summary>
        static float Peak(SurfaceKind kind)
        {
            if (Peaks.TryGetValue(kind, out float existing)) return existing;
            var p = GetPattern(kind);
            float peak = 1f;
            for (int i = 0; i < p.lum.Length; i++)
            {
                float h = p.hue[i] * 0.05f;
                peak = Mathf.Max(peak, p.lum[i] * Mathf.Max(1f + h, 1f - h));
            }
            Peaks[kind] = peak;
            return peak;
        }

        static void EnsureGammaLut()
        {
            if (gammaLut != null) return;
            gammaLut = new byte[4096];
            for (int i = 0; i < gammaLut.Length; i++) gammaLut[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(ToGamma(i / 4095f) * 255f), 0, 255);
        }

        static byte Encode(float value, bool linear)
        {
            value = Mathf.Clamp01(value);
            return linear ? gammaLut[(int)(value * 4095f + 0.5f)] : (byte)(value * 255f + 0.5f);
        }

        static Pattern GetPattern(SurfaceKind kind)
        {
            if (Patterns.TryGetValue(kind, out var p)) return p;
            int n = kind == SurfaceKind.ConcretePanel || kind == SurfaceKind.Bedding ||
                kind == SurfaceKind.Loam ? 256 : 128;
            p = new Pattern { size = n, lum = new float[n * n], hue = new float[n * n] };
            double sumL = 0, sumH = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float hue;
                    float l = Sample(kind, x, y, n, out hue);
                    p.lum[y * n + x] = l;
                    p.hue[y * n + x] = hue;
                    sumL += l;
                    sumH += hue;
                }
            float meanL = (float)(sumL / (n * n)), meanH = (float)(sumH / (n * n));
            for (int i = 0; i < p.lum.Length; i++)
            {
                p.lum[i] /= meanL;
                p.hue[i] -= meanH;
            }
            Patterns[kind] = p;
            return p;
        }

        // ------------------------------------------------------------------ noise helpers

        /// <summary>Stable hash in [0,1).</summary>
        static float H(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Tileable value noise in [-1,1]: x in [0,px), y in [0,py) wraps around.</summary>
        static float VN(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            x0 = ((x0 % px) + px) % px;
            y0 = ((y0 % py) + py) % py;
            int x1 = (x0 + 1) % px, y1 = (y0 + 1) % py;
            float a = Mathf.Lerp(H(x0, y0, seed), H(x1, y0, seed), fx);
            float b = Mathf.Lerp(H(x0, y1, seed), H(x1, y1, seed), fx);
            return Mathf.Lerp(a, b, fy) * 2f - 1f;
        }

        /// <summary>Soft bump: 0 outside [a,b], 1 in the middle.</summary>
        static float Band(float d, float a, float b)
        {
            float t = (d - a) / (b - a);
            return t <= 0f || t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI);
        }

        // ------------------------------------------------------------------ patterns

        /// <summary>Brightness multiplier (around 1) and warm/cool shift (-1..1) of one pixel. Texture row 0 is v = 0.</summary>
        static float Sample(SurfaceKind kind, int x, int y, int n, out float hue)
        {
            float u = x / (float)n, v = y / (float)n;
            float l = 1f;
            hue = 0f;
            switch (kind)
            {
                case SurfaceKind.Snow:
                {
                    // Wind-shaped drifts, with fine blue-tinted shadows in the troughs.
                    float wind = VN(u*3,v*3,3,3,338);
                    float drift = VN(u*2,v*8+wind,2,8,339);
                    l += .036f*wind + .045f*drift + .03f*(H(x,y,340)-.5f);
                    hue = drift*.38f;
                    break;
                }
                case SurfaceKind.Grass:
                {
                    // Soft mottling plus scattered dark/light blades.
                    l += 0.07f * VN(u * 4f, v * 4f, 4, 4, 1) + 0.05f * VN(u * 16f, v * 16f, 16, 16, 2);
                    float s = H(x, y, 3);
                    if (s < 0.10f) l -= 0.10f; else if (s > 0.90f) l += 0.09f;
                    if (H(x, y / 3, 4) > 0.86f) l += 0.05f;
                    float turf = VN(u * 3f, v * 3f, 3, 3, 333);
                    l += .105f * turf;
                    hue = .85f * VN(u * 6f, v * 6f, 6, 6, 5) - .8f * turf;
                    break;
                }
                case SurfaceKind.Asphalt:
                {
                    // Worn patches, aggregate grain, a few bright stones and dark pits.
                    l += 0.06f * VN(u * 4f, v * 4f, 4, 4, 11) + 0.04f * VN(u * 13f, v * 13f, 13, 13, 12) + (H(x, y, 13) - 0.5f) * 0.14f;
                    if (H(x, y, 14) > 0.984f) l += 0.22f;
                    if (H(x, y, 15) < 0.010f) l -= 0.18f;
                    // Periodic noise contours fragment into hairline fissures.
                    float patch=VN(u*5,v*5,5,5,117);
                    float crack=Mathf.Abs(VN(u*3,v*3,3,3,141)+.14f*VN(u*18,v*18,18,18,142));
                    l-=.26f*Mathf.Clamp01((.055f-crack)*22)*Mathf.Clamp01(patch*3);
                    l+=.075f*patch;
                    break;
                }
                case SurfaceKind.Paving:
                {
                    // Concrete slabs of 0.5 m with recessed joints.
                    int cx = x / 32, cy = y / 32, lx = x % 32, ly = y % 32;
                    // A darker recessed joint and small chips along its lip, at the same texel density.
                    float wear = H(x, y, 27);
                    if (lx < 2 || ly < 2) { l = 0.65f + wear * 0.13f; break; }
                    if ((lx == 2 || ly == 2) && wear < 0.14f) l -= 0.18f;
                    l += 0.045f * VN(u * 8f, v * 8f, 8, 8, 26);
                    l += (H(cx, cy, 21) - 0.5f) * 0.10f + (H(x, y, 22) - 0.5f) * 0.05f;
                    if (lx == 2 || ly == 2) l += 0.05f;
                    if (lx == 31 || ly == 31) l -= 0.04f;
                    hue = (H(cx, cy, 23) - 0.5f) * 0.8f;
                    break;
                }
                case SurfaceKind.PlazaTiles:
                {
                    // Basket weave: 0.5 m cells holding two 0.25 x 0.5 m pavers, alternately laid across and along.
                    int cx = x / 32, cy = y / 32, lx = x % 32, ly = y % 32;
                    bool across = ((cx + cy) & 1) == 0;
                    int bi = across ? ly / 16 : lx / 16;
                    int bx = across ? lx : lx % 16, by = across ? ly % 16 : ly;
                    if (bx == 0 || by == 0) { l = 0.80f; break; }
                    l += (H(cx * 2 + bi, cy * 3 + (across ? 0 : 7), 31) - 0.5f) * 0.14f + (H(x, y, 32) - 0.5f) * 0.04f;
                    if (bx == 1 || by == 1) l += 0.04f;
                    hue = (H(cx, cy * 5 + bi, 33) - 0.5f) * 1.2f;
                    break;
                }
                case SurfaceKind.Hide:
                {
                    float tone=VN(u*6,v*6,6,6,241);
                    l+=.066f*tone+.034f*VN(u*17,v*17,17,17,242)+.054f*(H(x,y,243)-.5f);
                    hue=.67f*tone;
                    break;
                }
                case SurfaceKind.Canopy:
                {
                    float light=VN(u*6,v*6,6,6,252);
                    float leaves=VN(u*19,v*24,19,24,253);
                    l+=.24f*light+.23f*leaves+.12f*VN(u*33,v*33,33,33,254);
                    if(leaves<-.4f) l-=.12f;
                    hue=light;
                    break;
                }
                case SurfaceKind.Loam:
                case SurfaceKind.Bedding:
                {
                    // Soil mottling at three scales, with a light edge and a dark crevice on clumps.
                    float clods=VN(u*37,v*37,37,37,501);
                    float patch=VN(u*5,v*5,5,5,502);
                    float grain=H(x,y,503)-.5f;
                    l+=.35f*patch+.21f*VN(u*13,v*13,13,13,504)+.31f*clods+.22f*grain;
                    l+=.32f*(clods-VN(u*37+.34f,v*37+.34f,37,37,501));
                    hue=patch+clods;
                    if(kind==SurfaceKind.Bedding)
                    {
                        // Short straws in two directions. Integer shears keep opposite tile edges aligned.
                        for(int k=-1;k<=1;k+=2)
                        {
                            float a=u+k*v,b=v-k*u;
                            float f=VN(a*12,b*92,12,92,507+k);
                            if(f>.30f) { l+=.31f; hue+=.68f; }
                            else if(f>.24f) l-=.17f;
                        }
                    }
                    break;
                }
                case SurfaceKind.Dirt:
                {
                    l += 0.09f * VN(u * 4f, v * 4f, 4, 4, 41) + 0.06f * VN(u * 11f, v * 11f, 11, 11, 42) + (H(x, y, 43) - 0.5f) * 0.05f;
                    float s = H(x, y, 44);
                    if (s < 0.03f) l -= 0.16f; else if (s > 0.975f) l += 0.12f;
                    hue = 0.5f * VN(u * 5f, v * 5f, 5, 5, 45);
                    break;
                }
                case SurfaceKind.Concrete:
                {
                    l += 0.05f * VN(u * 5f, v * 5f, 5, 5, 51) + 0.03f * VN(u * 17f, v * 17f, 17, 17, 52) + (H(x, y, 53) - 0.5f) * 0.06f;
                    if (H(x, y, 54) < 0.02f) l -= 0.12f;
                    break;
                }
                case SurfaceKind.Stone:
                {
                    // Coursed stone blocks: 0.25 m courses, 0.5 m blocks, shifted from course to course.
                    int row = y / 32, ly = y % 32;
                    int xo = (x + (row & 1) * 32 + row * 11) % n;
                    int bx = xo % 64, block = xo / 64;
                    if (ly < 2 || bx < 2) { l = 0.76f; break; }
                    l += (H(block, row, 61) - 0.5f) * 0.16f + (H(x, y, 62) - 0.5f) * 0.07f + 0.03f * VN(u * 8f, v * 8f, 8, 8, 63);
                    if (ly == 2) l += 0.05f;
                    hue = (H(block, row, 64) - 0.5f) * 0.8f;
                    break;
                }
                case SurfaceKind.Plaster:
                {
                    // Trowelled render: broad soft clouds, fine grain, faint horizontal strokes, rain streaks running
                    // down the wall and a few hairline cracks and chipped specks.
                    l += 0.07f * VN(u * 4f, v * 4f, 4, 4, 71) + 0.045f * VN(u * 12f, v * 12f, 12, 12, 72) + (H(x, y, 73) - 0.5f) * 0.045f
                        + 0.025f * VN(u * 2f, v * 24f, 2, 24, 74);
                    float damp = VN(u * 7f, v * 5f, 7, 5, 91);
                    l -= Mathf.Max(0f, damp - 0.12f) * (0.28f + H(x, y, 92) * 0.12f);
                    float streak = VN(u * 24f, v * 2f, 24, 2, 76);
                    if (streak > 0.25f) l -= 0.05f * (streak - 0.25f) * 4f * (0.4f + 0.6f * v);
                    float crack = VN(u * 3f + 0.35f * VN(u * 9f, v * 9f, 9, 9, 77), v * 3f, 3, 3, 78);
                    if (Mathf.Abs(crack) < 0.012f) l -= 0.10f;
                    float chip = H(x / 2, y / 2, 79);
                    if (chip > 0.992f) l += 0.08f; else if (chip < 0.006f) l -= 0.09f;
                    hue = 0.45f * VN(u * 3f, v * 3f, 3, 3, 75);
                    break;
                }
                case SurfaceKind.Brick:
                {
                    // Running bond: 0.125 m courses, 0.25 m bricks, lighter mortar.
                    int row = y / 16, ly = y % 16;
                    int xo = (x + (row & 1) * 16) % n;
                    int bx = xo % 32, bi = xo / 32;
                    if (ly < 2 || bx < 2) { l = 1.04f + H(x, y, 87) * 0.14f; break; }
                    l += (H(bi, row, 81) - 0.5f) * 0.22f + (H(x, y, 82) - 0.5f) * 0.06f + 0.04f * VN(u * 3f, v * 3f, 3, 3, 84);
                    float burnt = H(bi, row, 85);
                    if (burnt < 0.07f) l -= 0.14f; else if (burnt > 0.95f) l += 0.08f;   // overfired and pale bricks
                    // Recessed mortar, chipped corners and a sunlit lip on the opposite edge.
                    if (bx == 2) l -= 0.10f;
                    if (bx == 31) l += 0.055f;
                    if ((ly < 4 || ly > 13) && (bx < 5 || bx > 28) && H(x, y, 89) > 0.68f) l -= 0.16f;
                    if (ly == 2) l -= 0.06f;        // shaded underside of the brick (v grows upwards)
                    if (ly == 15) l += 0.04f;
                    hue = (H(bi, row, 83) - 0.5f) * 1.2f;
                    break;
                }
                case SurfaceKind.Siding:
                {
                    // Horizontal lap boards of 0.25 m: a shadow under each lap, a lit lower lip, grain along the board.
                    int board = y / 32, ly = y % 32;
                    l += (H(board, 0, 91) - 0.5f) * 0.06f + 0.03f * VN(u * 3f, v * 64f, 3, 64, 92) + (ly / 31f - 0.5f) * 0.05f;
                    if (ly >= 29) l -= 0.18f;
                    if (ly <= 1) l += 0.07f;
                    hue = (H(board, 5, 93) - 0.5f) * 0.4f;
                    break;
                }
                case SurfaceKind.RoofTile:
                {
                    // Barrel tiles in 0.25 m columns and 0.25 m courses (symmetric, so both slopes read the same).
                    int col = x / 32, row = y / 32, lx = x % 32, ly = y % 32;
                    l += 0.16f * Mathf.Sin(Mathf.PI * (lx + 0.5f) / 32f) - 0.10f;
                    if (lx < 2) l -= 0.12f;
                    if (ly < 3) l -= 0.29f;
                    else if (ly < 7) l -= (7 - ly) * 0.035f;
                    if (ly == 31) l += 0.08f;
                    l += 0.05f * Mathf.Sin(Mathf.PI * ly / 32f) + (H(col, row, 101) - 0.5f) * 0.14f + (H(x, y, 102) - 0.5f) * 0.03f;
                    hue = (H(col, row, 103) - 0.5f) * 1.4f;
                    break;
                }
                case SurfaceKind.Wood:
                {
                    // Grain running along u.
                    l += 0.09f * VN(u * 2f, v * 20f, 2, 20, 111) + 0.05f * VN(u * 4f, v * 56f, 4, 56, 112);
                    if (VN(u, v * 36f, 1, 36, 113) > 0.45f) l -= 0.07f;
                    hue = 0.4f * VN(u * 2f, v * 8f, 2, 8, 114);
                    break;
                }
                case SurfaceKind.Parquet:
                {
                    // Four slats per block, laid in alternating directions.
                    int block = n/4, bx = x/block, by = y/block;
                    bool turned = (bx+by)%2 != 0;
                    int along = (turned ? y : x)%block, across = (turned ? x : y)%block;
                    int key = 16*by + 4*bx + across/(block/4);
                    l += (H(key,0,321)-.5f)*.24f + (H(across,key,322)-.5f)*.095f;
                    hue = H(key,0,323)-.5f;
                    if (along==0 || across%(block/4)==0) l *= .77f;
                    else if (across%(block/4)==1) l += .04f;
                    break;
                }
                case SurfaceKind.Terrazzo:
                {
                    // Polished cement with irregular stone fragments.
                    int a=x/4, b=y/4;
                    float dx=x%4-1.5f, dy=y%4-1.5f;
                    if (dx*dx+dy*dy < H(a,b,325)*3.5f && H(x,y,326)>.14f)
                    {
                        l += (H(a,b,327)-.56f)*.53f;
                        hue = H(a,b,328)-.5f;
                    }
                    else l += (H(x,y,329)-.5f)*.06f;
                    break;
                }
                case SurfaceKind.Weave:
                    l += ((x/2+y/2)%2==0 ? .055f : -.055f)
                         + .08f*(H(x,0,330)+H(y,0,331)-1f);
                    break;
                case SurfaceKind.Planks:
                {
                    // Floor boards of 0.25 m along u, 1 m long, with staggered end joints.
                    int row = y / 16, ly = y % 16;
                    int xo = (x + (int)(H(row, 0, 121) * 64f)) % n;
                    int seg = xo / 64, lx = xo % 64;
                    if (ly == 0 || lx == 0) { l = 0.78f; break; }
                    l += (H(row, seg, 122) - 0.5f) * 0.16f + 0.05f * VN(u * 4f, v * 64f, 4, 64, 123);
                    // Grain bends around the occasional knot. Fade it at board ends.
                    float dx = (lx - 16f - H(row, seg, 332) * 32f) * .32f;
                    float dy = ly - 8f;
                    float r = Mathf.Sqrt(dx*dx+dy*dy);
                    float knot = Mathf.Clamp01(1f-r*.21f);
                    l += .052f*Mathf.Sin(ly*2.45f + VN(4*u,16*v,4,16,334)*2.5f + knot*6f);
                    if (H(row,seg,335) > .72f) l -= knot*(.18f+.11f*Mathf.Cos(5*r));
                    if (ly == 1) l += 0.065f;
                    hue = (H(row, seg, 124) - 0.5f) * 0.9f;
                    break;
                }
                case SurfaceKind.FloorTiles:
                {
                    // 0.5 m tiles in a soft checker with grout lines.
                    int cx = x / 64, cy = y / 64, lx = x % 64, ly = y % 64;
                    if (lx < 2 || ly < 2) { l = 0.80f; break; }
                    bool even = ((cx + cy) & 1) == 0;
                    l += (even ? 0.035f : -0.035f) + (H(x, y, 131) - 0.5f) * 0.025f + 0.03f * ((lx + ly) / 126f - 0.5f);
                    float vein = Mathf.Abs(VN(u*3,v*3,3,3,336) + .18f*VN(u*15,v*15,15,15,337));
                    l -= .085f*Mathf.Clamp01(1f-9f*vein);
                    if (lx == 2 || ly == 2) l += 0.06f;
                    if (lx == 63 || ly == 63) l -= .045f;
                    hue = even ? 0.25f : -0.25f;
                    break;
                }
                case SurfaceKind.ConcretePanel:
                {
                    // Precast facade panels (256 px over 3 m): two panels per repeat, each one storey high, with recessed
                    // joints, four formwork tie holes, a lighter chamfer at the top and dirt washing down from the joint.
                    int pw = 128, lx = x % pw, col = x / pw;
                    float fy = y / (float)n;                      // 0 = bottom of the storey
                    if (lx < 3 || y < 3) { l = 0.70f; break; }
                    if (lx == 3 || y == 3) { l = 1.10f; break; }
                    l += (H(col, 0, 141) - 0.5f) * 0.07f + 0.045f * VN(u * 6f, v * 6f, 6, 6, 142) + 0.03f * VN(u * 20f, v * 20f, 20, 20, 143)
                        + (H(x, y, 144) - 0.5f) * 0.04f;
                    // Rain marks: darker streaks that start at the top joint and fade on the way down.
                    float st = VN(u * 32f, v * 1f, 32, 1, 145);
                    if (st > 0.1f) l -= 0.09f * (st - 0.1f) * fy * fy * 2.2f;
                    l -= 0.05f * Mathf.Clamp01(1f - fy * 6f);    // splash band just above the joint below
                    // Tie holes at the quarter points.
                    int hx = Mathf.Abs(lx - 32) < Mathf.Abs(lx - 96) ? 32 : 96, hy = Mathf.Abs(y - 64) < Mathf.Abs(y - 192) ? 64 : 192;
                    int dx = lx - hx, dy = y - hy, d2 = dx * dx + dy * dy;
                    if (d2 <= 9) l -= 0.22f; else if (d2 <= 16) l += 0.05f;
                    hue = (H(col, 3, 146) - 0.5f) * 0.5f + 0.3f * VN(u * 4f, v * 4f, 4, 4, 147);
                    break;
                }
                case SurfaceKind.Stucco:
                {
                    // Rough sprayed render: dense small bumps lit from above, over soft clouds.
                    float bump = VN(u * 40f, v * 40f, 40, 40, 151), above = VN(u * 40f, v * 40f + 0.35f, 40, 40, 151);
                    l += 0.16f * (bump - above) + 0.06f * VN(u * 5f, v * 5f, 5, 5, 152) + (H(x, y, 153) - 0.5f) * 0.05f;
                    float sx = VN(u * 16f, v * 2f, 16, 2, 154);
                    if (sx > 0.3f) l -= 0.05f * (sx - 0.3f) * 3f;
                    hue = 0.4f * VN(u * 4f, v * 4f, 4, 4, 155);
                    break;
                }
                case SurfaceKind.MetalPanel:
                {
                    // Ribbed metal cladding: 0.25 m vertical ribs with a lit edge and a shadow line, horizontal seams every metre.
                    int lx = x % 16, ly = y % 64;
                    l += 0.10f * Mathf.Cos(2f * Mathf.PI * (lx + 0.5f) / 16f) + 0.03f * VN(u * 2f, v * 12f, 2, 12, 161) + (H(x, y, 162) - 0.5f) * 0.02f;
                    if (lx == 0) l -= 0.16f; else if (lx == 1) l += 0.10f;
                    if (ly < 2) l -= 0.14f; else if (ly == 2) l += 0.07f;
                    if (ly >= 2 && ly <= 4 && (x % 32) >= 14 && (x % 32) <= 16) l -= 0.18f;   // rivets under each seam
                    hue = -0.3f + 0.2f * VN(u * 3f, v * 3f, 3, 3, 163);
                    break;
                }
                case SurfaceKind.RoofGravel:
                {
                    // Flat roof membrane: tar sheets one metre wide with lapped seams, covered in loose light and dark gravel.
                    int ly = y % 64;
                    l += 0.08f * VN(u * 5f, v * 5f, 5, 5, 171) + 0.05f * VN(u * 18f, v * 18f, 18, 18, 172);
                    float g = H(x, y, 173);
                    if (g > 0.80f) l += 0.16f; else if (g < 0.16f) l -= 0.14f;
                    if (H(x / 2, y / 2, 174) > 0.975f) l += 0.14f;
                    if (ly < 2) l -= 0.20f; else if (ly < 4) l += 0.06f;
                    float puddle = VN(u * 3f, v * 3f, 3, 3, 175);
                    if (puddle > 0.55f) l -= 0.10f;
                    hue = 0.5f * VN(u * 6f, v * 6f, 6, 6, 176);
                    break;
                }
                case SurfaceKind.Glass:
                {
                    // Sky gradient (lighter and cooler towards the top) with two diagonal reflections and a shaded rim.
                    float uu = (x + 0.5f) / n, vv = (y + 0.5f) / n;
                    float sky = vv + 0.045f * VN(uu * 4f, vv * 2f, 4, 2, 177);
                    l = 0.72f + 0.51f * sky;
                    // Soft reflected horizon with a cool sky and a shaded street below it.
                    l -= 0.09f * Mathf.Clamp01((0.48f - sky) * 9f);
                    float d = uu + vv * 0.8f;
                    float skyline=.26f+.18f*H((int)(uu*9),0,178);
                    l-=.12f*Mathf.Clamp01((skyline-vv)*34);
                    l+=.14f*Band(d,.78f,.98f)+.082f*Band(d,1.08f,1.14f);
                    l-=.10f*Mathf.Clamp01((vv-.87f)*8);
                    if (uu < 0.06f || uu > 0.94f || vv < 0.06f || vv > 0.94f) l -= 0.10f;
                    hue = -0.8f * (vv - 0.5f);
                    break;
                }
            }
            return l;
        }

        /// <summary>Drops the cached patterns (they are rebuilt on demand).</summary>
        public static void ClearPatterns() { Patterns.Clear(); Peaks.Clear(); }
    }
}
