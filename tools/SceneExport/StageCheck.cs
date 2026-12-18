using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

// Test doubles only for the controller, UI-facing hooks and audio. The scene coroutine,
// map, path follower, props, skinned model and furniture use the game sources.
namespace OpwnWorld.Game
{
    internal class GameController
    {
        public Simulation Sim;
        public StagePlayer Player;
        public StageController Rig = new StageController(), Npcs = new StageController();
    }

    internal class StageController
    {
        public Transform ActionFocus, Partner;
        public float? ActionYaw;
        public Transform avatar;
        public Transform AvatarOf(string id) => avatar;
        public void Engage(string id) { }
        public Simulation simulation;
        public void CollectPositions(List<Vector3> into)
        {
            if(avatar!=null) into.Add(avatar.position);
        }
        public PathMover Invite(CharacterState npc,Vector3 destination)
        {
            var mover=new GameObject("Guest").AddComponent<PathMover>();
            avatar=mover.transform;
            mover.model=CharacterModel.Create(avatar,npc.appearance,npc.gender,npc.AgeYears(simulation.Today));
            mover.Teleport(destination.x,destination.z);
            return mover;
        }
        public void EndVisit()
        {
            UnityEngine.Object.Destroy(avatar.gameObject);
            avatar=null;
        }
    }

    internal class StagePlayer
    {
        public PathMover mover;
        public WorldMap map;
        public Transform transform => mover.transform;
        public bool IsMoving => mover.IsMoving;
        public CharacterModel Model => mover.model;
        public string CurrentPlaceId => "home_player";
        public void Stop() => mover.Stop();
        public bool MoveTo(float x,float z) => mover.MoveTo(map,x,z);
    }

    internal class Atmosphere
    {
        public static Atmosphere Active => null;
        public float ActionSound(CharacterPose pose) => 1;
    }
}

namespace OpwnWorld.SceneExport
{
    static class StageCheck
    {
        const float dt = 1f/30;
        static void Drive(IEnumerator routine,Action tick)
        {
            while (routine.MoveNext())
            {
                if (routine.Current is IEnumerator nested) Drive(nested,tick);
                else
                {
                    float duration = routine.Current is WaitForSeconds wait ? wait.seconds : dt;
                    for (float t=0;t<duration;t+=dt) { Shim.Tick(dt); tick(); }
                }
            }
        }

        static void CheckDisk(Simulation sim)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            var disk=new FileSaveStorage(dir);
            var final=System.IO.Path.Combine(dir,"save1.json");
            try
            {
                var json=SaveSerializer.ToJson(sim);
                disk.Write("save1",json);
                System.IO.File.WriteAllText(final+".tmp","{");
                if(disk.Read("save1")!=json) throw new Exception("Partial temp replaced good save");
                System.IO.File.Move(final,final+".bak");
                System.IO.File.WriteAllText(final+".tmp",json);
                if(disk.Read("save1")!=json) throw new Exception("Interrupted rename");
                disk.Write("save1","{");
                if(SaveSerializer.FromJson(disk.Previous("save1")).playerId!=sim.Player.id)
                    throw new Exception("Missing backup");
                // A file at the directory path models a write failure even under privileged test runners.
                if(new FileSaveStorage(final).TryWrite("save1",json)) throw new Exception("False success");
                disk.Delete("save1");
                if(disk.Exists("save1") || disk.Previous("save1")!=null) throw new Exception("Delete");
                Console.WriteLine("Disk recovery, invalid directory, backup and deletion OK");
            }
            finally { if(System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir,true); }
        }

