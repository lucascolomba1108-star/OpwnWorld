using UnityEngine;
using OpwnWorld.Sim;
using V=UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    public static partial class WorldBuilder
    {
        static Rect[] Wings(BuildingDef b,CourtyardPlan plan)
        {
            var parts=new Rect[plan.right==b.w?2:3];
            parts[0]=new Rect(b.x,b.z,b.w,plan.row);
            parts[1]=new Rect(b.x,b.z+plan.row,plan.left,b.d-plan.row);
            if(parts.Length==3) parts[2]=new Rect(b.x+plan.right,b.z+plan.row,b.w-plan.right,b.d-plan.row);
            return parts;
        }

        static void CourtyardBounds(BuildingDef b,CourtyardPlan plan,BuildingView view,BoxCollider box,float height)
        {
            var parts=view.wings=Wings(b,plan);
            view.wingColliders=new BoxCollider[parts.Length];
            for(int i=0;i<parts.Length;i++)
            {
                var r=parts[i];
                var c=view.wingColliders[i]=i==0?box:view.gameObject.AddComponent<BoxCollider>();
                c.center=new V(r.xMin+r.width*.5f,height*.5f,r.yMin+r.height*.5f);
                c.size=new V(r.width-.6f,height,r.height-.6f);
            }
        }

        static void CourtyardBase(Transform root,BuildingDef b,CourtyardPlan plan,Look look,Color wall)
        {
            var stone=MaterialCache.Get(MaterialCache.Hex("#D9C7A5"),SurfaceKind.PlazaTiles);
            var dark=MaterialCache.Get(MaterialCache.Hex("#574841"),SurfaceKind.Concrete);
            foreach(var r in Wings(b,plan))
            {
                var center=new V(r.xMin+r.width*.5f,.015f,r.yMin+r.height*.5f);
                Prims.Cube(root,"Base",center,new V(r.width,.03f,r.height),MaterialCache.Shade(wall,.82f));
                NoShadowCast(Prims.Cube(root,"Piso",center+V.up*.0075f,new V(r.width,.045f,r.height),look.floorMat));
            }
            var origin=new V(b.x+plan.left+2,.02f,b.z+plan.row+2);
            Prims.Cube(root,"Pátio",origin,new V(4,.04f,4),stone);
            for(int i=-1;i<=1;i+=2)
                Prims.Cube(root,"Faixa",origin+new V(i*1.55f,.022f,0),new V(.12f,.012f,4),dark);
        }

        static void CourtyardWalls(BuildingDef b,CourtyardPlan p,Transform north,Transform east,Transform details,Look look)
        {
            float left=b.x+p.left-.5f,right=b.x+p.right+.5f;
            float end=b.z+b.d-.5f,back=b.z+p.row-.5f,x=b.x+b.w-.5f;
            bool two=p.right<b.w;
            void Wall(Transform pivot,string side,float line,float a,float z,bool door=false)
            {
                WallRun(pivot,pivot,side,line,a-WallThickness*.5f,z+WallThickness*.5f,look,door,b.x+p.Door,b.x+p.Door+2);
            }
            Wall(north,"N",end,b.x+.5f,left);
            Wall(east,"E",left,back,end);
            Wall(north,"N",back,left,two?right:x,true);
            Wall(east,"E",x,b.z+.5f,two?end:back);
            if(two)
            {
                Wall(north,"N",end,right,x);
                Wall(north,"W",right,back,end);
            }
            var entry=WallFrame(details,"Serviço","N",b.x+p.Door+1,back);
            Door(entry,2,look);
            Prims.Cube(entry,"Cobertura",new V(0,2.65f,-.68f),new V(2.82f,.12f,1.42f),look.trimMat);
            for(int i=-1;i<=1;i+=2)
            {
                var pos=new V(i*1.22f,1.75f,-.18f);
                Prims.Cube(entry,"Arandela",pos,new V(.13f,.6f,.12f),LampGlow);
                Glow(look,entry,pos,new V(.14f,.61f,.13f));
            }
            void Bay(string side,float line,float mid)
            {
                var frame=WallFrame(details,"Janela",side,mid,line);
                Prims.Cube(frame,"Moldura",new V(0,1.6f,-.12f),new V(2.12f,1.74f,.1f),look.trimMat);
                Prims.Cube(frame,"Vidro",new V(0,1.6f,-.18f),new V(1.94f,1.53f,.05f),look.glassMat);
                Prims.Cube(frame,"Montante",new V(0,1.6f,-.22f),new V(.08f,1.56f,.05f),look.trimMat);
                Prims.Cube(frame,"Peitoril",new V(0,.75f,-.28f),new V(2.31f,.12f,.41f),look.trimMat);
            }
            Bay("E",left,(back+end)*.5f);
            if(two) Bay("W",right,(back+end)*.5f);
            for(float u=b.z+2;u<(two?end:back)-1;u+=3) Bay("E",x,u);
            for(float u=b.x+2;u<left-1;u+=3) Bay("N",end,u);
            if(two) Bay("N",end,(right+x)*.5f);
        }

        static float CourtyardRoof(Transform top,BuildingDef b,CourtyardPlan p,Look look)
        {
            var finish=MaterialCache.Get(look.roofSurface,SurfaceKind.RoofGravel);
            var trim=MaterialCache.Get(look.roof,SurfaceKind.MetalPanel);
            var glass=MaterialCache.Get(MaterialCache.Hex("#527580"),SurfaceKind.Glass);
            foreach(var r in Wings(b,p))
            {
                float x=r.xMin+r.width*.5f-b.x-b.w*.5f,z=r.yMin+r.height*.5f-b.z-b.d*.5f;
                Prims.Cube(top,"Laje",new V(x,.11f,z),new V(r.width,.22f,r.height),finish);
                foreach(int side in new[]{-1,1})
                {
                    Prims.Cube(top,"Borda",new V(x+side*(r.width-.14f)*.5f,.34f,z),new V(.14f,.27f,r.height),trim);
                    if(r.yMin==b.z || side==1)
                        Prims.Cube(top,"Borda",new V(x,.34f,z+side*(r.height-.14f)*.5f),new V(r.width,.27f,.14f),trim);
                }
                if (b.courtyardLeft>0 && p.right<b.w)
                {
                    // Roof vents and paired loading lights for industrial service courts.
                    if (r.yMin==b.z)
                    {
                        int strips=Mathf.Max(2,(int)(r.width/4f));
                        for(int j=0;j<strips;j++)
                        {
                            var mid=new V(x+(j-(strips-1)*.5f)*3.1f,.46f,z);
                            Prims.Cube(top,"Ventilação",mid,new V(1.65f,.48f,r.height-2),trim);
                            Prims.Cube(top,"Luz zenital",mid+V.up*.28f,new V(1.48f,.09f,r.height-2.2f),glass);
                        }
                    }
                    else
                    {
                        Prims.Cube(top,"Exaustor",new V(x,.59f,z),new V(2.8f,.74f,2.3f),look.trimMat);
                        for(int j=-1;j<=1;j+=2)
                            Prims.Cylinder(top,"Turbina",new V(x+j*.67f,1f,z),1.14f,.15f,trim,12);
                    }
                    continue;
                }
                if(r.yMin!=b.z)
                {
                    if(p.right==b.w)
                    {
                        // The reading room has a shaded green roof.
                        for(int i=-3;i<=3;i++)
                        {
                            var pos=new V(x+i*1.15f,.46f,z);
                            Prims.Cube(top,"Canteiro",pos,new V(1.12f,.44f,2.24f),look.trimMat);
                            for(int j=-1;j<=1;j++)
                                Prims.Ball(top,"Arbusto",pos+new V(0,.41f,j*.65f),
                                    new V(1.05f,.58f,.84f),MaterialCache.Hex((i+j)%2==0?"#5A7941":"#88964E"));
                        }
                    }
                    else
                    {
                        // Raised acoustic housings over each wing of the venue.
                        Prims.Cube(top,"Caixa acústica",new V(x,.83f,z),new V(4.72f,1.21f,3.1f),look.wallMat);
                        Prims.Cube(top,"Rufo",new V(x,1.46f,z),new V(4.96f,.15f,3.28f),trim);
                        for(int j=0;j<4;j++)
                            Prims.Cube(top,"Veneziana",new V(x,.52f+j*.21f,z+1.58f),new V(3.84f,.07f,.18f),look.trimMat);
                    }
                    continue;
                }
                if(p.right<b.w)
                {
                    // Stepped drum and crescent on the concert hall marquee.
                    var plum=MaterialCache.Hex("#53294B");
                    var gold=MaterialCache.Hex("#F1BD68");
                    Prims.Cylinder(top,"Auditório",new V(x,1.06f,z),7.24f,1.69f,plum,false,32);
                    Prims.Cylinder(top,"Friso",new V(x,1.91f,z),7.42f,.16f,gold,false,32);
                    Prims.Cylinder(top,"Coroa",new V(x,2.08f,z),6.98f,.21f,look.wall,false,32);
                    Prims.Cylinder(top,"Lua",new V(x,2.22f,z),4.34f,.1f,gold,false,32);
                    Prims.Cylinder(top,"Eclipse",new V(x+.76f,2.29f,z+.25f),3.94f,.09f,look.wall,false,32);
                    continue;
                }
                float span=r.width*.58f;
                Prims.Cube(top,"Lanternim",new V(x,.5f,z),new V(span+.24f,.55f,2.66f),trim);
                Prims.Cube(top,"Claraboia",new V(x,.81f,z),new V(span,.12f,2.46f),glass);
                for(int j=-4;j<=4;j++)
                    Prims.Cube(top,"Nervura",new V(x+j*span/8,.89f,z),new V(.078f,.085f,2.52f),look.trimMat);
            }
            return p.right<b.w && b.courtyardLeft==0?2.35f:1.3f;
        }
    }
}
