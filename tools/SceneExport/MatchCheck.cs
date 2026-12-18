using System;
using System.Collections.Generic;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    static class MatchCheck
    {
        static readonly List<CharacterPose> clips=new List<CharacterPose>();
        static int Cm(float n) => checked((int)Math.Round(n*100));
        static void CheckPlayback(MatchField field,CharacterModel[] models)
        {
            var reel=field.reel;
            foreach(int rate in new[]{1,4,12})
            foreach(int fps in new[]{30,60})
            {
                field.Rate(rate);
                int receives=0,sets=0,hits=0;
                float closest=1,farthest=0;
                for(int n=0;n<3;n++)
                {
                    var play=reel.plays[n];
                    int slot=play.side*reel.count+((play.shooter==4?1:4)+reel.count-1)%reel.count;
                    var skin=models[slot].GetComponentInChildren<SkinnedMeshRenderer>();
                    float previous=-1,last=-1;
                    for(float time=0;time<1;time+=rate/(fps*reel.duration))
                    {
                        float at=reel.ContactFrame(previous,time);
                        if(at<last || at>time) throw new Exception("Replay clock");
                        previous=time;last=at;
                        var ball=field.Frame(n,at);
                        Shim.Tick(1f/fps);
                        if(at==.64f) hits++;
                        if(at==.44f) sets++;
                        if(at<.15f || at>.40f) continue;
                        float gap=RigCheck.PassGap(skin);
                        if(!(gap>0 && gap<.015f)) throw new Exception($"Replay hands {rate}x {fps} Hz at {at}: {gap}");
                        if(at!=.27f) continue;
                        receives++;
                        var centre=(skin.bones[CharBody.WristL].position+skin.bones[CharBody.WristR].position)*.5f;
                        float distance=Vector3.Distance(centre,ball);
                        if(!(ball.y>centre.y && distance>=.155f && distance<=.24f))
                            throw new Exception($"Replay contact {rate}x {fps} Hz: {distance}");
                        closest=Math.Min(closest,distance);farthest=Math.Max(farthest,distance);
                    }
                }
                if(receives!=3 || sets!=3 || hits!=3) throw new Exception("Lost contact in accelerated replay");
                Console.WriteLine($"Volley {rate}x {fps} Hz: {receives} receptions, {sets} sets, {hits} attacks, wrist to ball {closest:F3}-{farthest:F3} m");
            }
            field.Rate(1);
        }

        public static int Run(Simulation sim,Exporter exporter)
        {
            sim.sports.Ensure(sim.Today);
            var state=sim.state.sports;
            var next=state.fixtures.Find(f=>!f.played);
            long day=next.day;
            next.day=sim.Today;
            if(MatchRoute.Find(sim,"coach_match_"+next.home)!=next ||
               MatchRoute.Find(sim,"coach_match_"+next.away)!=next ||
               MatchRoute.Find(sim,"watch_"+next.home)!=next ||
               MatchRoute.Find(sim,"coach_session_"+next.home)!=null) throw new Exception("Match routing");
            var squad=sim.sports.Squad(sim.sports.Team(next.home));
            state.agency.clients.Add(new ClientState{id=squad[0].id,teamId=next.home});
            state.coaching.match=new CoachPlay{fixture=state.fixtures.IndexOf(next)};
            var sideline=new GameObject("Banco");
            var coached=new MatchField(sideline.transform,sim,next,false);
            if(!coached.HasClients || !Array.Exists(sideline.GetComponentsInChildren<CharacterModel>(),m=>m.Pose==CharacterPose.Direct))
                throw new Exception("Missing agent or coach");
            state.coaching.match=null;
            state.agency.clients.Clear();
            next.day=day;
            Shim.Reset();
            Console.WriteLine("Verified coach routing and represented athlete");
            foreach(string sport in new[]{"futebol","basquete","volei"})
            {
                var teams=sim.content.teamList.FindAll(t=>t.sport==sport);
                var f=new FixtureState { sport=sport,home=teams[0].id,away=teams[1].id,played=true };
                for(int i=0;i<=100;i++)
                {
                    f.slot=i;
                    f.shootout=sport=="futebol" && i%2==0;
                    f.overtime=sport=="basquete" && i%2==0;
                    f.homeScore=sport=="volei"?3:sport=="basquete"?70+i%15:i%5;
                    f.awayScore=sport=="volei"?i%3:sport=="basquete"?f.homeScore+(i%7+2):f.shootout?f.homeScore:i%4;
                    if(i%4==0) (f.homeScore,f.awayScore)=(f.awayScore,f.homeScore);
                    f.winner=i%4==0?f.home:f.away;
                    var r=new MatchReel(f);
                    var last=r.plays[r.plays.Count-1];
                    if(last.home!=f.homeScore || last.away!=f.awayScore ||
                        f.shootout && (last.local>last.visitor)!=(f.winner==f.home)) throw new Exception("Score");
                    if(f.overtime && (last.period!=5 || last.clock!=2700)) throw new Exception("OT");
                    if(r.volley && last.period!=last.home+last.away) throw new Exception("Set");
                    for(int j=0;j<r.plays.Count;j++)
                    {
                        for(int n=0;n<=10;n++)
                        {
                            Vector3 p=r.Ball(j,n/10f);
                            if(!float.IsFinite(p.sqrMagnitude) || p.y<0) throw new Exception("Ball");
                            for(int m=0;m<2*r.count;m++)
                            {
                                p=r.Runner(j,m,n/10f,out _);
                                if(!float.IsFinite(p.sqrMagnitude) || Math.Abs(p.x)>r.half || Math.Abs(p.z)>r.width)
                                    throw new Exception("Player");
                            }
                        }
                    }
                }
                f.homeScore=sport=="volei"?3:sport=="futebol"?2:84;
                f.awayScore=sport=="volei"?2:sport=="futebol"?2:81;
                f.winner=f.home;
                Shim.Reset();
                var stadium=new GameObject("Stadium");
                var field=new MatchField(stadium.transform,sim,f,false);
                var models=stadium.GetComponentsInChildren<CharacterModel>();
                float worst=0;
                for(int n=0;n<field.reel.plays.Count;n++)
                {
                    var play=field.reel.plays[n];
                    var shooter=models[play.side*field.reel.count+(play.shooter+field.reel.count-1)%field.reel.count];
                    var bones=shooter.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                    if(n<10)
                    {
                        for(int k=0;k<=64;k++)
                        {
                            var at=field.Frame(n,k*.01f);
                            Shim.Tick(field.reel.duration*.01f);
                            if(sport=="volei" && k>=15 && k<=40)
                            {
                                var receiver=models[play.side*field.reel.count+((play.shooter==4?1:4)+field.reel.count-1)%field.reel.count];
                                var skin=receiver.GetComponentInChildren<SkinnedMeshRenderer>();
                                var centre=(skin.bones[CharBody.WristL].position+skin.bones[CharBody.WristR].position)*.5f;
                                float separation=RigCheck.PassGap(skin);
                                if(!(separation>=0 && separation<.015f))
                                    throw new Exception($"Receiver hands {n} frame {k}: {separation}");
                                if(k==27)
                                {
                                    float distance=Vector3.Distance(centre,at);
                                    if(!(at.y>centre.y && distance>=.155f && distance<=.24f))
                                        throw new Exception($"Missed reception {n}: {distance}");
                                    Console.WriteLine($"Receiver surfaces {separation:F4} m, ball to wrists {distance:F3} m");
                                }
                            }
                            if(k!=64) continue;
                            int joint=sport=="futebol"?CharBody.FootR:CharBody.WristR;
                            float gap=Vector3.Distance(at,bones[joint].position);
                            if(!float.IsFinite(gap) || gap>(sport=="futebol"?.24f:.32f)) throw new Exception($"Missed release {sport} {gap}");
                            worst=Math.Max(worst,gap);
                        }
                    }
                    else { field.Frame(n,.6f); Shim.Tick(.05f); }
                }
                if(sport=="volei") CheckPlayback(field,models);
                Console.WriteLine($"Peak ankle/wrist to ball centre at release over ten plays: {worst:F3} m");
                Console.WriteLine(sport+" OK, 101 fixtures + "+field.reel.plays.Count+" rendered plays");
                if(Environment.GetEnvironmentVariable("FRAMES")!="1") continue;
                var reel=field.reel;
                var tape=new List<object>();
                for(int i=0;i<reel.plays.Count;i++)
                {
                    var frames=new List<int[]>();
                    for(int k=0;k<=40;k++)
                    {
                        float t=k/40f;
                        var p=reel.Ball(i,t);
                        var frame=new List<int>{Cm(p.x),Cm(p.y),Cm(p.z)};
                        for(int j=0;j<2*reel.count;j++)
                        {
                            var a=reel.Runner(i,j,t,out var pose);
                            var d=reel.Facing(i,j,t,a,p,pose);
                            if(!clips.Contains(pose)) clips.Add(pose);
                            frame.Add(Cm(a.x)); frame.Add(Cm(a.z)); frame.Add(clips.IndexOf(pose)); frame.Add(Cm(Mathf.Atan2(d.x,d.z)));
                        }
                        frames.Add(frame.ToArray());
                    }
                    var scores=new List<string>();
                    for(int k=0;k<=40;k++) scores.Add(reel.Score(i,k/40f));
                    tape.Add(new {frames,scores,reel.plays[i].label});
                }
                exporter.Export(sport,new[]{MatchField.Court(null,reel)},new Dictionary<string,object>{
                    ["tape"]=tape,["teams"]=new[]{teams[0].name,teams[1].name},["duration"]=reel.duration,
                    ["half"]=reel.half,["width"]=reel.width,["count"]=reel.count,["poses"]=clips.ConvertAll(c=>c.ToString()) });
            }
            for(int side=0;side<2;side++)
            {
                Shim.Reset();
                var actor=CharacterModel.Create(null,new Appearance { skin=side+1,hairStyle=side+1 },Gender.Male,24);
                actor.SetDetail(2);
                actor.SetOutfit(OutfitKind.Sport,side==0?5:0);
                actor.faceCameraWhenIdle=false;
                actor.Face(Vector3.forward);
                int n=0;
                foreach(var pose in clips)
                {
                    actor.SetPose(pose);
                    for(int i=0;i<14;i++) Shim.Tick(.05f);
                    // Record exactly one stride so the wrap is continuous.
                    float period=pose==CharacterPose.Run?Mathf.PI*.2f:pose==CharacterPose.Ready?Mathf.PI*.5f:1.6f;
                    for(int k=0;k<32;k++)
                    {
                        actor.Synchronize(pose,(pose==CharacterPose.Dive?.84f:.64f)+(k-16)*.0125f);
                        Shim.Tick(period/32);
                        exporter.Export((side==0?"Azul":"Coral")+(n++),new[]{actor.gameObject},
                            new Dictionary<string,object>{["focus"]=new float[3]});
                    }
                }
                Console.WriteLine("Animation samples "+n);
            }
            return 0;
        }
    }
}
