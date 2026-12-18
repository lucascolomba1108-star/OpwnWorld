using UnityEngine;
using OpwnWorld.Sim;
using V=UnityEngine.Vector3;
using S=OpwnWorld.Game.OutdoorSurface;

namespace OpwnWorld.Game
{
    public sealed class PastureView : MonoBehaviour
    {
        readonly Transform[] necks=new Transform[8];
        static Color C(string hex)=>MaterialCache.Hex(hex);

        public static void Shelter(Transform yard,FarmPlot p,bool birds)
        {
            var roof=MaterialCache.Get(C(birds?"#8A3C2D":"#446864"),SurfaceKind.MetalPanel);
            var pine=MaterialCache.Get(C("#A87449"),SurfaceKind.Wood);
            var walnut=MaterialCache.Get(C("#604330"),SurfaceKind.Wood);
            float width=birds?3.75f:4.75f, half=width/2;
            var pen=Prims.Empty(yard,birds?"Galinheiro":"Aprisco",new V(birds?13:18.5f,0,-.2f)).transform;
            var touch=pen.gameObject.AddComponent<Interactable>();
            touch.kind=InteractableKind.Object;touch.objectType="farm_plot";touch.placeId=p.placeId;
            touch.objectId="Aves e ovelhas";touch.focusPoint=pen.position+V.forward*2.55f;
            var box=pen.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=true;box.center=V.up*.62f;box.size=new V(width,1.24f,3.8f);
            void Beam(float x,float y,float z,float w,float h,float d,Material mat)=>
                Prims.Cube(pen,"Estrutura",new V(x,y,z),new V(w,h,d),mat);
            Beam(0,.018f,0,width,.066f,3.8f,MaterialCache.Get(C(birds?"#AE854C":"#779443"),birds?SurfaceKind.Bedding:SurfaceKind.Grass));
            for(int i=-1;i<=1;i+=2)
            {
                for(int j=-1;j<=1;j++)
                    Beam(i*half,.47f,j*1.84f,.13f,.94f,.13f,walnut);
                for(int j=0;j<3;j++)
                {
                    float y=.22f+.28f*j;
                    Beam(i*half,y,0,.08f,.103f,3.7f,pine);
                    Beam(0,y,i*1.84f,width,.103f,.08f,pine);
                }
                Beam(i*(half-.22f),.89f,-.82f,.14f,1.78f,.14f,walnut);
                Beam(i*(half-.22f),.89f,-1.68f,.14f,1.78f,.14f,walnut);
                Prims.Cube(pen,"Cobertura",new V(0,1.83f,-1.3f+i*.34f),new V(width,.11f,.76f),roof)
                    .transform.localRotation=Quaternion.Euler(i*21,0,0);
            }
            Beam(0,1.98f,-1.3f,width+.05f,.11f,.11f,walnut);
            Beam(0,.8f,-1.73f,width-.42f,1.5f,.09f,pine);
            if(birds)
            {
                Beam(0,.29f,-1.27f,2.8f,.12f,.7f,walnut);
                for(int i=-2;i<=2;i++) Beam(i*.68f,.59f,-1.27f,.05f,.54f,.66f,pine);
                for(int i=0;i<p.layingDays*3;i++)
                    Prims.Ball(pen,"Ovo",new V(-1.21f+i*.46f,.426f,-1.13f),new V(.103f,.147f,.103f),C("#F6EBCE"));
            }
            else
            {
                Beam(0,.29f,-1.26f,2.56f,.46f,.72f,walnut);
                Beam(0,.55f,-1.26f,2.42f,.15f,.61f,MaterialCache.Get(C("#CCAB5A"),SurfaceKind.Bedding));
                for(int i=-5;i<=5;i++) Beam(.232f*i,.53f,-.9f,.065f,.58f,.05f,pine);
            }
        }