        static void CheckWaterMotion()
        {
            if (!GraphicsQuality.AmbientMotion) return;
            Shim.Reset();
            PropBuilder.ClearRuntime();
            foreach (string type in new[] { "pond", "water_trough", "fountain", "fountain_grand" })
            {
                var root = new GameObject(type).transform;
                PropBuilder.BuildWithDetail(root, type, 0, 0, 0, GraphicsQuality.PropDetail);
                var pivot = root.Find("Dynamic").GetChild(0);
                var start = pivot.localPosition;
                var forward = pivot.forward;
                bool moved = false, turned = false;
                for (int i = 0; i < 150; i++)
                {
                    Shim.Tick(1f / 30f);
                    var offset = pivot.localPosition - start;
                    if (Mathf.Abs(offset.x) + Mathf.Abs(offset.z) > .0001f)
                        throw new Exception(type + " water drifted sideways");
                    moved |= Mathf.Abs(offset.y) > .001f;
                    turned |= (pivot.forward - forward).sqrMagnitude > .0001f;
                }
                bool circular = type == "fountain" || type == "fountain_grand";
                if (!moved || turned != circular) throw new Exception(type + " water motion mismatch");
            }
            PropBuilder.ClearRuntime();
            Console.WriteLine("Pond and trough stay aligned, circular fountains rotate OK");
        }

        static void CheckStreetLights()
        {
            Shim.Reset();
            PropBuilder.ClearRuntime();
            int limit = GraphicsQuality.PropDetail == 0 ? 4 : GraphicsQuality.PropDetail == 1 ? 2 : 0;
            var street = new GameObject("Street").transform;
            for (int i=0;i<8;i++)
            {
                var lamp=Prims.Empty(street,"Post",new Vector3(i*4,0,0)).transform;
                PropBuilder.BuildWithDetail(lamp,"lamp",i*4,0,0,GraphicsQuality.PropDetail);
            }
            PropBuilder.SetLampsLit(true);
            foreach (int end in new[]{0,7})
            {
                PropBuilder.FocusLamps(new Vector3(4*end,0,0));
                int count=PropBuilder.Lamps.Count(l=>l.light.enabled);
                if(count!=limit || (limit>0 && !PropBuilder.Lamps[end].light.enabled))
                    throw new Exception("Street light budget or proximity");
            }
            PropBuilder.SetLampsLit(false);
            if(PropBuilder.Lamps.Any(l=>l.light.enabled)) throw new Exception("Street lights still on at dawn");
            PropBuilder.ClearRuntime();
            Console.WriteLine($"Nearest street lamps, budget {limit} and dawn OK");
        }

