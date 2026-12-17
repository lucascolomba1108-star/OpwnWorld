using System.Collections;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    // Stage the action on the live map. Only the player root changes navigation cells.
    // Seat and mattress offsets affect the model, never the saved position.
    internal sealed class ActivityScene
    {
        readonly GameController game;
        readonly CharacterModel actor;
        readonly InteractionTarget target;
        readonly string id;
        readonly OutfitKind original;
        readonly List<PlacedObject> furniture;
        readonly CharacterPose pose;
        readonly int kit = -1;
        GameObject set;
        PetScene pet;
        Transform door;
        CharacterModel companion;
        bool visiting;
        bool engaged, arrived;
        readonly Vector3 origin;

        public ActivityScene(GameController owner, string optionId, InteractionTarget source)
        {
            game = owner;
            actor = owner.Player.Model;
            original = actor.Outfit;
            origin = actor.transform.localPosition;
            target = source;
            id = optionId ?? "";
            pose = ActionCatalog.Resolve(id,game.Sim.Player.job?.professionId);
            if(ActionCatalog.IsPerformance(id) || id=="music_rehearse")
            {
                pose=Concert.Lead(game.Sim);
            }
            if (pose == CharacterPose.Kick && id != "act:play_plaza")
            {
                var team = game.Sim.sports.Def(id.StartsWith("act:") ? game.Sim.sports.MyTeam?.id : id.Substring(id.IndexOf('_')+1));
                var sport = team?.sport;
                if (team != null) kit = game.Sim.content.teamList.IndexOf(team);
                if (sport == "basquete") pose = CharacterPose.Bounce;
                if (sport == "volei") pose = CharacterPose.Volley;
            }
            furniture = game.Sim.world.ObjectsIn(game.Player.CurrentPlaceId);
        }

        PlacedObject Find(params string[] types)
        {
            PlacedObject best = null;
            float score = float.MaxValue;
            var pos = game.Player.transform.position;
            foreach (var item in furniture)
            {
                int rank = System.Array.IndexOf(types,item.type);
                if (rank < 0) continue;
                if (target != null && target.objectX == item.x && target.objectZ == item.z) return item;
                float cost = rank*1000 + (item.owner == "player" ? -200 : 0)
                    + Mathf.Abs(item.standX-pos.x) + Mathf.Abs(item.standZ-pos.z);
                if (cost < score) { best = item; score = cost; }
            }
            return best;
        }

        PlacedObject Station()
        {
            switch (pose)
            {
                case CharacterPose.Sleep: return Find("bed","sofa");
                case CharacterPose.Sit: return Find("sofa","chair","bench","armchair");
                case CharacterPose.WorkAtDesk: return Find("computer","desk","office_desk");
                case CharacterPose.Read: case CharacterPose.Write: return Find("desk","table");
                case CharacterPose.Eat: return Find("chair","table","sofa");
                case CharacterPose.Brush: return Find("sink","mirror");
                case CharacterPose.Scan: case CharacterPose.Pour: case CharacterPose.Stamp:
                case CharacterPose.Drink: return Find("counter","table");
                case CharacterPose.Knead: return Find("counter","table","stove");
                case CharacterPose.Wash: return id == "act:shower" ? Find("shower") : Find("sink","mirror");
                case CharacterPose.Fold: return Find("washer","wardrobe");
                case CharacterPose.Play: return Find("toy_box");
                case CharacterPose.Tidy: return id == "act:lavar_louca" ? Find("kitchen_sink") : null;
                default: return null;
            }
        }

        Vector3 Center(PlacedObject item) =>
            new Vector3(item.CenterX,game.Player.transform.position.y,item.CenterZ);

        IEnumerator Approach(PlacedObject item)
        {
            arrived = false;
            if (item == null) yield break;
            var pos = game.Player.transform.position;
            var goal = new Vector3(item.standX,pos.y,item.standZ);
            if ((pos-goal).sqrMagnitude > .09f)
            {
                if (!game.Player.MoveTo(goal.x,goal.z)) yield break;
                float limit = Time.time + 12f;
                while (game.Player.IsMoving && Time.time < limit) yield return null;
                if (game.Player.IsMoving) { game.Player.Stop(); yield break; }
            }
            if ((game.Player.transform.position-goal).sqrMagnitude > .4f) yield break;
            arrived = true;
            var dir = Center(item)-game.Player.transform.position;
            actor.Face(dir);
            if (pose == CharacterPose.Cook && item.type == "fridge")
                game.Rig.ActionYaw = Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg + 50;
            yield return new WaitForSeconds(.24f);
        }

        IEnumerator Offset(Vector3 destination)
        {
            Vector3 start = actor.transform.localPosition;
            for (float t=0;t<.38f;t+=Time.deltaTime)
            {
                actor.transform.localPosition = Vector3.Lerp(start,destination,Mathf.SmoothStep(0,1,t/.38f));
                yield return null;
            }
            actor.transform.localPosition = destination;
        }

        IEnumerator Hold(CharacterPose motion, float seconds)
        {
            actor.SetPose(motion);
            float cue = .23f;
            for (float t=0;t<seconds;t+=Time.deltaTime)
            {
                pet?.Tick(Time.time);
                if (door != null)
                    door.localRotation = Quaternion.Euler(0,-95*Mathf.SmoothStep(0,1,Mathf.Min(t,seconds-t)/.42f),0);
                if (t >= cue)
                {
                    cue += Atmosphere.Active != null ? Atmosphere.Active.ActionSound(motion) : seconds;
                }
                yield return null;
            }
        }

        void ClearSet()
        {
            if (set != null) { set.SetActive(false); Object.Destroy(set); }
            door = null;
            if(actor!=null) actor.Track(null);
        }

        Transform KitchenSet(PlacedObject item)
        {
            ClearSet();
            set = new GameObject("Kitchen action");
            set.transform.position = Center(item) + Vector3.up*.045f;
            Vector3 front = game.Player.transform.position-Center(item);
            front.y = 0;
            if (front.sqrMagnitude > .01f) set.transform.rotation = Quaternion.LookRotation(front);
            return set.transform;
        }

        void OpenFridge(PlacedObject item)
        {
            // The static furniture is batched. A temporary interior and hinged panel cover its working side.
            var parent = KitchenSet(item);
            var white = MaterialCache.Hex("#E5EAE7");
            Prims.Cube(parent,"Interior",new Vector3(0,.93f,.47f),new Vector3(.74f,1.64f,.04f),MaterialCache.Hex("#698384"));
            for (int i=0;i<3;i++)
            {
                float h = .42f + .42f*i;
                Prims.Cube(parent,"Shelf",new Vector3(0,h,.52f),new Vector3(.71f,.033f,.11f),white);
                Prims.Cylinder(parent,"Jar",new Vector3(.17f-i*.14f,h+.11f,.52f),.12f,.18f,MaterialCache.Hex(i==1?"#E69343":"#75BB87"));
            }
            door = Prims.Empty(parent,"Hinge",new Vector3(-.37f,.93f,.59f)).transform;
            Prims.RoundedCube(door,"Door",new Vector3(.37f,0,0),new Vector3(.74f,1.66f,.068f),.025f,white);
            var handle=Prims.Cube(door,"Handle",new Vector3(.65f,.12f,.065f),new Vector3(.032f,.42f,.04f),MaterialCache.Hex("#354146"));
            actor.Track(handle.transform);
        }

        IEnumerator Kitchen()
        {
            var fridge = Find("fridge","refrigerator");
            var stove = Find("stove","oven","cooker","counter");
            var table = Find("table","dining_table","counter");
            if (fridge != null)
            {
                yield return Approach(fridge);
                if (arrived)
                {
                    OpenFridge(fridge);
                    yield return Hold(CharacterPose.Reach,1.58f);
                    ClearSet();
                    actor.SetPose(CharacterPose.Carry);
                }
            }
            yield return Approach(stove);
            if (arrived)
            {
                var top = KitchenSet(stove);
                Prims.Cylinder(top,"Pan",new Vector3(0,1.02f,.28f),.37f,.15f,MaterialCache.Hex("#384D59"));
                Prims.Cylinder(top,"Soup",new Vector3(0,1.10f,.28f),.34f,.014f,MaterialCache.Hex("#D8813D"));
                Prims.Cube(top,"Handle",new Vector3(.24f,1.05f,.28f),new Vector3(.22f,.04f,.046f),MaterialCache.Hex("#303939"));
            }
            yield return Hold(CharacterPose.Cook,2.65f);
            ClearSet();
            actor.SetPose(CharacterPose.Serve);
            yield return Approach(table);
            yield return Hold(CharacterPose.Serve,1.0f);
            if (arrived)
            {
                var top = KitchenSet(table);
                Prims.Cylinder(top,"Plate",new Vector3(0,.81f,.18f),.35f,.03f,MaterialCache.Hex("#FFF9DB"));
                Prims.Ball(top,"Meal",new Vector3(0,.86f,.18f),new Vector3(.24f,.085f,.22f),MaterialCache.Hex("#E39743"));
                actor.SetPose(CharacterPose.Stand);
                yield return new WaitForSeconds(.55f);
            }
        }

        // Walk a clear stretch of the same venue and return to the interaction point for queued actions.
        IEnumerator Stroll()
        {
            var start = game.Player.transform.position;
            var map = game.Sim.world;
            var place = map.PlaceAt(start.x,start.z);
            var directions = new[]{Vector3.right,Vector3.forward,Vector3.left,Vector3.back};
            foreach (var direction in directions)
            {
                int steps = 0;
                for (int i=1;i<=4;i++)
                {
                    var point = start + direction*i;
                    if (!map.grid.Walkable(Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.z)) ||
                        map.PlaceAt(point.x,point.z) != place) break;
                    steps++;
                }
                if (steps<2) continue;
                var end = start + direction*steps;
                if (!game.Player.MoveTo(end.x,end.z)) continue;
                actor.SetPose(CharacterPose.Walk);
                while (game.Player.IsMoving) { pet?.Tick(Time.time); yield return null; }
                actor.SetPose(CharacterPose.Look);
                yield return new WaitForSeconds(.6f);
                if (game.Player.MoveTo(start.x,start.z))
                    while (game.Player.IsMoving) { pet?.Tick(Time.time); yield return null; }
                actor.SetPose(CharacterPose.Stand);
                yield break;
            }
            yield return Hold(CharacterPose.Walk,1.5f);
        }

        public IEnumerator Play()
        {
            game.Rig.ActionFocus = actor.transform;
            if (id=="act:passear_cachorro" || id=="act:banho_no_cachorro" || id=="act:brincar_com_pet" ||
                id=="act:alimentar_pet" || id=="act:vet_adestramento" || id=="act:vet_vacinar_pet" ||
                id=="act:petshop_banho_e_tosa" || id=="act:petshop_visitar_animais")
            {
                var pets=game.Sim.kin.Pets;
                string species=id.Contains("cachorro") || pets.Count==0 ? "cachorro":pets[0].species;
                pet=new PetScene(actor.Visual,species,id=="act:passear_cachorro");
            }
            var routine = default(ActionCatalog.Routine);
            bool shift = (id == "work" || id == "act:work_shift") &&
                ActionCatalog.Routines.TryGetValue(game.Sim.Player.job?.professionId ?? "",out routine);
            if (shift) actor.SetOutfit(routine.uniform);
            else if (ActionCatalog.Uniform(pose) == OutfitKind.Sport) actor.SetOutfit(OutfitKind.Sport,kit);
            else if (id == "class" || id == "act:attend_class") actor.SetOutfit(OutfitKind.SchoolUniform);
            if (target?.kind == TargetKind.Npc && game.Npcs.AvatarOf(target.npcId) != null)
            {
                game.Npcs.Engage(target.npcId);
                engaged = true;
                game.Rig.Partner = game.Npcs.AvatarOf(target.npcId);
            }
            if (engaged && game.Rig.Partner != null)
            {
                var partner = game.Rig.Partner.GetComponentInChildren<CharacterModel>();
                if (partner != null)
                {
                    companion=partner;
                    actor.Companion=partner;
                    partner.Companion=actor;
                    actor.Face(partner.transform.position-actor.transform.position);
                    partner.Face(actor.transform.position-partner.transform.position);
                    if (pose == CharacterPose.Play) partner.SetPose(CharacterPose.Play);
                    else if (pose == CharacterPose.Hug || pose == CharacterPose.Shake) partner.SetPose(pose);
                    else if (id == "marry_now") partner.SetPose(CharacterPose.Write);
                    else if (id == "propose") partner.SetPose(CharacterPose.Look);
                    else if (id == "homework") partner.SetPose(CharacterPose.Write);
                    else if (id == "breakup") partner.SetPose(CharacterPose.SadSlump);
                    else if (id.StartsWith("gift_")) partner.SetPose(CharacterPose.Celebrate);
                }
            }
            if(id=="local_family" || id=="local_music" || id=="local_garden")
            {
                yield return StageGuest();
                yield return Hold(pose,3.5f);
                yield break;
            }
            if(companion!=null && (pose==CharacterPose.Hug || pose==CharacterPose.Shake))
            {
                var delta=companion.transform.position-actor.transform.position;
                delta.y=0;
                float space=(actor.Height+companion.Height)*(pose==CharacterPose.Hug?.112f:.235f);
                var step=delta.normalized*Mathf.Clamp(delta.magnitude-space,-.35f,.77f);
                var at=actor.transform.position;
                bool clear=true;
                for(int i=1;i<=8;i++)
                {
                    var cell=at+step*(i/8f);
                    if(!game.Sim.world.grid.Walkable(Mathf.FloorToInt(cell.x),Mathf.FloorToInt(cell.z))) clear=false;
                }
                if(clear && step.sqrMagnitude>.0025f)
                {
                    actor.SetMoving(true,step.magnitude/.38f);
                    yield return Offset(origin+actor.transform.parent.InverseTransformDirection(step));
                    actor.SetMoving(false,0);
                }
                yield return Hold(pose,2.35f);
                companion.SetPose(CharacterPose.Stand);
                actor.SetPose(CharacterPose.Stand);
                if((actor.transform.localPosition-origin).sqrMagnitude>.001f) yield return Offset(origin);
                yield break;
            }
            if(ActionCatalog.IsPerformance(id) || id=="music_rehearse")
            {
                yield return Hold(pose,3.8f);
                if(ActionCatalog.IsPerformance(id)) yield return Hold(CharacterPose.Wave,1.1f);
                yield break;
            }
            if(id.StartsWith("scout_") || id.StartsWith("coach_session_"))
            {
                yield return Hold(CharacterPose.Look,1.25f);
                yield return Hold(pose,2.3f);
                yield return Hold(id.StartsWith("scout_")?CharacterPose.Write:CharacterPose.Clap,1.45f);
                yield break;
            }
            if (shift)
            {
                yield return Hold(routine.opening,1.35f);
                if (pose == CharacterPose.Cook) yield return Kitchen();
                else
                {
                    yield return Approach(Station());
                    yield return Hold(pose,2.65f);
                }
                yield return Hold(routine.ending,1.42f);
                yield break;
            }
            if (pose == CharacterPose.Walk && !engaged)
            {
                yield return Stroll();
                yield break;
            }
            if (pose == CharacterPose.Cook && !engaged)
            {
                yield return Kitchen();
                yield break;
            }
            var item = engaged ? null : Station();
            if (item == null && target?.kind == TargetKind.Object && !engaged)
            {
                foreach (var candidate in furniture)
                    if (candidate.x == target.objectX && candidate.z == target.objectZ)
                    {
                        actor.Face(Center(candidate) - game.Player.transform.position);
                        break;
                    }
            }
            yield return Approach(item);
            if (pose == CharacterPose.Sleep) actor.SetOutfit(OutfitKind.Sleepwear);
            bool lie = arrived && pose == CharacterPose.Sleep;
            bool sit = !lie && arrived && (item.type == "chair" || item.type == "bench" || item.type == "sofa" || item.type == "armchair");
            if (pose == CharacterPose.Sleep && !lie)
            {
                // A mattress is required to lie down. A failed route must not put the actor through the floor.
                yield return Hold(CharacterPose.SadSlump,1.5f);
                yield break;
            }
            actor.Seated = sit;
            if (lie || sit)
            {
                var dest = Center(item);
                Vector3 facing;
                if (lie)
                {
                    bool bed = item.type == "bed";
                    facing = (bed ? item.d >= item.w : item.d > item.w) ? Vector3.back : Vector3.left;
                    if (bed && Mathf.Min(item.w,item.d) > 1) dest += Quaternion.Euler(0,90,0)*facing*.23f;
                    dest.y += bed ? .46f : .43f;
                }
                else
                {
                    var table = Find("table","desk");
                    facing = table != null && item.type == "chair" ? Center(table)-dest :
                        item.w >= item.d ? Vector3.back : Vector3.left;
                    dest += facing.normalized*.13f;
                    dest.y += Mathf.Clamp(.54f-actor.Height*.27f,0,.28f);
                }
                actor.Face(facing);
                actor.SetPose(pose);
                yield return Offset(game.Player.transform.InverseTransformPoint(dest));
            }
            if (id=="act:shower" && arrived)
            {
                set=Prims.Empty(actor.Visual,"Chuveiro",Vector3.zero);
                var drops=new Transform[25];
                for(int i=0;i<drops.Length;i++)
                    drops[i]=Prims.Cube(set.transform,"Água",Vector3.zero,new Vector3(.013f,.12f,.013f),
                        MaterialCache.Hex("#80CFEB")).transform;
                actor.SetPose(CharacterPose.Wash);
                for(float t=0;t<3.1f;t+=Time.deltaTime)
                {
                    for(int i=0;i<drops.Length;i++)
                        drops[i].localPosition=new Vector3((i%5-2)*.13f,2.04f-(t*3.2f+i*.67f)%1.98f,(i/5-2)*.13f);
                    yield return null;
                }
                yield break;
            }
            yield return Hold(pose, id == "travel" ? 1.6f : pose == CharacterPose.Talk ? 2.25f : 3.1f);
            if (lie || sit)
            {
                actor.SetPose(CharacterPose.Stand);
                yield return Offset(origin);
            }
        }

        // Show the invited resident for the duration of the project, without changing their schedule.
        IEnumerator StageGuest()
        {
            var sim=game.Sim;
            string who=sim.state.meta.neighborhood.invitation;
            if(string.IsNullOrEmpty(who)) yield break;
            var npc=sim.GetCharacter(who);
            if(npc==null || !npc.alive || npc==sim.Player) yield break;
            var originPoint=actor.transform.position;
            var map=sim.world;
            var occupied=new List<Vector3>();
            game.Npcs.CollectPositions(occupied);
            for(int i=0;i<16;i++)
            {
                var dir=Quaternion.Euler(0,i*45,0)*Vector3.forward;
                var at=originPoint+dir*(i<8?1.25f:2f);
                at.x=Mathf.FloorToInt(at.x)+.5f;
                at.z=Mathf.FloorToInt(at.z)+.5f;
                if((at-originPoint).sqrMagnitude<.84f || !map.grid.Walkable(Mathf.FloorToInt(at.x),Mathf.FloorToInt(at.z)) ||
                    map.PlaceAt(at.x,at.z)!=map.PlaceAt(originPoint.x,originPoint.z) ||
                    occupied.Exists(pos=>(pos-at).sqrMagnitude<.5f)) continue;
                visiting=true;
                var mover=game.Npcs.Invite(npc,at);
                for(float waited=0;mover!=null && mover.IsMoving && waited<4;waited+=Time.deltaTime) yield return null;
                if(mover==null) yield break;
                if(mover.IsMoving) mover.Teleport(at.x,at.z);
                game.Npcs.Engage(who);
                engaged=true;
                companion=mover.model;
                break;
            }
            if(companion==null) yield break;
            game.Rig.Partner=companion.transform;
            actor.Companion=companion;
            companion.Companion=actor;
            actor.Face(companion.transform.position-originPoint);
            companion.Face(originPoint-companion.transform.position);
            companion.SetPose(id=="local_music"?CharacterPose.Guitar:id=="local_garden"?CharacterPose.Prune:CharacterPose.Talk);
        }

        public void End()
        {
            if(actor!=null) actor.Companion=null;
            if(companion!=null)
            {
                companion.Companion=null;
                companion.SetPose(CharacterPose.Stand);
                companion=null;
            }
            pet?.End();
            pet=null;
            ClearSet();
            if (actor != null)
            {
                actor.transform.localPosition = origin;
                actor.Seated = false;
                actor.SetPose(CharacterPose.Stand);
                actor.SetOutfit(original);
            }
            if (game.Rig != null) { game.Rig.ActionFocus = null; game.Rig.Partner = null; game.Rig.ActionYaw = null; }
            if (engaged && game.Npcs != null) game.Npcs.Engage(null);
            if(visiting && game.Npcs!=null) game.Npcs.EndVisit();
        }
    }
}
