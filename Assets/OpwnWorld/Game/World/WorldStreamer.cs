using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Keeps the world built only around the camera focus. Chunks within <see cref="GraphicsQuality.StreamRadius"/> are
    /// built nearest first, a few milliseconds per frame (<see cref="GraphicsQuality.BuildBudgetMs"/>); chunks that fall
    /// well outside it are destroyed with their meshes, colliders and tap targets. When the focus jumps (start of a
    /// session, a bus ride, a teleport) the chunks right around it are built at once so the player never stands in a hole.
    /// Lives on the world root, so it goes away with the world.
    /// </summary>
    public class WorldStreamer : MonoBehaviour
    {
        WorldView view;
        System.Func<Vector3> focusSource;
        IEnumerator building;
        int buildingX, buildingZ;
        Vector3 lastFocus;
        bool hasFocus;
        readonly List<WorldView.Chunk> scratch = new List<WorldView.Chunk>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        /// <summary>Ground point the world is currently built around.</summary>
        public Vector3 Focus => lastFocus;
        /// <summary>True while chunks inside the radius are still missing.</summary>
        public bool Busy { get; private set; }

        public static WorldStreamer Attach(WorldView view, System.Func<Vector3> focus)
        {
            var s = view.root.gameObject.AddComponent<WorldStreamer>();
            s.view = view;
            s.focusSource = focus;
            view.streamer = s;
            return s;
        }

        /// <summary>Builds (or finishes) one chunk right now.</summary>
        public void BuildNow(int cx, int cz)
        {
            if (building != null && buildingX == cx && buildingZ == cz)
            {
                while (building.MoveNext()) { }
                building = null;
                return;
            }
            if (view.GetChunk(cx, cz) == null) WorldBuilder.BuildChunkNow(view, cx, cz);
        }

        /// <summary>
        /// Throws away every chunk (except one holding the building the player is in) so they are built again with the
        /// current quality settings, nearest first.
        /// </summary>
        public void RebuildAll()
        {
            scratch.Clear();
            foreach (var c in view.Chunks) if (!HasOpenBuilding(c)) scratch.Add(c);
            if (building != null) building = null;
            foreach (var c in scratch) WorldBuilder.ReleaseChunk(view, c.cx, c.cz);
            hasFocus = false;   // next frame counts as a jump: the chunks around the player come back at once
        }

        /// <summary>Builds every chunk within <paramref name="radius"/> of a point right now (loading screens, tests).</summary>
        public void LoadAround(Vector3 point, float radius)
        {
            SetFocus(point);
            // Include a boundary chunk even when the circle is tangent to its far edge.
            view.ChunkAt(point.x - radius, point.z - radius, out int x0, out int z0);
            view.ChunkAt(point.x + radius, point.z + radius, out int x1, out int z1);
            for (int z = z0 - 1; z <= z1; z++)
                for (int x = x0 - 1; x <= x1; x++)
                    if (view.ChunkExists(x, z) && Distance(x, z, point) <= radius) BuildNow(x, z);
        }

        void SetFocus(Vector3 p)
        {
            lastFocus = new Vector3(p.x, 0f, p.z);
            hasFocus = true;
            OutdoorAmbient.SetFocus(lastFocus);
        }

        float Distance(int cx, int cz, Vector3 p)
        {
            float s = view.ChunkSize;
            float dx = Mathf.Max(0f, Mathf.Max(cx * s - p.x, p.x - (cx + 1) * s));
            float dz = Mathf.Max(0f, Mathf.Max(cz * s - p.z, p.z - (cz + 1) * s));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>True when a ground point is close enough to the focus for people and cars to be shown there.</summary>
        public bool IsNear(float x, float z, float radius)
        {
            if (!hasFocus) return true;
            float dx = x - lastFocus.x, dz = z - lastFocus.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        void Update()
        {
            if (view == null || view.root == null || focusSource == null) return;
            Vector3 focus = focusSource();
            bool jumped = !hasFocus || (new Vector2(focus.x - lastFocus.x, focus.z - lastFocus.z)).sqrMagnitude > view.ChunkSize * view.ChunkSize;
            SetFocus(focus);
            float radius = GraphicsQuality.StreamRadius;

            // A jump: the chunks right around the new focus first, all at once.
            if (jumped) LoadAround(focus, view.ChunkSize * 0.5f);
            else
            {
                view.ChunkAt(focus.x, focus.z, out int fx, out int fz);
                var here = view.GetChunk(fx, fz);
                if ((here == null || !here.ready) && view.ChunkExists(fx, fz)) BuildNow(fx, fz);
            }

            // Release what is well outside the radius (a margin avoids building and destroying the same chunk back and forth).
            scratch.Clear();
            foreach (var c in view.Chunks)
                if (c.ready && Distance(c.cx, c.cz, focus) > radius + view.ChunkSize * 0.75f && !HasOpenBuilding(c)) scratch.Add(c);
            foreach (var c in scratch) WorldBuilder.ReleaseChunk(view, c.cx, c.cz);

            // Build the nearest missing chunks within the frame budget.
            clock.Reset();
            clock.Start();
            Busy = false;
            while (clock.Elapsed.TotalMilliseconds < GraphicsQuality.BuildBudgetMs)
            {
                if (building == null && !PickNext(focus, radius)) break;
                if (!building.MoveNext()) building = null;
                Busy = true;
            }
            clock.Stop();
        }

        bool HasOpenBuilding(WorldView.Chunk c)
        {
            foreach (var id in c.buildings)
                if (view.buildings.TryGetValue(id, out var b) && b != null && b.Cutaway) return true;
            return false;
        }

        bool PickNext(Vector3 focus, float radius)
        {
            float best = float.MaxValue;
            int bx = 0, bz = 0;
            view.ChunkAt(focus.x - radius, focus.z - radius, out int x0, out int z0);
            view.ChunkAt(focus.x + radius, focus.z + radius, out int x1, out int z1);
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    if (!view.ChunkExists(cx, cz) || view.GetChunk(cx, cz) != null) continue;
                    float d = Distance(cx, cz, focus);
                    if (d <= radius && d < best) { best = d; bx = cx; bz = cz; }
                }
            if (best == float.MaxValue) return false;
            buildingX = bx; buildingZ = bz;
            building = WorldBuilder.BuildChunk(view, bx, bz);
            return true;
        }
    }
}
