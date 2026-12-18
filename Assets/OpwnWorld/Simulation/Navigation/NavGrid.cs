using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public struct NavPoint
    {
        public float x, z;
        public NavPoint(float x, float z) { this.x = x; this.z = z; }
    }

    /// <summary>
    /// Walkability grid (1 cell = 1 m) with weighted A*. Engine-independent: the Unity layer only follows the waypoints.
    /// Roads cost more than sidewalks, so people prefer sidewalks and crosswalks without any scripting.
    /// </summary>
    public class NavGrid
    {
        public readonly int width, depth;
        readonly byte[] cost;   // 0 = blocked

        public NavGrid(int width, int depth)
        {
            this.width = width;
            this.depth = depth;
            cost = new byte[width * depth];
        }

        public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < width && z < depth;
        public int Cost(int x, int z) => InBounds(x, z) ? cost[z * width + x] : 0;
        public bool Walkable(int x, int z) => Cost(x, z) > 0;
        public void SetCost(int x, int z, int c) { if (InBounds(x, z)) cost[z * width + x] = (byte)c; }

        public void Fill(int x, int z, int w, int d, int c)
        {
            for (int j = z; j < z + d; j++)
                for (int i = x; i < x + w; i++) SetCost(i, j, c);
        }

        /// <summary>Closest walkable cell to (x,z), searching outwards in rings.</summary>
        public bool NearestWalkable(ref int x, ref int z, int maxRadius = 6)
        {
            x = Math.Max(0, Math.Min(width - 1, x));
            z = Math.Max(0, Math.Min(depth - 1, z));
            if (Walkable(x, z)) return true;
            for (int r = 1; r <= maxRadius; r++)
            {
                int bestX = -1, bestZ = -1, best = int.MaxValue;
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                        int nx = x + dx, nz = z + dz;
                        if (!Walkable(nx, nz)) continue;
                        int dist = dx * dx + dz * dz;
                        if (dist < best) { best = dist; bestX = nx; bestZ = nz; }
                    }
                if (bestX >= 0) { x = bestX; z = bestZ; return true; }
            }
            return false;
        }

        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        // Scratch buffers reused between searches (no per-path allocations beyond the result).
        int[] gScore, cameFrom, heap, heapPos;
        int heapCount;
        int searchId;
        int[] visited;

        void EnsureBuffers()
        {
            if (gScore != null) return;
            int n = width * depth;
            gScore = new int[n]; cameFrom = new int[n]; heap = new int[n]; heapPos = new int[n]; visited = new int[n];
        }

        int[] fScore;

        /// <summary>Path between two world positions as cell-centre waypoints, smoothed. Null when unreachable.</summary>
        public List<NavPoint> FindPath(float sx, float sz, float tx, float tz)
        {
            int x0 = (int)Math.Floor(sx), z0 = (int)Math.Floor(sz), x1 = (int)Math.Floor(tx), z1 = (int)Math.Floor(tz);
            if (!NearestWalkable(ref x0, ref z0) || !NearestWalkable(ref x1, ref z1)) return null;
            EnsureBuffers();
            if (fScore == null) fScore = new int[width * depth];
            searchId++;
            heapCount = 0;
            int start = z0 * width + x0, goal = z1 * width + x1;
            gScore[start] = 0;
            cameFrom[start] = -1;
            visited[start] = searchId;
            fScore[start] = Heuristic(x0, z0, x1, z1);
            Push(start);
            bool found = start == goal;
            while (heapCount > 0 && !found)
            {
                int cur = Pop();
                if (cur == goal) { found = true; break; }
                int cx = cur % width, cz = cur / width;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], nz = cz + DZ[k];
                    if (!Walkable(nx, nz)) continue;
                    if (k >= 4 && (!Walkable(cx + DX[k], cz) || !Walkable(cx, cz + DZ[k]))) continue; // no corner cutting
                    int ni = nz * width + nx;
                    int step = cost[ni] * (k >= 4 ? 14 : 10);
                    int g = gScore[cur] + step;
                    if (visited[ni] == searchId && g >= gScore[ni]) continue;
                    bool isNew = visited[ni] != searchId;
                    visited[ni] = searchId;
                    gScore[ni] = g;
                    cameFrom[ni] = cur;
                    fScore[ni] = g + Heuristic(nx, nz, x1, z1);
                    if (isNew || heapPos[ni] < 0) Push(ni); else SiftUp(heapPos[ni]);
                }
            }
            if (!found) return null;
            var cells = new List<int>();
            for (int c = goal; c != -1; c = cameFrom[c]) cells.Add(c);
            cells.Reverse();
            var path=Smooth(cells);
            // A path consumer may only omit the centre of the initial cell if the actual
            // sub-cell start has an unobstructed corridor to the second waypoint.
            if(path.Count>1 && !Corridor(sx,sz,path[1].x,path[1].z))
                path.Insert(0,new NavPoint(sx,sz));
            return path;
        }

        int Heuristic(int x, int z, int tx, int tz)
        {
            int dx = Math.Abs(x - tx), dz = Math.Abs(z - tz);
            return 80 * (dx + dz) - 48 * Math.Min(dx, dz);   // octile distance with the minimum cell cost (8)
        }

        void Push(int node)
        {
            heap[heapCount] = node;
            heapPos[node] = heapCount;
            SiftUp(heapCount++);
        }

        int Pop()
        {
            int top = heap[0];
            heapPos[top] = -1;
            heapCount--;
            if (heapCount > 0)
            {
                heap[0] = heap[heapCount];
                heapPos[heap[0]] = 0;
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < heapCount && fScore[heap[l]] < fScore[heap[m]]) m = l;
                    if (r < heapCount && fScore[heap[r]] < fScore[heap[m]]) m = r;
                    if (m == i) break;
                    Swap(i, m);
                    i = m;
                }
            }
            return top;
        }

        void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (fScore[heap[i]] >= fScore[heap[parent]]) break;
                Swap(i, parent);
                i = parent;
            }
        }

        void Swap(int a, int b)
        {
            int t = heap[a]; heap[a] = heap[b]; heap[b] = t;
            heapPos[heap[a]] = a; heapPos[heap[b]] = b;
        }

        /// <summary>String-pulling: drops intermediate waypoints when a straight walk between two cells stays on equally cheap ground.</summary>
        List<NavPoint> Smooth(List<int> cells)
        {
            var result = new List<NavPoint>();
            int i = 0;
            result.Add(Center(cells[0]));
            while (i < cells.Count - 1)
            {
                int j = cells.Count - 1;
                while (j > i + 1 && !ClearLine(cells[i], cells[j])) j--;
                result.Add(Center(cells[j]));
                i = j;
            }
            return result;
        }

        NavPoint Center(int cell) => new NavPoint(cell % width + 0.5f, cell / width + 0.5f);

        bool ClearLine(int a, int b)
        {
            float ax = a % width + 0.5f, az = a / width + 0.5f, bx = b % width + 0.5f, bz = b / width + 0.5f;
            return Corridor(ax,az,bx,bz,Math.Max(cost[a],cost[b]));
        }

        bool Corridor(float ax,float az,float bx,float bz,int limit=255)
        {
            float dx = bx - ax, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if(len<.001f) return Pass(ax,az,limit);
            int steps = (int)(len * 5) + 1;
            // Each sample covers half a stride on either side, including the small
            // triangular intersections a point sample can miss at oblique corners.
            float margin=.211f+len/(2*steps);
            float px = -dz / len * 0.3f, pz = dx / len * 0.3f;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float x = ax + dx * t, z = az + dz * t;
                if (!Fits(x,z,margin) || !Pass(x, z, limit) || !Pass(x + px, z + pz, limit) || !Pass(x - px, z - pz, limit)) return false;
            }
            return true;
        }

        public bool CanStand(float x,float z) => Fits(x,z,.21f);

        bool Fits(float x,float z,float r)
        {
            return Pass(x-r,z-r,255) && Pass(x+r,z-r,255) && Pass(x-r,z+r,255) && Pass(x+r,z+r,255);
        }

        bool Pass(float x, float z, int limit)
        {
            int c = Cost((int)Math.Floor(x), (int)Math.Floor(z));
            return c > 0 && c <= limit;
        }
    }
}
