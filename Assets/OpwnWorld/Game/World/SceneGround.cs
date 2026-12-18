using UnityEngine;
using V = UnityEngine.Vector3;
using MeshData = OpwnWorld.Game.OutdoorMeshes.Builder;

namespace OpwnWorld.Game
{
    public static partial class PropBuilder
    {
        internal static void LandscapePlant(Transform parent,string type,V at,float scale,int seed)
        {
            var t=Prims.Empty(parent,type,at).transform;
            t.localScale=Vector3.one*scale;
            int previous=detailNow;
            try
            {
                detailNow=GraphicsQuality.PropDetail;
                int variant=Mathf.Min(3,(int)(H(at.x,seed,2)*4));
                TreeModel(type,variant,detailNow>1?1:0).Spawn(t,TreeColors(type,at.x,seed),
                    TreeScale(type,at.x,seed),H(at.x,seed,3)*360,seed);
            }
            finally { detailNow=previous; }
        }
    }

    internal static class SceneGround
    {
        static Material Mat(string color,SurfaceKind kind) => MaterialCache.Get(MaterialCache.Hex(color),kind);

        // Local metre UVs keep the grain the same size on large and small surfaces.
        internal static void Finish(Transform p,MeshData b,string name,string color,SurfaceKind kind)
        {
            if(b.VertexCount==0) return;
            var mesh=b.ToMesh(name);
            var go=OutdoorMeshes.Spawn(p,name,mesh,Mat(color,kind),V.zero);
            go.AddComponent<CombinedMesh>().mesh=mesh;
        }

        static void Sheet(MeshData b,float x,float z,float w,float d,float y,float tile,bool drape=false)
        {
            int start=b.VertexCount;
            for(int j=0;j<4;j++)
            {
                float u=x+(j>=2?w:0),v=z+(j==1||j==2?d:0);
                b.Vert(new V(u,y+(drape?Rise(u,v,false):0),v),V.up,new Vector2(u/tile,v/tile));
            }
            b.Quad(start,start+1,start+2,start+3);
        }

        public static void Floor(Transform p,string color,SurfaceKind kind,float tile)
        {
            var b=new MeshData();
            Sheet(b,-16,-16,32,32,-.003f,tile);
            Finish(p,b,"Piso",color,kind);
        }

        // The road recycles every 12 m. Both elevation and planting repeat at that interval.
        static float Rise(float x,float z,bool road)
        {
            float edge=road ? Mathf.Abs(x)-5.46f : Mathf.Max(Mathf.Abs(x)-2.26f,Mathf.Abs(z)-2.56f);
            float phase=z*(Mathf.PI/6);
            float ripple=.18f*Mathf.Sin(phase+x*.75f)+.12f*Mathf.Cos(phase*2-x*1.2f);
            return (road?-.045f:-.009f)+Mathf.SmoothStep(0,1,edge/3.6f)*((road?1.04f:.76f)+ripple);
        }

        static void Lawn(Transform p,bool road)
        {
            var lawn=new MeshData();
            var blades=new MeshData();
            var sun=new MeshData();
            int width=road?24:12, depth=road?48:12;
            float step=GraphicsQuality.PropDetail==2?1:.5f;
            int stride=(int)(2*width/step)+1;
            for(int j=0;j<=2*depth/step;j++)
            for(int i=0;i<stride;i++)
            {
                float x=-width+i*step,z=-depth+j*step;
                var normal=new V(Rise(x-.1f,z,road)-Rise(x+.1f,z,road),.2f,Rise(x,z-.1f,road)-Rise(x,z+.1f,road));
                int k=lawn.Vert(new V(x,Rise(x,z,road),z),normal,new Vector2(x/2,z/2));
                if(i>0 && j>0) lawn.Quad(k-stride-1,k-1,k,k-stride);
            }
            Finish(p,lawn,"Talude","#829553",SurfaceKind.Grass);
            int count=road?120:1100;
            if(GraphicsQuality.PropDetail>0) count/=3;
            for(int repeat=road?-3:0;repeat<=(road?3:0);repeat++)
            for(int i=0;i<count;i++)
            {
                float x=(i%2==0?1:-1)*(road?5.74f+Prims.Hash(i,7)*4:.63f+Prims.Hash(i,7)*4.25f);
                float z=Prims.Hash(i,8)*12-6+12*repeat;
                if(!road && (Mathf.Abs(z)>1.73f && Mathf.Abs(z)<2.65f || Mathf.Abs(x)<1.97f && Mathf.Abs(z)<1.22f)) continue;
                var basePos=new V(x,Rise(x,z,road)-.018f,z);
                float size=.07f+.14f*Prims.Hash(i,9);
                for(int j=0;j<4;j++)
                {
                    var leaf=(i+j)%4==0?sun:blades;
                    float a=j*2.4f+i;
                    var axis=new V(Mathf.Cos(a),0,Mathf.Sin(a));
                    var foot=basePos+axis*.026f;
                    var half=new V(axis.z,0,-axis.x)*.019f;
                    leaf.DoubleTri(foot-half,foot+half,foot+axis*size*.63f+V.up*(size*(.7f+.11f*j)));
                }
            }
            Finish(p,blades,"Capim","#566F39",SurfaceKind.Flat);
            Finish(p,sun,"Folhas","#B6BE68",SurfaceKind.Flat);
        }