        public static int Run(Simulation sim,Exporter exporter)
        {
            CheckWaterMotion();
            CheckStreetLights();
            CheckDisk(sim);
            Shim.Reset();
            var game = new GameController { Sim = sim };
            game.Npcs.simulation=sim;
            var home = sim.world.ObjectsIn("home_player");
            var table = home.First(o=>o.type=="table");
            var mover = new GameObject("Player").AddComponent<PathMover>();
            game.Player = new StagePlayer { mover=mover,map=sim.world };
            var actor = CharacterModel.Create(mover.transform, new Appearance { shirt=0,hairStyle=11,skin=2,bag=1 },Gender.Female,26);
            actor.SetDetail(1);
            mover.model = actor;
            mover.Teleport(table.standX,table.standZ);
            bool capture = Environment.GetEnvironmentVariable("FRAMES") == "1";
            if (capture)
            {
                FurnitureBuilder.PlaceType = "home";
                var room = new GameObject("Kitchen").transform;
                Prims.Cube(room,"Floor",new Vector3(table.CenterX,-.05f,table.CenterZ),new Vector3(20,.1f,20),MaterialCache.Hex("#D7C6AB"));
                foreach (var obj in home.Where(o=>o.x<=table.x+1 && o.z<=table.z+1))
                {
                    var item = Prims.Empty(room,obj.type,new Vector3(obj.CenterX,.045f,obj.CenterZ));
                    var building = sim.world.Building(obj.placeId);
                    var def = building.objects.First(x=>x.x+building.x==obj.x && x.z+building.z==obj.z);
                    FurnitureBuilder.OrientAppliance(item.transform,building,def);
                    FurnitureBuilder.Build(item.transform,obj.type,obj.w,obj.d,obj.owner,MaterialCache.Hex("#4EA594"),obj.CenterX,obj.CenterZ);
                }
            }
            int count = 0;
            foreach (var id in new[]{"cook"}.Concat(sim.content.activities.Keys.Where(k=>k!="cook")))
            {
                var scene = new ActivityScene(game,"act:"+id,InteractionTarget.Place("home_player"));
                int frame = 0;
                var observed = new HashSet<CharacterPose>();
                var sets = new HashSet<string>();
                Drive(scene.Play(),()=>{
                    if (++frame>2000) throw new Exception("Timeout "+id);
                    observed.Add(actor.Pose);
                    if (id != "cook") return;
                    foreach (var go in Shim.Roots.Where(r=>r.name=="Kitchen action"))
                        foreach (var tr in go.GetComponentsInChildren<Transform>()) sets.Add(tr.gameObject.name);
                    if (capture && frame%2==0)
                        exporter.Export("Kitchen"+(frame/2-1),Shim.Roots.ToArray(),new Dictionary<string,object>{
                            ["focus"]=new[]{table.CenterX-.94f,.75f,table.CenterZ}, ["zoom"]=2.73f });
                });
                if (id=="cook")
                {
                    Console.WriteLine("Kitchen: "+string.Join(", ",observed)+" | "+string.Join(", ",sets)+" | "+frame/2+" frames");
                    if (!sets.Contains("Hinge") || !sets.Contains("Pan") || !sets.Contains("Plate")) throw new Exception("Kitchen route incomplete");
                }
                if (!observed.Contains(ActionCatalog.Resolve("act:"+id,null))) throw new Exception("Missing pose "+id);
                scene.End();
                Shim.Tick(dt);
                if (actor.Pose!=CharacterPose.Stand || actor.transform.localPosition.sqrMagnitude>.001f ||
                    game.Rig.ActionFocus!=null || mover.IsMoving || Shim.Roots.Any(x=>x.name=="Kitchen action"))
                    throw new Exception("Incomplete cleanup "+id);
                count++;
            }
            Console.WriteLine("Staged and cleared "+count+" actions");
            var examples = new HashSet<string>{"fotografo","caixa","barista","mecanico","medico","jardineiro"};
            bool jobs = Environment.GetEnvironmentVariable("JOBS") == "1";
            foreach (var job in sim.content.professions.Keys)
            {
                sim.Player.job = new JobState { professionId=job };
                var scene = new ActivityScene(game,"work",InteractionTarget.Place("home_player"));
                int frame=0;
                actor.Face(new Vector3(.4f,0,-1));
                var sequence = new List<CharacterPose>();
                Drive(scene.Play(),()=>{
                    if(jobs && examples.Contains(job) && frame++%2==0)
                    {
                        var p=actor.transform.position;
                        exporter.Export(job+(frame/2),new[]{mover.gameObject},new Dictionary<string,object>{
                            ["focus"]=new[]{p.x,p.y+.99f,p.z},["zoom"]=1.33f });
                    }
                    if(sequence.Count==0 || sequence.Last()!=actor.Pose) sequence.Add(actor.Pose);
                });
                var routine=ActionCatalog.Routines[job];
                bool seen=sequence.Contains(ActionCatalog.Jobs[job]) && sequence.First()==routine.opening && sequence.Last()==routine.ending;
                scene.End();
                Shim.Tick(dt);
                if (!seen || actor.Pose!=CharacterPose.Stand || actor.Outfit!=OutfitKind.Casual)
                    throw new Exception("Job "+job);
            }
            Console.WriteLine("Staged and cleared "+sim.content.professions.Count+" professions");
            sim.Player.birthDay=sim.Today-23*GameCalendar.DaysPerYear;
            sim.music.Ensure();
            sim.state.music.levels["canto"]=40;
            foreach(var inst in sim.content.music.instruments) if(!inst.voice) sim.Player.items[inst.item]=1;
            var options=new List<InteractionOption>();
            sim.music.Collect(InteractionTarget.Place(sim.Player.homePlaceId),options);
            var practice=options.Single(o=>o.id=="music_practice").children();
            void Check(string id,CharacterPose expected)
            {
                var scene=new ActivityScene(game,id,null);
                bool seen=false;
                Drive(scene.Play(),()=>seen |= actor.Pose==expected);
                scene.End();
                Shim.Tick(dt);
                if(!seen || actor.Pose!=CharacterPose.Stand) throw new Exception("Stage "+id);
            }
            var instruments=new Dictionary<string,CharacterPose>{
                ["violao"]=CharacterPose.Guitar,["bateria"]=CharacterPose.Drums,
                ["teclado"]=CharacterPose.Piano,["canto"]=CharacterPose.Sing};
            var actions=sim.music.InstrumentsPage().items.Where(i=>i.worldAction!=null).Select(i=>i.worldAction.id).ToList();
            foreach(var pair in instruments)
            {
                if(!actions.Contains("practice_"+pair.Key)) throw new Exception("Phone missing "+pair.Key);
                Check(practice.Single(o=>o.id=="practice_"+pair.Key).id,pair.Value);
                Check("lesson_"+pair.Key,pair.Value);
                Check("compose_"+pair.Key,pair.Value);
            }
            foreach(var id in new[]{"music_gig","music_microfone","music_rua","music_rehearse"})
                Check(id,CharacterPose.Sing);
            Check("music_teach",CharacterPose.Teach);
            Check("coach_session_fut_golden",CharacterPose.Direct);
            Check("scout_fut_golden",CharacterPose.Inspect);
            Console.WriteLine("Verified 19 music and sideline actions");
            foreach(string id in new[]{"local_trip","local_return","local_music","local_garden","local_family","local_photo","local_research","local_club","local_paint"})
                Check(id,ActionCatalog.Resolve(id,null));
            sim.state.meta.neighborhood.invitation=sim.Player.relationships[0].otherId;
            var shared=new ActivityScene(game,"local_music",null);
            bool duet=false;
            Drive(shared.Play(),()=>duet|=actor.Companion!=null && actor.Companion.Pose==CharacterPose.Guitar);
            shared.End();
            if(!duet || game.Npcs.avatar!=null || actor.Companion!=null || game.Rig.Partner!=null) throw new Exception("Missing guest");
            Console.WriteLine("9 neighborhood commands and guest musician OK");
            foreach(int age in new[]{8,16,28,72})
            {
                var partner=CharacterModel.Create(null,new Appearance(),Gender.Male,age);
                game.Npcs.avatar=partner.transform;
                partner.transform.position=actor.transform.position+Vector3.forward*.86f;
                foreach(string id in new[]{"meet","comfort"})
                {
                    var scene=new ActivityScene(game,id,InteractionTarget.Npc("partner"));
                    var expected=ActionCatalog.Resolve(id,null);
                    int frames=0;
                    float maxGap=0;
                    Transform Wrist(CharacterModel model)=>model.GetComponentsInChildren<SkinnedMeshRenderer>().Single().bones[CharBody.WristR];
                    var a=Wrist(actor); var b=Wrist(partner);
                    Drive(scene.Play(),()=>{
                        if(actor.Pose!=expected || partner.Pose!=expected) return;
                        if(++frames>20 && id=="meet")
                            maxGap=Math.Max(maxGap,Vector3.Distance(a.position,b.position));
                    });
                    scene.End();
                    Console.WriteLine($"Pair {age} {id}, {frames} frames"+(id=="meet"?$", max wrist separation {maxGap:F3} m":""));
                    if(frames<30 || actor.Companion!=null || partner.Companion!=null || actor.transform.localPosition.sqrMagnitude>.001f ||
                        !float.IsFinite(maxGap) || maxGap>.28f) throw new Exception("Pair "+id);
                }
                partner.gameObject.SetActive(false);
            }
            return 0;
        }
    }
}
