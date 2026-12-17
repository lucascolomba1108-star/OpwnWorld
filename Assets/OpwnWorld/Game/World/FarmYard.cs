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
            Color C(string hex)=>MaterialCache.Hex(hex);
            void Beam(float a,float y,float b,float w,float h,float d,string color) =>
                Prims.Cube(yard,"Lote",new Vector3(a,y,b),new Vector3(w,h,d),C(color));
            const string wood="#A36842",leaf="#638F37";
            for(int i=0;i<4;i++)
            {
                float a=-1.65f+1.1f*i;
                Beam(a,.065f,0,.85f,.13f,3.8f,p.watered==day?"#593727":"#975B38");
                if(p.crop=="") continue;
                bool ripe=p.harvest<=day;
                float h=(p.crop=="corn"?1.25f:.75f)*Mathf.Clamp01(1.2f-.24f*(p.harvest-day));
                for(int j=-2;j<=2;j++)
                {
                    float b=j*.74f;
                    Beam(a,.12f+h*.5f,b,.06f,h,.06f,leaf);
                    Prims.Bead(yard,"Safra",new Vector3(a,.12f+h*.75f,b),new Vector3(.42f,h*.7f,.48f),
                        C(ripe?"#EAC352":leaf));
                }
            }
            if(p.fruit>=0)
            {
                Prims.Cylinder(yard,"Tronco",new Vector3(-4.1f,1,0),.32f,2,C(wood));
                for(int i=-1;i<=1;i++)
                {
                    var pos=new Vector3(-4.1f+i*.83f,2.65f-.52f*Mathf.Abs(i),0);
                    Prims.Ball(yard,"Copa",pos,new Vector3(2,2,2),C(i==0?"#81AA44":"#497D39"));
                    if(p.fruit<=day)for(int side=-1;side<=1;side+=2)for(int j=-1;j<=1;j++)
                        Prims.Bead(yard,"Manga",pos+new Vector3(j*.34f,-.18f+.25f*j,side*.96f),new Vector3(.22f,.31f,.23f),C("#FFA538"));
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                for(int t=-1;t<=1;t+=2) Beam(4.8f+s*1.9f,.52f,t*1.9f,.14f,1.04f,.14f,wood);
                foreach(float y in new[]{.33f,.78f})
                {
                    Beam(4.8f+s*1.9f,y,0,.09f,.12f,3.8f,wood);
                    Beam(4.8f,y,s*1.9f,3.8f,.12f,.09f,wood);
                }
                if(p.pigs>0)
                {
                    var pig=Prims.Empty(yard,"Porco",new Vector3(4.8f+s*.78f,0,s*.4f)).transform;
                    pig.localScale=Vector3.one*(.66f+.108f*p.feeds);
                    pig.localRotation=Quaternion.Euler(0,180+s*32,0);
                    var pink=C("#EA9887");
                    Prims.Ball(pig,"Corpo",new Vector3(0,.56f,0),new Vector3(.75f,.82f,1.35f),pink);
                    Prims.Ball(pig,"Cabeça",new Vector3(0,.61f,-.59f),Vector3.one*.7f,pink);
                    Prims.Ball(pig,"Focinho",new Vector3(0,.51f,-.93f),new Vector3(.33f,.2f,.13f),C("#B95F61"));
                    for(int k=-1;k<=1;k+=2)
                    {
                        Prims.Bead(pig,"Orelha",new Vector3(.21f*k,.92f,-.55f),new Vector3(.17f,.26f,.12f),pink);
                        Prims.Bead(pig,"Olho",new Vector3(.17f*k,.68f,-.89f),Vector3.one*.066f,C("#382721"));
                        for(int l=-1;l<=1;l+=2)
                            Prims.Cylinder(pig,"Pata",new Vector3(k*.21f,.17f,l*.35f),.17f,.34f,pink);
                    }
                }
            }
            Prims.CombineStatic(yard.gameObject);
            return yard;
        }
    }
}
