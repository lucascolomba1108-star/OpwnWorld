using UnityEngine;
using OpwnWorld.Sim;
using V=UnityEngine.Vector3;
using S=OpwnWorld.Game.OutdoorSurface;

namespace OpwnWorld.Game
{
    // Two parcels share the 40 x 28 m zone laid out in farmstead().
    internal static class NorthFieldView
    {
        public static int Stage(FarmPlot plot,long day)
        {
            int mask=0;
            foreach(var field in plot.fields)
            {
                int crop=0;
                for(int i=0;i<CropSpec.All.Length;i++) if(CropSpec.All[i].id==field.crop) {crop=i+1;break;}
                int state=1+crop*8+(field.prepared?1:0)+(field.ready<=day?2:0)+4*field.parts;
                mask |= state<<(field.index*7);
            }
            return mask;
        }

        public static void Build(Transform yard,FarmPlot plot,long day)
        {
            foreach(var field in plot.fields)
            {
                var origin=new V(-3+20*field.index,0,19.8f);
                var frame=Prims.Empty(yard,field.Name,origin).transform;
                var box=frame.gameObject.AddComponent<BoxCollider>();
                box.center=V.up*.43f;box.size=new V(19.8f,.91f,27.8f);box.isTrigger=true;
                var tap=frame.gameObject.AddComponent<Interactable>();
                tap.objectId=field.Name;tap.kind=InteractableKind.Object;tap.placeId=plot.placeId;tap.objectType="farm_plot";
                tap.focusPoint=frame.position+V.back*13.62f;
                var stake=MaterialCache.Get("#A57241");
                for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                {
                    var pos=new V(i*9.83f,.49f,j*13.77f);
                    Prims.Cube(frame,"Marco",pos,new V(.114f,1,.114f),stake);
                    Prims.Cube(frame,"Faixa",pos+V.up*.4f,new V(.12f,.125f,.12f),MaterialCache.Get("#FAEAD1"));
                }
                for(int half=0;half<2;half++)
                {
                    bool empty=field.parts>half || field.crop=="";
                    string crop=empty?"":field.crop;
                    PlotModel(crop,!empty && field.ready<=day,field.prepared).Spawn(frame,null,new V(half*10-5,0,0),1,0);
                }
            }
        }

        // Bake once per species and maturity. No per-plant scene objects.
        static OutdoorModel PlotModel(string id,bool ripe,bool tilled)
        {
            bool low=GraphicsQuality.PropDetail==2;
            string key="parcel_"+id+(ripe?"_fruit":"")+(low?"_low":"")+(tilled?"_tilled":"");
            if(OutdoorModel.TryGet(key,out var model)) return model;
            bool tree=id=="coffee" || id=="orange" || id=="banana";
            bool vine=id=="grape",cereal=id=="wheat" || id=="cane";
            bool straw=ripe && id=="wheat";
            Color C(string hex)=>MaterialCache.Hex(hex);
            var s=new OutdoorSculpt().Palette(C(tilled?"#62422C":"#825639"),C(straw?"#C3973E":"#48692D"),
                C(straw?"#E1C363":"#829D3F"),C(id=="orange"?"#F69425":id=="coffee"?"#BE372A":vine?"#603C76":"#E5CA53"),C("#78482C"));
            int rows=tree?3:vine?4:8;
            int count=tree?8:vine?12:low?20:34;
            for(int i=0;i<rows;i++)
            {
                float x=(i+.5f)*9.6f/rows-4.8f;
                s.Use(S.Ground,0).Box(new V(x,.033f,0),new V(tilled?.78f:.59f,.078f,26));
                if(id=="") continue;
                if(vine)
                {
                    for(int n=-12;n<=12;n+=6) s.Use(S.Wood,4).Box(new V(x,.76f,n),new V(.07f,1.52f,.07f));
                    s.Use(S.Metal,4).Box(new V(x,1.22f,0),new V(.023f,.018f,24));
                }
                for(int j=0;j<count;j++)
                {
                    float h=Prims.Hash(i,j,912),a=6.28f*h;
                    V p=new V(x+.15f*(h-.5f),.073f,(j+.5f)*25/count-12.5f);
                    if(tree || vine)
                    {
                        float height=vine?1.07f:(id=="coffee"?1.22f:1.95f)+.42f*h;
                        var top=p+V.up*height+new V(.1f*Mathf.Sin(a),0,.1f*Mathf.Cos(a));
                        s.Use(S.Bark,4).Rod(p,top,.098f,.049f,5);
                        for(int k=0;k<4;k++)
                        {
                            float angle=a+k*1.57f;
                            V axis=new V(Mathf.Sin(angle),0,Mathf.Cos(angle));
                            V tip=top+axis*(vine?.29f:.58f)+V.up*(k%2)*.32f;
                            s.Use(S.Bark,4).Rod(p+V.up*(height*.45f),tip,.058f,.018f,5);
                            if(id!="banana")
                                s.Use(S.Canopy,1+k%2).Blob(tip,V.one*(vine?.41f:.74f),low?1:2,.21f,j*7+k);
                            else
                                s.Use(S.Foliage,1+k%2).Ball(tip,new V(.32f,.18f,.98f),
                                Quaternion.Euler(0,angle*57.3f,0),low?1:2);
                            for(int leaf=0;leaf<(low?3:12);leaf++)
                            {
                                float phi=leaf*2.4f;
                                V dir=new V(Mathf.Sin(phi),0,Mathf.Cos(phi));
                                V start=tip+dir*(vine?.32f:.61f)+V.up*(.34f-.16f*(leaf%5));
                                V mid=start+dir*.153f+V.up*.075f;
                                V side=new V(dir.z,0,-dir.x)*.085f;
                                // Fold across the two edges. Each half needs its own normal.
                                var blade=s.Use(S.Foliage,1+(leaf+k)%2).Xf();
                                blade.DoubleTri(start,mid+side,mid-side);
                                blade.DoubleTri(mid-side,mid+side,start+dir*.32f-V.up*.06f);
                            }
                            if(!ripe) continue;
                            for(int n=0;n<(low?1:3);n++)
                            {
                                var fruit=tip+axis*(vine?.36f:.69f)-V.up*(vine?.25f:.34f+.15f*(n%2))+
                                    new V(axis.z,0,-axis.x)*((n-1)*.245f);
                                s.Use(S.Foliage,3).Ball(fruit,new V(.119f,vine || id=="banana"?.211f:.116f,.119f),1);
                            }
                        }
                    }
                    else
                    {
                        float ht=(id=="cane"?1.9f:cereal?1:id=="greens"?.32f:.61f)*(ripe?1:.57f)*(.86f+.28f*h);
                        for(int k=0;k<(low?4:8);k++)
                        {
                            float angle=a+k*2.4f;
                            var dir=new V(Mathf.Sin(angle),0,Mathf.Cos(angle));
                            var cross=new V(dir.z,0,-dir.x)*(cereal?.058f:.122f);
                            var start=p+dir*.12f;
                            var tip=p+V.up*ht*(.67f+.066f*(k%4)+.14f*Mathf.Sin(a+k))+dir*(cereal?.31f:.41f);
                            var mid=V.Lerp(start,tip,.55f)+V.up*.087f;
                            s.Use(S.Foliage,1+k%2).Xf().DoubleQuad(start,mid+cross,tip,mid-cross);
                            if(straw && k%2==0) s.Use(S.Foliage,3).Rod(tip,tip+V.up*.155f,.033f,.011f,4);
                        }
                    }
                }
            }
            return s.Bake(key);
        }
    }
}
