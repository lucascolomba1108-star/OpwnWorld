using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    // The event studio owns all performers, so dismissing a decision also removes the crowd.
    internal static class Concert
    {
        public static CharacterPose Lead(Simulation sim)
        {
            sim.music.BestLevel(out var instrument);
            return ActionCatalog.Instrument(instrument?.id ?? "canto");
        }

        public static void Build(Transform stage,Simulation sim,CharacterPose solo)
        {
            void Block(string name,float x,float y,float z,float w,float h,float d,string tint)
                => Prims.Cube(stage,name,new Vector3(x,y,z),new Vector3(w,h,d),MaterialCache.Hex(tint));
            Block("Palco",0,-.27f,.42f,8,.52f,3.3f,"#21233B");
            Block("Faixa",0,-.12f,-1.25f,8,.046f,.05f,"#F9AF52");
            Block("Fundo",0,1.4f,2,9,3.8f,.12f,"#211936");
            for(int i=-13;i<=13;i++)
            {
                float height=.7f+.51f*Mathf.Cos(i*1.42f)+.66f*Mathf.Abs(Mathf.Sin(i*.47f));
                Block("Luz",i*.29f,1.32f,1.88f,.09f,height,.04f,i%3==0?"#59CECD":"#B363A7");
            }
            for(int k=-1;k<=1;k+=2)
            {
                Block("Caixa",k*3, .62f,0,.56f,1.24f,.56f,"#151829");
                for(int j=0;j<2;j++)
                    Prims.Ball(stage,"Alto-falante",new Vector3(k*3,.34f+j*.56f,-.285f),
                        new Vector3(.43f,.43f,.085f),MaterialCache.Hex("#495270"));
            }
            var members=sim.music.BandMembers();
            var roles=new[]{CharacterPose.Guitar,CharacterPose.Drums,CharacterPose.Piano,CharacterPose.Sing};
            int role=0;
            for(int i=0;i<members.Count && i<3;i++)
            {
                if(roles[role]==solo) role++;
                var c=members[i];
                var a=CharacterModel.Create(stage,c.appearance,c.gender,c.AgeYears(sim.Today));
                a.transform.localPosition=new Vector3(i==0?-1.65f:i==1?1.65f:.88f,0,i==2?1.24f:.34f);
                a.SetDetail(1);
                a.PresentationClock=true;
                a.faceCameraWhenIdle=false;
                a.Face(new Vector3(-a.transform.localPosition.x*.13f,0,-1));
                a.SetPose(roles[role++]);
            }
            int count=sim.state.music.show?.tier=="rua"?4:8;
            for(int i=0;i<count;i++)
            {
                float x=(i%2==0?-1:1)*(.71f+(i/2)*.77f);
                var look=new Appearance{skin=i%5,hairStyle=i+1,shirt=3+i};
                var fan=CharacterModel.Create(stage,look,i%3==0?Gender.Male:Gender.Female,22+i);
                fan.transform.localPosition=new Vector3(x,-.54f,-1.84f-.21f*(i%3));
                fan.SetDetail(2);
                fan.PresentationClock=true;
                fan.faceCameraWhenIdle=false;
                fan.Face(new Vector3(-x*.32f,0,1));
                fan.SetPose(i%3==0?CharacterPose.Dance:CharacterPose.Clap);
            }
        }
    }
}
