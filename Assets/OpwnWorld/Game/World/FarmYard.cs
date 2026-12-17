using UnityEngine;
using OpwnWorld.Sim;
using System.Collections.Generic;

namespace OpwnWorld.Game
{
    // The strip between the rear wall and the first field is reserved by farmstead().
    public sealed class FarmYard
    {
        readonly Dictionary<string,(Transform root, FarmPlot plot, int stage)> yards =
            new Dictionary<string,(Transform,FarmPlot,int)>();

        public void Clear()
        {
            foreach (var old in yards.Values) if(old.root!=null) Object.Destroy(old.root.gameObject);
            yards.Clear();
        }

        public void Refresh(WorldView world, Simulation sim)
        {
            foreach(var p in sim.state.farms)
            {
                if(p.ownerId!=sim.Player.id || !world.buildings.TryGetValue(p.placeId,out var barn)) continue;
                int stage=Stage(p,sim.Today);
                if(yards.TryGetValue(p.placeId,out var old) && old.root!=null)
                {
                    if(old.plot==p && old.stage==stage && old.root.parent==barn.transform) continue;
                    Object.Destroy(old.root.gameObject);
                }
                yards[p.placeId]=(Build(world,barn,p,sim.Today),p,stage);
            }
        }

        static int Stage(FarmPlot p,long day)
        {
            int crop=p.crop=="" ? 0 : (p.crop=="corn"?1:6)+(int)System.Math.Max(0,p.harvest-day);
            int tree=p.fruit<0 ? 0 : (p.fruit<=day?2:1);
            return crop+16*tree+64*(p.pigs==0?0:1+p.feeds)+(p.watered==day?512:0);
        }

        public static Transform Build(WorldView world, BuildingView barn, FarmPlot p,long day)
        {
            float x=barn.def.x+11,z=barn.def.z+barn.def.d+3.2f;
            var yard=Prims.Empty(barn.transform,"Lote",Vector3.zero).transform;
            yard.position=new Vector3(x,world.GroundHeight(x,z),z);
            var tap=yard.gameObject.AddComponent<Interactable>();
            tap.kind=InteractableKind.Object;tap.objectType="farm_plot";tap.placeId=p.placeId;
            tap.focusPoint=yard.position+new Vector3(0,0,2.6f);
            var box=yard.gameObject.AddComponent<BoxCollider>();
            box.center=new Vector3(0,.55f,0);box.size=new Vector3(13,1.1f,4);
            box.isTrigger=true;
            Material Surface(string color,SurfaceKind kind) => MaterialCache.Get(MaterialCache.Hex(color),kind);
            var wood=Surface("#99613B",SurfaceKind.Wood);
            var dark=Surface("#583826",SurfaceKind.Wood);
            var soil=Surface(p.watered==day?"#503322":"#79452D",SurfaceKind.Loam);
            var iron=Surface("#425058",SurfaceKind.MetalPanel);
            void Board(float a,float y,float b,float w,float h,float d,Material mat) =>
                Prims.Cube(yard,"Madeira",new Vector3(a,y,b),new Vector3(w,h,d),mat);
            void Shade(float a,float b,float w,float d,float y=.059f)
            {
                if(MaterialCache.BlobShadow!=null)
                    Prims.Quad(yard,"Sombra",new Vector3(a,y,b),w,d,MaterialCache.BlobShadow);
            }
            Prims.RoundedCube(yard,"Terra",new Vector3(0,.01f,0),new Vector3(4.5f,.092f,4.28f),.045f,soil);
            for(int i=0;i<4;i++)
            {
                float a=-1.65f+1.1f*i;
                Prims.RoundedCube(yard,"Canteiro",new Vector3(a,.1f,0),new Vector3(.84f,.22f,3.96f),.102f,soil,2);
                Board(a+.38f,.19f,0,.033f,.039f,3.94f,iron);
                if(p.crop=="") continue;
                bool ripe=p.harvest<=day;
                float scale=Mathf.Clamp01(1.1f-.21f*(p.harvest-day));
                var crop=FarmModels.Crop(p.crop=="corn",ripe);
                for(int j=-2;j<=2;j++)
                {
                    float b=j*.77f;
                    float r=Prims.Hash(i,j,73);
                    crop.Spawn(yard,null,new Vector3(a+r*.1f-.05f,.205f,b),scale*(.84f+.2f*r),r*360);
                    Shade(a,b,.77f,.72f,.215f);
                }
            }
            for(int i=-1;i<=1;i+=2)
            {
                Board(i*2.23f,.12f,0,.08f,.22f,4.24f,wood);
                Board(0,.12f,i*2.1f,4.5f,.22f,.08f,wood);
            }
            if(p.fruit>=0)
            {
                Shade(-4.1f,0,3.3f,3.3f);
                FarmModels.Mango(p.fruit<=day).Spawn(yard,null,new Vector3(-4.1f,0,0),1,0);
            }
            Prims.RoundedCube(yard,"Pocilga",new Vector3(4.8f,.008f,0),new Vector3(3.82f,.084f,3.82f),.04f,
                Surface("#96704B",SurfaceKind.Bedding));
            for(int s=-1;s<=1;s+=2)
            {
                for(int t=-1;t<=1;t++)
                {
                    float post=4.8f+s*1.9f;
                    Board(post,.52f,t*1.9f,.14f,1.04f,.14f,dark);
                    Board(post,1.04f,t*1.9f,.17f,.055f,.17f,iron);
                }
                foreach(float y in new[]{.31f,.63f,.91f})
                {
                    Board(4.8f+s*1.9f,y,0,.074f,.106f,3.8f,wood);
                    Board(4.8f,y,s*1.9f,3.8f,.106f,.074f,wood);
                }
                if(p.pigs>0)
                {
                    var pos=new Vector3(4.8f+s*.79f,.05f,s*.28f);
                    Shade(pos.x,pos.z,1.65f,2.2f);
                    FarmModels.Pig(s<0).Spawn(yard,null,pos,.64f+.095f*p.feeds,s<0?38:-48);
                }
            }
            // Cross-braced timber gate, galvanised hinge plates and a feed rack.
            Board(4.8f,.53f,1.92f,.14f,1.04f,.15f,dark);
            Prims.Cube(yard,"Travessa",new Vector3(3.85f,.61f,1.844f),new Vector3(1.93f,.105f,.065f),wood)
                .transform.localRotation=Quaternion.Euler(0,0,19);
            foreach(float y in new[]{.31f,.91f})
            {
                Board(3.08f,y,1.98f,.44f,.09f,.035f,iron);
                Board(4.72f,y,1.98f,.24f,.08f,.035f,iron);
            }
            FarmModels.Straw().Spawn(yard);
            Board(4.8f,.12f,-1.42f,1.54f,.18f,.54f,iron);
            Board(4.8f,.214f,-1.42f,1.41f,.018f,.43f,Surface("#6297A1",SurfaceKind.Glass));
            MeshCombiner.Bake(yard,world.root.GetComponent<WorldResources>()?.atlas);
            return yard;
        }
    }
}
