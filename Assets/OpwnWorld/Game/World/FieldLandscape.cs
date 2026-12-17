using UnityEngine;
using V=UnityEngine.Vector3;
using S=OpwnWorld.Game.OutdoorSurface;

namespace OpwnWorld.Game
{
    public static partial class PropBuilder
    {
        internal static void FieldOrchard(Transform parent)
        {
            var orchard=new[]{Hex("#60503A"),Hex("#658039"),Hex("#95AA54"),Hex("#415F35"),Hex("#E6A03D"),Hex("#BA6425")};
            void Tree(float x,float z,float size,int index)
            {
                if(index<8) FarmModels.Mango(index==3).Spawn(parent,null,new V(x,-.06f,z),size*1.58f,137*index);
                else TreeModel("tree_mango",index%2,1).Spawn(parent,orchard,new V(x,-.06f,z),size,137*index,index);
                if(MaterialCache.BlobShadow!=null)
                    Prims.Quad(parent,"Sombra",new V(x,-.038f,z),size*6,size*5,MaterialCache.BlobShadow);
            }
            Tree(-10.5f,2,1.08f,3);
            Tree(-12,-5,.86f,4);
            Tree(13.7f,12,1.29f,6);
            Tree(15.2f,-2,.84f,7);
            for(int i=0;i<11;i++) Tree(-26+5.4f*i,23+H(i,3,7)*6,1.04f+H(i,2,5)*.7f,i);
            WindPumpModel().Spawn(parent,null,new V(9.7f,0,15),.86f,25);
            SiloModel().Spawn(parent,null,new V(-12.3f,0,13),1.15f,26);
            SiloModel().Spawn(parent,null,new V(-15.9f,0,14.5f),.83f,43);
            for(int i=0;i<4;i++)
                HayBaleModel().Spawn(parent,null,new V(-10.3f+i%2*1.85f,0,7.3f+i/2*2.15f),.92f,70+i*6);
            for(int i=0;i<3;i++)
            {
                var pos=new V(9.2f+H(i,2,18)*3.1f,-.045f,-4+i*3.85f);
                CowModel(i%2).Spawn(parent,null,pos,.91f,35+i*151);
                if(MaterialCache.BlobShadow!=null) Prims.Quad(parent,"Sombra",pos+Vector3.up*.01f,2.1f,3.1f,MaterialCache.BlobShadow);
            }
        }
    }

    internal static class FieldLandscape
    {
        static Color C(string hex)=>MaterialCache.Hex(hex);
        static float H(int i,int salt)=>Prims.Hash(i,73,salt);
        static bool Lite=>GraphicsQuality.PropDetail==2;

        // A strip of stubble or freshly turned soil. The seed changes between
        // strips, but their edges meet at exactly the same height.
        internal static OutdoorModel Patch(bool worked,int seed)
        {
            string key="tillage_"+worked+"_"+seed+"_"+Lite;
            if(OutdoorModel.TryGet(key,out var cached)) return cached;
            var s=new OutdoorSculpt();
            if(worked)
            {
                s.Palette(C("#613E2D"),C("#472D22"),C("#79533D"));
                for(int i=0;i<10;i++)
                {
                    float x=-1.35f+.3f*i;
                    for(int j=0;j<5;j++)
                    {
                        float z=-1+j*.4f;
                        float top=.082f+.044f*H(i*5+j,seed);
                        V Ridge(float offset,float m)=>new V(x+offset,m,z);
                        var dz=V.forward*.4f;
                        var a=Ridge(-.151f,.012f);var b=Ridge(-.036f,top);
                        var c=Ridge(.056f,top*.85f);var d=Ridge(.151f,.012f);
                        var shift=dz+V.right*(.028f*Mathf.Sin(i+j));
                        s.Use(S.Ground,0).Xf().FlatQuad(a,a+dz,b+shift,b);
                        s.Use(S.Ground,2).Xf().FlatQuad(b,b+shift,c+shift,c);
                        s.Use(S.Ground,1).Xf().FlatQuad(c,c+shift,d+dz,d);
                    }
                }
                if(!Lite) for(int i=0;i<30;i++)
                    s.Use(S.Ground,i%3).Ball(new V(H(i,seed+47)*2.94f-1.47f,.095f,H(i,seed+65)*1.94f-.97f),.025f+.047f*H(i,78),1);
            }
            else
            {
                s.Palette(C("#C59446"),C("#F3CE79"),C("#AB6E32"));
                for(int i=0;i<(Lite?100:245);i++)
                {
                    float x=(i%10)*.3f-1.35f+(H(i,seed+1)-.5f)*.14f;
                    var p=new V(x,.012f,H(i,seed+8)*2-1);
                    var up=new V(.06f*H(i,3),.10f+.25f*H(i,seed+18),.06f);
                    var blade=s.Use(S.Foliage,i%3).Xf();
                    blade.DoubleTri(p-V.right*.023f,p+V.right*.023f,p+up);
                    blade.DoubleTri(p-V.forward*.02f,p+V.forward*.02f,p+up+new V(-.095f,-.04f,.015f));
                    if(i%3==0) blade.DoubleTri(p,p+new V(.17f,.017f,.09f),p+new V(.07f,.022f,.072f));
                }
            }
            return s.Bake(key);
        }

