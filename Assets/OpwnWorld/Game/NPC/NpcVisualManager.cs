using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Visual presence of NPCs. The simulation says where each person is (a pure function of time); this manager shows
    /// avatars only for people in the visible region, hides those under a closed roof, and never simulates anyone off-map.
    /// </summary>
    public class NpcVisualManager : MonoBehaviour
    {
        class Avatar
        {
            public CharacterState npc;
            public GameObject go;
            public CharacterModel model;
            public PathMover mover;
            public float waveUntil;
            public string placeId = "";
            public long spotSeed = -1;
            public int age = -1;
            public bool leaving;
        }

        const float SyncInterval = 0.75f;
        const int WanderSlotMinutes = 25;

        GameController game;
        readonly Dictionary<string, Avatar> avatars = new Dictionary<string, Avatar>();
        readonly List<string> toRemove = new List<string>();
        float timer;
        string playerBuilding = "";
        string engagedNpc = "";
        string invited = "";

        // Reserve one avatar through streaming and schedule updates. The
        // simulation clock and the resident's actual job/home never change.
        public PathMover Invite(CharacterState npc,Vector3 destination)
        {
            if(!avatars.TryGetValue(npc.id,out var a))
            {
                a=Create(npc);
                avatars[npc.id]=a;
                a.go.SetActive(false);
            }
            invited=npc.id;
            a.leaving=false;
            a.mover.Stop();
            a.model.Seated=false;
            a.model.SetPose(CharacterPose.Stand);
            var map=game.Sim.world;
            var start=a.go.transform.position;
            if(!a.go.activeSelf || (start-destination).sqrMagnitude>36 ||
                map.PlaceAt(start.x,start.z)!=map.PlaceAt(destination.x,destination.z))
            {
                start=destination;
                foreach(var dir in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                {
                    var at=destination+dir*2.7f;
                    if(!map.grid.Walkable(Mathf.FloorToInt(at.x),Mathf.FloorToInt(at.z)) ||
                        map.PlaceAt(at.x,at.z)!=map.PlaceAt(destination.x,destination.z) ||
                        (at-game.Player.transform.position).sqrMagnitude<3) continue;
                    start=at;
                    break;
                }
                a.mover.Teleport(start.x,start.z);
            }
            a.go.SetActive(true);
            if(!a.mover.MoveTo(map,destination.x,destination.z)) a.mover.Teleport(destination.x,destination.z);
            return a.mover;
        }

        public void EndVisit()
        {
            if(invited=="") return;
            string id=invited;
            invited="";
            if(!avatars.TryGetValue(id,out var a)) return;
            a.mover.Stop();
            a.placeId="";
            a.spotSeed=-1;
            Sync(a.npc,false,game.Sim.Now,game.Sim.Now/WanderSlotMinutes,
                GameCalendar.MinuteOfDay(game.Sim.Now)<360 || GameCalendar.MinuteOfDay(game.Sim.Now)>=1320);
        }
        int detailTier = 1;

        public void Init(GameController controller)
        {
            game = controller;
            Resync(true);
        }

        /// <summary>Adds where every visible person stands (the traffic stops for them).</summary>
        public void CollectPositions(List<Vector3> into)
        {
            foreach (var kv in avatars)
                if (kv.Value.go != null && kv.Value.go.activeSelf) into.Add(kv.Value.go.transform.position);
        }

        public Transform AvatarOf(string npcId) => avatars.TryGetValue(npcId, out var a) ? a.go.transform : null;

        /// <summary>The NPC the player is talking to stops wandering and faces the player.</summary>
        public void Engage(string npcId)
        {
            if (avatars.TryGetValue(engagedNpc, out var previous) && previous.model != null)
                previous.model.SetPose(CharacterPose.Stand);
            if (game.Player != null && game.Player.Model.Pose == CharacterPose.Talk)
                game.Player.Model.SetPose(CharacterPose.Stand);
            engagedNpc = npcId ?? "";
            if (avatars.TryGetValue(engagedNpc, out var a))
            {
                a.mover.Stop();
                game.Player.Stop();
                a.model.SetPose(CharacterPose.Talk);
                game.Player.Model.SetPose(CharacterPose.Talk);
                Vector3 dir = game.Player.transform.position - a.go.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    a.model.Face(dir.normalized);
                    game.Player.Model.Face(-dir.normalized);
                }
            }
        }

        public void OnPlayerBuildingChanged(string placeId)
        {
            playerBuilding = placeId ?? "";
            if (game != null) UpdateVisibility();   // before Init (loading a save indoors) Resync applies it
        }

        /// <summary>
        /// Character detail follows the camera zoom: full meshes when zoomed in, medium at the normal play distance and
        /// cheap ones when the whole block is on screen. The band between two levels avoids flickering at the limits.
        /// </summary>
        int DetailFor(float orthoSize)
        {
            if (detailTier == 0) return orthoSize > 7.5f ? 1 : 0;
            if (detailTier == 1) return orthoSize < 6.8f ? 0 : orthoSize > 13f ? 2 : 1;
            return orthoSize < 12.2f ? 1 : 2;
        }

        void UpdateDetail()
        {
            if (game.Rig == null || game.Rig.Cam == null) return;
            detailTier = DetailFor(game.Rig.Cam.orthographicSize);
            // The player is always one step better than the crowd.
            if (game.Player != null && game.Player.Model != null) game.Player.Model.SetDetail(Mathf.Max(0, detailTier - 1));
            // Rebuilding a mesh is not free: at most two characters change per frame.
            int budget = 2;
            foreach (var kv in avatars)
            {
                var a = kv.Value;
                if (a.model == null || !a.go.activeSelf) continue;
                int wanted=detailTier;
                if(kv.Key==engagedNpc) wanted=0;
                else if(game.Player!=null && avatars.Count>=12)
                {
                    float d2=(a.go.transform.position-game.Player.transform.position).sqrMagnitude;
                    if(d2>(a.model.Detail==2?225:289)) wanted=2;
                    else if(d2>(a.model.Detail==1?64:100)) wanted=Mathf.Max(1,wanted);
                }
                wanted=Mathf.Max(wanted,GraphicsQuality.MinCharacterDetail);
                if(a.model.Detail==wanted) continue;
                a.model.SetDetail(wanted);
                if (--budget <= 0) break;
            }
        }

        float nextCourtesy;
        void UpdateCourtesy()
        {
            if (game.Player == null || Time.time < nextCourtesy) return;
            nextCourtesy = Time.time + .12f;
            foreach (var a in avatars.Values)
            {
                if (a.go == null || !a.go.activeSelf) continue;
                var delta = game.Player.transform.position - a.go.transform.position;
                bool ahead = delta.sqrMagnitude < 4f && Vector3.Dot(a.model.Visual.forward, delta) > .1f;
                a.mover.paceFactor = ahead ? Mathf.Clamp(delta.magnitude * .5f, .28f, 1f) : 1f;
                if (a.model.Pose == CharacterPose.Wave && Time.time > a.waveUntil) a.model.SetPose(CharacterPose.Stand);
            }
        }

        void Update()
        {
            if (game == null || game.Sim == null) return;
            UpdateDetail();
            UpdateCourtesy();
            // A whole town is not looked up in one frame: each tick handles one slice of the residents, so everybody
            // is still refreshed every SyncInterval but the cost never lands on a single frame.
            timer += Time.deltaTime;
            if (timer < SyncInterval / Slices) return;
            timer = 0f;
            ResyncSlice(slice);
            slice = (slice + 1) % Slices;
            UpdateVisibility();
            if (slice == 0) Greetings();
        }

        const int Slices = 8;
        int slice;

        void ResyncSlice(int which)
        {
            var sim = game.Sim;
            long now = sim.Now;
            long slot = now / WanderSlotMinutes;
            int hour = GameCalendar.MinuteOfDay(now) / 60;
            bool night = hour < 6 || hour >= 22;
            var people = sim.state.characters;
            for (int i = which; i < people.Count; i += Slices) Sync(people[i], false, now, slot, night);
        }

        /// <summary>Aligns avatars with the simulation. <paramref name="instant"/> teleports (after time jumps) instead of walking.</summary>
        public void Resync(bool instant)
        {
            var sim = game.Sim;
            var map = sim.world;
            long now = sim.Now;
            long slot = now / WanderSlotMinutes;
            int hour = GameCalendar.MinuteOfDay(now) / 60;
            bool night = hour < 6 || hour >= 22;

            foreach (var c in sim.state.characters) Sync(c, instant, now, slot, night);
            UpdateVisibility();
            if (!instant) Greetings();
        }

        void Sync(CharacterState c, bool instant, long now, long slot, bool night)
        {
            var sim = game.Sim;
            var map = sim.world;
            {
                if (c == sim.Player || c.id==invited) return;
                string place = c.alive ? sim.npcs.PlaceAt(c, now) : null;
                bool onMap = place != null && map.IsOnMap(place);
                avatars.TryGetValue(c.id, out var a);
                // Streamed world: only people around the player get an avatar; far ones are dropped at once.
                if (onMap && game.World != null && !game.World.IsNearPlace(place, GraphicsQuality.PeopleRadius))
                {
                    if (a != null) { Remove(a); avatars.Remove(c.id); }
                    return;
                }
                if (!onMap)
                {
                    if (a == null || a.leaving) return;
                    if (instant || !a.go.activeSelf) { Remove(a); avatars.Remove(c.id); }
                    else
                    {
                        // Walks to the bus stop and leaves the region.
                        a.leaving = true;
                        var at = a.go.transform.position;
                        var exit = map.Entry(map.NearestStop(at.x, at.z));
                        var gone = a;
                        if (!a.mover.MoveTo(map, exit.x, exit.z, () => { Remove(gone); avatars.Remove(gone.npc.id); })) { Remove(a); avatars.Remove(c.id); }
                    }
                    return;
                }
                if (a == null)
                {
                    // A crowded square does not need everybody drawn: strangers beyond the limit stay out of sight
                    // until somebody leaves. Family, friends and whoever the player is dealing with always appear.
                    if (avatars.Count >= GraphicsQuality.MaxPeople && c.id != engagedNpc && sim.Player.GetRelationship(c.id) == null) return;
                    a = Create(c);
                    avatars[c.id] = a;
                    var start = instant ? Spot(c, place, slot, night) : map.Outside(place);
                    a.mover.Teleport(start.x, start.z);
                    a.placeId = instant ? place : "";
                    a.spotSeed = instant ? slot : -1;
                }
                a.leaving = false;
                int age = c.AgeYears(sim.Today);
                if (age != a.age) { a.model.SetAge(age); a.age = age; }
                if (c.id == engagedNpc) return;

                bool placeChanged = a.placeId != place;
                bool stationary = night || IsStationed(c, place);
                if (placeChanged || (!stationary && a.spotSeed != slot && !a.mover.IsMoving))
                {
                    var spot = Spot(c, place, slot, night);
                    a.placeId = place;
                    a.spotSeed = slot;
                    if (instant) a.mover.Teleport(spot.x, spot.z);
                    else if (!a.mover.MoveTo(map, spot.x, spot.z)) a.mover.Teleport(spot.x, spot.z);
                }
                if (a.mover.IsMoving || !a.go.activeSelf || a.model.Pose == CharacterPose.Wave) return;
                var pose = CharacterPose.Stand;
                var outfit = OutfitKind.Casual;
                if (stationary && !night)
                {
                    if (place == "school_public" && a.age < 18)
                    {
                        pose = CharacterPose.Write;
                        outfit = OutfitKind.SchoolUniform;
                    }
                    else if (IsStationed(c,place))
                    {
                        pose = ActionCatalog.Resolve("work",c.job?.professionId);
                        if (ActionCatalog.Routines.TryGetValue(c.job?.professionId ?? "", out var routine))
                        {
                            outfit = routine.uniform;
                            int phase = ((int)(Time.time / 3f) + (c.id.GetHashCode() & 255)) % 4;
                            if (phase == 0) pose = routine.opening;
                            if (phase == 3) pose = routine.ending;
                        }
                        if (pose == CharacterPose.Walk) pose = CharacterPose.Look;
                    }
                }
                else if (night && c.homePlaceId == place) pose = CharacterPose.SadSlump;
                else if (sim.content.places.TryGetValue(place,out var placeDef))
                {
                    int choice = (int)((Rng.StableHash(c.id) + slot) & 3);
                    switch (placeDef.type)
                    {
                        case "restaurant": case "cafe": case "bar": pose = choice == 0 ? CharacterPose.Drink : CharacterPose.Eat; break;
                        case "library": case "school": pose = CharacterPose.Read; break;
                        case "gym": pose = choice == 0 ? CharacterPose.Stretch : CharacterPose.Exercise; break;
                        case "park": case "plaza": pose = a.age < 13 ? CharacterPose.Play : choice == 0 ? CharacterPose.Stretch : CharacterPose.Look; break;
                        case "home": pose = choice == 0 ? CharacterPose.Tidy : choice == 1 ? CharacterPose.Read : CharacterPose.Phone; break;
                        default: pose = choice == 0 ? CharacterPose.Phone : choice == 1 ? CharacterPose.Look : CharacterPose.Stand; break;
                    }
                }
                if (a.model.Pose != pose && stationary)
                {
                    var pos = a.go.transform.position;
                    foreach (var obj in map.ObjectsIn(place))
                        if (Mathf.Abs(obj.standX-pos.x)+Mathf.Abs(obj.standZ-pos.z)<.6f)
                        {
                            a.model.Face(new Vector3(obj.CenterX-pos.x,0,obj.CenterZ-pos.z));
                            break;
                        }
                }
                if (ActionCatalog.Uniform(pose) == OutfitKind.Sport) outfit = OutfitKind.Sport;
                a.model.SetOutfit(outfit);
                a.model.SetPose(pose);
            }
        }

        /// <summary>
        /// People who like the player do not wait to be tapped: someone nearby walks over and says hello (who and how
        /// often is decided by the simulation: a couple of people a day, never the same one twice).
        /// </summary>
        void Greetings()
        {
            var sim = game.Sim;
            if (game.Player == null || game.InputBlocked || sim.PlayerAge < 6) return;
            Vector3 at = game.Player.transform.position;
            foreach (var kv in avatars)
            {
                var a = kv.Value;
                if (a.go == null || !a.go.activeSelf || a.leaving || a.npc.id==invited || a.npc.id == engagedNpc) continue;
                Vector3 from = a.go.transform.position;
                float d2 = (from - at).sqrMagnitude;
                if (d2 > 49f || !sim.initiative.WantsToGreet(a.npc)) continue;
                var who = a;
                if (d2 <= 5f) SayHello(who);
                else
                {
                    Vector3 stop = at + (from - at).normalized * 1.2f;
                    a.mover.MoveTo(sim.world, stop.x, stop.z, () => SayHello(who));
                }
                break;
            }
        }

        void SayHello(Avatar a)
        {
            if (a.go == null || game.Player == null) return;
            Vector3 dir = game.Player.transform.position - a.go.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 16f) return;      // the player walked away: maybe later
            if (dir.sqrMagnitude > 0.01f) a.model.Face(dir.normalized);
            string line = game.Sim.initiative.Greet(a.npc);
            if (line != "")
            {
                if (a.npc.id != engagedNpc)
                {
                    a.model.SetPose(CharacterPose.Wave);
                    a.waveUntil = Time.time + 1.5f;
                }
                game.Sim.Notify(line);
            }
        }

        /// <summary>Workers stay at their stations and students at their desks; everyone else strolls around the place.</summary>
        bool IsStationed(CharacterState c, string place)
        {
            var sim = game.Sim;
            var biz = c.job != null ? sim.GetBusiness(c.job.businessId) : null;
            if (biz != null && biz.placeId == place) return true;
            return place == "school_public" && c.AgeYears(sim.Today) < 18;
        }

        NavPoint Spot(CharacterState c, string place, long slot, bool night)
        {
            var sim = game.Sim;
            var map = sim.world;
            long id = Rng.StableHash(c.id);
            var biz = c.job != null ? sim.GetBusiness(c.job.businessId) : null;
            if (biz != null && biz.placeId == place)
            {
                var stations = new List<PlacedObject>();
                foreach (var o in map.ObjectsIn(place)) if (o.work) stations.Add(o);
                if (stations.Count > 0)
                {
                    int index = biz.employeeIds.IndexOf(c.id);
                    var st = stations[(index < 0 ? 0 : index) % stations.Count];
                    // Several employees may share a station: fan them out along it.
                    if (index < stations.Count) return new NavPoint(st.standX, st.standZ);
                    return map.RandomSpot(place, id);
                }
                return map.RandomSpot(place, id);
            }
            if (place == "school_public" && c.AgeYears(sim.Today) < 18)
            {
                var desks = new List<PlacedObject>();
                foreach (var o in map.ObjectsIn(place)) if (o.type == "desk") desks.Add(o);
                if (desks.Count > 0)
                {
                    var d = desks[(int)((id & 0x7fffffff) % desks.Count)];
                    return new NavPoint(d.standX, d.standZ);
                }
            }
            if (night && place == c.homePlaceId)
            {
                var bed = map.FindObject(place, "bed");
                if (bed != null) return map.RandomSpot(place, id);
            }
            return map.RandomSpot(place, id * 31 + slot);
        }

        Avatar Create(CharacterState c)
        {
            var sim = game.Sim;
            var go = new GameObject("NPC " + c.firstName);
            go.transform.SetParent(transform, false);
            var a = new Avatar { npc = c, go = go };
            a.age = c.AgeYears(sim.Today);
            int before = CharacterModel.DefaultDetail;
            CharacterModel.DefaultDetail = detailTier;      // built once, already at the level the camera asks for
            a.model = CharacterModel.Create(go.transform, c.appearance, c.gender, a.age);
            CharacterModel.DefaultDetail = before;
            a.mover = go.AddComponent<PathMover>();
            a.mover.model = a.model;
            a.mover.speed = (a.age < 12 ? 2.2f : a.age < 60 ? 2.6f : 2.0f) * (0.9f + Rng.Hash01(Rng.StableHash(c.id), 7) * 0.25f);
            a.model.SetMood(0.5f + c.personality.kindness * 0.4f);
            var tag = go.AddComponent<Interactable>();
            tag.kind = InteractableKind.Npc;
            tag.npcId = c.id;
            return a;
        }

        void Remove(Avatar a)
        {
            if (a.go != null) Destroy(a.go);
        }

        void UpdateVisibility()
        {
            if (game == null || game.Sim == null) return;
            var map = game.Sim.world;
            toRemove.Clear();
            foreach (var kv in avatars)
            {
                var a = kv.Value;
                if (a.go == null) { toRemove.Add(kv.Key); continue; }
                var pos = a.go.transform.position;
                string at = map.PlaceAt(pos.x, pos.z);
                // Anyone inside a building whose roof is closed cannot be seen: skip rendering and animation entirely.
                bool hidden = a.npc.id!=invited && at != null && map.Building(at) != null && at != playerBuilding && !a.mover.IsMoving;
                if (a.go.activeSelf == hidden) a.go.SetActive(!hidden);
            }
            foreach (var id in toRemove) avatars.Remove(id);
        }
    }
}
