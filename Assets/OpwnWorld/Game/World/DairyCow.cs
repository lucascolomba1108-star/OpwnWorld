using UnityEngine;
using V=UnityEngine.Vector3;
using S=OpwnWorld.Game.OutdoorSurface;

namespace OpwnWorld.Game
{
    // Standing and grazing cows in town share the same geometry as the
    // articulated cow in the pasture and milking stall.
    internal sealed class DairyCow
    {
        readonly Transform neck, tail;
        readonly float phase;
        public DairyCow(Transform parent,V position,float yaw,float scale,int index)
        {
            var root=Prims.Empty(parent,"Vaca",position).transform;
            root.localRotation=Quaternion.Euler(0,yaw,0);
            root.localScale=V.one*scale;
            var model=Model(2);
            var renderers=model.Spawn(root,index%3==1?new[]{C("#F2D7AF"),C("#833D26")}:null);
            for(int i=0;i<renderers.Length;i++)
            {
                if(model.parts[i].group==1) neck=renderers[i].transform.parent;
                if(model.parts[i].group==2) tail=renderers[i].transform.parent;
            }
            if(MaterialCache.BlobShadow!=null)
                Prims.Quad(root,"Sombra",V.up*.013f,1.68f,3.14f,MaterialCache.BlobShadow);
            phase=index*3.81f;
            Animate(0,true);
        }

        public void Animate(float time,bool graze)
        {
            float t=time+phase;
            float down=graze?Mathf.SmoothStep(0,1,Mathf.Clamp01(.55f+.82f*Mathf.Sin(t*.57f))):.20f;
            neck.localRotation=Quaternion.Euler(7+70*down+2.4f*Mathf.Sin(3*t),Mathf.Sin(1.1f*t)*(13-9*down),2*Mathf.Sin(t));
            float flick=Mathf.Pow(Mathf.Max(0,Mathf.Sin(1.5f*t)),4);
            tail.localRotation=Quaternion.Euler(4+flick*10,0,5*Mathf.Sin(2*t)+flick*31*Mathf.Sin(6*t));
        }

