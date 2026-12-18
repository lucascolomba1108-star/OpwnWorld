using UnityEngine;
using M = OpwnWorld.Game.OutdoorMeshes;
using S = OpwnWorld.Game.OutdoorSurface;
using V = UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    // Small shared meshes. Dimensions in metres, snout facing local +Z.
    static class FarmModels
    {
        static bool Simple => GraphicsQuality.PropDetail >= 2;
        static string Key(string id) => Simple ? id+"_low" : id;
        static Color C(string hex) => MaterialCache.Hex(hex);
        public static OutdoorModel Straw()
        {
            string key=Key("pen_straw");
            if(OutdoorModel.TryGet(key,out var model)) return model;
            var s=new OutdoorSculpt().Palette(C("#E7BE71"),C("#AE743D"),C("#D6A253"));
            for(int j=0;j<(Simple?82:315);j++)
            {
                float x=Prims.Hash(j,5,9)*3.38f-1.69f,z=Prims.Hash(j,7,10)*3.38f-1.69f;
                if(x*x+z*z<1.6f && j%4!=0) continue;
                var start=new V(4.8f+x,.053f,z);
                float a=j*2.4f;
                var end=start+new V(Mathf.Cos(a)*.174f,.013f,Mathf.Sin(a)*.174f);
                var across=new V(-Mathf.Sin(a)*.017f,0,Mathf.Cos(a)*.017f);
                s.Use(S.Ground,j%3).Xf().DoubleTri(start,end,(start+end)*.5f+across);
            }
            return s.Bake(key);
        }

        public static OutdoorModel Pig(bool grazing)
        {
            string key=Key(grazing?"pig_feeding":"pig_standing");
            if(OutdoorModel.TryGet(key,out var model)) return model;
            var s=new OutdoorSculpt().Palette(C(grazing?"#DF9884":"#F2B29A"),C("#CF776E"),C("#523C39"),
                C("#392321"),C("#FFF0D7"),C("#9B4A48"));
            s.Use(S.Hide,0);
            V[] Ring(float z,float y,float width,float height)
            {
                var ring=new V[Simple?10:16];
                for(int i=0;i<ring.Length;i++)
                {
                    float a=i*Mathf.PI*2/ring.Length;
                    ring[i]=new V(Mathf.Cos(a)*width,y+Mathf.Sin(a)*height,z);
                }
                return ring;
            }
            var head=new V(0,.58f,.45f);
            var tilt=Quaternion.Euler(grazing?40:8,grazing?8:-7,0);
            V[] Head(float z,float y,float width,float height)
            {
                var ring=Ring(z,y,width,height);
                for(int i=0;i<ring.Length;i++) ring[i]=head+tilt*ring[i];
                return ring;
            }
            M.Loft(s.Xf(),new[]{Ring(-.76f,.59f,.08f,.12f),Ring(-.7f,.56f,.23f,.27f),
                Ring(-.53f,.56f,.33f,.36f),Ring(-.28f,.56f,.355f,.39f),Ring(.04f,.55f,.36f,.39f),
                Ring(.29f,.57f,.33f,.36f),Ring(.417f,.56f,.294f,.322f),
                Ring(.55f,.56f,.212f,.24f),Ring(.627f,.55f,.06f,.07f)});
            for(int side=-1;side<=1;side+=2)
            {
                float x=.19f*side;
                for(int leg=-1;leg<=1;leg+=2)
                {
                    float z=leg*.43f+side*.038f;
                    int joint=s.Group(new V(x,.47f,z),OutdoorMotion.None,0);
                    s.Use(S.Hide,0,joint);
                    s.Ball(new V(x*.87f,.455f,z),new V(.154f,.238f,.167f));
                    s.Tube(new[]{new V(x*.83f,.49f,z),new V(x,.32f,z+.04f),new V(x,.19f,z-.04f),new V(x,.07f,z)},
                        new[]{.113f,.104f,.071f,.055f},10);
                    for(int toe=-1;toe<=1;toe+=2)
                        s.Use(S.Rubber,2,joint).RBox(new V(x+toe*.034f,.046f,z+.025f),new V(.066f,.09f,.137f),.025f);
                }
            }
            var curl=new V[16];
            for(int i=0;i<16;i++)
            {
                float a=i*.54f;
                curl[i]=new V(Mathf.Sin(a)*.046f,.68f+.045f*Mathf.Cos(a),-.718f-.013f*i);
            }
            s.Use(S.Fabric,1,s.Group(curl[0],OutdoorMotion.None,0)).Tube(curl,.021f,.01f,6);
            int neck=s.Group(head,OutdoorMotion.None,0);
            s.Use(S.Hide,0,neck);
            M.Loft(s.Xf(),new[]{Head(-.10f,0,.21f,.245f),Head(.04f,0,.3f,.326f),
                Head(.19f,.01f,.28f,.29f),Head(.32f,-.015f,.235f,.238f),
                Head(.46f,-.062f,.146f,.133f),Head(.54f,-.071f,.122f,.099f)});
            s.Push(head,tilt,V.one);
            // Mandible rotates beneath the fixed upper snout, in the tilted head frame.
            int jaw=s.Group(new V(0,-.143f,.255f),OutdoorMotion.None,0);
            s.Use(S.Hide,0,jaw).Ball(new V(0,-.193f,.37f),new V(.127f,.069f,.156f));
            s.Use(S.Rubber,5,jaw).Ball(new V(0,-.164f,.442f),new V(.109f,.018f,.098f));
            s.Use(S.Fabric,1,neck).Ball(new V(0,-.065f,.544f),new V(.145f,.113f,.048f),3);
            for(int i=-1;i<=1;i+=2)
            {
                s.Use(S.Rubber,5,neck).Ball(new V(i*.055f,-.061f,.588f),new V(.023f,.037f,.009f));
                s.Use(S.Rubber,3,neck).Ball(new V(i*.178f,.035f,.382f),new V(.033f,.034f,.036f));
                s.Use(S.Glass,4,neck).Ball(new V(i*.189f,.047f,.411f),.009f,1);
                var a=new V(i*.083f,.222f,.21f);
                var b=new V(i*.278f,.117f,.15f);
                var tip=new V(i*.324f,.325f,.169f);
                var fold=new V(i*.217f,.269f,.244f);
                var ear=s.Use(S.Fabric,0,neck).Xf();
                ear.DoubleTri(a,b,tip);
                ear.DoubleTri(a,fold,tip);
                ear.DoubleTri(a,b,fold);
                s.Use(S.Fabric,1,neck).Xf().DoubleTri(b,tip,fold);
            }
            s.Pop();
            return s.Bake(key);
        }

        // A folded blade has a midrib, a light-facing side and a drooping tip.
        static void Blade(OutdoorSculpt s,V basePoint,float angle,float length,float width,float rise,float drop,int tint)
        {
            var dir=new V(Mathf.Sin(angle),0,Mathf.Cos(angle));
            var cross=new V(dir.z,0,-dir.x)*width;
            V mid=basePoint+dir*length*.5f+V.up*rise;
            V end=basePoint+dir*length+V.up*(rise-drop);
            if(Simple)
            {
                s.Use(S.Foliage,tint).Xf().DoubleQuad(basePoint,mid+cross,end,mid-cross);
                return;
            }
            var rib=mid+V.up*(width*.4f);
            var mesh=s.Use(S.Foliage,tint).Xf();
            for(int side=-1;side<=1;side+=2)
            {
                var edge=mid+cross*side;
                mesh.DoubleTri(basePoint,edge,rib);
                mesh.DoubleTri(rib,edge,end);
            }
        }

        public static OutdoorModel Crop(bool corn,bool ripe)
        {
            string key=Key((corn?"maize":"soy")+(ripe?"_ripe":"_young"));
            if(OutdoorModel.TryGet(key,out var model)) return model;
            var s=new OutdoorSculpt().Palette(C("#50652C"),C("#769338"),C("#9EAF44"),C("#E5B248"),C("#BD8932"));
            float h=corn?1.62f:.76f;
            s.Use(S.Foliage,0).Cone(V.zero,.029f,.012f,h,6);
            for(int j=0;j<10;j++)
            {
                float angle=2.42f*j;
                V p=V.up*(h*(.13f+j*.074f));
                if(corn) Blade(s,p,angle,.46f-j*.02f,.063f,.24f,.33f-.023f*j,j%3);
                else
                {
                    var tip=p+new V(Mathf.Sin(angle)*.19f,.09f,Mathf.Cos(angle)*.19f);
                    s.Use(S.Foliage,0).Rod(p,tip,.012f,4);
                    for(int i=-1;i<=1;i++) Blade(s,tip,angle+i*1.14f,.17f,.066f,.062f,.085f,j%3);
                    if(ripe && j%2==0) s.Use(S.Foliage,4).Rod(tip,tip+V.down*.105f,.023f,.007f,5);
                }
            }
            if(corn && ripe)
            {
                for(int i=-1;i<=1;i+=2)
                {
                    V start=new V(0,.82f+i*.13f,0), offset=new V(i*.105f,.28f,.072f);
                    s.Use(S.Foliage,3).Rod(start,start+offset,.063f,.035f,8);
                    s.Use(S.Foliage,1).Rod(start,start+offset*.65f,.071f,.058f,7);
                }
                for(int j=-1;j<=1;j++) s.Use(S.Foliage,4).Rod(V.up*h,new V(j*.085f,h+.22f-.075f*Mathf.Abs(j),0),.015f,.004f,4);
            }
            return s.Bake(key);
        }

        public static OutdoorModel Mango(bool ripe)
        {
            string key=Key(ripe?"mango_fruit":"mango_young");
            if(OutdoorModel.TryGet(key,out var model)) return model;
            var s=new OutdoorSculpt().Palette(C("#304C2A"),C("#416933"),C("#638437"),C("#89A245"),
                C("#69412B"),C("#FDA834"),C("#ED7134"));
            s.Use(S.Bark,4).Tube(new[]{V.zero,new V(.08f,.68f,0),new V(-.04f,1.31f,.02f),new V(0,2.5f,0)},
                new[]{.195f,.122f,.111f,.045f},9);
            for(int j=0;j<13;j++)
            {
                float a=j*2.4f;
                var dir=new V(Mathf.Sin(a),0,Mathf.Cos(a));
                var tip=dir*(1.02f-j*.071f)+V.up*(1.9f+j*.087f);
                s.Use(S.Bark,4).Rod(V.up*(1.08f+j*.074f),tip,.075f,.019f,6);
                if(j<5) s.Rod(new V(.042f,.41f,0),dir*.46f,.093f,.02f,6);
                s.Use(S.Canopy,j%3).Blob(tip,new V(.68f,.54f,.67f),2,.24f,18+j);
                for(int k=0;k<(Simple?5:24);k++)
                {
                    float az=k*2.4f;
                    V point=tip+new V(Mathf.Sin(az)*.5f,.43f-.15f*(k%5),Mathf.Cos(az)*.5f);
                    Blade(s,point,az,.37f,.091f,.08f,.26f,1+(k+j)%3);
                }
                if(!ripe || j>=9) continue;
                for(int i=-1;i<=1;i+=2)
                {
                    var fruit=tip+dir*.78f+new V(dir.z*i*.116f,-.18f+i*.09f,-dir.x*i*.116f);
                    s.Use(S.Foliage,0).Rod(tip+dir*.51f,fruit,.012f,4);
                    s.Use(S.Foliage,i==1?5:6).Ball(fruit,new V(.09f,.145f,.086f),Quaternion.Euler(10,0,24*i));
                }
            }
            return s.Bake(key);
        }
    }
}
