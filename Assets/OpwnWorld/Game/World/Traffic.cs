using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>A point where two lanes cross: a car may leave one for the other there.</summary>
    public struct TrafficNode
    {
        public float s;          // distance along this lane
        public int lane;         // the crossing lane
        public float otherS;     // distance along the crossing lane
    }

    /// <summary>One direction of a street, as a straight line cars follow (keep right).</summary>
    public class TrafficLane
    {
        public Vector2 start, dir;
        public float length;
        public bool entersAtEdge, exitsAtEdge;   // begins / ends at the border of the district: cars come from and leave to the rest of the city
        public readonly List<TrafficNode> nodes = new List<TrafficNode>();

        public Vector2 At(float s) => start + dir * s;
    }

    /// <summary>
    /// The lanes of a district, derived from its road zones: two per street, minus the one taken by cars parked along
    /// the kerb. Pure geometry, shared by the game and by the preview export.
    /// </summary>
    public static class TrafficNetwork
    {
        /// <summary>A lane is unusable when a parked car stands closer than this to its line (metres).</summary>
        const float ParkedClearance = 1.9f;

        public static List<TrafficLane> Build(WorldLayoutDef layout)
        {
            var lanes = new List<TrafficLane>();
            var parked = new List<PropDef>();
            foreach (var prop in layout.props) if (prop.type == "car") parked.Add(prop);
            foreach (var zone in layout.zones)
            {
                if (zone.kind != "road") continue;
                bool horizontal = zone.w >= zone.d;
                float lo = horizontal ? zone.z : zone.x, width = horizontal ? zone.d : zone.w;
                float from = horizontal ? zone.x : zone.z, span = horizontal ? zone.w : zone.d;
                if (span < 12f || width < 3.5f) continue;
                for (int side = 0; side < 2; side++)
                {
                    // Keep right: +X runs along the low-z side of the street, +Z along the high-x side.
                    bool forward = horizontal ? side == 0 : side == 1;
                    float across = lo + width * (side == 0 ? 0.27f : 0.73f);
                    if (Blocked(parked, zone, horizontal, across)) continue;
                    var lane = new TrafficLane { length = span };
                    float begin = forward ? from : from + span;
                    lane.start = horizontal ? new Vector2(begin, across) : new Vector2(across, begin);
                    lane.dir = horizontal ? new Vector2(forward ? 1f : -1f, 0f) : new Vector2(0f, forward ? 1f : -1f);
                    float limit = horizontal ? layout.width : layout.depth;
                    float end = forward ? from + span : from;
                    lane.entersAtEdge = begin <= 0.5f || begin >= limit - 0.5f;
                    lane.exitsAtEdge = end <= 0.5f || end >= limit - 0.5f;
                    lanes.Add(lane);
                }
            }
            for (int a = 0; a < lanes.Count; a++)
                for (int b = a + 1; b < lanes.Count; b++)
                {
                    var la = lanes[a]; var lb = lanes[b];
                    if (Mathf.Abs(Vector2.Dot(la.dir, lb.dir)) > 0.01f) continue;   // only perpendicular lanes cross
                    // The crossing point lies on la's line and on lb's line.
                    Vector2 p = Mathf.Abs(la.dir.x) > 0.5f ? new Vector2(lb.start.x, la.start.y) : new Vector2(la.start.x, lb.start.y);
                    float sa = Vector2.Dot(p - la.start, la.dir), sb = Vector2.Dot(p - lb.start, lb.dir);
                    if (sa < 0f || sa > la.length || sb < 0f || sb > lb.length) continue;
                    la.nodes.Add(new TrafficNode { s = sa, lane = b, otherS = sb });
                    lb.nodes.Add(new TrafficNode { s = sb, lane = a, otherS = sa });
                }
            foreach (var lane in lanes) lane.nodes.Sort((x, y) => x.s.CompareTo(y.s));
            return lanes;
        }

        static bool Blocked(List<PropDef> parked, ZoneDef road, bool horizontal, float across)
        {
            foreach (var p in parked)
            {
                if (p.x < road.x - 0.5f || p.x > road.x + road.w + 0.5f || p.z < road.z - 0.5f || p.z > road.z + road.d + 0.5f) continue;
                if (Mathf.Abs((horizontal ? p.z : p.x) - across) < ParkedClearance) return true;
            }
            return false;
        }

        public static float TotalLength(List<TrafficLane> lanes)
        {
            float total = 0f;
            foreach (var lane in lanes) total += lane.length;
            return total;
        }
    }

    /// <summary>
    /// Cars driving through the district the player is in. They enter from the edges of the map, keep to their lane,
    /// turn at crossings, keep their distance, give way at junctions and stop for people on the street. Purely visual:
    /// the simulation does not know about them. Fewer cars drive at night.
    /// </summary>
    public class TrafficManager : MonoBehaviour
    {
        public static bool Enabled = true;
        /// <summary>Metres of lane per car at the busiest hour.</summary>
        public static float MetresPerCar = 55f;
        public static int MaxCars = 14;

        const float CruiseSpeed = 6.5f, Accel = 4.5f, Brake = 13f;
        const float CarLength = 4.2f, TurnRadius = 2.3f;
        /// <summary>Crossings: a leaving car blocks within JunctionRadius, a coming one within ApproachRadius; waiting cars stop StopLine short.</summary>
        const float JunctionRadius = 4.2f, ApproachRadius = 10f, StopLine = 5.2f;

        class Car
        {
            public Transform root;
            public int lane;
            public float s, speed, cruise;
            public int nextNode;
            // Turning: a quarter circle from one lane onto another.
            public bool turning;
            public int toLane;
            public float toS, arc;
            public Vector2 arcStart, fromDir, toDir;
            public Vector2 pos, heading;
            public float radius, halfAxis, reverse;
            public float waited, push;   // seconds standing still; seconds left of going through after a long wait
        }

        /// <summary>Hour of the day (0..24); null = always busy.</summary>
        public System.Func<float> Hour;
        /// <summary>Fills the list with where people are standing or walking; null = nobody.</summary>
        public System.Action<List<Vector3>> People;
        WorldView view;
        List<TrafficLane> lanes = new List<TrafficLane>();
        readonly List<Car> cars = new List<Car>();
        readonly List<int> entries = new List<int>();
        readonly List<Vector3> people = new List<Vector3>();
        float totalLength, spawnTimer;
        int serial;
        System.Random random = new System.Random(7);

        /// <summary>Creates the traffic of a freshly built district (destroyed together with it).</summary>
        public static TrafficManager Create(WorldView view, WorldLayoutDef layout, System.Func<float> hour, System.Action<List<Vector3>> people)
        {
            if (view == null || view.dynamicRoot == null) return null;
            var go = new GameObject("Traffic");
            go.transform.SetParent(view.dynamicRoot, false);
            var manager = go.AddComponent<TrafficManager>();
            manager.Hour = hour;
            manager.People = people;
            manager.view = view;
            manager.CollectPeople();
            manager.Setup(layout);
            return manager;
        }

        /// <summary>For the preview export: the cars of a busy hour standing where they would be driving.</summary>
        public static int SpawnPreview(WorldLayoutDef layout, WorldView view, Transform parent)
        {
            var go = new GameObject("Traffic");
            go.transform.SetParent(parent, false);
            var manager = go.AddComponent<TrafficManager>();
            manager.view = view;
            manager.CollectPeople();
            manager.Setup(layout);
            return manager.cars.Count;
        }

        void Setup(WorldLayoutDef layout)
        {
            lanes = TrafficNetwork.Build(layout);
            totalLength = TrafficNetwork.TotalLength(lanes);
            entries.Clear();
            for (int i = 0; i < lanes.Count; i++) if (lanes[i].entersAtEdge) entries.Add(i);
            random = new System.Random(unchecked((int)Rng.StableHash(layout.id)) ^ 0x5EED);
            if (lanes.Count == 0 || !Enabled) return;
            // Start with the street already in motion: cars spread over the lanes (only around the player on a streamed map).
            int wanted = Wanted();
            int guard = 0;
            while (cars.Count < wanted && guard++ < wanted * 40)
            {
                int lane = random.Next(lanes.Count);
                float s = (float)random.NextDouble() * Mathf.Max(0f, lanes[lane].length - 8f) + 4f;
                if (Focused && !Near(lanes[lane].At(s), Radius)) continue;
                if (Free(lane, s, 9f) && !NearNode(lanes[lane], s)) Spawn(lane, s);
            }
        }

        // ---- around the player: on a streamed world cars exist only within the tier's people radius of the focus.

        bool Focused => view != null && view.streamer != null;
        static float Radius => GraphicsQuality.PeopleRadius * 1.2f;
        Vector3 nearFocus;
        float nearLength = -1f;

        bool Near(Vector2 p, float radius)
        {
            var f = view.streamer.Focus;
            float dx = p.x - f.x, dz = p.y - f.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>Lane length within the radius of the focus (sampled every 4 m, refreshed when the focus moves).</summary>
        float LengthNearFocus()
        {
            var f = view.streamer.Focus;
            if (nearLength >= 0f && (f - nearFocus).sqrMagnitude < 64f) return nearLength;
            nearFocus = f;
            nearLength = 0f;
            foreach (var lane in lanes)
                for (float s = 2f; s < lane.length; s += 4f)
                    if (Near(lane.At(s), Radius)) nearLength += 4f;
            return nearLength;
        }

        /// <summary>A free spot on a lane in the outer part of the radius (cars appear out of the player's sight).</summary>
        void SpawnAroundFocus()
        {
            for (int tries = 0; tries < 8; tries++)
            {
                int lane = random.Next(lanes.Count);
                float s = (float)random.NextDouble() * Mathf.Max(0f, lanes[lane].length - 8f) + 4f;
                var p = lanes[lane].At(s);
                if (!Near(p, Radius) || Near(p, Radius * 0.6f)) continue;
                if (Free(lane, s, 12f) && !NearNode(lanes[lane], s)) { Spawn(lane, s); return; }
            }
        }

        bool NearNode(TrafficLane lane, float s)
        {
            foreach (var n in lane.nodes) if (Mathf.Abs(n.s - s) < 6f) return true;
            return false;
        }

        /// <summary>How many cars the hour calls for: busy by day, a few in the evening, almost none late at night.</summary>
        int Wanted()
        {
            if (lanes.Count == 0) return 0;
            float busy = 1f;
            if (Hour != null)
            {
                float hour = Hour();
                busy = hour < 5f ? 0.15f : hour < 7f ? 0.5f : hour < 20f ? 1f : hour < 23f ? 0.55f : 0.25f;
            }
            int most = Mathf.Min(MaxCars, GraphicsQuality.MaxCars);
            float length = Focused ? LengthNearFocus() : totalLength;
            if (Focused && length <= 0f) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(length / MetresPerCar * busy), busy > 0.2f ? Mathf.Min(2, most) : 1, most);
        }

        bool Free(int lane, float s, float gap, Car self = null)
        {
            Vector2 point = lanes[lane].At(s);
            foreach(var p in people)
                if((new Vector2(p.x,p.z)-point).sqrMagnitude<9f) return false;
            foreach (var c in cars)
            {
                if (c == self) continue;
                if ((c.pos - point).sqrMagnitude < CarLength * CarLength) return false;
                if ((c.turning ? c.toLane : c.lane) == lane && Mathf.Abs((c.turning ? c.toS : c.s) - s) < gap) return false;
            }
            return true;
        }

        void Spawn(int laneIndex, float s)
        {
            var lane = lanes[laneIndex];
            Vector2 p = lane.At(s);
            var root = new GameObject("car_" + serial).transform;
            root.SetParent(transform, false);
            // Keep paint independent of body shape.
            int variant = serial%29 == 10 ? PropBuilder.Supercar : serial%7 == 1 ? PropBuilder.Motorcycle : serial%11 == 5 ? PropBuilder.Luxury : serial%4;
            PropBuilder.BuildVehicle(root, variant, Prims.Hash(3.7f + serial * 7.31f, 1.3f + serial * 3.17f, 1), GraphicsQuality.PropDetail, true);
            serial++;
            var car = new Car { root = root, lane = laneIndex, s = s, cruise = CruiseSpeed * (0.85f + (float)random.NextDouble() * 0.3f), pos = p, heading = lane.dir };
            car.radius = variant == PropBuilder.Motorcycle ? .34f : .86f;
            car.halfAxis = variant == PropBuilder.Motorcycle ? .75f : 1.09f;
            car.speed = car.cruise;
            car.nextNode = FirstNode(lane, s);
            cars.Add(car);
            Place(car);
        }

        static int FirstNode(TrafficLane lane, float s)
        {
            for (int i = 0; i < lane.nodes.Count; i++) if (lane.nodes[i].s - TurnRadius >= s) return i;
            return lane.nodes.Count;
        }

        void Place(Car car)
        {
            float y = view != null ? view.GroundHeight(car.pos.x, car.pos.y) : 0f;
            car.root.localPosition = new Vector3(car.pos.x, y, car.pos.y);
            car.root.localRotation = Quaternion.LookRotation(new Vector3(car.heading.x, 0f, car.heading.y), Vector3.up);
        }

        void Update()
        {
            if (Enabled) Step(Mathf.Min(Time.deltaTime, 0.1f));
        }

        /// <summary>
        /// Runs the traffic of a district by itself for a while and reports how it behaved (cars that came and went,
        /// the longest anyone stood still, the closest two cars got). Used by the export tool to check the rules
        /// without the engine.
        /// </summary>
        public static string SelfTest(WorldLayoutDef layout, float seconds, float wetness = 0)
        {
            var go = new GameObject("TrafficTest");
            var m = go.AddComponent<TrafficManager>();
            m.Setup(layout);
            m.Wetness = wetness;
            int start = m.cars.Count, turns = 0;
            float closest = 99f, longestStop = 0f;
            var stopped = new Dictionary<Car, float>();
            var wasTurning = new HashSet<Car>();
            const float dt = 1f / 30f;
            for (float t = 0f; t < seconds; t += dt)
            {
                m.Step(dt);
                for (int i = 0; i < m.cars.Count; i++)
                {
                    var c = m.cars[i];
                    stopped.TryGetValue(c, out float still);
                    still = c.speed < 0.05f ? still + dt : 0f;
                    stopped[c] = still;
                    if (still > longestStop) longestStop = still;
                    if (c.turning && wasTurning.Add(c)) turns++;
                    if (!c.turning) wasTurning.Remove(c);
                    for (int j = i + 1; j < m.cars.Count; j++) closest = Mathf.Min(closest, (c.pos - m.cars[j].pos).magnitude);
                }
            }
            int stuck = 0;
            foreach (var c in m.cars) if (stopped.TryGetValue(c, out float still) && still > 20f) stuck++;
            return m.lanes.Count + " lanes, " + Mathf.RoundToInt(m.totalLength) + " m, cars " + start + " -> " + m.cars.Count + ", spawned " + m.serial
                 + ", turns " + turns + ", closest " + closest.ToString("0.0") + " m, longest stop " + longestStop.ToString("0.0") + " s, stuck now " + stuck;
        }

        public float Wetness { get; set; }

        public void Step(float dt)
        {
            if (lanes.Count == 0 || dt <= 0f) return;

            CollectPeople();

            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var car = cars[i];
                if (car.reverse > 0)
                {
                    float back = Mathf.Min(car.reverse, dt * 1.2f);
                    car.reverse -= back;
                    if (car.s > back && !BumperContact(car, -back))
                    {
                        car.s -= back;
                        car.pos = lanes[car.lane].At(car.s);
                        Place(car);
                    }
                    else car.reverse = 0;
                    continue;
                }
                float target = Mathf.Min(car.cruise * (1f - .24f * Wetness), Mathf.Max(0f, Clearance(car, i)) * 1.6f);
                if (car.turning) target = Mathf.Min(target, car.cruise * 0.55f);
                car.speed = Mathf.MoveTowards(car.speed, target, (target < car.speed ? Brake : Accel) * dt);
                if (car.speed > 0 && BumperContact(car, car.speed * dt)) car.speed = 0;
                if (!car.turning && car.waited > 2 && car.speed < .1f && BumperContact(car, .35f))
                {
                    car.reverse = 1.8f;
                    car.waited = car.speed = 0;
                    continue;
                }
                car.waited = car.speed < 0.1f ? car.waited + dt : 0f;
                if (car.push > 0f) car.push -= dt;
                else if (car.waited > 5f) { car.push = 3f; car.waited = 0f; }
                if (!Advance(car, car.speed * dt) || (Focused && !Near(car.pos, Radius * 1.25f))) { Destroy(car.root.gameObject); cars.RemoveAt(i); continue; }
                Place(car);
            }

            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                spawnTimer = 0.8f + (float)random.NextDouble() * 1.6f;
                if (cars.Count < Wanted())
                {
                    if (Focused) SpawnAroundFocus();
                    else if (entries.Count > 0)
                    {
                        int lane = entries[random.Next(entries.Count)];
                        if (Free(lane, 0f, 12f)) Spawn(lane, 0f);
                    }
                }
            }
        }

        // Sweep the front bumper against the other vehicles' longitudinal capsules.
        // A car already touching can pull away, including on a bend.
        static float Gap(Car car, Vector3 person, float step=0)
        {
            var center=car.pos+car.heading*step;
            var heading=car.heading;
            if(car.turning && step>0)
            {
                float angle=Mathf.Min(Mathf.PI*.5f,(car.arc+step)/TurnRadius);
                float sin=Mathf.Sin(angle), cos=Mathf.Cos(angle);
                center=car.arcStart+(car.fromDir*sin+car.toDir*(1-cos))*TurnRadius;
                heading=car.fromDir*cos+car.toDir*sin;
            }
            return StreetFootprint.Clearance(person.x-center.x,person.z-center.y,
                heading.x,heading.y,car.halfAxis+car.radius+.15f,car.radius+.08f);
        }

        public bool BlocksWalk(Vector3 from,Vector3 to)
        {
            foreach(var car in cars)
            {
                float gap=Gap(car,to);
                if(gap<0 && gap<Gap(car,from)) return true;
            }
            return false;
        }

        bool BumperContact(Car car, float step)
        {
            foreach(var p in people)
            {
                float gap=Gap(car,p,step);
                if(gap<.1f && gap<Gap(car,p)) return true;
            }
            Vector2 nose = car.pos + car.heading * (step < 0 ? -car.halfAxis : car.halfAxis);
            Vector2 next = nose + car.heading * step;
            foreach (var other in cars)
            {
                if (other == car || (other.pos - car.pos).sqrMagnitude > 25f) continue;
                Vector2 delta = next - other.pos;
                float t = Mathf.Clamp(Vector2.Dot(delta, other.heading), -other.halfAxis, other.halfAxis);
                Vector2 normal = delta - other.heading * t;
                float r = car.radius + other.radius;
                if (normal.sqrMagnitude >= r * r || Vector2.Dot(normal, car.heading) * step >= 0) continue;
                return true;
            }
            return false;
        }

        void CollectPeople()
        {
            people.Clear();
            People?.Invoke(people);
        }

        /// <summary>Free road ahead of the car in metres (negative: too close already).</summary>
        float Clearance(Car car, int index)
        {
            float clear = 50f;
            int myLane = car.turning ? car.toLane : car.lane;
            float myS = car.turning ? car.toS : car.s;
            // The car in front on the same lane.
            for (int j = 0; j < cars.Count; j++)
            {
                if (j == index) continue;
                var o = cars[j];
                if ((o.turning ? o.toLane : o.lane) != myLane) continue;
                float gap = (o.turning ? o.toS : o.s) - myS;
                if (gap > 0f) clear = Mathf.Min(clear, gap - CarLength - 1.2f - Wetness * 1.4f);
            }
            // Any other car right in front of the bonnet (crossing, turning or merging). When two cars see each
            // other this way, the one that came first into the list moves on, so nobody waits for ever.
            bool assertive = car.push > 0f;   // waited long enough: goes through carefully instead of waiting for ever
            for (int j = 0; j < cars.Count; j++)
            {
                if (j == index) continue;
                var o = cars[j];
                if (!o.turning && !car.turning && o.lane == car.lane) continue;
                if (!o.turning && o.speed < 0.3f && BehindStopLine(o) && (car.pos - o.pos).sqrMagnitude > 20f) continue;   // waiting its turn out of the way
                float along = Ahead(car, o);
                if (along > 0f && !(index < j && Ahead(o, car) > 0f)) clear = Mathf.Min(clear, along - CarLength - 0.3f);
            }
            // People on the street ahead.
            Vector2 side = new Vector2(-car.heading.y, car.heading.x);
            for (int k = 0; k < people.Count; k++)
            {
                Vector2 rel = new Vector2(people[k].x - car.pos.x, people[k].z - car.pos.y);
                float along = Vector2.Dot(rel, car.heading);
                if (along > 0.3f && along < 9f && Mathf.Abs(Vector2.Dot(rel, side)) < 1.5f) clear = Mathf.Min(clear, along - 3.2f - car.speed * .12f - Wetness * .75f);
            }
            // Junction ahead: the car nearest to the crossing point goes first.
            if (!car.turning && !assertive)
            {
                var lane = lanes[car.lane];
                for (int n = car.nextNode; n < lane.nodes.Count; n++)
                {
                    float dist = lane.nodes[n].s - car.s;
                    if (dist > ApproachRadius + StopLine) break;
                    if (dist < 1.6f) continue;   // already on the crossing: clear it
                    Vector2 point = lane.At(lane.nodes[n].s);
                    for (int j = 0; j < cars.Count; j++)
                    {
                        if (j == index) continue;
                        var o = cars[j];
                        if (!o.turning && Mathf.Abs(Vector2.Dot(lanes[o.lane].dir, lane.dir)) > 0.5f) continue;   // same street: no conflict
                        Vector2 to = point - o.pos;
                        float od = to.magnitude;
                        // Cars coming to the crossing count from further away than cars already leaving it.
                        bool coming = o.turning || Vector2.Dot(to, o.heading) > 0f;
                        if (od > (coming ? ApproachRadius : JunctionRadius)) continue;
                        if (od < dist || (Mathf.Abs(od - dist) < 0.01f && j < index)) clear = Mathf.Min(clear, dist - StopLine);
                    }
                }
            }
            return clear;
        }

        /// <summary>Distance to another car when it is inside the strip right ahead of this one; 0 when it is not.</summary>
        bool BehindStopLine(Car car)
        {
            var lane = lanes[car.lane];
            return car.nextNode < lane.nodes.Count && lane.nodes[car.nextNode].s - car.s > StopLine - 1f;
        }

        static float Ahead(Car car, Car other)
        {
            Vector2 rel = other.pos - car.pos;
            float along = Vector2.Dot(rel, car.heading);
            if (along < 0.5f || along > (car.turning ? 4.6f : 6.5f)) return 0f;
            return Mathf.Abs(rel.x * car.heading.y - rel.y * car.heading.x) < 1.85f ? along : 0f;
        }

        /// <summary>Moves the car along its lane or its turn. False when it has left the district.</summary>
        bool Advance(Car car, float step)
        {
            int guard = 0;
            while (step > 0f && guard++ < 4)
            {
                if (car.turning)
                {
                    float arcLength = Mathf.PI * 0.5f * TurnRadius;
                    float move = Mathf.Min(step, arcLength - car.arc);
                    // A turn may start midway through this very tick.
                    if(BumperContact(car,move)) { car.speed=0; return true; }
                    car.arc += move; step -= move;
                    float a = car.arc / TurnRadius;
                    Vector2 centre = car.arcStart + car.toDir * TurnRadius;
                    car.pos = centre + (car.fromDir * Mathf.Sin(a) - car.toDir * Mathf.Cos(a)) * TurnRadius;
                    car.heading = (car.fromDir * Mathf.Cos(a) + car.toDir * Mathf.Sin(a)).normalized;
                    car.toS += move * (2f * TurnRadius / arcLength) * 0.5f;
                    if (car.arc < arcLength - 0.0001f) return true;
                    car.turning = false;
                    car.lane = car.toLane;
                    var target = lanes[car.lane];
                    car.s = Vector2.Dot(car.pos - target.start, target.dir);
                    car.nextNode = FirstNode(target, car.s);
                    continue;
                }

                var lane = lanes[car.lane];
                // Decide at each crossing, a turn radius before it.
                if (car.nextNode < lane.nodes.Count && car.s + step >= lane.nodes[car.nextNode].s - TurnRadius)
                {
                    var node = lane.nodes[car.nextNode];
                    float toTurn = Mathf.Max(0f, node.s - TurnRadius - car.s);
                    if (WantsTurn(car, lane, node))
                    {
                        car.s += toTurn; step -= toTurn;
                        car.turning = true;
                        car.arc = 0f;
                        car.arcStart = lane.At(car.s);
                        car.fromDir = lane.dir;
                        car.toLane = node.lane;
                        car.toDir = lanes[node.lane].dir;
                        car.toS = node.otherS;
                        car.pos = car.arcStart;
                        continue;
                    }
                    car.nextNode++;
                    continue;
                }
                car.s += step; step = 0f;
                car.pos = lane.At(car.s);
                car.heading = lane.dir;
                if (car.s >= lane.length - (lane.exitsAtEdge ? 0f : 1.5f)) return false;
            }
            return true;
        }

        bool WantsTurn(Car car, TrafficLane lane, TrafficNode node)
        {
            var other = lanes[node.lane];
            float room = other.length - node.otherS;
            if (room < TurnRadius + 4f && !other.exitsAtEdge) return false;
            if (room < TurnRadius + 1f) return false;
            if (!Free(node.lane, node.otherS + TurnRadius, CarLength + 1.5f, car)) return false;
            // A street that ends here leaves no choice: take the last crossing that leads somewhere.
            if (!lane.exitsAtEdge)
            {
                bool laterChoice = false;
                for (int n = car.nextNode + 1; n < lane.nodes.Count; n++)
                {
                    var o = lanes[lane.nodes[n].lane];
                    if (o.length - lane.nodes[n].otherS >= TurnRadius + 4f || o.exitsAtEdge) { laterChoice = true; break; }
                }
                if (!laterChoice) return true;
            }
            return random.NextDouble() < 0.3;
        }
    }
}