        static Color C(string hex)=>MaterialCache.Hex(hex);
        public static OutdoorModel Model(int pose)
        {
            bool simple=GraphicsQuality.PropDetail==2;
            string key="dairy_"+pose+(simple?"_low":"");
            if(OutdoorModel.TryGet(key,out var cached)) return cached;
            var s=new OutdoorSculpt().Palette(C("#F7F0DD"),C("#322D2B"),C("#DD9D89"),C("#251C1B"),C("#E2CC99"),C("#E7A528"),C("#FFF2D4"));
            int n=simple?12:24;
            V[] Ring(float z,float y,float width,float height)
            {
                var ring=new V[n];
                for(int k=0;k<n;k++)
                {
                    float a=k*2*Mathf.PI/n;
                    ring[k]=new V(width*Mathf.Sin(a),y+height*Mathf.Cos(a),z);
                }
                return ring;
            }
            // Per-ring boundaries wrap the dark coat around the ribs, with no
            // separate shells sticking out of the flank.
            var ribs=new[]{Ring(-.96f,1.14f,.12f,.14f),Ring(-.88f,1.07f,.29f,.33f),
                Ring(-.69f,1.04f,.36f,.424f),Ring(-.46f,1.01f,.34f,.42f),Ring(-.25f,.982f,.375f,.437f),
                Ring(.02f,.968f,.40f,.45f),Ring(.30f,.989f,.368f,.446f),Ring(.55f,1.032f,.317f,.426f),
                Ring(.72f,1.07f,.31f,.363f),Ring(.88f,1.12f,.216f,.235f)};
            OutdoorMeshes.Loft(s.Use(S.Hide,0).Xf(),ribs);
            // Clip the same two triangles as Loft on each cell. A separate
            // coarse patch would cut through the curved back between rings.
            var skin=s.Use(S.Hide,1).Xf();
            float Spot(V p)
            {
                float Oval(float z,float y,float w,float h)
                {
                    float u=(p.z-z)/w,v=(p.y-y)/h;
                    return 1-u*u-v*v;
                }
                return Mathf.Max(Oval(-.58f,1.32f,.32f,.43f),
                    Mathf.Max(Oval(.43f,1.43f,.26f,.30f),Oval(.06f,.82f,.235f,.145f)))
                    +.18f*Mathf.Sin(18*p.z+7*p.x)*Mathf.Cos(17*p.y);
            }
            var points=new V[4];
            void Mark(V a,V b,V c)
            {
                int count=0;
                void Edge(V u,V v)
                {
                    float x=Spot(u),y=Spot(v);
                    if(x>0) points[count++]=u;
                    if((x>0)!=(y>0)) points[count++]=V.Lerp(u,v,x/(x-y));
                }
                Edge(a,b); Edge(b,c); Edge(c,a);
                int first=skin.VertexCount;
                for(int i=0;i<count;i++)
                {
                    V p=points[i];
                    V normal=new V(p.x*1.4f,p.y-1.025f,p.z*.14f).normalized;
                    skin.Vert(p+normal*.003f,normal,new Vector2(p.z,p.y));
                }
                if(count>=3) skin.Tri(first,first+1,first+2);
                if(count==4) skin.Tri(first,first+2,first+3);
            }
            for(int r=0;r<ribs.Length-1;r++)
            for(int j=0;j<n;j++)
            {
                int k=(j+1)%n;
                V a=ribs[r][j],b=ribs[r+1][j],c=ribs[r+1][k],d=ribs[r][k];
                Mark(a,b,c); Mark(a,c,d);
            }
            s.Use(S.Hide,2).Ball(new V(0,.608f,-.43f),new V(.195f,.158f,.208f),2);
            foreach(int side in new[]{-1,1})
            {
                foreach(int end in new[]{-1,1})
                {
                    bool rear=end<0;
                    float x=side*.215f,z=end*.602f+.043f*side;
                    V P(float y,float dz)=>new V(x,y,z+dz);
                    var hip=P(1.02f,0); var knee=P(.62f,rear?.13f:-.028f);
                    var hock=P(.37f,rear?-.12f:.01f);
                    var fetlock=P(.158f,rear?-.058f:-.03f);
                    s.Use(S.Hide,0).Tube(new[]{hip,knee,hock,fetlock,P(.068f,.02f)},
                        new[]{rear?.156f:.118f,rear?.11f:.071f,.064f,.042f,.058f},simple?6:10);
                    s.Ball(hock,new V(.066f,.081f,.07f),1);
                    s.Use(S.Hide,rear?1:0).Ball(P(.899f,0),new V(.147f,.249f,rear?.185f:.14f),2);
                    for(int toe=-1;toe<=1;toe+=2)
                        s.Use(S.Stone,3).RBox(P(.055f,.048f)+V.right*(toe*.032f),new V(.059f,.107f,.176f),.023f);
                    s.Use(S.Hide,2).Rod(new V(.08f*side,.49f,-.43f+.062f*end),new V(.087f*side,.399f,-.43f+.062f*end),.025f,.016f,7);
                }
            }
            var pivot=new V(0,1.169f,.655f);
            int head=pose==2?s.Group(pivot,OutdoorMotion.None,0):0;
            var q=Quaternion.Euler(pose==1?77:pose==0?6:0,0,0);
            V Head(float x,float y,float z)=>pivot+q*new V(x,y,z);
            s.Use(S.Hide,1,head).Tube(new[]{pivot,Head(0,.045f,.135f),Head(0,.132f,.31f),Head(0,.203f,.49f),Head(0,.20f,.575f)},new[]{.222f,.207f,.19f,.154f,.155f},12);
            var rotation=q*Quaternion.Euler(35,0,0);
            V Face(float x,float y,float z)=>Head(0,.196f,.592f)+rotation*new V(x,y,z);
            s.Ball(Face(0,0,.089f),new V(.186f,.211f,.238f),rotation,2);
            s.Rod(Face(0,0,.103f),Face(0,-.024f,.395f),.166f,.106f,12);
            s.Use(S.Hide,0,head).Ball(Face(0,.142f,.166f),new V(.057f,.067f,.154f),rotation,2);
            s.Use(S.Hide,2,head).Ball(Face(0,-.033f,.387f),new V(.148f,.104f,.108f),rotation,2);
            s.Use(S.Hide,3,head).Ball(Face(0,-.088f,.45f),new V(.096f,.009f,.029f),rotation,1);
            foreach(int side in new[]{-1,1})
            {
                s.Use(S.Hide,3,head).Ball(Face(side*.074f,-.006f,.474f),new V(.032f,.019f,.011f),rotation,2);
                s.Ball(Face(side*.152f,.064f,.18f),.031f,2);
                s.Use(S.Lamp,6,head).Ball(Face(side*.178f,.075f,.189f),.007f,1);
                var ear=rotation*Quaternion.Euler(0,side*19,side*21);
                s.Use(S.Hide,1,head).Ball(Face(side*.212f,.075f,-.028f),new V(.138f,.044f,.079f),ear,2);
                s.Use(S.Hide,2,head).Ball(Face(side*.239f,.09f,.004f),new V(.087f,.033f,.053f),ear,2);
                s.Use(S.Plastic,5,head).RBox(Face(side*.253f,.05f,.038f),new V(.045f,.068f,.014f),.005f);
                s.Use(S.Stone,4,head).Tube(new[]{Face(side*.1f,.135f,-.018f),Face(side*.176f,.178f,-.04f),Face(side*.213f,.259f,-.032f)},new[]{.045f,.032f,.004f},8);
            }
            var tailBase=new V(0,1.264f,-.923f);
            int tail=pose==2?s.Group(tailBase,OutdoorMotion.None,0):0;
            s.Use(S.Hide,0,tail).Tube(new[]{tailBase,new V(.02f,1,-1.03f),new V(.03f,.486f,-1.044f)},.033f,.018f,7);
            s.Use(S.Hide,1,tail).Ball(new V(.03f,.417f,-1.044f),new V(.043f,.124f,.048f),2);
            return s.Bake(key);
        }
    }
}
