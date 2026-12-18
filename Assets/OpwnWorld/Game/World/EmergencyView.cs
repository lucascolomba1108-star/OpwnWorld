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
            Box(p,"Piso",0,-.06f,0,24,.12f,24,"#97B1B5");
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
            for(int j=0;j<9;j++)
            {
                var point=at+new V(.14f*Mathf.Cos(j*2.4f),.065f*(j%3),.14f*Mathf.Sin(j*2.4f));
                Prims.Cylinder(p,"Haste",point,.018f,.23f,C("#456540"));
                Prims.Sphere(p,"Flor",point+V.up*.12f,V.one*.125f,C(j%3==0?"#F4C96D":"#FFF9E9"));
            }
        }

        public static Transform Memorial(Transform p,bool wake,string name)
        {
            Box(p,"Jardim",0,-.08f,0,32,.15f,32,wake?"#AC9079":"#72925E");
            for(int s=-1;s<=1;s+=2)
            {
                if(wake)
                {
                    Box(p,"Painel",s*2,1.75f,3.2f,4,3.5f,.15f,"#DFD5C5");
                    for(int i=0;i<10;i++) Box(p,"Madeira",s*(1.55f+.17f*i),1.75f,3.07f,.1f,3.5f,.1f,"#755540");
                }
                else for(int i=0;i<5;i++)
                {
                    float x=s*(3.5f+.52f*(i%2)), z=4-2*i;
                    Prims.Cylinder(p,"Tronco",new V(x,1,z),.23f,2,C("#735638"));
                    Prims.Sphere(p,"Cipreste",new V(x,2.1f,z),new V(1.25f,3.6f,1.25f),C("#345940"));
                }
                Prims.Cylinder(p,"Vaso",new V(s*.78f,.117f,1),.27f,.25f,C("#9A744E"));
                Flowers(p,new V(s*.78f,.28f,1));
                if(wake)
                {
                    Prims.Cylinder(p,"Castiçal",new V(s*.85f,.34f,-.98f),.075f,.68f,C("#AA804E"));
                    Prims.Cylinder(p,"Base",new V(s*.85f,.04f,-.98f),.29f,.08f,C("#AA804E"));
                    Prims.Cylinder(p,"Vela",new V(s*.85f,.797f,-.98f),.12f,.235f,C("#FFEDCC"));
                    Prims.Sphere(p,"Chama",new V(s*.85f,.97f,-.98f),new V(.04f,.105f,.04f),C("#FFAD3B"));
                }
            }
            if(!wake)
            {
                Box(p,"Terra",0,.025f,0,1.1f,.08f,2.08f,"#664C39");
                Box(p,"Granito",0,.56f,1.18f,1.34f,1.17f,.22f,"#5B6267",.105f);
                Box(p,"Placa",0,.7f,1.044f,1.18f,.44f,.055f,"#292F35",.025f);
                Prims.Text(p,"Nome",name,new V(0,.70f,1.008f),Quaternion.identity,.087f,C("#FFE0A1"));
            }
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
