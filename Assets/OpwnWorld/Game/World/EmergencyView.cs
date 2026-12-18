using OpwnWorld.Sim;
using UnityEngine;
using V = UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    // Shared by the live sequence and the headless scene exporter.
    internal static class EmergencyView
    {
        static Color C(string hex) => MaterialCache.Hex(hex);
        static Transform Box(Transform p,string name,float x,float y,float z,float w,float h,float d,string color,float round=0)
        {
            var at=new V(x,y,z);
            var size=new V(w,h,d);
            return (round>0 ? Prims.RoundedCube(p,name,at,size,round,C(color),2) :
                Prims.Cube(p,name,at,size,C(color))).transform;
        }

        public static CharacterModel Person(Transform p, CharacterState who, long day, V at, float yaw, CharacterPose pose, OutfitKind clothes=OutfitKind.Casual,bool kneel=false)
        {
            var m=CharacterModel.Create(p,who?.appearance,who?.gender??Gender.Female,who==null?32:who.AgeYears(day));
            m.transform.localPosition=at;
            m.transform.localRotation=Quaternion.Euler(0,yaw,0);
            m.faceCameraWhenIdle=false;
            m.PresentationClock=true;
            m.SetOutfit(clothes);
            m.SetMood(.2f);
            m.SetPose(pose);
            m.OnKnees=kneel;
            m.AtStretcher=pose==CharacterPose.Examine && !m.OnKnees;
            m.SettlePose();
            return m;
        }

        public static Transform Vehicle(Transform p,int kind)
        {
            string name=kind==0?"SAMU":kind==1?"Polícia":kind==2?"Bombeiros":"Guincho";
            var car=Prims.Empty(p,name,V.zero).transform;
            PropBuilder.BuildVehicle(car,kind==1?0:2,kind==1?.96f:kind==2?.04f:kind==3?.3f:.45f,1);
            string stripe=kind==0?"#CC4138":kind==1?"#ECEADE":kind==2?"#EDBD48":"#352F32";
            if(kind==0 || kind==2)
            {
                Box(car,"Baú",0,1.47f,-1.06f,1.68f,1.13f,1.79f,kind==0?"#F2F0E8":"#BA392B",.09f);
                for(int s=-1;s<=1;s+=2)
                {
                    Box(car,"Porta",s*.405f,1.48f,-1.963f,.78f,.99f,.025f,"#CBD4D4");
                    Box(car,"Vidro",s*.405f,1.68f,-1.985f,.64f,.38f,.02f,"#354D60");
                    if(kind==0)
                    {
                        Box(car,"Cruz",s*.85f,1.56f,-1.05f,.02f,.59f,.17f,stripe);
                        Box(car,"Cruz",s*.85f,1.56f,-1.05f,.02f,.17f,.59f,stripe);
                    }
                    else for(int j=0;j<8;j++) Box(car,"Persiana",s*.85f,1.21f+.085f*j,-1.06f,.022f,.077f,1.5f,"#A6B2B6");
                }
            }
            for(int s=-1;s<=1;s+=2)
                Box(car,"Faixa",s*.852f,.77f,0,.022f,.12f,1.53f,stripe);
            float height=kind==1?1.42f:1.55f;
            Box(car,"Barra",0,height,.18f,1.08f,.07f,.21f,"#23313C",.02f);
            Box(car,"Giroflex",-.28f,height+.078f,.18f,.51f,.11f,.19f,"#F54232",.04f);
            Box(car,"Giroflex",.28f,height+.078f,.18f,.51f,.11f,.19f,kind==1?"#3289FF":"#FFB22A",.04f);
            if(kind==3)
            {
                Box(car,"Plataforma",0,1.06f,-2.86f,2.04f,.14f,4.5f,"#53616B");
                for(int s=-1;s<=1;s+=2)
                {
                    Box(car,"Guia",s*.99f,1.15f,-2.86f,.09f,.13f,4.5f,"#E9B22F");
                    var wheel=Prims.Cylinder(car,"Pneu",new V(s*.81f,.36f,-4),.72f,.29f,C("#25272B"));
                    wheel.transform.localRotation=Quaternion.Euler(0,0,90);
                    Box(car,"Chassi",s*.61f,.59f,-3.6f,.23f,.4f,2.86f,"#424953");
                }
            }
            return car;
        }

        public static void Ward(Transform p)
        {
            SceneGround.Floor(p,"#A9BFC3",SurfaceKind.FloorTiles,2.4f);
            Box(p,"Parede",0,1.8f,3,16,3.6f,.12f,"#E0EAE7");
            Box(p,"Corrimão",0,1.18f,2.88f,16,.18f,.13f,"#497C88");
            for(int s=-1;s<=1;s+=2)
            {
                Box(p,"Cabeceira",0,.74f,s*1.12f,1.13f,.56f,.08f,"#517889",.035f);
                Box(p,"Estrutura",s*.44f,.34f,0,.07f,.65f,1.74f,"#65777D");
                Box(p,"Grade",s*.54f,.85f,.23f,.06f,.31f,1.33f,"#DEE5EA",.027f);
            }
            Box(p,"Maca",0,.6f,0,1.1f,.15f,2.2f,"#375D6C",.06f);
            Box(p,"Colchão",0,.727f,0,1,.14f,2.14f,"#E4EBE8",.066f);
            Box(p,"Travesseiro",0,.84f,-.77f,.72f,.125f,.46f,"#FAF6EE",.06f);
            Box(p,"Manta",0,.976f,.53f,.96f,.43f,1.13f,"#73ABBA",.14f);
            Box(p,"Dobra",0,1.109f,.094f,.955f,.12f,.19f,"#89C1CF",.054f);
            Box(p,"Soro",-.99f,1.89f,-.86f,.21f,.36f,.11f,"#DCEDE9",.045f);
            Prims.Cylinder(p,"Haste",new V(-1.15f,1.04f,-.86f),.036f,2.08f,C("#66797C"));
            Box(p,"Gancho",-1.07f,2.08f,-.86f,.21f,.035f,.035f,"#66797C");
            Box(p,"Monitor",1.38f,1.5f,.9f,.88f,.64f,.16f,"#E0E7E2",.05f);
            Box(p,"Tela",1.38f,1.5f,.808f,.76f,.51f,.035f,"#173443");
            Prims.Cylinder(p,"Suporte",new V(1.38f,.67f,.93f),.065f,1.34f,C("#67787A"));
        }

        static void Flowers(Transform p,V at)
        {
            var stems=new OutdoorMeshes.Builder();
            var petals=new OutdoorMeshes.Builder();
            var centers=new OutdoorMeshes.Builder();
            for(int j=0;j<11;j++)
            {
                float a=j*2.4f;
                var dir=new V(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=new V(-dir.z,0,dir.x);
                var foot=at+dir*.03f-V.up*.1f;
                var head=at+dir*(j<7?.14f:.058f)+V.up*(.125f+.04f*(j%3)+(j<7?0:.079f));
                OutdoorMeshes.Rod(stems,foot,head,.006f,.004f,5);
                var mid=(foot+head)*.5f;
                var bend=mid+dir*.076f+V.up*.065f;
                stems.DoubleTri(mid,bend-side*.03f,bend+side*.03f);
                stems.DoubleTri(bend+side*.03f,bend-side*.03f,mid+dir*.145f+V.up*.075f);
                var axis=(V.up+dir*(j<7?1.6f:.45f)).normalized;
                var across=V.Cross(axis,side);
                OutdoorMeshes.Rod(centers,head,head+axis*.018f,.022f,.015f,8);
                for(int k=0;k<10;k++)
                {
                    float t=k*.62832f;
                    var radial=side*Mathf.Cos(t)+across*Mathf.Sin(t);
                    var w=V.Cross(axis,radial)*.018f;
                    var basePetal=head+radial*.04f+axis*.012f;
                    var tip=head+radial*.063f+axis*(k%2==0?.031f:.017f);
                    petals.DoubleTri(head,basePetal-w,basePetal+w);
                    petals.DoubleQuad(basePetal+w,basePetal-w,tip-w*.51f,tip+w*.51f);
                }
            }
            SceneGround.Finish(p,stems,"Folhas","#3E633D",SurfaceKind.Flat);
            SceneGround.Finish(p,petals,"Pétalas","#FFF6DF",SurfaceKind.Flat);
            SceneGround.Finish(p,centers,"Miolos","#E7A537",SurfaceKind.Flat);
        }

        static void Headstone(Transform p,string name,string dates)
        {
            const string brass="#C7A267", slate="#394348";
            var outline=new Vector2[27];
            outline[0]=new Vector2(-.5f,0);
            outline[1]=new Vector2(.5f,0);
            for(int i=0;i<=24;i++)
            {
                float a=Mathf.PI*i/24;
                outline[i+2]=new Vector2(.5f*Mathf.Cos(a),.72f+.28f*Mathf.Sin(a));
            }
            var mesh=OutdoorMeshes.ExtrudeMesh("memorial_arch",outline,1);
            void Arch(float w,float h,float z,float d,string color)
            {
                Prims.MeshObject(p,"Arco",mesh,MaterialCache.Get(C(color),SurfaceKind.Terrazzo),
                    new V(0,.21f,z),Quaternion.identity,new V(w,h,d));
            }
            Box(p,"Embasamento",0,.092f,1.31f,1.36f,.184f,.54f,slate,.035f);
            Box(p,"Pedestal",0,.204f,1.31f,1.22f,.09f,.43f,"#78807D",.024f);
            Arch(1.12f,1.24f,1.31f,.26f,"#626B69");
            Arch(1.06f,1.21f,1.18f,.05f,slate);
            Arch(.965f,1.15f,1.15f,.017f,brass);
            Arch(.934f,1.13f,1.14f,.018f,"#232E33");
            var ivory=C("#FFEDC3");
            Prims.Text(p,"Nome",name,new V(0,.86f,1.12f),Quaternion.identity,
                Mathf.Min(.155f,1.48f/Mathf.Max(1,name.Length)),ivory);
            Prims.Text(p,"Anos",dates,new V(0,.62f,1.12f),Quaternion.identity,.108f,ivory);
            Box(p,"Filete",0,.745f,1.12f,.35f,.009f,.009f,brass);
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<6;i++)
            {
                float a=.26f*i;
                var leaf=Prims.Sphere(p,"Louro",new V(s*(.052f+.205f*Mathf.Sin(a)),1.023f+.154f*(1-Mathf.Cos(a)),1.116f),
                    new V(.038f,.092f,.021f),C(brass));
                leaf.transform.localRotation=Quaternion.Euler(0,0,s*(i%2==0?-22:-76)+s*i*8);
            }
        }

        public static Transform GraveCover(Transform p)
        {
            var lid=Prims.Empty(p,"Jazigo",V.zero).transform;
            Box(lid,"Laje",0,.113f,-.083f,1.24f,.075f,2.24f,"#4A5354",.022f);
            Prims.Cube(lid,"Pedra",new V(0,.156f,-.083f),new V(1.115f,.031f,2.116f),
                MaterialCache.Get(C("#A8AAA3"),SurfaceKind.Terrazzo));
            for(int s=-1;s<=1;s+=2)
                Box(lid,"Friso",s*.576f,.15f,-.083f,.009f,.006f,2.145f,"#C7A267");
            var bouquet=Prims.Empty(lid,"Ramo",new V(-.12f,.31f,-.69f)).transform;
            bouquet.localRotation=Quaternion.Euler(78,33,0);
            Flowers(bouquet,V.zero);
            return lid;
        }

        public static Transform Memorial(Transform p,bool wake,string name,string dates)
        {
            if(wake) SceneGround.Floor(p,"#BC987B",SurfaceKind.Parquet,2.4f);
            else SceneGround.Cemetery(p);
            for(int s=-1;s<=1;s+=2)
            {
                if(wake)
                {
                    Box(p,"Painel",s*2,1.75f,3.2f,4,3.5f,.15f,"#DFD5C5");
                    for(int i=0;i<10;i++) Box(p,"Madeira",s*(1.55f+.17f*i),1.75f,3.07f,.1f,3.5f,.1f,"#755540");
                }
                Prims.Cylinder(p,"Vaso",new V(s*.78f,.117f,1),.27f,.25f,C("#9A744E"));
                Prims.Cylinder(p,"Aro",new V(s*.78f,.24f,1),.302f,.038f,C("#C8A66C"));
                Flowers(p,new V(s*.78f,.29f,1));
                if(wake)
                {
                    Prims.Cylinder(p,"Castiçal",new V(s*.85f,.34f,-.98f),.075f,.68f,C("#AA804E"));
                    Prims.Cylinder(p,"Base",new V(s*.85f,.04f,-.98f),.29f,.08f,C("#AA804E"));
                    Prims.Cylinder(p,"Vela",new V(s*.85f,.797f,-.98f),.12f,.235f,C("#FFEDCC"));
                    Prims.Sphere(p,"Chama",new V(s*.85f,.97f,-.98f),new V(.04f,.105f,.04f),C("#FFAD3B"));
                }
            }
            if(!wake) Headstone(p,name,dates);
            var coffin=Prims.Empty(p,"Urna",V.zero).transform;
            Box(coffin,"Madeira",0,.22f,0,.91f,.44f,1.97f,"#684231",.08f);
            Box(coffin,"Friso",0,.42f,0,.94f,.046f,2,"#CC9D58",.02f);
            Box(coffin,"Tampa",0,.49f,0,.89f,.126f,1.95f,"#86573D",.06f);
            for(int s=-1;s<=1;s+=2)
                for(int i=-1;i<=1;i++) Box(coffin,"Alça",s*.47f,.25f,.64f*i,.059f,.047f,.3f,"#D6B170",.022f);
            Flowers(coffin,new V(0,.62f,0));
            if(wake) Box(p,"Suporte",0,.23f,0,.68f,.46f,1.65f,"#49392F");
            return coffin;
        }
    }
}
