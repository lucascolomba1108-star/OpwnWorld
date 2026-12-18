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
            public bool leaving, reserved;
            public NavPoint goal;
            public PlacedObject station;
            public float conversationEnd, nextChat;
            public Avatar partner;
            public bool social, offDuty;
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
                if (kv.Value.go != null && kv.Value.go.activeSelf) into.Add(kv.Value.model.transform.position);
        }

        public Transform AvatarOf(string npcId) => avatars.TryGetValue(npcId, out var a) ? a.model.transform : null;

        /// <summary>The NPC the player is talking to stops wandering and faces the player.</summary>
        public void Engage(string npcId)
        {
            if (avatars.TryGetValue(engagedNpc, out var previous) && previous.model != null)
            {
                previous.model.SetPose(previous.model.Seated ? CharacterPose.Sit : CharacterPose.Stand);
                if(previous.reserved && !previous.model.Seated &&
                    (previous.go.transform.position-new Vector3(previous.goal.x,previous.go.transform.position.y,previous.goal.z)).sqrMagnitude>.16f)
                    previous.placeId="";
            }
            if (game.Player != null && game.Player.Model.Pose == CharacterPose.Talk)
                game.Player.Model.SetPose(CharacterPose.Stand);
            engagedNpc = npcId ?? "";
            if (avatars.TryGetValue(engagedNpc, out var a))
            {
                a.mover.Stop();
                game.Player.Stop();
                a.model.SetPose(CharacterPose.Talk);
                game.Player.Model.SetPose(CharacterPose.Talk);
                Vector3 dir = game.Player.transform.position - a.model.transform.position;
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

        static bool Approaching(Vector3 point, Vector3 from, Vector3 to)
        {
            var d=point-to; d.y=0;
            if(d.sqrMagnitude>=.32f) return false;
            var old=point-from; old.y=0;
            return old.sqrMagnitude>d.sqrMagnitude;
        }

        public bool BlocksWalk(PathMover self,Vector3 from,Vector3 to)
        {
            if(game.Player!=null && self.transform!=game.Player.transform &&
                Approaching(game.Player.transform.position,from,to)) return true;
            foreach(var a in avatars.Values)
                if(a.mover!=self && a.go.activeSelf && Approaching(a.model.transform.position,from,to)) return true;
            return false;
        }

        float nextCourtesy;
        void UpdateCourtesy()
        {
            if (game.Player == null || Time.time < nextCourtesy) return;
            nextCourtesy = Time.time + .12f;
            foreach (var a in avatars.Values)
            {
                if (a.go == null || !a.go.activeSelf) continue;
                var delta = game.Player.transform.position - a.model.transform.position;
                bool ahead = delta.sqrMagnitude < 4f && Vector3.Dot(a.model.Visual.forward, delta) > .1f;
                a.mover.paceFactor = ahead ? Mathf.Clamp(delta.magnitude * .5f, .28f, 1f) : 1f;
                if (a.model.Pose == CharacterPose.Wave && Time.time > a.waveUntil) a.model.SetPose(a.model.Seated ? CharacterPose.Sit : CharacterPose.Stand);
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
            if (slice == 0) { Greetings(); Conversations(); }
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

        // A resident can enter the visible neighbourhood halfway through a journey.
        // Sample the actual pavement route only on creation. Live avatars keep walking.
        readonly Dictionary<string,List<NavPoint>> busWalks=new Dictionary<string,List<NavPoint>>();
        NavGrid routesGrid;

        NavPoint JoiningPoint(DaySegment trip,int minute,string id)
        {
            var map=game.Sim.world;
            var door=map.Outside(trip.destination);
            bool bus=!map.IsOnMap(trip.origin);
            var start=bus ? map.Entry(map.NearestStop(door.x,door.z)) : map.Outside(trip.origin);
            if(routesGrid!=map.grid) { busWalks.Clear(); routesGrid=map.grid; }
            if(!bus || !busWalks.TryGetValue(trip.destination,out var route))
            {
                route=map.FindPath(start.x,start.z,door.x,door.z);
                if(bus) busWalks[trip.destination]=route;
            }
            if(route==null || route.Count<2) return start;
            // The first portion of a regional trip is on the bus. Allow for
            // different stops and walking speeds without advancing past the door.
            float remaining=(trip.end-minute)*(1.25f+.55f*Rng.Hash01(Rng.StableHash(id),9));
            if(minute<=trip.start) return start;
            for(int k=route.Count-1;k>0;k--)
            {
                var a=route[k]; var b=route[k-1];
                float dx=b.x-a.x,dz=b.z-a.z;
                float distance=Mathf.Sqrt(dx*dx+dz*dz);
                if(remaining<distance)
                {
                    float x=Mathf.FloorToInt(a.x+dx*remaining/distance)+.5f;
                    float z=Mathf.FloorToInt(a.z+dz*remaining/distance)+.5f;
                    return map.grid.CanStand(x,z) ? new NavPoint(x,z) : b;
                }
                remaining-=distance;
            }
            return start;
        }

        void Sync(CharacterState c, bool instant, long now, long slot, bool night)
        {
            var sim = game.Sim;
            var map = sim.world;
            {
                if (c == sim.Player || c.id==invited) return;
                var segment=sim.npcs.SegmentAt(c,now);
                bool travelling=segment.activity==NpcActivity.Travel;
                string place=travelling ? segment.destination : segment.placeId;
                bool onMap=map.IsOnMap(place);
                avatars.TryGetValue(c.id,out var a);
                if(c.id==engagedNpc) return;
                if(a!=null && a.leaving && a.mover.IsMoving) return;
                slot=(now+(Rng.StableHash(c.id)&0xffff)%WanderSlotMinutes)/WanderSlotMinutes;
                night=segment.activity==NpcActivity.Sleep;
                bool near=onMap && (game.World==null || game.World.IsNearPlace(place,GraphicsQuality.PeopleRadius));
                int minute=GameCalendar.MinuteOfDay(now);
                bool departing=travelling && minute-segment.start<2 && map.IsOnMap(segment.origin)
                    && game.World!=null && game.World.IsNearPlace(segment.origin,GraphicsQuality.PeopleRadius);
                if(!near && onMap && !departing)
                {
                    if(a==null) return;
                    float radius=GraphicsQuality.PeopleRadius;
                    if(instant || !a.go.activeSelf || (game.Player.transform.position-a.go.transform.position).sqrMagnitude>radius*radius)
                    { Remove(a); avatars.Remove(c.id); return; }
                }
                if(travelling && !map.IsOnMap(segment.origin) && a==null &&
                    segment.end-minute>18+(int)(Rng.Hash01(Rng.StableHash(c.id),13)*10)) return;
                if (!onMap)
                {
                    if (a == null || a.leaving) return;
                    if (instant || !a.go.activeSelf) { Remove(a); avatars.Remove(c.id); }
                    else
                    {
                        // Walks to the bus stop and leaves the region.
                        a.leaving = true;
                        a.model.Seated=false;
                        a.reserved=false;
                        a.social=false;
                        var at = a.go.transform.position;
                        var exit = map.Entry(map.NearestStop(at.x, at.z));
                        var gone = a;
                        if (!a.mover.MoveTo(map, exit.x, exit.z, () => { Remove(gone); avatars.Remove(gone.npc.id); })) { Remove(a); avatars.Remove(c.id); }
                    }
                    return;
                }
                bool fresh=a==null;
                bool pupil=place=="school_public" && c.AgeYears(sim.Today)<18;
                bool offDuty=!travelling && segment.activity==NpcActivity.Leisure && IsStationed(c,place);
                bool stationary=night || (!offDuty && IsStationed(c,place));
                if(fresh && avatars.Count>=GraphicsQuality.MaxPeople && sim.Player.GetRelationship(c.id)==null) return;
                bool changed=fresh || a.leaving || a.placeId!=place || a.offDuty!=offDuty ||
                    night!=(a.station!=null && a.station.type=="bed");
                bool choose=changed || (!stationary && a.spotSeed!=slot && !a.mover.IsMoving && a.conversationEnd<=Time.time);
                if(choose)
                {
                    if(!TrySpot(c,place,slot,pupil,night,offDuty,segment,a,out var spot,out var station))
                    {
                        // Overflow classes run off camera. Never materialise two students on one chair.
                        if(a!=null && !a.go.activeSelf) { Remove(a); avatars.Remove(c.id); }
                        else if(a!=null && !a.mover.IsMoving && changed)
                        {
                            var entry=map.Entry(place);
                            a.leaving=a.mover.MoveTo(map,entry.x,entry.z,()=>{ Remove(a); avatars.Remove(c.id); });
                        }
                        return;
                    }
                    if(fresh)
                    {
                        var start=travelling ? JoiningPoint(segment,minute,c.id) : map.Outside(place);
                        if((!instant || travelling) && Occupied(start,null)) return;
                        a=Create(c);
                        avatars[c.id]=a;
                        a.mover.Teleport(start.x,start.z);
                    }
                    a.leaving=false;
                    a.model.Seated=false;
                    a.conversationEnd=0;
                    a.offDuty=offDuty;
                    a.goal=spot;
                    a.station=station;
                    a.reserved=true;
                    a.placeId=place;
                    a.spotSeed=slot;
                    if(pupil) a.model.SetOutfit(OutfitKind.SchoolUniform);
                    else if(!night && !stationary) a.model.SetOutfit(OutfitKind.Casual);
                    if(instant && !travelling) a.mover.Teleport(spot.x,spot.z);
                    else if(!a.mover.MoveTo(map,spot.x,spot.z))
                    { a.placeId=""; a.reserved=false; return; }
                }
                int age=c.AgeYears(sim.Today);
                if(age!=a.age) { a.model.SetAge(age); a.age=age; }
                a.social=!stationary && !travelling && (segment.family || segment.withId!=null ||
                    segment.activity==NpcActivity.Leisure || segment.activity==NpcActivity.Home ||
                    segment.activity==NpcActivity.Play || segment.activity==NpcActivity.EatOut);
                if(a.mover.IsMoving || !a.go.activeSelf || a.model.Pose==CharacterPose.Wave) return;
                if(a.reserved && stationary && !a.model.Seated)
                {
                    var at=a.go.transform.position;
                    if(Mathf.Abs(at.x-a.goal.x)+Mathf.Abs(at.z-a.goal.z)>.6f)
                    {
                        a.mover.MoveTo(map,a.goal.x,a.goal.z);
                        return;
                    }
                }
                if(!stationary && a.model.Seated) a.model.Seated=false;
                if(travelling) { a.model.SetPose(CharacterPose.Look); return; }
                if(a.social && a.conversationEnd>Time.time && a.partner?.go!=null && a.partner.go.activeSelf &&
                    a.partner.social && !a.partner.mover.IsMoving && a.partner.npc.id!=engagedNpc)
                {
                    a.model.Face(a.partner.go.transform.position-a.go.transform.position);
                    bool speaks=(int)((a.conversationEnd-Time.time)/2.4f)%2==0;
                    a.model.SetPose(speaks==(string.CompareOrdinal(c.id,a.partner.npc.id)<0) ? CharacterPose.Talk : CharacterPose.Stand);
                    return;
                }
                var pose = CharacterPose.Stand;
                var outfit = OutfitKind.Casual;
                if (stationary && !night)
                {
                    if (place == "school_public" && a.age < 18)
                    {
                        int lesson=(int)(((now+(Rng.StableHash(c.id)&255))/5)%8);
                        pose=lesson<3 ? CharacterPose.Write : lesson<5 ? CharacterPose.Read : lesson==7 && (now+slot)%17<2 ? CharacterPose.Wave : CharacterPose.Sit;
                        if(a.station!=null)
                        {
                            if(pose==CharacterPose.Wave) a.waveUntil=Time.time+1.4f;
                            a.model.Seated=true;
                            a.model.Face(Vector3.forward);
                            a.model.SeatOffset=new Vector3(a.station.CenterX-a.goal.x,Mathf.Max(0,.405f-a.model.Height*.25f),a.station.CenterZ-.10f-a.goal.z);
                        }
                        outfit = OutfitKind.SchoolUniform;
                    }
                    else if (IsStationed(c,place))
                    {
                        pose = ActionCatalog.Resolve("work",c.job?.professionId);
                        if (ActionCatalog.Routines.TryGetValue(c.job?.professionId ?? "", out var routine))
                        {
                            outfit = routine.uniform;
                            int phase = ((int)((Time.time + (Rng.StableHash(c.id)&255)*.17f) / 4.5f) + (c.id.GetHashCode() & 255)) % 4;
                            if (phase == 0) pose = routine.opening;
                            if (phase == 3) pose = routine.ending;
                        }
                        if (pose == CharacterPose.Walk || a.station==null) pose = CharacterPose.Look;
                        if(segment.activity==NpcActivity.WorkLunch) pose=CharacterPose.Eat;
                    }
                }
                else if (night && a.station!=null && a.station.type=="bed")
                {
                    pose=CharacterPose.Sleep;
                    a.model.Seated=true;
                    a.model.SeatOffset=new Vector3(a.station.CenterX-a.goal.x,.46f,a.station.CenterZ-a.goal.z);
                    a.model.Face(a.station.w>a.station.d ? Vector3.right : Vector3.forward);
                }
                else if(offDuty) pose=CharacterPose.Phone;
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
                if (a.model.Pose != pose && stationary && !pupil)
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
                if (a.go == null || !a.go.activeSelf || a.leaving || a.model.Seated || a.conversationEnd>Time.time || a.npc.id==invited || a.npc.id == engagedNpc) continue;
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
            Vector3 dir = game.Player.transform.position - a.model.transform.position;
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

        bool Occupied(NavPoint spot,Avatar self)
        {
            var pos=new Vector3(spot.x,0,spot.z);
            if(game.Player!=null)
            {
                var d=game.Player.transform.position-pos;
                if(d.x*d.x+d.z*d.z<.32f) return true;
            }
            foreach(var a in avatars.Values)
            {
                if(a==self) continue;
                if(a.reserved && Mathf.Abs(a.goal.x-spot.x)+Mathf.Abs(a.goal.z-spot.z)<.6f) return true;
                var diff=a.go.transform.position-pos;
                if(diff.x*diff.x+diff.z*diff.z<.32f) return true;
            }
            return game.Traffic!=null && game.Traffic.BlocksWalk(pos+Vector3.right*8,pos);
        }

        bool TrySpot(CharacterState c,string place,long slot,bool pupil,bool night,bool offDuty,DaySegment segment,Avatar self,out NavPoint spot,out PlacedObject station)
        {
            var map=game.Sim.world;
            long id=Rng.StableHash(c.id);
            spot=default;
            station=null;
            if(offDuty)
            {
                spot=map.Outside(place);
                if(!Occupied(spot,self)) return true;
            }
            if(night || (!offDuty && IsStationed(c,place)))
            {
                foreach(var item in map.ObjectsIn(place))
                {
                    if(night ? item.type!="bed" : pupil ? item.type!="desk" : !item.work) continue;
                    spot=new NavPoint(item.standX,item.standZ);
                    if(Occupied(spot,self)) continue;
                    station=item;
                    return true;
                }
                if(pupil || night) return false;
            }
            // Friends meeting up and household outings share a destination,
            // with a free cell next to the first member rather than on top.
            if(segment.withId!=null || segment.family)
            foreach(var other in avatars.Values)
            {
                if(other==self || !other.reserved || other.placeId!=place) continue;
                if(other.npc.id!=segment.withId && !(segment.family &&
                    game.Sim.HouseholdOf(c)!=null && game.Sim.HouseholdOf(c)==game.Sim.HouseholdOf(other.npc))) continue;
                for(int k=0;k<8;k++)
                {
                    int dir=(int)((id+k)&7);
                    int dx=dir<3?-1:dir<5?0:1, dz=dir==3?-1:dir==4?1:dir<3?dir-1:dir-6;
                    spot=new NavPoint(other.goal.x+dx,other.goal.z+dz);
                    if(map.grid.CanStand(spot.x,spot.z) && map.PlaceAt(spot.x,spot.z)==place && !Occupied(spot,self)) return true;
                }
            }
            for(int attempt=0;attempt<12;attempt++)
            {
                spot=map.RandomSpot(place,id*31+slot+attempt*71);
                if(!Occupied(spot,self)) return true;
            }
            return false;
        }

        bool FreeToChat(Avatar a) => a.social && a.go.activeSelf && !a.mover.IsMoving &&
            !a.leaving && a.npc.id!=engagedNpc && a.npc.id!=invited && a.nextChat<=Time.time;

        void Conversations()
        {
            foreach(var a in avatars.Values)
            {
                if(!FreeToChat(a)) continue;
                foreach(var b in avatars.Values)
                {
                    if(a==b || b.placeId!=a.placeId || !FreeToChat(b)) continue;
                    var delta=b.go.transform.position-a.go.transform.position;
                    if(delta.sqrMagnitude>6.25f || delta.sqrMagnitude<.6f) continue;
                    float duration=6+Rng.Hash01(Rng.StableHash(a.npc.id),game.Sim.Now)*6;
                    a.partner=b; b.partner=a;
                    a.conversationEnd=b.conversationEnd=Time.time+duration;
                    a.nextChat=b.nextChat=a.conversationEnd+duration*3;
                    break;
                }
            }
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
            a.mover.Blocked = (from,to) => BlocksWalk(a.mover,from,to)
                || (game.Traffic!=null && game.Traffic.BlocksWalk(from,to));
            a.mover.Interrupted = () => { a.placeId=""; a.leaving=false; a.reserved=false; };
            a.mover.speed = (a.age < 12 ? 1.55f : a.age < 60 ? 1.65f : 1.22f) * (0.9f + Rng.Hash01(Rng.StableHash(c.id), 7) * 0.25f);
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
