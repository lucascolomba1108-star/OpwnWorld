using System;
using System.Collections.Generic;
using System.Reflection;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    /// <summary>
    /// Calls builders that may or may not exist in the tree being exported (found by reflection), so the exporter
    /// keeps compiling while they are being written: FurnitureBuilder, PropBuilder, StreetDresser, InteriorDresser.
    /// </summary>
    static class Optional
    {
        static readonly string[] BaseFurniture = { "bed", "fridge", "table", "shower", "sofa", "desk", "stove", "shelf", "checkout", "counter", "board", "bookshelf" };
        static readonly string[] BaseProps = { "tree", "bush", "lamp", "bench", "car", "flower", "busstop", "fountain", "playground" };

        static Type Find(string name) => typeof(WorldBuilder).Assembly.GetType("OpwnWorld.Game." + name);

        static string[] Types(Type t, string[] fallback)
        {
            foreach (var n in new[] { "Types", "AllTypes", "KnownTypes" })
            {
                object v = t.GetField(n, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) ?? t.GetProperty(n, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (v is IEnumerable<string> e) return new List<string>(e).ToArray();
            }
            return fallback;
        }

        static Vector2 Footprint(Type t, string type)
        {
            var m = t.GetMethod("DefaultSize", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            if (m != null && m.Invoke(null, new object[] { type }) is Vector2 v && v.x > 0f && v.y > 0f) return v;
            switch (type)
            {
                case "bed": return new Vector2(1, 2);
                case "table": case "sofa": case "shelf": case "checkout": case "counter": case "board": case "bookshelf": case "desk": return new Vector2(2, 1);
                default: return new Vector2(1, 1);
            }
        }

        // Extra footprints shown next to the default one (a piece must look right at several sizes).
        static readonly Dictionary<string, Vector2[]> FurnitureVariants = new Dictionary<string, Vector2[]>
        {
            { "tv", new[] { new Vector2(1, 1) } }, { "wardrobe", new[] { new Vector2(1, 1) } }, { "kitchen_sink", new[] { new Vector2(1, 1) } },
            { "bathtub", new[] { new Vector2(1, 2) } }, { "clothesline", new[] { new Vector2(1, 1) } }, { "weights", new[] { new Vector2(1, 1) } },
            { "bar_counter", new[] { new Vector2(2, 1) } }, { "bar_stool", new[] { new Vector2(3, 1) } }, { "pool_table", new[] { new Vector2(2, 1) } },
            { "stage", new[] { new Vector2(2, 1) } }, { "display_case", new[] { new Vector2(1, 1) } }, { "clothes_rack", new[] { new Vector2(1, 1) } },
            { "cinema_seat", new[] { new Vector2(3, 1) } }, { "cinema_screen", new[] { new Vector2(2, 1) } }, { "locker", new[] { new Vector2(2, 1) } },
            { "treadmill", new[] { new Vector2(2, 1) } }, { "hospital_bed", new[] { new Vector2(2, 1) } }, { "crib", new[] { new Vector2(1, 1) } },
            { "yoga_mat", new[] { new Vector2(1, 1) } }, { "table", new[] { new Vector2(2, 1), new Vector2(2, 2) } },
        };

        /// <summary>Every furniture type (and a few extra footprints) laid out in rows. Returns the size of the floor used (zero when there is no FurnitureBuilder).</summary>
        public static Vector2 FurnitureShowcase(Transform root)
        {
            var t = Find("FurnitureBuilder");
            var build = t?.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            if (build == null) return Vector2.zero;
            var types = Types(t, BaseFurniture);
            const float maxRow = 30f, gap = 1.1f;
            float cx = 0f, cz = 0f, rowD = 0f, usedW = 0f;
            int n = 0;
            string[] breakBefore = { "crib", "treadmill" };
            for (int i = 0; i < types.Length; i++)
            {
                var sizes = new List<Vector2> { Footprint(t, types[i]) };
                if (i >= 20 && FurnitureVariants.TryGetValue(types[i], out var extra)) sizes.AddRange(extra);
                else if (i < 20 && types[i] == "table") sizes.AddRange(FurnitureVariants["table"]);
                if (Array.IndexOf(breakBefore, types[i]) >= 0 && cx > 0f) { cz += rowD; cx = 0f; rowD = 0f; }
                foreach (var size in sizes)
                {
                    float cw = Mathf.Max(size.x, 1f) + gap, cd = Mathf.Max(size.y, 1f) + gap + 0.5f;
                    if (cx + cw > maxRow && cx > 0f) { cz += rowD; cx = 0f; rowD = 0f; }
                    float x = cx + cw * 0.5f, z = cz + cd * 0.5f + 0.2f;
                    var holder = Prims.Empty(root, types[i] + (sizes.Count > 1 ? "_" + size.x + "x" + size.y : ""), new Vector3(x, 0f, z)).transform;
                    var accent = Color.HSVToRGB(Prims.Hash(i, 3f, 1), 0.45f, 0.9f);
                    build.Invoke(null, new object[] { holder, types[i], size.x, size.y, n % 4 == 0 ? "player" : "", accent, x, z });
                    Prims.Text(root, "Label", types[i] + (sizes.Count > 1 ? " " + size.x + "x" + size.y : ""), new Vector3(x, 0.02f, z - size.y * 0.5f - 0.45f), Quaternion.Euler(90f, 0f, 0f), 0.2f, new Color(0.2f, 0.2f, 0.2f));
                    Console.WriteLine("LAYOUT " + types[i] + " " + size.x + "x" + size.y + " at " + x.ToString("0.0") + "," + z.ToString("0.0"));
                    cx += cw; rowD = Mathf.Max(rowD, cd); usedW = Mathf.Max(usedW, cx); n++;
                }
            }
            return new Vector2(usedW, cz + rowD + 0.4f);
        }

        /// <summary>Every prop type on a grid (three variations each). Returns the size of the floor used.</summary>
        public static Vector2 PropShowcase(Transform root)
        {
            var t = Find("PropBuilder");
            var build = t?.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            if (build == null) return Vector2.zero;
            var types = Types(t, BaseProps);
            int perRow = Mathf.CeilToInt(Mathf.Sqrt(types.Length));
            const float cell = 7f;
            for (int i = 0; i < types.Length; i++)
            {
                float cx = (i % perRow) * cell + cell * 0.5f, cz = (i / perRow) * cell + cell * 0.5f;
                for (int v = 0; v < 3; v++)
                {
                    float x = cx + (v - 1) * 2.2f, z = cz + (v == 1 ? 0.8f : 0f), rot = v * 90f;
                    var holder = Prims.Empty(root, types[i], new Vector3(x, 0f, z)).transform;
                    holder.localRotation = Quaternion.Euler(0f, rot, 0f);
                    build.Invoke(null, new object[] { holder, types[i], x, z, rot });
                }
                Prims.Text(root, "Label", types[i], new Vector3(cx, 0.02f, cz - cell * 0.5f + 0.4f), Quaternion.Euler(90f, 0f, 0f), 0.4f, new Color(0.15f, 0.25f, 0.15f));
            }
            return new Vector2(perRow * cell, Mathf.CeilToInt(types.Length / (float)perRow) * cell);
        }

        /// <summary>Runs StreetDresser.Dress(layout, parent) when it exists and WorldBuilder did not already call it.</summary>
        public static void StreetDress(WorldLayoutDef layout, WorldView view)
        {
            var t = Find("StreetDresser");
            var dress = t?.GetMethod("Dress", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(WorldLayoutDef), typeof(Transform) }, null);
            if (dress == null) return;
            if (view.root.Find("Static/StreetDressing") != null || view.root.Find("StreetDressing") != null || view.root.Find("Static/Dressing") != null) return;
            var parent = Prims.Empty(view.root, "StreetDressingPreview", Vector3.zero).transform;
            dress.Invoke(null, new object[] { layout, parent });
            if (parent.childCount == 0) UnityEngine.Object.DestroyImmediate(parent.gameObject);
        }
    }
}