        internal static OutdoorModel Boundary()
        {
            string key="field_edge_"+Lite;
            if(OutdoorModel.TryGet(key,out var model)) return model;
            var s=new OutdoorSculpt().Palette(C("#936640"),C("#B78751"),C("#6B4B33"),C("#99A553"),C("#768638"),C("#E3C177"));
            // Curved, discontinuous tread marks with alternating chevrons.
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<34;i++)
            {
                float t=i/33f, z=8.1f+5.28f*t;
                float x=-1.73f-2.39f*(t*t*(3-2*t))+side*.76f;
                float angle=-32*Mathf.Sin(Mathf.PI*t);
                if(H(i,side+5)<.12f) continue;
                for(int k=-1;k<=1;k+=2)
                    s.Use(S.Ground,i%4==0?0:2).Box(new V(x+k*.078f,-.014f,z),new V(.18f,.007f,.057f),
                        Quaternion.Euler(0,angle+k*32,0));
            }
            for(int i=0;i<(Lite?360:1240);i++)
            {
                int end=i%2==0?-1:1;
                float x=H(i,5)*12.9f-6.45f;
                float z=(end>0?13.45f:-10.45f)+.32f*Mathf.Sin(x*1.8f)+H(i,13)*1.21f-.605f;
                if(end>0 && x< -2.7f && x> -5.3f) continue;
                float size=.038f+.122f*H(i,47);
                s.Use(S.Ground,3+i%2).Ball(new V(x,-.049f,z),new V(size*1.6f,.058f,size),1);
                if(i%2==0) s.Xf().DoubleTri(new V(x-size*.3f,-.02f,z),new V(x+size*.3f,-.02f,z),new V(x+size*.32f,size,z+.054f));
            }
            for(int i=0;i<(Lite?110:440);i++)
            {
                int end=i%2==0?-1:1;
                float x=H(i,23)*12-6, z=end*(8.02f+H(i,17)*H(i,17)*.73f);
                float r=.016f+.052f*H(i,3);
                s.Use(S.Ground,i%3).Ball(new V(x,-.014f,z),new V(r*1.31f,r*.5f,r),1);
                if(i%3==0) s.Use(S.Ground,5).Xf().DoubleTri(new V(x,.008f,z),new V(x+.16f,.012f,z+.09f),new V(x+.1f,.017f,z+.073f));
            }
            return s.Bake(key);
        }

