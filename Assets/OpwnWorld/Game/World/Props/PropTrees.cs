using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Trees for a Brazilian street: broad shade tree, ipê in bloom, palm, mango with fruit, flowering ornamental,
    /// araucaria pine and flamboyant. Palette slots: 0 bark, 1 leaves, 2 sunlit leaves, 3 shaded leaves, 4/5 flowers or fruit.
    /// Canopies sit in a moving group (pivot at the top of the trunk) so they can sway.
    /// </summary>
    public static partial class PropBuilder
    {
        public static readonly string[] TreeSpecies = { "tree_shade", "tree_ipe", "tree_mango", "tree_palm", "tree_ornamental", "tree_pine", "tree_flamboyant" };
        static readonly float[] TreeWeights = { 0.25f, 0.22f, 0.13f, 0.12f, 0.12f, 0.07f, 0.09f };

        /// <summary>Species used for a plain "tree" at this position: neighbours tend to match (planted in groups), with some strays.</summary>
        public static string TreeSpeciesAt(float x, float z)
        {
            float h = H(x, z, 31) < 0.5f ? H(Mathf.Floor(x / 10f), Mathf.Floor(z / 10f), 32) : H(x, z, 33);
            float acc = 0f;
            for (int i = 0; i < TreeSpecies.Length; i++)
            {
                acc += TreeWeights[i];
                if (h < acc) return TreeSpecies[i];
            }
            return TreeSpecies[0];
        }

        static readonly Color[][] ShadeLeaves =
        {
            new[] { Hex("#538759"), Hex("#89B865"), Hex("#2F6044") },
            new[] { Hex("#759348"), Hex("#AEC468"), Hex("#426438") },
            new[] { Hex("#32785B"), Hex("#69A571"), Hex("#235342") }
        };
        static readonly Color[][] IpeBlooms =
        {
            new[] { Hex("#F3C63F"), Hex("#FBE07A"), Hex("#E2A72C") },
            new[] { Hex("#F3C63F"), Hex("#FBE07A"), Hex("#E2A72C") },
            new[] { Hex("#EF8DB8"), Hex("#F8BBD6"), Hex("#DC6FA1") },
            new[] { Hex("#A583DB"), Hex("#C8B0EE"), Hex("#8B68C6") },
            new[] { Hex("#F4EFE4"), Hex("#FFFFFF"), Hex("#DDD5C4") }
        };
        static readonly Color[][] OrnamentalBlooms =
        {
            new[] { Hex("#9B6BD3"), Hex("#C4A0EC") },
            new[] { Hex("#EE7FB0"), Hex("#F9B9D5") },
            new[] { Hex("#F6F1E7"), Hex("#F9D76B") }
        };

        /// <summary>Palette of the tree at a position (see the slot list in the class summary).</summary>
        public static Color[] TreeColors(string species, float x, float z)
        {
            float h = H(x, z, 41);
            switch (species)
            {
                case "tree_ipe":
                {
                    var bloom = Pick(IpeBlooms, h);
                    return new[] { Hex("#6F5643"), bloom[0], bloom[1], bloom[2], bloom[1], bloom[0] };
                }
                case "tree_palm":
                    return new[] { Hex("#B39C7A"), Hex("#5FB26E"), Hex("#7FCB7F"), Hex("#478F5C"), h < 0.5f ? Hex("#8A6B45") : Hex("#9BBF5A"), Hex("#6E9E58") };
                case "tree_mango":
                    return new[] { Hex("#7B5F47"), Hex("#457C44"), Hex("#85AB4F"), Hex("#284F36"), Hex("#F6A93B"), Hex("#E8643C") };
                case "tree_ornamental":
                {
                    var bloom = Pick(OrnamentalBlooms, h);
                    var leaves = Pick(ShadeLeaves, H(x, z, 42));
                    return new[] { Hex("#94775A"), leaves[0], leaves[1], leaves[2], bloom[0], bloom[1] };
                }
                case "tree_pine":
                    return new[] { Hex("#7A5E48"), Hex("#3E8F64"), Hex("#32785B"), Hex("#2E7553"), Hex("#32785B"), Hex("#32785B") };
                case "tree_flamboyant":
                    return new[] { Hex("#86694D"), Hex("#53833F"), Hex("#84B153"), Hex("#346241"), Hex("#EF5B3C"), Hex("#F58A3C") };
                default:
                {
                    var leaves = Pick(ShadeLeaves, h);
                    return new[] { Hex("#8B6B4E"), leaves[0], leaves[1], leaves[2], leaves[1], leaves[1] };
                }
            }
        }

        static float TreeHeight(string species)
        {
            switch (species)
            {
                case "tree_palm": return 5.6f;
                case "tree_pine": return 5.2f;
                case "tree_ornamental": return 3.4f;
                case "tree_flamboyant": return 3.5f;
                default: return 4.2f;
            }
        }

        /// <summary>Uniform size factor of the tree at a position.</summary>
        public static float TreeScale(string species, float x, float z)
        {
            float h = H(x, z, 1);
            return species == "tree_palm" || species == "tree_pine" ? 0.9f + 0.2f * h : 0.86f + 0.26f * h;
        }

        /// <summary>Approximate canopy radius of the tree at a position (for leaf litter and similar dressing).</summary>
        public static float TreeCanopyRadius(string species, float x, float z)
        {
            float s = TreeScale(species, x, z);
            switch (species)
            {
                case "tree_palm": return 1.6f * s;
                case "tree_pine": return 1.5f * s;
                case "tree_ornamental": return 1.2f * s;
                case "tree_flamboyant": return 2.0f * s;
                case "tree_mango": return 1.8f * s;
                default: return 1.65f * s;
            }
        }

        static void TreeBounds(string species, float x, float z, out Vector3 center, out Vector3 size)
        {
            float s = TreeScale(species, x, z), h = TreeHeight(species) * s;
            center = new Vector3(0f, h * 0.5f, 0f);
            size = new Vector3(1.5f * s, h, 1.5f * s);
        }

        static void BuildTree(Transform root, string species, float x, float z, int detail)
        {
            int variant = Mathf.Min(3,(int)(H(x,z,2)*4));
            var model = TreeModel(species, variant, detail > 1 ? 1 : 0);
            model.Spawn(root, TreeColors(species, x, z), TreeScale(species, x, z), Mathf.Floor(H(x, z, 3) * 8f) * 45f, H(x, z, 4) * 6f);
            if (detail > 1) return;
            float hb = H(x, z, 5);
            int kind = hb < 0.34f ? 0 : hb < 0.52f ? 1 : hb < 0.74f ? 2 : 3;
            var flowers = Pick(FlowerColors, H(x, z, 6));
            TreeBase(kind).Spawn(root, new[] { Hex("#CFC8B8"), Hex("#8A6B4F"), Hex("#7DBF7A"), flowers, Hex("#F7D460") });
        }

        static OutdoorModel TreeModel(string species, int variant, int lod)
        {
            // Three weights: the full tree, the same tree with coarser crowns and half the loose leaves (mid-range
            // phones), and the plain low-detail tree (weak phones).
            bool mid = lod == 0 && detailNow == 1;
            string key = species + "_v" + variant + (lod > 0 ? "_low" : mid ? "_mid" : "");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt();
            treeMid = mid;
            switch (species)
            {
                case "tree_ipe": SculptIpe(s, variant, lod); break;
                case "tree_palm": SculptPalm(s, variant, lod); break;
                case "tree_mango": SculptMango(s, variant, lod); break;
                case "tree_ornamental": SculptOrnamental(s, variant, lod); break;
                case "tree_pine": SculptPine(s, variant, lod); break;
                case "tree_flamboyant": SculptFlamboyant(s, variant, lod); break;
                default: SculptShade(s, variant, lod); break;
            }
            treeMid = false;
            s.Palette(TreeColors(species, 0f, 0f));
            return s.Bake(key);
        }

        // ------------------------------------------------------------------ shared pieces

        static Vector3 trunkTop;

        /// <summary>Tapered trunk with a flare at the foot and a slight wander; leaves its top in <see cref="trunkTop"/>.</summary>
        static void Trunk(OutdoorSculpt s, float height, float baseRadius, float topRadius, float wander, int seed, int sides, int rings, float lean = 0f)
        {
            var rng = new Rng(seed);
            Pts.Clear(); Radii.Clear();
            float ox = 0f, oz = 0f;
            for (int i = 0; i <= rings; i++)
            {
                float f = i / (float)rings, y = height * Mathf.Pow(f, 1.5f);
                if (i > 0) { ox += rng.Range(-wander, wander); oz += rng.Range(-wander, wander); }
                Pts.Add(new Vector3(ox + lean * f * f, y, oz));
                Radii.Add(Mathf.Lerp(baseRadius, topRadius, Mathf.Pow(f, 0.7f)) + baseRadius * 0.85f * Mathf.Exp(-y / 0.14f));
            }
            trunkTop = Pts[Pts.Count - 1];
            s.Use(OutdoorSurface.Bark, 0).Tube(Pts, Radii, sides);
        }

        static void Roots(OutdoorSculpt s, float baseRadius, int count, int seed)
        {
            var rng = new Rng(seed * 3 + 1);
            s.Use(OutdoorSurface.Bark, 0);
            for (int i = 0; i < count; i++)
            {
                float a = (i + rng.Range(-0.25f, 0.25f)) * Mathf.PI * 2f / count, len = rng.Range(2.6f, 3.6f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Pts.Clear(); Radii.Clear();
                Pts.Add(dir * (baseRadius * 0.5f) + Vector3.up * 0.26f); Radii.Add(baseRadius * 0.55f);
                Pts.Add(dir * (baseRadius * 1.8f) + Vector3.up * 0.08f); Radii.Add(baseRadius * 0.36f);
                Pts.Add(dir * (baseRadius * len) + Vector3.up * -0.03f); Radii.Add(baseRadius * 0.12f);
                s.Tube(Pts, Radii, 5, false);
            }
        }

        static readonly List<Vector3> BranchPts = new List<Vector3>(16);
        static readonly Vector3[] Three = new Vector3[3];

        /// <summary>Branch curving up from <paramref name="from"/> to <paramref name="to"/>, on the given part.</summary>
        static void Branch(OutdoorSculpt s, OutdoorSurface surface, int tint, int group, Vector3 from, Vector3 to, float r0, float r1, int sides, float lift = 0.14f)
        {
            Three[0] = from;
            Three[1] = Vector3.Lerp(from, to, 0.5f) + Vector3.up * ((to - from).magnitude * lift);
            Three[2] = to;
            BranchPts.Clear();
            OutdoorSculpt.Smooth(BranchPts, Three, 2);
            s.Use(surface, tint, group).Tube(BranchPts, r0, r1, sides, false);
        }

        /// <summary>One lump of foliage, optionally covered with loose leaves (see <see cref="Leaves"/>).</summary>
        /// <summary>Set while the mid-weight version of a tree is sculpted (see <see cref="TreeModel"/>).</summary>
        static bool treeMid;

        static void Puff(OutdoorSculpt s, int tint, int group, Vector3 center, Vector3 radii, int frequency, int seed, int lod, float lumpiness = 0.2f, int leaves = 0, float leafSize = 0.26f)
        {
            if (lod > 0) { frequency = Mathf.Max(1, frequency - 2); lumpiness *= 0.5f; }
            else if (treeMid) { frequency = Mathf.Max(2, frequency - 1); leaves /= 2; }
            var rot = Quaternion.Euler(0f, seed * 47f, 0f);
            // Split large crowns into branch tips, leaving daylight between neighbouring boughs.
            if (leaves > 0 && lod == 0)
            {
                var rng = new Rng(seed*17+9);
                int tips = treeMid ? 4 : 7;
                for (int i=0;i<tips;i++)
                {
                    float a=seed+i*2.4f, y=i==0?.56f:rng.Range(-.43f,.42f);
                    float r=i==0?.14f:rng.Range(.54f,.88f);
                    var point=center+V(Mathf.Cos(a)*r*radii.x,y*radii.y,Mathf.Sin(a)*r*radii.z);
                    var size=V(radii.x*.41f,radii.y*.45f,radii.z*.38f)*rng.Range(.78f,1.14f);
                    int shade=y>.31f ? 2 : y<-.24f ? 3 : tint;
                    if(!treeMid || i%2==0) s.Use(OutdoorSurface.Bark,0,group).Rod(center-Vector3.up*radii.y*.37f,point,.033f,.009f,4,false);
                    s.Use(OutdoorSurface.Canopy,shade,group).Blob(point,size,rot,1,.36f,seed+i);
                    if(!treeMid) Spray(s,point,size,group,shade,2,seed+i,9);
                    Leaves(s,2,shade==2?1:3,group,point,size,rot,.44f,seed+i,
                        Mathf.Max(3,leaves/tips),leafSize*.93f,-.6f,.38f);
                }
                return;
            }
            s.Use(lod == 0 ? OutdoorSurface.Canopy : OutdoorSurface.Foliage, tint, group).Blob(center, radii, rot, frequency, lumpiness, seed);
            if (leaves > 0 && lod == 0) Leaves(s, tint == 3 ? 1 : 2, tint == 2 ? 1 : 3, group, center, radii, rot, lumpiness, seed, leaves, leafSize, -0.45f, 1f);
        }

        /// <summary>
        /// Loose leaves over a foliage lump: small kites lying on its surface like shingles, tips lifted, sunlit tone on top and
        /// shaded tone below. They break up the outline and the flat colour, which is what makes a canopy read as leafy.
        /// <paramref name="droop"/> &gt;= 0 points the tips down the slope (leaves), &lt; 0 up (flower sprays, needles).
        /// </summary>
        static void Leaves(OutdoorSculpt s, int tintLight, int tintDark, int group, Vector3 center, Vector3 radii, Quaternion rot, float lumpiness, int seed,
            int count, float size, float minY, float droop)
        {
            var rng = new Rng(seed * 13 + 5);
            var light = s.Use(OutdoorSurface.Foliage, tintLight, group).Xf(center, rot);
            var dark = s.Use(OutdoorSurface.Foliage, tintDark, group).Xf(center, rot);
            for (int i = 0; i < count; i++)
            {
                float y = 1f - (i + 0.5f) / count * (1f - minY);
                float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = i * 2.39996f + rng.Range(-0.3f, 0.3f);
                Vector3 d = new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
                float r = 1f + lumpiness * OutdoorMeshes.Lumps(d, seed);
                Vector3 p = new Vector3(d.x * radii.x, d.y * radii.y, d.z * radii.z) * r;
                Vector3 n = new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized;
                LeafCard((d.y > 0.15f) != (rng.Next() < 0.22f) ? light : dark, p, n, droop >= 0f ? Vector3.down : Vector3.up, size, a, ref rng);
            }
        }

        // Overlapping pointed leaflets. Each fan costs two triangles per leaflet.
        static void Spray(OutdoorSculpt s,Vector3 center,Vector3 size,int group,int shade,int sun,int seed,int count)
        {
            var rng=new Rng(seed+723);
            for(int i=0;i<count;i++)
            {
                float a=i*2.4f+seed;
                var dir=V(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=V(-dir.z,0,dir.x);
                float h=rng.Range(-.65f,1.23f);
                var tip=Vector3.Scale(size,dir*rng.Range(.89f,1.54f)+Vector3.up*h);
                var width=Vector3.Scale(size,side*.44f);
                var mid=center+tip*.56f+Vector3.up*(size.y*.29f);
                var b=s.Use(OutdoorSurface.Foliage,h>.45f?sun:shade,group).Xf();
                b.DoubleTri(center,mid+width,center+tip);
                b.DoubleTri(center,center+tip,mid-width);
            }
        }

        /// <summary>One leaf: a kite rooted at <paramref name="p"/> on a surface with normal <paramref name="n"/>, pointing roughly along <paramref name="toward"/>, tip lifted.</summary>
        static void LeafCard(OutdoorMeshes.Builder b, Vector3 p, Vector3 n, Vector3 toward, float size, float fallbackAngle, ref Rng rng)
        {
            Vector3 along = toward - n * Vector3.Dot(toward, n);
            float spin = rng.Range(-0.7f, 0.7f);
            Vector3 across = Vector3.Cross(n, along);
            if (across.sqrMagnitude < 0.04f)
            {
                across = Vector3.Cross(n, new Vector3(Mathf.Cos(fallbackAngle), 0.3f, Mathf.Sin(fallbackAngle)));
                along = Vector3.Cross(across, n);
                spin = rng.Range(-3.1f, 3.1f);
            }
            along = along.normalized; across = across.normalized;
            Vector3 dir = along * Mathf.Cos(spin) + across * Mathf.Sin(spin), side = Vector3.Cross(n, dir);
            float len = size * rng.Range(0.75f, 1.25f), tilt = rng.Range(0.4f, 0.9f);
            Vector3 leaf = dir * Mathf.Cos(tilt) + n * Mathf.Sin(tilt);
            Vector3 foot = p - n * (len * 0.15f), tip = foot + leaf * len, mid = foot + leaf * (len * 0.42f);
            Vector3 left = mid + side * (len * 0.3f), right = mid - side * (len * 0.3f);
            Vector3 face = Vector3.Cross(left - foot, tip - foot);
            bool outward = Vector3.Dot(face, n) >= 0f;
            Vector3 normal = (n + (outward ? face : -face).normalized * 0.6f).normalized;
            int i0 = b.Vert(foot, normal, new Vector2(0.5f, 0f)), i1 = b.Vert(left, normal, new Vector2(0f, 0.5f));
            int i2 = b.Vert(tip, normal, new Vector2(0.5f, 1f)), i3 = b.Vert(right, normal, new Vector2(1f, 0.5f));
            if (outward) { b.Tri(i0, i1, i2); b.Tri(i0, i2, i3); }
            else { b.Tri(i0, i2, i1); b.Tri(i0, i3, i2); }
        }

        // ------------------------------------------------------------------ species

        static void SculptShade(OutdoorSculpt s, int v, int lod)
        {
            int seed = 11 + v * 7;
            var rng = new Rng(seed);
            Trunk(s, 2.0f, 0.16f, 0.115f, 0.03f, seed, lod > 0 ? 5 : 8, lod > 0 ? 3 : 5);
            Vector3 top = trunkTop;
            if (lod == 0) Roots(s, 0.16f, 4, seed);
            int g = s.Group(top, OutdoorMotion.Sway, 1.1f);
            Vector3 c = new Vector3(top.x, 3.0f, top.z);
            Puff(s, 1, g, c, V(1.23f, .73f + .11f*v, 1.19f), 4, seed, lod, 0.2f, 70, 0.27f);
            int n = lod == 0 ? 3 + v%2 : 3;
            for (int i = 0; i < n; i++)
            {
                float a = (i + rng.Range(-0.2f, 0.2f)) * Mathf.PI * 2f / n + v * 0.9f + 0.4f, rad = rng.Range(0.78f, 0.92f), size = rng.Range(0.8f, 0.92f);
                Vector3 pc = c + new Vector3(Mathf.Cos(a) * rad, rng.Range(-0.48f, -0.3f), Mathf.Sin(a) * rad);
                Puff(s, i == 1 ? 1 : 3, g, pc, V(size, size * 0.78f, size), 3, seed + i + 1, lod, 0.2f, 36, 0.25f);
                if (lod == 0) Branch(s, OutdoorSurface.Bark, 0, 0, top - Vector3.up * 0.3f, pc - Vector3.up * 0.25f, 0.07f, 0.035f, 5);
            }
            Puff(s, 2, g, c + V(-0.25f, 0.62f, -0.2f), V(0.8f, 0.55f, 0.8f), 2, seed + 20, lod, 0.18f, 30, 0.25f);
        }

        static void SculptIpe(OutdoorSculpt s, int v, int lod)
        {
            int seed = 31 + v * 5;
            var rng = new Rng(seed);
            Trunk(s, 1.75f, 0.12f, 0.085f, 0.035f, seed, lod > 0 ? 5 : 7, lod > 0 ? 3 : 5);
            Vector3 top = trunkTop;
            if (lod == 0) Roots(s, 0.12f, 3, seed);
            int g = s.Group(top, OutdoorMotion.Sway, 1.3f);
            int n = lod > 0 ? 4 : 5;
            for (int i = 0; i < n; i++)
            {
                float a = (i + rng.Range(-0.2f, 0.2f)) * Mathf.PI * 2f / n + v * 0.5f, rad = rng.Range(0.72f, 0.98f), size = rng.Range(.43f,.65f);
                Vector3 pc = new Vector3(top.x + Mathf.Cos(a) * rad, (i % 2 == 0 ? 2.7f : 3.1f) + rng.Range(-0.12f, 0.12f), top.z + Mathf.Sin(a) * rad);
                Puff(s, 1 + i % 3, g, pc, V(size, size * 0.8f, size), 3, seed + i, lod, 0.24f, 30, 0.2f);
                // Ipês bloom without leaves, so the branches stay visible between the flower clouds.
                Branch(s, OutdoorSurface.Bark, 0, 0, top - Vector3.up * rng.Range(0.05f, 0.4f), pc - Vector3.up * 0.2f, 0.058f, 0.026f, 4, 0.2f);
            }
            Branch(s, OutdoorSurface.Bark, 0, g, top, top + V(.1f,1.85f,-.1f), .068f, .02f, 5);
            Puff(s, 2, g, V(top.x + 0.1f, 3.6f, top.z - 0.1f), V(.55f,.42f,.55f), 2, seed + 9, lod, 0.2f, 30, 0.2f);
        }

        static readonly List<Vector3> Rib = new List<Vector3>(16);

        /// <summary>Palm frond: an arching rib with a row of leaflets on each side (double-sided).</summary>
        static void Frond(OutdoorSculpt s, int tint, int ribTint, int group, Vector3 origin, float yawDeg, float startElevDeg, float endElevDeg, float length, float width, int segments, bool rib)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            Rib.Clear();
            Vector3 p = Vector3.zero;
            Rib.Add(p);
            float step = length / segments;
            for (int i = 0; i < segments; i++)
            {
                float e = Mathf.Lerp(startElevDeg, endElevDeg, (i + 0.5f) / segments) * Mathf.Deg2Rad;
                p += new Vector3(0f, Mathf.Sin(e), Mathf.Cos(e)) * step;
                Rib.Add(p);
            }
            var b = s.Use(OutdoorSurface.Foliage, tint, group).Xf(origin, rot);
            for (int i = 0; i < segments; i++)
            {
                float f = (i + 0.5f) / segments;
                float w = width * Mathf.Max(0.3f, Mathf.Sin(Mathf.PI * Mathf.Pow(f, 0.75f))) * (i == segments - 1 ? 0.6f : 1f);
                Vector3 a = Rib[i], c = Rib[i + 1], mid = (a + c) * 0.5f, tan = (c - a).normalized;
                Vector3 up = Vector3.Cross(tan, Vector3.right).normalized;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 tip = mid + Vector3.right * (side * w) - up * (w * 0.42f) + tan * (step * 0.6f);
                    b.DoubleTri(a, c, tip);
                }
            }
            if (rib) OutdoorMeshes.Tube(s.Use(OutdoorSurface.Foliage, ribTint, group).Xf(origin, rot), Rib, 0.024f, 0.007f, 3, false);
        }

        static void SculptPalm(OutdoorSculpt s, int v, int lod)
        {
            int seed = 51 + v * 3;
            var rng = new Rng(seed);
            float height = v == 0 ? 4.3f : 3.9f, lean = v == 0 ? 0.35f : -0.25f;
            int rings = lod > 0 ? 5 : 13;
            Pts.Clear(); Radii.Clear();
            for (int i = 0; i <= rings; i++)
            {
                float f = i / (float)rings;
                Pts.Add(new Vector3(lean * f * f, height * f, lean * 0.4f * Mathf.Sin(f * 2.5f)));
                // Leaf-scar rings: the radius alternates a little all the way up.
                Radii.Add((Mathf.Lerp(0.17f, 0.105f, f) + 0.1f * Mathf.Exp(-height * f / 0.2f)) * (lod == 0 && i % 2 == 1 ? 1.1f : 1f));
            }
            s.Use(OutdoorSurface.Bark, 0).Tube(Pts, Radii, lod > 0 ? 5 : 8);
            Vector3 top = Pts[Pts.Count - 1];
            Vector3 axis = (Pts[Pts.Count - 1] - Pts[Pts.Count - 2]).normalized;
            int g = s.Group(top, OutdoorMotion.Sway, 1.6f);
            // Crownshaft and crown.
            s.Use(OutdoorSurface.Foliage, 3, g);
            OutdoorMeshes.Cylinder(s.Xf(top - axis * 0.05f, OutdoorSculpt.Along(axis)), 0.12f, 0.085f, 0.5f, lod > 0 ? 5 : 8);
            Vector3 crown = top + axis * 0.4f;
            int lower = lod > 0 ? 7 : 9, upper = lod > 0 ? 0 : 4, segs = lod > 0 ? 4 : 8;
            for (int i = 0; i < lower; i++)
            {
                float yaw = (i + rng.Range(-0.2f, 0.2f)) * 360f / lower;
                Frond(s, i % 2 == 0 ? 1 : 3, 3, g, crown, yaw, rng.Range(30f, 52f), rng.Range(-72f, -52f), rng.Range(1.85f, 2.2f), 0.36f, segs, lod == 0);
            }
            for (int i = 0; i < upper; i++)
            {
                float yaw = (i + 0.5f + rng.Range(-0.2f, 0.2f)) * 360f / upper;
                Frond(s, 2, 3, g, crown + Vector3.up * 0.05f, yaw, rng.Range(66f, 80f), rng.Range(-25f, 5f), rng.Range(1.4f, 1.7f), 0.28f, segs, true);
            }
            if (lod == 0)
            {
                s.Use(OutdoorSurface.Foliage, 4, g);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.7f + v;
                    s.Ball(top + new Vector3(Mathf.Cos(a) * 0.16f, 0.2f - (i % 2) * 0.12f, Mathf.Sin(a) * 0.16f), 0.115f, 1);
                }
            }
        }

        static void SculptMango(OutdoorSculpt s, int v, int lod)
        {
            int seed = 71 + v * 9;
            var rng = new Rng(seed);
            Trunk(s, 1.6f, 0.22f, 0.16f, 0.035f, seed, lod > 0 ? 5 : 8, lod > 0 ? 3 : 4);
            Vector3 top = trunkTop;
            if (lod == 0) Roots(s, 0.22f, 5, seed);
            int g = s.Group(top, OutdoorMotion.Sway, 0.9f);
            Vector3 c = new Vector3(top.x, 2.9f, top.z);
            Puff(s, 1, g, c, V(1.12f, .77f+.09f*v, 1.12f), 4, seed, lod, 0.16f, 72, 0.27f);
            int n = 3;
            for (int i = 0; i < n; i++)
            {
                float a = (i + rng.Range(-0.2f, 0.2f)) * Mathf.PI * 2f / n + v + 2.3f, rad = rng.Range(0.85f, 1.0f), size = rng.Range(.71f,.87f);
                Vector3 pc = c + new Vector3(Mathf.Cos(a) * rad, rng.Range(-0.55f, -0.4f), Mathf.Sin(a) * rad);
                Puff(s, 3, g, pc, V(size, size * 0.74f, size), 3, seed + i + 1, lod, 0.2f, 30, 0.26f);
                if (lod == 0) Branch(s, OutdoorSurface.Bark, 0, 0, top - Vector3.up * 0.25f, pc - Vector3.up * 0.3f, 0.1f, 0.05f, 5);
                if(lod>0) continue;
                for(int j=-1;j<=1;j++)
                {
                    var stem=pc+V(-Mathf.Sin(a)*j*.32f,-.21f,Mathf.Cos(a)*j*.32f);
                    var fruit=stem-Vector3.up*rng.Range(.21f,.36f);
                    s.Use(OutdoorSurface.Bark,0,g).Rod(pc,stem,.02f,.009f,4);
                    s.Rod(stem,fruit,.009f,4);
                    s.Use(OutdoorSurface.Foliage,j==0?5:4,g).Ball(fruit,V(.078f,.105f,.078f),Quaternion.Euler(j*16,0,12),1);
                }
            }
            Puff(s, 2, g, c + V(-0.3f, 0.72f, -0.25f), V(0.85f, 0.55f, 0.85f), 2, seed + 20, lod, 0.18f, 24, 0.26f);
        }

        static void SculptOrnamental(OutdoorSculpt s, int v, int lod)
        {
            int seed = 91 + v * 4;
            var rng = new Rng(seed);
            // Several slender stems leaving the ground together.
            s.Use(OutdoorSurface.Bark, 0);
            int stems = lod > 0 ? 2 : 3;
            for (int i = 0; i < stems; i++)
            {
                float a = i * Mathf.PI * 2f / stems + v, spread = 0.32f;
                Pts.Clear(); Radii.Clear();
                Pts.Add(new Vector3(Mathf.Cos(a) * 0.05f, 0f, Mathf.Sin(a) * 0.05f)); Radii.Add(0.085f);
                Pts.Add(new Vector3(Mathf.Cos(a) * 0.1f, 0.5f, Mathf.Sin(a) * 0.1f)); Radii.Add(0.06f);
                Pts.Add(new Vector3(Mathf.Cos(a) * spread * 0.6f, 1.15f, Mathf.Sin(a) * spread * 0.6f)); Radii.Add(0.05f);
                Pts.Add(new Vector3(Mathf.Cos(a) * spread, 1.8f, Mathf.Sin(a) * spread)); Radii.Add(0.035f);
                s.Tube(Pts, Radii, lod > 0 ? 4 : 6, false);
            }
            Vector3 top = new Vector3(0f, 1.6f, 0f);
            int g = s.Group(top, OutdoorMotion.Sway, 1.4f);
            Vector3 c = new Vector3(0f, 2.4f, 0f);
            Puff(s, 1, g, c, V(0.95f, 0.82f, 0.95f), 4, seed, lod, 0.2f, 64, 0.22f);
            for (int i = 0; i < 2; i++)
            {
                float a = i * Mathf.PI + v * 1.1f + 0.5f;
                Puff(s, i == 0 ? 3 : 1, g, c + new Vector3(Mathf.Cos(a) * 0.6f, -0.3f, Mathf.Sin(a) * 0.6f), V(0.62f, 0.5f, 0.62f), 3, seed + i + 1, lod, 0.2f, 26, 0.2f);
            }
            Puff(s, 2, g, c + V(-0.15f, 0.52f, -0.2f), V(0.58f, 0.4f, 0.58f), 2, seed + 5, lod);
            // Flower clusters breaking out of the leaves: a small core with a spray of petals each.
            int blooms = lod > 0 ? 4 : 13;
            for (int i = 0; i < blooms; i++)
            {
                float a = i * 2.39996f + rng.Range(-0.3f, 0.3f), elev = 1.15f - 1.35f * (i + 0.5f) / blooms + rng.Range(-0.1f, 0.1f);
                Vector3 dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(elev), Mathf.Sin(elev), Mathf.Sin(a) * Mathf.Cos(elev));
                float size = rng.Range(0.13f, 0.19f);
                Vector3 at = c + new Vector3(dir.x * 1.0f, dir.y * 0.86f, dir.z * 1.0f);
                int tint = i % 3 == 0 ? 5 : 4;
                s.Use(OutdoorSurface.Foliage, tint, g).Ball(at, V(size, size * 0.8f, size), 1);
                if (lod == 0) Leaves(s, tint, tint == 4 ? 5 : 4, g, at, V(size, size * 0.8f, size), Quaternion.identity, 0f, seed + 30 + i, 5, size * 1.5f, 0.1f, -1f);
            }
        }

        static void SculptPine(OutdoorSculpt s, int v, int lod)
        {
            int seed = 111 + v * 6;
            var rng = new Rng(seed);
            Trunk(s, 4.5f, 0.17f, 0.075f, 0.012f, seed, lod > 0 ? 5 : 8, lod > 0 ? 3 : 5);
            Vector3 top = trunkTop;
            if (lod == 0) Roots(s, 0.17f, 3, seed);
            int g = s.Group(new Vector3(top.x, 3.0f, top.z), OutdoorMotion.Sway, 0.8f);
            // Candelabra whorls: branches leave the trunk level and turn up, each ending in a flat tuft of needles.
            for (int tier = 0; tier < 2; tier++)
            {
                int n = lod > 0 ? 4 : 5;
                float y0 = tier == 0 ? 3.25f - v * 0.15f : 4.0f, reach = tier == 0 ? 1.4f : 1.02f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + rng.Range(-0.15f, 0.15f) + tier * 0.5f) * Mathf.PI * 2f / n, len = reach * rng.Range(0.9f, 1.08f);
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 from = new Vector3(top.x, y0, top.z), end = from + dir * len + Vector3.up * 0.42f;
                    Pts.Clear();
                    Pts.Add(from); Pts.Add(from + dir * (len * 0.55f) - Vector3.up * 0.05f); Pts.Add(from + dir * (len * 0.92f) + Vector3.up * 0.1f); Pts.Add(end);
                    BranchPts.Clear();
                    OutdoorSculpt.Smooth(BranchPts, Pts, lod > 0 ? 1 : 2);
                    s.Use(OutdoorSurface.Bark, 0, g).Tube(BranchPts, 0.05f, 0.028f, 3, false);
                    int tint = (i + tier) % 2 == 0 ? 1 : 3;
                    Vector3 tuft = end + Vector3.up * 0.06f, radii = V(.38f,.22f,.37f);
                    Puff(s, tint, g, tuft, radii, 2, seed + tier * 10 + i, lod > 0 ? 1 : 0, 0.12f);
                    if (lod == 0)
                    {
                        for (int j=treeMid?2:1;j<=3;j+=treeMid?2:1)
                        {
                            var spray=Vector3.Lerp(from,end,j*.25f)-V(0,.14f+j*.025f,0);
                            s.Use(OutdoorSurface.Foliage,tint,g).Blob(spray,V(.24f,.17f,.23f),1,.5f,seed+i+j);
                        }
                    }
                    // Needles: stiff sprays standing up around each tuft.
                    if(lod==0 && !treeMid) Spray(s,tuft,radii*1.2f,g,tint,2,seed+i,12);
                    if (lod == 0) Leaves(s, 2, tint == 1 ? 3 : 1, g, tuft, radii, Quaternion.Euler(0f, (seed + tier * 10 + i) * 47f, 0f), 0.12f, seed + tier * 10 + i, 10, 0.24f, -0.1f, -1f);
                }
            }
            Puff(s, 2, g, new Vector3(top.x, 4.62f, top.z), V(0.55f, 0.34f, 0.55f), 2, seed + 60, lod, 0.14f);
            if (lod == 0) Leaves(s, 2, 1, g, new Vector3(top.x, 4.62f, top.z), V(0.55f, 0.34f, 0.55f), Quaternion.Euler(0f, (seed + 60) * 47f, 0f), 0.14f, seed + 60, 14, 0.24f, 0f, -1f);
        }

        static void SculptFlamboyant(OutdoorSculpt s, int v, int lod)
        {
            int seed = 131 + v * 8;
            var rng = new Rng(seed);
            Trunk(s, 1.5f, 0.19f, 0.145f, 0.04f, seed, lod > 0 ? 5 : 8, lod > 0 ? 3 : 4);
            Vector3 top = trunkTop;
            if (lod == 0) Roots(s, 0.19f, 4, seed);
            int g = s.Group(top, OutdoorMotion.Sway, 0.9f);
            Vector3 c = new Vector3(top.x, 2.5f, top.z);
            // A wide, flat umbrella of green...
            Puff(s, 1, g, c, V(1.5f, 0.5f, 1.5f), 4, seed, lod, 0.14f, 48, 0.26f);
            for (int i = 0; i < 3; i++)
            {
                float a = (i + rng.Range(-0.2f, 0.2f)) * Mathf.PI * 2f / 3f + v * 0.7f, rad = rng.Range(1.0f, 1.15f);
                Vector3 pc = c + new Vector3(Mathf.Cos(a) * rad, rng.Range(-0.12f, -0.04f), Mathf.Sin(a) * rad);
                Puff(s, 3, g, pc, V(0.82f, 0.36f, 0.82f), 2, seed + i + 1, lod, 0.16f, 24, 0.24f);
                if (lod == 0) Branch(s, OutdoorSurface.Bark, 0, 0, top - Vector3.up * 0.2f, pc - Vector3.up * 0.15f, 0.09f, 0.04f, 5, 0.1f);
            }
            // ...with red-orange blossom spilling over the top.
            int blooms = lod > 0 ? 3 : 5;
            for (int i = 0; i < blooms; i++)
            {
                float a = (i + rng.Range(-0.2f, 0.2f)) * Mathf.PI * 2f / (blooms - 1) + 0.4f, rad = i == 0 ? 0f : rng.Range(0.8f, 0.98f);
                float size = i == 0 ? 0.78f : rng.Range(0.56f, 0.68f);
                Vector3 pc = c + new Vector3(Mathf.Cos(a) * rad, 0.4f - rad * 0.16f, Mathf.Sin(a) * rad);
                int tint = i % 2 == 0 ? 4 : 5;
                for (int j=0;j<(lod>0?3:treeMid?5:10);j++)
                {
                    float angle=j*2.4f, distance=size*Mathf.Sqrt((j+.5f)/(lod>0?3f:treeMid?5f:10f));
                    var bloom=pc+V(Mathf.Cos(angle)*distance,.09f*Mathf.Sin(j*4),Mathf.Sin(angle)*distance);
                    s.Use(OutdoorSurface.Canopy,4+j%2,g).Blob(bloom,V(.19f,.13f,.17f),1,.42f,seed+j);
                }
                if (lod == 0) Leaves(s, tint == 4 ? 5 : 4, tint, g, pc, V(size, size * 0.4f, size), Quaternion.Euler(0f, (seed + 30 + i) * 47f, 0f), 0.18f, seed + 30 + i, 18, 0.2f, -0.2f, 1f);
            }
        }

        // ------------------------------------------------------------------ what grows around the foot of a tree

        static readonly Color[] FlowerColors = { Hex("#F29BC1"), Hex("#F7D460"), Hex("#EF6F6C"), Hex("#F5F2EA"), Hex("#9B7EDE"), Hex("#F2A65A") };

        /// <summary>0 = kerb ring with soil, 1 = ring of stones, 2 = flowers and grass, 3 = grass tufts. Palette: stone, soil, grass, petals, flower centre.</summary>
        static OutdoorModel TreeBase(int kind)
        {
            string key = "treebase_" + kind;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#CFC8B8"), Hex("#8A6B4F"), Hex("#7DBF7A"), Hex("#F29BC1"), Hex("#F7D460"));
            var rng = new Rng(700 + kind);
            if (kind == 0)
            {
                s.Use(OutdoorSurface.Stone, 0).Torus(V(0f, 0.06f, 0f), Quaternion.identity, 0.46f, 0.065f, 16, 5, 1.05f);
                s.Use(OutdoorSurface.Ground, 1).Disc(V(0f, 0.095f, 0f), 0.45f, 16);
                s.Use(OutdoorSurface.Foliage, 2);
                for (int i = 0; i < 4; i++) { float a = rng.Range(0f, 6.28f); Tuft(s, V(Mathf.Cos(a) * 0.3f, 0.095f, Mathf.Sin(a) * 0.3f), 0.16f, 3, ref rng); }
            }
            else if (kind == 1)
            {
                s.Use(OutdoorSurface.Ground, 1).Disc(V(0f, 0.085f, 0f), 0.42f, 14);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2f / 7f + rng.Range(-0.08f, 0.08f), r = 0.44f + rng.Range(-0.02f, 0.02f);
                    s.Use(OutdoorSurface.Stone, 0).Blob(V(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r), V(0.16f, rng.Range(0.075f, 0.1f), 0.1f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f + rng.Range(-15f, 15f), 0f), 1, 0.12f, 40 + i, 0.5f);
                }
            }
            else
            {
                s.Use(OutdoorSurface.Foliage, 2);
                int tufts = kind == 2 ? 3 : 8;
                for (int i = 0; i < tufts; i++)
                {
                    float a = i * Mathf.PI * 2f / tufts + rng.Range(-0.3f, 0.3f), r = rng.Range(0.3f, 0.46f);
                    Tuft(s, V(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), rng.Range(0.16f, 0.24f), 4, ref rng);
                }
                if (kind == 2)
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i + 0.5f) * Mathf.PI * 2f / 4f + rng.Range(-0.3f, 0.3f), r = rng.Range(0.3f, 0.45f), h = rng.Range(0.13f, 0.2f);
                        Vector3 foot = V(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        s.Use(OutdoorSurface.Foliage, 2).Rod(foot, foot + Vector3.up * h, 0.008f, 3);
                        Daisy(s, foot + Vector3.up * h, 0.06f, 5, OutdoorSurface.Foliage, 3, 4, rng.Range(-20f, 20f), rng.Range(0f, 360f));
                    }
            }
            return s.Bake(key);
        }
    }
}
