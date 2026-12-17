using System;
using System.Collections.Generic;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    static class PoseReview
    {
        public static int Show(Simulation sim,Exporter exporter)
        {
            Shim.Reset();
            if(Environment.GetEnvironmentVariable("CONCERT_PCM") is string path)
            {
                using var audio=new System.IO.BinaryWriter(System.IO.File.Create(path));
                foreach(float v in ConcertTrack.Render()) audio.Write(v);
            }
            var stage=new GameObject("Show");
            var band=sim.state.music.band=new BandState();
            foreach(var c in sim.state.characters)
                if(c!=sim.Player && c.alive && c.AgeYears(sim.Today)>=20 && band.members.Count<3)
                    band.members.Add(c.id);
            var lead=CharacterModel.Create(stage.transform,new Appearance{shirt=6,hairStyle=1},Gender.Female,27);
            lead.SetDetail(1);
            lead.faceCameraWhenIdle=false;
            lead.Face(Vector3.back);
            lead.SetPose(CharacterPose.Sing);
            Concert.Build(stage.transform,sim,CharacterPose.Sing);
            if(stage.GetComponentsInChildren<CharacterModel>().Length!=12) throw new Exception("Incomplete stage");
            for(int f=-12;f<=48;f++)
            {
                Shim.Tick(1f/18);
                if(f>=0) exporter.Export("Show"+f,new[]{stage},new Dictionary<string,object>{
                    ["focus"]=new[]{0f,.88f,0f},["zoom"]=1.54f,["fps"]=18});
            }
            return 0;
        }

        public static int Run(Exporter exporter,string mode)
        {
            var poses=(CharacterPose[])Enum.GetValues(typeof(CharacterPose));
            bool platform=mode=="platform";
            bool grips=mode=="grips" || platform;
            bool close=mode=="hands" || grips;
            if(close) poses=new[]{CharacterPose.Phone,CharacterPose.Carry,CharacterPose.Drive,CharacterPose.Wave,CharacterPose.Read,CharacterPose.WorkAtDesk};
            if(grips) poses=new[]{CharacterPose.Shake,CharacterPose.Reach,CharacterPose.Celebrate,
                CharacterPose.Fold,CharacterPose.Talk,CharacterPose.Knead};
            if(platform) poses=new[]{CharacterPose.Pass,CharacterPose.Run,CharacterPose.Roller,CharacterPose.Sing};
            bool sport=mode=="sport";
            if(sport) poses=new[]{CharacterPose.Bounce,CharacterPose.Volley,CharacterPose.Shot,CharacterPose.Spike,CharacterPose.Pass,CharacterPose.Block};
            bool elbows=mode=="elbows";
            if(elbows) poses=new[]{CharacterPose.Teach,CharacterPose.Roller,CharacterPose.Pass,CharacterPose.Bounce,CharacterPose.Dance};
            if(mode=="farm") { elbows=true; poses=new[]{CharacterPose.Water,CharacterPose.Sow,CharacterPose.Feed,CharacterPose.Curd,CharacterPose.Reap,CharacterPose.Bag,CharacterPose.Haul}; }
            if(mode=="outings") { elbows=true; poses=new[]{CharacterPose.Sled,CharacterPose.Ride,CharacterPose.Surf,CharacterPose.Snowshoe,CharacterPose.Refuel,CharacterPose.Stitch,CharacterPose.Paint,CharacterPose.FreeThrow}; }
            if(mode=="equipment") { elbows=true; poses=new[]{CharacterPose.Fish,CharacterPose.Ski,CharacterPose.Hockey}; }
            int count=close || elbows?1:sport?2:4;
            for(int start=0;start<poses.Length;start+=count)
            {
                Shim.Reset();
                var root=new GameObject("Stage");
                Prims.Cube(root.transform,"Floor",new Vector3(0,-.05f,0),new Vector3(30,.1f,30),MaterialCache.Hex("#C1D2CF"));
                var name=poses[start].ToString();
                Transform wrist=null, actor=null;
                for(int j=0;j<count && j+start<poses.Length;j++)
                {
                    var pose=poses[start+j];
                    var model=CharacterModel.Create(root.transform,new Appearance {skin=j%3+1,hairStyle=j+1,shirt=j+3},j%2==0?Gender.Male:Gender.Female,25);
                    model.SetDetail(close?0:1);
                    if(sport || (elbows && (pose==CharacterPose.Bounce || pose==CharacterPose.Pass))) model.SetOutfit(OutfitKind.Sport,j+2);
                    model.faceCameraWhenIdle=false;
                    if(elbows) model.Face(new Vector3(pose==CharacterPose.Dance?.25f:1.8f,0,-1));
                    else if(grips && pose==CharacterPose.Fold) model.Face(new Vector3(-1,0,-.35f));
                    else model.Face(new Vector3(close && pose==CharacterPose.Phone?1.2f:j%2==0?.51f:-.45f,0,-1));
                    model.transform.localPosition=Vector3.right*((j-(count-1)*.5f)*(sport?2.36f:2.08f));
                    model.Seated=pose==CharacterPose.Sit;
                    if(model.Seated)
                        Prims.Cube(root.transform,"Bench",model.transform.localPosition+new Vector3(0,.195f,.09f),
                            new Vector3(.56f,.39f,.40f),MaterialCache.Hex("#98704A"));
                    model.SetPose(pose);
                    if(grips)
                    {
                        actor=model.transform;
                        wrist=model.GetComponentsInChildren<SkinnedMeshRenderer>()[0].bones[CharBody.WristR];
                    }
                }
                for(int f=-18;f<(close?49:37);f++)
                {
                    if(grips) actor.localPosition=Vector3.zero;
                    Shim.Tick(close?1f/24:1f/18);
                    if(f<0) continue;
                    float h=name=="Drive"?.99f:name=="Wave"?1.65f:name=="Phone"?1.30f:1.08f;
                    if(grips)
                    {
                        h=1.2f;
                        var focus=wrist.position;
                        if(platform && name=="Pass")
                            focus=(focus+actor.GetComponentsInChildren<SkinnedMeshRenderer>()[0].bones[CharBody.WristL].position)*.5f;
                        actor.localPosition=new Vector3(0,h,.35f)-focus;
                    }
                    exporter.Export(name+f,new[]{root},new Dictionary<string,object>{
                        ["focus"]=close?new[]{name=="Wave"?-.37f:0f,h,name=="Wave"?0f:.35f}:new[]{0f,elbows?1.05f:sport?1.43f:1.15f,0f},
                        ["zoom"]=elbows?1.15f:sport?1.84f:grips?.31f:close?(name=="Phone"?.36f:.62f):1.39f,["fps"]=close?24:18});
                }
                Console.WriteLine(name);
            }
            return 0;
        }
    }
}