        static OutdoorModel Animal(bool hen,int growth)
        {
            string key=hen?"poedeira":"ovelha"+growth;
            if(OutdoorModel.TryGet(key,out var model)) return model;
            var s=new OutdoorSculpt().Palette(C(hen?"#AB582C":"#E6D9C0"),C(hen?"#E0A559":"#57463C"),
                C("#27211D"),C("#DF9F34"),C("#B63025"),C("#F7EFD9"));
            float y=hen?.29f:.65f;
            var head=hen?new V(0,.43f,.18f):new V(0,.83f,.51f);
            int neck=s.Group(head,OutdoorMotion.None,0);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float x=sign*(hen?.067f:.19f);
                if(hen)
                {
                    s.Use(S.Hide,3).Rod(new V(x,.03f,0),new V(x,.25f,0),.02f);
                    for(int j=-1;j<=1;j++) s.Rod(new V(x,.03f,0),new V(x+j*.048f,.012f,.083f),.011f);
                    s.Use(S.Hide,1).Ball(new V(sign*.117f,y,0),new V(.055f,.106f,.186f),Quaternion.Euler(19,0,0));
                }
                else for(int leg=-1;leg<=1;leg+=2)
                {
                    var foot=new V(x,.07f,leg*.31f);
                    s.Use(S.Hide,1).Rod(foot,foot+V.up*.48f,.049f,.09f,8);
                    s.Use(S.Rubber,2).RBox(foot,new V(.125f,.135f,.151f),.036f);
                }
            }
            if(hen)
            {
                s.Use(S.Hide,0).Ball(new V(0,y,0),new V(.145f,.155f,.233f),3);
                for(int i=-2;i<=2;i++) s.Use(S.Hide,2).Ball(new V(i*.034f,.403f,-.211f),
                    new V(.036f,.04f,.159f),Quaternion.Euler(44,i*10,0));
                s.Use(S.Hide,1,neck).Ball(new V(0,.412f,.135f),new V(.098f,.159f,.105f));
                s.Use(S.Hide,0,neck).Ball(head+V.up*.105f,.101f);
                s.Use(S.Hide,3,neck).Rod(head+new V(0,.09f,.078f),head+new V(0,.075f,.17f),.042f,.004f,7);
                for(int i=-1;i<=1;i++) s.Use(S.Hide,4,neck).Ball(head+new V(0,.205f,i*.043f),new V(.024f,.052f,.038f));
                s.Ball(head+new V(0,.024f,.09f),new V(.023f,.06f,.029f));
            }
            else
            {
                s.Use(S.Hide,0).Ball(new V(0,y,0),new V(.31f,.315f,.545f),3);
                for(int i=0;i<9;i++) for(int j=-2;j<=2;j++)
                {
                    float a=i*.69813f+j*.27f;
                    float r=.266f-j*j*.013f;
                    s.Ball(new V(r*Mathf.Cos(a),y+r*Mathf.Sin(a),j*.18f),.109f+.016f*growth,1);
                }
                s.Use(S.Hide,1,neck).Ball(head,new V(.189f,.19f,.245f));
                s.Ball(head+new V(0,-.105f,.17f),new V(.128f,.119f,.153f));
                s.Use(S.Hide,5,neck).Ball(head+new V(0,.146f,0),new V(.204f,.112f,.181f));
                for(int i=-1;i<=1;i+=2)
                    s.Use(S.Hide,1,neck).Ball(head+new V(i*.215f,.065f,0),new V(.14f,.048f,.069f),Quaternion.Euler(0,0,-i*22));
            }
            for(int i=-1;i<=1;i+=2)
            {
                var eye=head+(hen?new V(i*.079f,.127f,.055f):new V(i*.151f,.03f,.132f));
                s.Use(S.Glass,2,neck).Ball(eye,hen?.019f:.031f);
                s.Use(S.Glass,5,neck).Ball(eye+new V(i*.012f,.008f,.011f),.005f,1);
            }
            return s.Bake(key);
        }

        public void Stock(FarmPlot p,ColorAtlas atlas)
        {
            for(int i=0;i<8;i++)
            {
                bool hen=i<6;
                if(hen?!p.coop:!p.fold) continue;
                var pos=hen?new V(12+i%3,.055f,-.34f+i/3*.98f):new V(17.55f+(i-6)*1.9f,.055f,.15f);
                var root=Prims.Empty(transform,hen?"Galinha":"Ovelha",pos).transform;
                root.localRotation=Quaternion.Euler(0,hen?i*83:180+(i==6?-15:15),0);
                var model=Animal(hen,p.fleece);
                var parts=model.Spawn(root);
                for(int j=0;j<parts.Length;j++)
                    if(model.parts[j].group!=0) { necks[i]=parts[j].transform.parent;break; }
                MeshCombiner.Bake(root.Find("Static"),atlas);
                if(necks[i]!=null) MeshCombiner.Bake(necks[i],atlas);
            }
        }

        void Update()
        {
            for(int i=0;i<necks.Length;i++)
            {
                if(necks[i]==null) continue;
                float t=Time.time+i*2.28f;
                float bend=i<6?Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*6)),3)*86:22+Mathf.Sin(t*1.7f)*16;
                necks[i].localRotation=Quaternion.Euler(bend,Mathf.Sin(t*1.8f)*14,0);
            }
        }
    }
}
