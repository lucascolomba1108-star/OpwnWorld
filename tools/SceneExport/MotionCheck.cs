using System;
using System.IO;
using System.Collections.Generic;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    static class MotionCheck
    {
        static void CheckStride()
        {
            foreach(AgeStage age in Enum.GetValues(typeof(AgeStage)))
            foreach(var sex in new[]{Gender.Female,Gender.Male})
            foreach(float setting in new[]{-.34f,-.65f,0f,.5f,1f})
            {
                var body=BodySpec.For(age,sex,1);
                float pace=Mathf.Max(0,setting), reach=setting<0?-setting:1;
                float height=0, min=10, max=-10;
                for(int i=0;i<=240;i++)
                {
                    float angle=i*Mathf.PI/120;
                    CharPoses.Walk(body,angle,pace,out var pose,reach);
                    CharPoses.Walk(body,angle+Mathf.PI,pace,out var other,reach);
                    if(Math.Abs(pose.thighL.x-other.thighR.x)>.002f || Math.Abs(pose.shinL-other.shinR)>.002f)
                        throw new Exception("Uneven stride "+age);
                    CharPoses.ApplyPosture(body,0,ref pose);
                    CharPoses.Ground(body,true,ref pose);
                    float y=pose.hipsPos.y/body.LegLen;
                    if(!float.IsFinite(y) || (i!=0 && Math.Abs(y-height)>.035f))
                        throw new Exception($"Stride discontinuity {age} {pace} at {i}: {height} -> {y}");
                    min=Math.Min(min,y); max=Math.Max(max,y);
                    height=y;
                }
                if(max-min>.26f) throw new Exception($"Excess hip travel {age} {pace}: {max-min}");
            }
            Console.WriteLine("Stride symmetry and vertical travel checked in 60 age, body and speed combinations");
        }

        public static int Run(ContentDatabase content, Exporter exporter)
        {
            CheckStride();
            foreach(var kind in new[]{CharacterPose.Spike,CharacterPose.Block,CharacterPose.Shot,CharacterPose.Pass})
            {
                CharPoses.Pose(kind,BodySpec.For(AgeStage.Adult,Gender.Male,1),Mathf.PI/4,0,out var p);
                bool pass=kind==CharacterPose.Pass;
                if(pass ? p.shinR<30 || p.armR.x>-70 : p.lift<.25f || p.armR.x>-100)
                    throw new Exception("Missing action at contact: "+kind);
            }
            var missing=new List<string>();
            foreach (var id in content.activities.Keys)
                if (!ActionCatalog.Activities.ContainsKey(id)) missing.Add("activity "+id);
            foreach (var id in content.professions.Keys)
                if (!ActionCatalog.Jobs.ContainsKey(id)) missing.Add("profession "+id);
            foreach(var inst in content.music.instruments)
                foreach(var prefix in new[]{"practice_","lesson_","compose_"})
                {
                    var action=prefix+inst.id;
                    if(ActionCatalog.Resolve(action,null)==CharacterPose.Talk) missing.Add(action);
                }
            foreach(var e in content.events.Values)
                if((e.context=="show" || e.context=="coach") &&
                    ActionCatalog.EventPose(e.context,null,e.id)==CharacterPose.Talk) missing.Add(e.id);
            foreach(var e in content.events.Values)
                if(e.context=="life" && !ActionCatalog.Life.ContainsKey(e.id)) missing.Add(e.id);
            string routes=Environment.GetEnvironmentVariable("ROUTES");
            if(!string.IsNullOrEmpty(routes))
            {
                foreach(string id in File.ReadAllLines(routes))
                    if(ActionCatalog.Resolve(id,null)==CharacterPose.Talk) missing.Add("generic gesture: "+id);
            }
            if(missing.Count>0) throw new Exception("Missing animation: "+string.Join(", ",missing));
            string path=Environment.GetEnvironmentVariable("COVERAGE");
            if(!string.IsNullOrEmpty(path))
            {
                using var csv=new StreamWriter(path,false,new System.Text.UTF8Encoding(true));
                csv.WriteLine("Tipo;ID;Nome;Preparação;Gesto principal;Conclusão;Contexto");
                string Label(string s) => "\""+(s??"").Replace("\"","\"\"")+"\"";
                foreach(var job in content.professions.Values)
                {
                    var r=ActionCatalog.Routines[job.id];
                    csv.WriteLine($"Profissão;{job.id};{Label(job.name)};{r.opening};{ActionCatalog.Jobs[job.id]};{r.ending};{r.uniform}");
                }
                foreach(var a in content.activities.Values)
                    csv.WriteLine($"Atividade;{a.id};{Label(a.name)};;{ActionCatalog.Activities[a.id]};;{a.category}");
                foreach(var e in content.events.Values)
                {
                    string motion=e.context=="work"?"Conforme profissão":ActionCatalog.EventPose(e.context,null,e.id).ToString();
                    csv.WriteLine($"Evento;{e.id};{Label(e.title)};;{motion};;{e.context}");
                }
            }
            var routines=new HashSet<(CharacterPose,CharacterPose,CharacterPose)>();
            var motions=new HashSet<CharacterPose>();
            foreach(var job in ActionCatalog.Routines)
            {
                var first=job.Value.opening;
                var main=ActionCatalog.Jobs[job.Key];
                var last=job.Value.ending;
                routines.Add((first,main,last));
                motions.Add(first);motions.Add(main);motions.Add(last);
            }
            Console.WriteLine($"{routines.Count} routines use {motions.Count} gestures");
            foreach(var ev in content.events.Values)
                if(ActionCatalog.EventPose(ev.context,"medico",ev.id)==CharacterPose.Stand) throw new Exception(ev.id);
            Console.WriteLine($"{content.events.Count} event definitions assigned by context");
            foreach(var species in content.pets.Keys)
            {
                Shim.Reset();
                var root=new GameObject("Owner");
                var pet=new PetScene(root.transform,species,false);
                for(int i=0;i<60;i++) pet.Tick(i/30f);
                pet.End();
                Shim.FlushDestroy();
                if(root.GetComponentsInChildren<Transform>().Length!=1) throw new Exception(species);
            }
            Console.WriteLine($"Mapped {content.activities.Count} activities, {content.professions.Count} jobs");
            foreach (var kind in (CharacterPose[])Enum.GetValues(typeof(CharacterPose)))
            {
                Shim.Reset();
                var actor = CharacterModel.Create(null, new Appearance(), Gender.Female, 23);
                actor.SetPose(kind);
                var joints = actor.GetComponentsInChildren<Transform>();
                var reference = new Quaternion[joints.Length];
                var scales = new Vector3[joints.Length];
                var faces=new HashSet<Mesh>();
                var face=Array.Find(actor.GetComponentsInChildren<MeshFilter>(),x=>x.gameObject.name=="Face");
                int motion = 0;
                for (int i=0; i<60; i++)
                {
                    Shim.Tick(1f/30);
                    if(kind==CharacterPose.Sing) faces.Add(face.sharedMesh);
                    for (int n=0; n<joints.Length; n++)
                    {
                        var q = joints[n].localRotation;
                        if (!float.IsFinite(q.x+q.y+q.z+q.w)) throw new Exception("Invalid rotation "+kind);
                        if (i == 15)
                        {
                            reference[n]=q;
                            scales[n]=joints[n].localScale;
                        }
                        if (i>15 && (reference[n]!=q || (scales[n]-joints[n].localScale).sqrMagnitude > 1e-8f))
                            motion++;
                    }
                    CharPoses.Pose(kind,BodySpec.For(AgeStage.Child,Gender.Male,1),i/30f,0,out var p);
                    if (!float.IsFinite(p.armR.x+p.head.y+p.thighL.z+p.rootPos.z)) throw new Exception(kind.ToString());
                }
                if(kind==CharacterPose.Sing && faces.Count<3) throw new Exception("Static singing face");
                if (motion==0) throw new Exception("No movement after blend "+kind);
                actor.SetPose(CharacterPose.Stand);
                Shim.Tick(.1f);
                foreach (var child in actor.GetComponentsInChildren<Transform>())
                    if (child.gameObject.name.StartsWith("Prop_")) throw new Exception("Leaked prop " + kind);
                Console.WriteLine(kind + " sampled, joint variation " + motion);
            }
            if (Environment.GetEnvironmentVariable("FRAMES") != "1") return 0;
            string[] shots = { "Kick Bounce", "Dance Exercise", "Sweep Fix", "Read Phone", "Cook Serve", "Guitar Volley", "Teach Write", "Talk Wave" };
            foreach (var shot in shots)
            {
                Shim.Reset();
                var root = Prims.Empty(null,"Stage",Vector3.zero).transform;
                Prims.Cube(root,"Ground",new Vector3(0,-.05f,0),new Vector3(20,.1f,20),MaterialCache.Hex("#DFE5DB"));
                var poses = shot.Split(' ');
                for (int i=0;i<2;i++)
                {
                    var actor = CharacterModel.Create(root,new Appearance { skin=i+1,hairStyle=i==0?11:8, shirt=i==0?0:4, pants=i, bag=1,topStyle=1,bottomStyle=2 },
                        i==0 ? Gender.Female : Gender.Male,25);
                    actor.SetDetail(1);
                    actor.transform.localPosition = new Vector3(i==0?-.84f:.84f,0,0);
                    actor.Face(new Vector3(i==0?.48f:-.48f,0,-1));
                    var kind = Enum.Parse<CharacterPose>(poses[i]);
                    if (ActionCatalog.Uniform(kind) == OutfitKind.Sport) actor.SetOutfit(OutfitKind.Sport,i*5);
                    actor.SetPose(kind);
                }
                for (int i=0;i<15;i++) Shim.Tick(1f/30);
                for (int i=0;i<45;i++)
                {
                    exporter.Export(poses[0]+i,new[]{root.gameObject},new Dictionary<string,object>{
                        ["focus"]=new[]{0f,poses[1]=="Volley"?1.42f:1f,0f}, ["zoom"]=poses[1]=="Volley"?2f:1.53f });
                    Shim.Tick(1f/30); Shim.Tick(1f/30);
                }
                Console.WriteLine("Captured " + shot);
            }
            return 0;
        }
    }
}