        // Rosettes with curved blades, intermixed with flowering stems. Batch by tint.
        static void Borders(Transform p,bool road)
        {
            var dark=new MeshData();
            var light=new MeshData();
            var flowers=new MeshData();
            int count=road?18:53;
            for(int s=-1;s<=1;s+=2)
            for(int repeat=road?-3:0;repeat<=(road?3:0);repeat++)
            for(int i=0;i<count;i++)
            {
                float x=s*((road?5.94f:2.15f)+Prims.Hash(i,s)*.95f);
                float z=(road?12f:3.44f)*(i/(float)count-.5f)+12*repeat;
                if(!road && i>38) { x=s*(.81f+Prims.Hash(i,1)*1.34f); z=1.49f+Prims.Hash(i,3)*.31f; }
                var pos=new V(x,Rise(x,z,road)-.026f,z);
                float radius=(.17f+.25f*Prims.Hash(i,4))*(road?1.36f:1);
                int leaves=GraphicsQuality.PropDetail==0?12:6;
                for(int j=0;j<leaves;j++)
                {
                    float a=i+j*2.4f;
                    var dir=new V(Mathf.Cos(a),0,Mathf.Sin(a));
                    var width=new V(dir.z,0,-dir.x)*radius*.097f;
                    var bend=pos+(dir*.34f+V.up*.64f)*radius;
                    var tip=pos+(dir*.85f+V.up*(.47f+Prims.Hash(i,j)))*radius;
                    var b=j%3==0?light:dark;
                    b.DoubleTri(pos,bend-width,bend+width);
                    b.DoubleTri(bend+width,bend-width,tip);
                }
                if(i%3!=1) continue;
                var head=pos+V.up*radius*1.49f;
                dark.DoubleQuad(pos,pos+V.right*.012f,head+V.right*.012f,head);
                for(int j=0;j<6;j++)
                {
                    float a=j*Mathf.PI/3;
                    var dir=new V(Mathf.Cos(a),0,Mathf.Sin(a));
                    var width=new V(dir.z,0,-dir.x)*.024f;
                    var tip=head+dir*.077f+V.up*.038f;
                    flowers.DoubleTri(head,tip-width,tip+width);
                }
            }
            Finish(p,dark,"Folhagem","#30583B",SurfaceKind.Flat);
            Finish(p,light,"Brotos","#749943",SurfaceKind.Flat);
            Finish(p,flowers,"Flores",road?"#FFC15A":"#FFE7BC",SurfaceKind.Flat);
        }

        public static void Verge(Transform p)
        {
            Lawn(p,true);
            Borders(p,true);
            var road=new MeshData();
            Sheet(road,-5.5f,-48,11,96,0,3);
            Finish(p,road,"Pista","#555760",SurfaceKind.Asphalt);
            var concrete=new MeshData();
            for(int s=-1;s<=1;s+=2)
            {
                Sheet(concrete,s<0?-5.52f:5.15f,-48,.37f,96,.003f,2);
                for(int i=-5;i<=6;i++)
                {
                    int key=(i+6)%2;
                    float z=i*6+s*1.25f,x=s*(key==0?7.45f:8.3f);
                    string tree=s>0 ? (key==0?"tree_ipe":"tree_shade") : (key==0?"tree_mango":"tree_flamboyant");
                    PropBuilder.LandscapePlant(p,tree,new V(x,Rise(x,z,true)-.11f,z),.88f,key+4*s);
                }
            }
            Finish(p,concrete,"Sarjeta","#979388",SurfaceKind.Concrete);
        }

        public static void Cemetery(Transform p)
        {
            Lawn(p,false);
            Borders(p,false);
            var paths=new MeshData();
            for(int s=-1;s<=1;s+=2)
            {
                for(int j=0;j<2;j++)
                    for(int i=-20;i<20;i++)
                        Sheet(paths,i*.51f+j*.23f,s*2.22f+j*.38f-.37f,.496f,.364f,.035f,1.4f,true);
                for(int i=-1;i<=1;i++)
                {
                    float x=s*(i==0?4.25f:i<0?6.55f:3.55f),z=i*3.6f;
                    PropBuilder.LandscapePlant(p,i==0?"tree_shade":i==1?"tree_ipe":"tree_pine",
                        new V(x,Rise(x,z,false)-.08f,z),i==0?.91f:.92f,8*s+i);
                }
                Prims.Cube(p,"Borda",new V(s*.55f,.032f,0),new V(.174f,.095f,2.27f),Mat("#8A806F",SurfaceKind.Stone));
                for(int j=0;j<6;j++)
                    Sheet(paths,s*.55f-.09f,-1.14f+j*.38f,.18f,.371f,.083f,.8f);
            }
            Sheet(paths,-.64f,-1.25f,1.28f,.17f,.084f,.8f);
            Finish(p,paths,"Cantaria","#C6BCA3",SurfaceKind.Stone);
            var earth=new MeshData();
            Sheet(earth,-.54f,-1.17f,1.08f,2.3f,.071f,.86f);
            Finish(p,earth,"Terra","#79553A",SurfaceKind.Loam);
        }
    }
}