        internal static OutdoorModel Meadow()
        {
            string key="field_verge_"+Lite;
            if(OutdoorModel.TryGet(key,out var model))return model;
            var s=new OutdoorSculpt().Palette(C("#8DA04A"),C("#566C31"),C("#BDAD5B"),C("#FFCD4A"),C("#F4E7BD"));
            for(int i=0;i<(Lite?510:1570);i++)
            {
                float z=H(i,11)*25-12;
                float x=(i%2==0?1:-1)*(6.04f+Mathf.Pow(H(i,21),1.6f)*3.2f);
                var p=new V(x,-.047f,z);
                float height=.15f+.34f*H(i,5);
                for(int j=0;j<4;j++)
                {
                    var dir=new V(Mathf.Cos(i+1.7f*j),0,Mathf.Sin(i+1.7f*j));
                    var cross=new V(-dir.z,0,dir.x)*.044f;
                    s.Use(S.Foliage,(i+j)%3).Xf().DoubleTri(p-cross,p+cross,p+dir*.18f+V.up*height*(1-j*.14f));
                }
                if(i%11==0)
                {
                    var top=p+V.up*height;
                    s.Use(S.Foliage,1).Rod(p,top,.009f,3,false);
                    s.Use(S.Foliage,3+i%2).Ball(top,new V(.075f,.04f,.075f),1);
                }
            }
            return s.Bake(key);
        }

        internal static OutdoorModel Barn()
        {
            const string key="tillage_barn";
            if(OutdoorModel.TryGet(key,out var barn)) return barn;
            var s=new OutdoorSculpt().Palette(C("#AC4932"),C("#843524"),C("#F2DBAF"),C("#3B4D52"),C("#26363D"),C("#4A2D20"));
            void Box(float x,float y,float z,float w,float h,float d,int paint,float angle=0)=>
                s.Use(S.Wood,paint).Box(new V(x,y,z),new V(w,h,d),Quaternion.Euler(0,0,angle));
            Box(0,2,0,8,4,6,0);
            for(int i=-11;i<=11;i++)
            {
                float x=i*.34f,h=4+(4-Mathf.Abs(x))*.52f;
                Box(x,h*.5f,-3.025f,.321f,h,.075f,i%3==0?1:0);
            }
            foreach(int side in new[]{-1,1})
            {
                Box(side*3.93f,2,-3.09f,.17f,4,.17f,2);
                Box(side*2.1f,5.03f,0,4.84f,.2f,6.85f,3,-side*28);
                for(int i=-8;i<=8;i++)
                    Box(side*2.1f,5.15f,i*.4f,4.87f,.055f,.045f,4,-side*28);
                Box(side*2.12f,5.02f,-3.48f,4.85f,.18f,.11f,2,-side*28);
                Box(side*1.98f,1.72f,-3.14f,.14f,3.44f,.12f,2);
                Box(side*.93f,1.65f,-3.13f,1.83f,3.28f,.12f,1);
                for(int k=-1;k<=1;k+=2)
                    Box(side*.93f,1.64f,-3.23f,.106f,3.55f,.06f,2,k*28);
                Box(side*2.97f,2.17f,-3.11f,1.23f,1.26f,.1f,2);
                Box(side*2.97f,2.17f,-3.18f,1.05f,1.08f,.07f,4);
                Box(side*2.97f,2.17f,-3.23f,.052f,1.08f,.05f,2);
                Box(side*2.97f,2.17f,-3.23f,1.05f,.052f,.05f,2);
                for(int i=-7;i<=7;i++) Box(side*4.03f,2,i*.39f,.065f,4,.055f,1);
            }
            // Eaves, gutter brackets, weatherboards and hayloft overhang.
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<6;i++)
                    Box(side*(2.18f+i*.335f),.25f,-3.08f,.29f,.42f,.10f,5);
                Box(side*1.99f,3.29f,-3.53f,.10f,.12f,.95f,5);
                Box(side*1.99f,3.04f,-3.53f,.08f,.58f,.09f,2);
                Box(side*.15f,1.52f,-3.32f,.055f,.38f,.075f,4);
            }
            Box(0,3.62f,-3.54f,4.92f,.13f,1.14f,3);
            Box(0,3.45f,-3.14f,4.32f,.2f,.17f,2);
            Box(0,4.6f,-3.12f,1.23f,1.23f,.1f,2);
            Box(0,4.6f,-3.18f,1.03f,1.03f,.08f,5);
            for(int i=-2;i<=2;i++) Box(0,4.6f+i*.17f,-3.235f,1.03f,.065f,.05f,1);
            return s.Bake(key);
        }
    }
}
