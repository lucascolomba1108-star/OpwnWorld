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

        /// <summary>Every furniture type on a grid. Returns the size of the floor used (zero when there is no FurnitureBuilder).</summary>
        public static Vector2 FurnitureShowcase(Transform root)
        {
            var t = Find("FurnitureBuilder");
            var build = t?.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            if (build == null) return Vector2.zero;
            var types = Types(t, BaseFurniture);
            int perRow = Mathf.CeilToInt(Mathf.Sqrt(types.Length));
            const float cell = 3.2f;
            for (int i = 0; i < types.Length; i++)
            {
                var size = Footprint(t, types[i]);
                float x = (i % perRow) * cell + cell * 0.5f, z = (i / perRow) * cell + cell * 0.5f;
                var holder = Prims.Empty(root, types[i], new Vector3(x, 0f, z)).transform;
                var accent = Color.HSVToRGB(Prims.Hash(i, 3f, 1), 0.45f, 0.9f);
                build.Invoke(null, new object[] { holder, types[i], size.x, size.y, i % 4 == 0 ? "player" : "", accent, x, z });
                Prims.Text(root, "Label", types[i], new Vector3(x, 0.02f, z - cell * 0.5f + 0.25f), Quaternion.Euler(90f, 0f, 0f), 0.22f, new Color(0.2f, 0.2f, 0.2f));
            }
            return new Vector2(perRow * cell, Mathf.CeilToInt(types.Length / (float)perRow) * cell);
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
