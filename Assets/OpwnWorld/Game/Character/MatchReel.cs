using System;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    // Presentation only. No draw from the simulation RNG and no second application of a score.
    public sealed class MatchReel
    {
        public struct Play
        {
            public int side, points, period, home, away, local, visitor, clock, shooter;
            public bool penalty;
            public string label;
        }

        public readonly List<Play> plays = new List<Play>();
        public readonly bool volley, basket;
        public readonly int count;
        public readonly float half, width, duration;
        // A fast replay can skip over the exact contact even at 60 Hz. Render
        // that instant once without changing the match clock or the result.
        public float ContactFrame(float previous,float current)
        {
            if(volley && previous<.27f && current>=.27f) return .27f;
            if(volley && previous<.44f && current>=.44f) return .44f;
            if(previous<.64f && current>=.64f) return .64f;
            return current;
        }

        readonly System.Random rng;
        int home, away, local, visitor;
        public int Home => home;
        public int Away => away;

        public MatchReel(FixtureState f)
        {
            rng = new System.Random((int)Rng.StableHash(f.home+"/"+f.away+"/"+f.day+"/"+f.slot));
            volley = f.sport == "volei";
            basket = f.sport == "basquete";
            count = basket ? 5 : 6;
            half = volley ? 9 : basket ? 14 : 22;
            width = volley ? 4.5f : basket ? 7.5f : 12;
            duration = volley ? 3.35f : basket ? 3.8f : 6.1f;
            if (!f.played) { Add(0,0,1,0); Add(1,0,1,0); return; }
            if (volley) Sets(f.homeScore,f.awayScore);
            else Timed(f);
            if (home != f.homeScore || away != f.awayScore) throw new InvalidOperationException("Placar inconsistente");
        }

        void Add(int side,int points,int period,int clock,bool penalty=false)
        {
            if (penalty || volley)
            {
                if (side == 0) local += points; else visitor += points;
                if (volley && Math.Max(local,visitor) >= (period==5 ? 15 : 25) && Math.Abs(local-visitor)>=2)
                {
                    if (local>visitor) home++; else away++;
                }
            }
            else if (side==0) home += points; else away += points;
            plays.Add(new Play {side=side,points=points,period=period,clock=clock,penalty=penalty,
                home=home,away=away,local=local,visitor=visitor,shooter=rng.Next(1,count),
                label=penalty ? (points>0?"Pênalti convertido":"Defesa") : volley ? "Ponto" :
                    points==0 ? (basket?"Rebote":"Defesa") : basket ? (points==3?"Cesta de três":"Cesta") : "Gol!"});
        }

        void Sets(int a,int b)
        {
            // Reserve the winning set, so no game continues after a third victory.
            int last = a>b?0:1;
            a-=1-last; b-=last;
            int total=a+b+1;
            for (int n=1;n<=total;n++)
            {
                int side = n==total ? last : rng.Next(a+b)<a ? 0:1;
                if (n!=total) { if (side==0) a--; else b--; }
                local=visitor=0;
                int target=n==5 ? 15:25;
                int loser=rng.Next(target-10,target-1);
                int h=side==0 ? target-1:loser, v=side==1 ? target-1:loser;
                while (h+v>0)
                {
                    int serve=rng.Next(h+v)<h ? 0:1;
                    if (serve==0) h--; else v--;
                    Add(serve,1,n,0);
                }
                Add(side,1,n,0);
            }
        }

        List<int> Scores(int amount)
        {
            var list=new List<int>();
            while (amount>0)
            {
                int value = !basket ? 1 : amount==3 || (amount>=5 && rng.Next(4)==0) ? 3 : Math.Min(amount,2);
                list.Add(value);
                amount-=value;
            }
            return list;
        }

        void Timed(FixtureState f)
        {
            int extra = f.overtime ? Math.Abs(f.homeScore-f.awayScore) : 0;
            int a=f.homeScore, b=f.awayScore;
            if (extra>0) a=b=Math.Min(a,b);
            var left=Scores(a); var right=Scores(b);
            int pairs = basket ? Math.Max(left.Count,right.Count)+12 : Math.Max(12,Math.Max(a,b)+3);
            int periods=basket?4:2, seconds=basket?2400:5400;
            for (int i=0;i<2*pairs;i++)
            {
                var team = i%2==0 ? left:right;
                int value=0;
                if (rng.Next(pairs-i/2)<team.Count)
                {
                    value=team[team.Count-1]; team.RemoveAt(team.Count-1);
                }
                Add(i%2,value,1+i*periods/(2*pairs),(i+1)*seconds/(2*pairs));
            }
            if (extra>0)
            {
                var overtime=Scores(extra);
                for(int i=0;i<overtime.Count;i++)
                    Add(f.homeScore>f.awayScore?0:1,overtime[i],5,2400+(i+1)*300/overtime.Count);
            }
            if (!f.shootout) return;
            // Four each after five attempts, then sudden death. No fictitious extra goal in the table.
            for (int i=0;i<12;i++)
            {
                bool scored=i<10 ? i!=2 && i!=5 : (i==10)==(f.winner==f.home);
                Add(i%2,scored?1:0,3,5400,true);
            }
        }

        // The controllable athlete occupies slot one. Use only scores already awarded by the simulation.
        public void AssignPlayer(int side,int units)
        {
            for(int i=0;i<plays.Count;i++)
            {
                var play=plays[i];
                if(play.side!=side || play.penalty || play.points==0) continue;
                bool credit=units>=play.points;
                if(credit)
                {
                    units-=play.points;
                    play.shooter=1;
                    play.label=volley?"Seu ponto!":basket?"Sua cesta!":"Seu gol!";
                }
                else if(play.shooter==1) play.shooter=2;
                plays[i]=play;
            }
        }

        public string Score(int index,float progress)
        {
            var play=plays[index];
            var previous=index==0 ? default : plays[index-1];
            var shown=progress>=.84f ? play : previous;
            int clock=(int)Mathf.Lerp(previous.clock,play.clock,progress);
            string phase=volley ? play.period+"º set" : play.penalty ? "Pênaltis" :
                (basket ? play.period==5?"Prorrogação":play.period+"º quarto" : play.period+"º tempo")
                +"   "+(clock/60).ToString("00")+":"+(clock%60).ToString("00");
            string points=(volley || play.penalty) ? (shown.period==play.period ? "  •  "+shown.local+" : "+shown.visitor : "  •  0 : 0") : "";
            return phase+"     "+shown.home+" × "+shown.away+points;
        }

        // Coordinates in metres. X runs between goals. Volleyball players stay on their own side.
        public Vector3 Runner(int index,int number,float t,out CharacterPose motion)
        {
            var play=plays[index];
            int side=number/count, slot=number%count;
            float sign=side==0 ? 1:-1;
            bool attack=side==play.side;
            float lateral=(slot%2==0?1:-1)*(.32f+.11f*(slot%3));
            bool shooting=slot==play.shooter && attack;
            float stop=shooting?.53f:.61f;
            float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/stop));
            float x,z;
            motion=CharacterPose.Run;
            if (volley)
            {
                if(attack && play.shooter!=1)
                {
                    if(slot==play.shooter) slot=1;
                    else if(slot==1) slot=play.shooter;
                }
                x=slot<3 ? -2:-6;
                z=(slot%3-1)*2.85f;
                x+=.68f*Mathf.Sin(t*6+slot);
                if (slot==1) { x=-.98f; motion=t>.46f && t<.82f ? (attack?CharacterPose.Spike:CharacterPose.Block) : CharacterPose.Ready; }
                else if (slot==4) motion=CharacterPose.Pass;
                else if (slot==2 && attack && t>.31f && t<.55f) motion=CharacterPose.Shot;
                else if (slot==5 && !attack && t<.24f) { x=-8.65f; motion=CharacterPose.Shot; }
                else motion=CharacterPose.Ready;
            }
            else if (!basket && slot==0)
            {
                x= -half+1;
                z= Mathf.Sin(t*5+index)*1.6f;
                motion= !attack && t>.68f && t<.96f ? CharacterPose.Dive : CharacterPose.Ready;
            }
            else
            {
                float near=basket ? (play.points==3 ? .35f:.68f) : play.penalty ? .60f:.62f;
                float start=attack ? -.25f-.08f*slot : -.1f-.06f*slot;
                float end=attack ? slot==play.shooter?near:.52f-.14f*(slot%4) : -.77f+.12f*(slot%4);
                x=half*Mathf.Lerp(start,end,u);
                z=width*(lateral+.09f*Mathf.Sin(5*Mathf.Min(t,stop)+slot+index));
                if (slot==play.shooter && attack)
                {
                    z*=1-.72f*u;
                    if(t>.48f && t<.85f) motion=basket?CharacterPose.Shot:CharacterPose.Strike;
                    else if(play.penalty || t>=.85f) motion=CharacterPose.Ready;
                    if(play.penalty) {x=half*near;z=0;}
                }
                else if (play.penalty)
                {
                    x=attack ? -4:-3;
                    z=(slot-3)*2.1f;
                    motion=CharacterPose.Ready;
                }
                else if (basket && !attack && slot==play.shooter && t>.48f && t<.83f) motion=CharacterPose.Block;
                else if (t>.59f) motion=CharacterPose.Ready;
            }
            if (t>=.85f && play.points>0) motion=attack ? CharacterPose.Celebrate:CharacterPose.SadSlump;
            return new Vector3(sign*x,0,sign*z);
        }

        public Vector3 Facing(int index,int number,float t,Vector3 at,Vector3 ball,CharacterPose motion)
        {
            float sign=number<count?1:-1;
            if(motion==CharacterPose.Strike || motion==CharacterPose.Shot || motion==CharacterPose.Spike ||
               motion==CharacterPose.Block) return Vector3.right*sign;
            var dir=motion==CharacterPose.Run ? Runner(index,number,t+.01f,out _)-at : ball-at;
            return dir.x*dir.x+dir.z*dir.z<.0001f ? Vector3.right*sign : dir;
        }

        public Vector3 Ball(int index,float t)
        {
            var p=plays[index];
            int team=p.side*count, other=count-team;
            float sign=p.side==0?1:-1;
            Vector3 At(int i,float y,float time) => Runner(index,i,time,out _)+Vector3.up*y;
            Vector3 Arc(Vector3 a,Vector3 b,float k,float h)
            {
                k=Mathf.Clamp01(k);
                return Vector3.Lerp(a,b,k)+Vector3.up*(4*h*k*(1-k));
            }
            if (volley)
            {
                var server=At(other+5,2,.04f);
                var receive=At(team+(p.shooter==4?1:4),1.27f,.27f)+Vector3.right*(sign*.54f);
                var set=At(team+(p.shooter==2?1:2),2.23f,.44f)+Vector3.right*(sign*.35f);
                var smash=At(team+p.shooter,2.66f,.64f)+Vector3.right*(sign*.35f);
                if(t<.27f) return Arc(server,receive,t/.27f,2.35f);
                if(t<.44f) return Arc(receive,set,(t-.27f)/.17f,1.45f);
                if(t<.64f) return Arc(set,smash,(t-.44f)/.20f,1.53f);
                return Arc(smash,new Vector3(sign*6.5f,.12f,index%2==0?-2:2),(t-.64f)/.2f,.48f);
            }
            float h=basket?1.2f:.14f;
            int n=team+p.shooter, mate=team+(p.shooter%(count-1))+1;
            Vector3 release=At(n,basket?2.28f:.23f,.64f)+Vector3.right*sign*.44f;
            if (!p.penalty && t<.32f)
                return Arc(At(team+(basket?0:(p.shooter+1)%(count-1)+1),h,0),At(mate,h,.32f),t/.32f,basket?.32f:.88f);
            if (!p.penalty && t<.54f) return Arc(At(mate,h,.32f),At(n,h,.54f),(t-.32f)/.22f,basket?.37f:.15f);
            if (t<.64f) return p.penalty ? release : Arc(At(n,h,.54f),release,(t-.54f)/.1f,0);
            Vector3 finish=basket ? new Vector3(sign*(half-1.17f),3.04f,p.points==0?.55f:0) :
                p.points>0 ? new Vector3(sign*(half+.45f),.84f,(index%3-1)*1.75f) : At(other,.82f,.84f);
            if(t<.84f) return Arc(release,finish,(t-.64f)/.2f,basket?1.65f:.9f);
            if (basket) return Arc(finish,finish+new Vector3(p.points==0?-sign*2:0,-2.9f,0),(t-.84f)/.16f,0);
            return Arc(finish,new Vector3(finish.x,.14f,finish.z),(t-.84f)/.16f,0);
        }
    }
}
