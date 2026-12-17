using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    public sealed class MatchField
    {
        readonly CharacterModel[] players;
        readonly Transform ball, shadow;
        readonly Transform[] flags=new Transform[6];
        public MatchReel reel;
        public bool HasClients { get; private set; }
        readonly CharacterModel coach;
        public static GameObject Court(Transform parent, MatchReel r)
        {
            var root = Prims.Empty(parent,"Arena",Vector3.zero);
            var field = root.transform;
            float l=r.half, w=r.width;
            const string white="#FFFAE4", ink="#16304B";
            Transform Box(float x,float y,float z,float dx,float dy,float dz,string color=white) =>
                Prims.Cube(field,"Arena",new Vector3(x,y,z),new Vector3(dx,dy,dz),MaterialCache.Hex(color)).transform;
            void Circle(float x,float y,float radius,string color)
            {
                for (int i=0;i<32;i++)
                {
                    float a=i*Mathf.PI/16;
                    Box(x+radius*Mathf.Cos(a),y,radius*Mathf.Sin(a),.075f,.06f,radius*.205f,color)
                        .localRotation=Quaternion.Euler(0,-i*11.25f,0);
                }
            }
            Box(0,-.18f,0,l*2+16,.3f,w*2+12,r.volley?"#218F95":r.basket?ink:"#227357");
            for(int i=0;i<16;i++)
                Box(l*((i+.5f)/8-1),-.05f,0,l/8,.1f,w*2,r.volley?"#EF935C":
                    r.basket?(i%2==0?"#E7B57F":"#EFC08A"):(i%2==0?"#479957":"#50A661"));
            Box(0,.01f,0,.1f,.02f,w*2);
            if (!r.volley) Circle(0,.025f,r.basket?1.8f:3.7f,white);
            for(int d=-1;d<=1;d+=2)
            {
                Box(d*l,.01f,0,.1f,.02f,2*w);
                Box(0,.01f,d*w,l*2,.02f,.1f);
                Box(0,.32f,d*(w+2),2*l+6,.68f,.2f,ink);
                for(int j=0;j<4;j++)
                {
                    Box(0,.35f+j*.58f,d*(w+3+j),2*l+6,.76f,1,ink);
                    for(int i=0;i<l*2+4;i++)
                    {
                        float x=i-l-2;
                        Box(x,1+j*.58f,d*(w+3+j),.66f,.67f,.48f,(i+j)%3==0?white:d==1?"#2988D5":"#F35546");
                        Box(x,1.49f+j*.58f,d*(w+3+j),.36f,.38f,.36f,(i+j)%2==0?"#DB996C":"#815443");
                    }
                }
                // End terraces and gates behind the goals. Keep the sideline nearest
                // the camera open above the seats, even at the lowest zoom.
                for(int row=0;row<5;row++)
                {
                    float h=.6f+row*.54f;
                    for(int wing=-1;wing<=1;wing+=2)
                    {
                        float x=d*(l+3.65f+row*.9f),z=wing*(w*.5f+1.6f);
                        Box(x,h*.5f,z,.9f,h,w,ink);
                        Box(x,h+.14f,z,.63f,.32f,w-.45f,row==2?white:d<0?"#2988D5":"#F35546");
                    }
                }
                Box(d*(l+6),3.4f,0,3.8f,.7f,3.2f,ink);
                Box(d*(l+5.6f),2.8f,w+5,.32f,5.6f,.32f,ink);
                Box(d*(l+5.6f),5.65f,w+5,4.5f,.35f,6,white);
                if(r.volley)
                {
                    Box(3*d,.01f,0,.1f,.02f,w*2);
                    Box(0,1.3f,d*(w+.32f),.14f,2.6f,.14f,ink);
                    Box(0,2.42f,0,.05f,.08f,2*w+.65f);
                    for(int i=0;i<5;i++) Box(0,1.42f+i*.2f,0,.022f,.023f,2*w+.65f,ink);
                    for(int i=-22;i<=22;i++) Box(0,1.92f,i*.2f,.023f,1,.022f,ink);
                    continue;
                }
                float depth=r.basket?5.8f:6, area=r.basket?2.45f:6;
                Box(d*(l-depth),.02f,0,.1f,.02f,2*area);
                for(int k=-1;k<=1;k+=2) Box(d*(l-depth/2),.02f,k*area,depth,.02f,.1f);
                if(r.basket)
                {
                    Circle(d*(l-depth),.025f,1.8f,white);
                    Box(d*(l+.45f),1.74f,0,.24f,3.5f,.24f,ink);
                    Box(d*l,3.45f,0,1,.16f,.14f,ink);
                    Box(d*(l-.56f),3.47f,0,.1f,1.06f,1.9f);
                    Box(d*(l-.76f),3.04f,0,.44f,.08f,.1f,"#EB4829");
                    Circle(d*(l-1.17f),3.04f,.28f,"#EB4829");
                }
                else
                {
                    Box(d*l,2.45f,0,.14f,.14f,6);
                    for(int k=-1;k<=1;k+=2) Box(d*l,1.22f,k*3,.14f,2.45f,.14f);
                    for(int k=-10;k<=10;k++) Box(d*(l+1),1.22f,k*.3f,.023f,2.44f,.023f);
                    for(int k=0;k<9;k++) Box(d*(l+1),k*.3f,0,.023f,.023f,6);
                }
            }
            Prims.CombineStatic(root);
            return root;
        }

        public MatchField(Transform root,Simulation sim,FixtureState fixture,bool onCourt)
        {
            reel=new MatchReel(fixture);
            Court(root,reel);
            for(int i=0;i<flags.Length;i++)
            {
                int d=i<3?1:-1;
                var flag=Prims.Empty(root,"Torcida",new Vector3((i%3-1)*reel.half*.72f,0,d*(reel.width+4))).transform;
                Prims.Cube(flag,"Haste",Vector3.up*.55f,new Vector3(.05f,1.1f,.05f),MaterialCache.Hex("#F3E5C9"));
                Prims.Cube(flag,"Bandeira",new Vector3(.49f,1,0),new Vector3(1,.62f,.06f),MaterialCache.Hex(d==1?"#2988D5":"#F35546"));
                Prims.Cube(flag,"Faixa",new Vector3(.49f,1,0),new Vector3(1,.14f,.07f),MaterialCache.Hex("#FFFAE4"));
                flags[i]=flag;
            }
            players=new CharacterModel[reel.count*2];
            if(sim.state.sports.coaching.match!=null)
            {
                var p=sim.Player;
                coach=CharacterModel.Create(root,p.appearance,p.gender,sim.PlayerAge);
                coach.PresentationClock=true;
                coach.SetDetail(1);
                coach.SetOutfit(OutfitKind.Work);
                coach.faceCameraWhenIdle=false;
                coach.transform.localPosition=new Vector3(-2,0,-reel.width-.89f);
                coach.Face(Vector3.forward);
                coach.SetPose(CharacterPose.Direct);
            }
            int homeKit=sim.content.teamList.IndexOf(sim.sports.Def(fixture.home));
            for(int side=0;side<2;side++)
            {
                string id=side==0?fixture.home:fixture.away;
                var squad=sim.sports.Squad(sim.sports.Team(id));
                squad.Remove(sim.Player);
                // Bring represented athletes into the visible subset without changing the actual team.
                int next=0;
                for(int j=0;j<squad.Count;j++)
                    if(sim.sports.ClientOf(squad[j].id)!=null)
                    {
                        var client=squad[j];
                        squad[j]=squad[next];
                        squad[next++]=client;
                    }
                if(onCourt && sim.sports.MyTeam?.id==id) squad.Insert(0,sim.Player);
                int kit=sim.content.teamList.IndexOf(sim.sports.Def(id));
                if(side==1 && kit%11==homeKit%11) kit=(kit+5)%11;
                for(int i=0;i<reel.count;i++)
                {
                    var c=squad.Count==0?null:squad[i%squad.Count];
                    var model=CharacterModel.Create(root,c?.appearance ?? new Appearance(),c?.gender ?? Gender.Male,c==sim.Player?sim.PlayerAge:24);
                    model.SetDetail(c==sim.Player?1:2);
                    if(c==sim.Player)
                        Prims.Ball(model.transform,"Você",Vector3.up*2.26f,Vector3.one*.19f,MaterialCache.Hex("#FFDC39"));
                    if(c!=null && c!=sim.Player && i<squad.Count && sim.sports.ClientOf(c.id)!=null)
                    {
                        HasClients=true;
                        Prims.Ball(model.transform,"Cliente",Vector3.up*2.26f,Vector3.one*.23f,MaterialCache.Hex("#47DFFF"));
                    }
                    model.SetOutfit(OutfitKind.Sport,kit);
                    model.faceCameraWhenIdle=false;
                    model.PresentationClock=true;
                    players[side*reel.count+(i+1)%reel.count]=model;
                }
            }
            ball=Prims.Ball(root,"Bola",Vector3.zero,Vector3.one*.31f,MaterialCache.Hex(reel.basket?"#F85D19":"#FFFEE9")).transform;
            if(reel.volley || reel.basket) foreach(var actor in players) actor.Track(ball);
            shadow=Prims.Ball(root,"Sombra",Vector3.zero,new Vector3(.35f,.014f,.35f),MaterialCache.Hex("#223342")).transform;
        }

        public void Rate(float rate)
        {
            if(coach!=null) coach.AnimationRate=rate;
            foreach(var actor in players) actor.AnimationRate=rate;
        }

        int lastIndex=-1;
        float lastTime;

        public Vector3 Frame(int index,float t)
        {
            var play=reel.plays[index];
            for(int i=0;i<flags.Length;i++)
            {
                var flag=flags[i];
                float cheer=play.points>0 && play.side==i/3 ? Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.84f,1,t)):0;
                float wave=Mathf.Sin(i*2+t*4*Mathf.PI);
                var point=flag.localPosition;
                point.y=1.95f+cheer*(.65f+.16f*wave);
                flag.localPosition=point;
                flag.localRotation=Quaternion.Euler(0,0,wave*(7+29*cheer));
            }
            var pos=reel.Ball(index,t);
            // Blend into the individual athlete's reach and back to the scripted arc.
            if(reel.volley || reel.basket)
            {
                float height=players[play.side*reel.count+play.shooter].Height;
                float weight=1-Mathf.SmoothStep(0,1,Mathf.Abs(t-.64f)/.12f);
                pos.y+=(height-1.84f)*1.4f*weight;
                if(reel.volley)
                {
                    int receiver=play.side*reel.count+(play.shooter==4?1:4);
                    float receive=1-Mathf.SmoothStep(0,1,Mathf.Abs(t-.27f)/.10f);
                    pos.y+=(players[receiver].Height-1.80f)*.62f*receive;
                }
            }
            ball.localPosition=pos;
            shadow.localPosition=new Vector3(pos.x,.045f,pos.z);
            for(int i=0;i<players.Length;i++)
            {
                var at=reel.Runner(index,i,t,out var pose);
                var actor=players[i];
                if(pose==CharacterPose.Run && index==lastIndex && t>lastTime)
                    actor.CoverGround((at-actor.transform.localPosition).magnitude,(t-lastTime)*reel.duration,i);
                actor.transform.localPosition=at;
                actor.Face(reel.Facing(index,i,t,at,pos,pose));
                actor.SetPose(pose);
                actor.Synchronize(pose,t,reel.volley && t>.24f);
            }
            lastIndex=index;
            lastTime=t;
            return pos;
        }
    }
}
