using UnityEngine;
using OpwnWorld.Sim;
using System.Collections.Generic;

namespace OpwnWorld.Game
{
    // The strip between the rear wall and the first field is reserved by farmstead().
    public sealed class FarmYard
    {
        readonly Dictionary<string,(Transform root, FarmPlot plot, int stage, int crew)> yards =
            new Dictionary<string,(Transform,FarmPlot,int,int)>();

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
                int minute=GameCalendar.MinuteOfDay(sim.Now);
                bool working=p.helper && p.shiftDay==sim.Today && minute>=360 && minute<600;
                bool feeding=working && p.shift.StartsWith("Trato") && (p.shift=="Trato" || minute<480);
                int stage=Stage(p,sim.Today) | (NorthFieldView.Stage(p,sim.Today)<<15) | (p.Nursery(sim.Today)<<29);
                int crew=(working?(feeding?1:2):0) | (p.coop?4:0) | (p.fold?8:0) | (p.fleece<<4) | (p.layingDays<<6);
                if(yards.TryGetValue(p.placeId,out var old) && old.root!=null)
                {
                    if(old.plot==p && old.stage==stage && old.root.parent==barn.transform && old.crew==crew) continue;
                    Object.Destroy(old.root.gameObject);
                }
                var yard=Build(world,barn,p,sim.Today);
                if(working)
                {
                    var pos=feeding?new Vector3(4.8f,0,-2.55f):new Vector3(1.65f,0,2.45f);
                    var station=Prims.Empty(yard,"Equipe",pos).transform;
                    var person=CharacterModel.Create(station,new Appearance{skin=3,hairStyle=2,shirt=4,pants=2},Gender.Female,36);
                    person.faceCameraWhenIdle=false;
                    person.Face(feeding?Vector3.forward:Vector3.back);
                    person.SetPose(feeding?CharacterPose.Feed:CharacterPose.Reap);
                }
                yards[p.placeId]=(yard,p,stage,crew);
            }
        }

        static int Stage(FarmPlot p,long day)
        {
            int crop=p.crop=="" ? 0 : (p.crop=="corn"?1:6)+(int)System.Math.Max(0,p.harvest-day);
            int tree=p.fruit<0 ? 0 : (p.fruit<=day?2:1);
            return crop+16*tree+64*(p.pigs==0?0:1+p.feeds)+(Wet(p,day)?512:0)
                +(p.installed?1024:0)+(p.sprinkler?2048:0)+(p.coldStore?4096:0)+(p.silo?8192:0)+(p.tilled?16384:0);
        }

        static bool Wet(FarmPlot p,long day) => p.watered==day ||
            (p.crop!="" && p.harvest>day && FarmLogistics.Rain(day));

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
            var soil=Surface(Wet(p,day)?"#503322":"#79452D",SurfaceKind.Loam);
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
                if(p.installed)
                {
                    Board(a+.38f,.212f,0,.033f,.039f,4.04f,iron);
                    for(int n=-2;n<=2;n++)
                        Prims.Cylinder(yard,"Gotejador",new Vector3(a+.38f,.24f,n*.77f),.066f,.05f,iron,8);
                }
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
            if(p.installed || p.coldStore)
            {
                var enamel=Surface("#D0DEDA",SurfaceKind.MetalPanel);
                var blue=Surface("#236681",SurfaceKind.MetalPanel);
                if(p.installed)
                {
                    Board(.36f,.21f,2.01f,3.41f,.062f,.062f,iron);
                    Prims.Cylinder(yard,"Filtro",new Vector3(2.03f,.445f,2.01f),.155f,.48f,blue);
                    foreach(float y in new[]{.31f,.61f})
                        Prims.Cylinder(yard,"Anel",new Vector3(2.03f,y,2.01f),.17f,.033f,enamel);
                    Board(2.03f,.72f,2.01f,.29f,.066f,.077f,p.sprinkler?Surface("#459450",SurfaceKind.MetalPanel):dark);
                }
                if(p.coldStore)
                {
                    const float cabinetX=-3.1f;
                    Shade(cabinetX,1.49f,1.66f,1.12f);
                    Board(cabinetX,.077f,1.49f,1.23f,.154f,.76f,iron);
                    Prims.RoundedCube(yard,"Câmara fria",new Vector3(cabinetX,.68f,1.49f),new Vector3(1.31f,1.08f,.82f),.062f,enamel);
                    Board(cabinetX,.69f,1.905f,1.24f,1,.036f,iron);
                    for(int i=-1;i<=1;i+=2)
                    {
                        Board(cabinetX+i*.302f,.795f,1.94f,.58f,.748f,.056f,enamel);
                        Board(cabinetX+i*.068f,.84f,1.99f,.04f,.25f,.056f,blue);
                    }
                    for(int i=0;i<4;i++) Board(cabinetX,.23f+i*.048f,1.93f,1.1f,.015f,.025f,enamel);
                    Prims.RoundedCube(yard,"Tampa",new Vector3(cabinetX,1.222f,1.49f),new Vector3(1.37f,.09f,.89f),.04f,blue);
                }
            }
            if(p.silo)
            {
                Shade(-5.8f,-1.29f,1.6f,1.48f);
                PropBuilder.GrainBin().Spawn(yard,null,new Vector3(-5.8f,.04f,-1.29f),.39f,135);
            }
            if(p.tilled)
                for(int i=0;i<4;i++)
                for(int j=-1;j<=1;j+=2)
                    Board(-1.65f+1.1f*i+j*.19f,.205f,0,.053f,.02f,3.73f,Surface("#513129",SurfaceKind.Loam));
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
            int nursery=p.Nursery(day);
            if(nursery>0)
            {
                var pen=Prims.Empty(yard,"Maternidade",new Vector3(8.5f,0,0)).transform;
                var touch=pen.gameObject.AddComponent<Interactable>();
                touch.kind=InteractableKind.Object;touch.objectType="farm_plot";touch.placeId=p.placeId;
                touch.objectId="Criação";
                touch.focusPoint=pen.position+new Vector3(0,0,2.6f);
                var trigger=pen.gameObject.AddComponent<BoxCollider>();
                trigger.center=Vector3.up*.48f;trigger.size=new Vector3(2.94f,.96f,3.52f);trigger.isTrigger=true;
                Board(8.5f,.036f,-.2f,2.93f,.08f,3.56f,Surface("#D7AF61",SurfaceKind.Bedding));
                for(int sign=-1;sign<=1;sign+=2)
                {
                    for(int end=-1;end<=1;end+=2)
                        Board(8.5f+sign*1.39f,.44f,-.2f+end*1.7f,.12f,.88f,.12f,dark);
                    foreach(float y in new[]{.19f,.43f,.67f})
                    {
                        Board(8.5f+sign*1.39f,y,-.2f,.07f,.12f,3.4f,wood);
                        Board(8.5f,y,-.2f+sign*1.7f,2.8f,.12f,.07f,wood);
                    }
                }
                Board(8.5f,.12f,-1.55f,1.25f,.16f,.36f,iron);
                Board(8.5f,.21f,-1.55f,1.14f,.025f,.3f,Surface("#639CA8",SurfaceKind.Glass));
            }
            if(p.coop) PastureView.Shelter(yard,p,true);
            if(p.fold) PastureView.Shelter(yard,p,false);
            NorthFieldView.Build(yard,p,day);
            MeshCombiner.Bake(yard,world.root.GetComponent<WorldResources>()?.atlas);
            if(p.coop || p.fold) yard.gameObject.AddComponent<PastureView>().Stock(p,world.root.GetComponent<WorldResources>()?.atlas);
            if(nursery>=2)
            {
                var young=Prims.Empty(yard,"Leitões",new Vector3(8.5f,.056f,-.3f)).transform;
                young.localScale=Vector3.one*(nursery==2?.39f:nursery==3?.48f:.59f);
                young.gameObject.AddComponent<PenMotion>().Build(0,world.root.GetComponent<WorldResources>()?.atlas,0);
            }
            if(p.pigs>0) yard.gameObject.AddComponent<PenMotion>().Build(p.feeds,world.root.GetComponent<WorldResources>()?.atlas);
            return yard;
        }
    }
}
