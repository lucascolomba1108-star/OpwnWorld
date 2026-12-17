using UnityEngine;
using V=UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    internal sealed partial class ActivityProps
    {
        static bool IsOutdoorTask(CharacterPose pose)=>pose>=CharacterPose.Sled && pose<=CharacterPose.FreeThrow;
        V releasePoint=new V(0,2.14f,.36f);

        public void AlignEquipment(BodySpec body,Transform footL,Transform footR,HandRig left,HandRig right,float t)
        {
            if(kind==CharacterPose.Snowshoe)
            {
                for(int i=0;i<2;i++)
                {
                    var foot=i==0?footL:footR;
                    keys[i].position=foot.TransformPoint(new V(0,-body.ankleH-.017f*scale,.048f*scale));
                    keys[i].rotation=foot.rotation;
                }
            }
            else if(kind==CharacterPose.FreeThrow)
            {
                float phase=Mathf.Repeat(t*2/Mathf.PI,1);
                if(phase<=.49f)
                {
                    var hands=root.InverseTransformPoint((left.Wrist.position+right.Wrist.position)*.5f);
                    releasePoint=hands+new V(.038f,.053f,.116f);
                    moving.localPosition=releasePoint;
                    moving.localScale=V.one;
                    return;
                }
                float flight=Mathf.Clamp01((phase-.49f)/.40f);
                moving.localPosition=V.Lerp(releasePoint,new V(0,3,2.27f),flight)+V.up*(2.91f*flight*(1-flight));
                if(phase>.89f) moving.localPosition-=V.up*((phase-.89f)*6);
                moving.localScale=V.one*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.96f,1,phase)));
            }
        }

        void BuildOutdoorTask()
        {
            const string wood="#A96538",ink="#273941",aqua="#258483",white="#FFF3D7";
            moving=Prims.Empty(root,"Equipamento",V.zero).transform;
            void Oval(Transform parent,V at,V dimensions,string color)=>
                Prims.Ball(parent,"Forma",at,dimensions,Dye(color));
            void Rod(Transform parent,V a,V b,float thickness,string color)
            {
                var shape=Prims.Cylinder(parent,"Barra",(a+b)*.5f,thickness,(a-b).magnitude,Dye(color));
                shape.transform.localRotation=Quaternion.FromToRotation(V.up,b-a);
            }
            if(kind==CharacterPose.Surf)
            {
                Oval(moving,V.zero,new V(.738f,.088f,2.16f),aqua);
                Oval(moving,V.up*.026f,new V(.56f,.043f,2.02f),white);
                Box(moving,"Longarina",V.up*.048f,new V(.028f,.006f,1.88f),wood);
                return;
            }
            if(kind==CharacterPose.FreeThrow)
            {
                Oval(moving,V.zero,V.one*.24f,"#CE672C");
                for(int i=0;i<3;i++)
                    Prims.Cylinder(moving,"Friso",V.zero,.243f,.008f,Dye(ink)).transform.localRotation=Quaternion.Euler(i==1?90:0,0,i==2?90:0);
                Box(root,"Tabela",new V(0,3.2f,2.55f),new V(1.3f,.85f,.045f),white);
                Rod(root,new V(0,0,2.79f),new V(0,3.2f,2.79f),.103f,ink);
                Rod(root,new V(0,3.2f,2.79f),new V(0,3.2f,2.55f),.098f,ink);
                V rim=new V(0,3,2.27f);
                V Edge(int j)=>rim+Quaternion.Euler(0,j*22.5f,0)*V.forward*.241f;
                for(int j=0;j<16;j++)
                {
                    Rod(root,Edge(j),Edge(j+1),.025f,"#DA5221");
                    Rod(root,Edge(j),V.Lerp(Edge(j+1),rim,.27f)-V.up*.32f,.009f,white);
                }
                return;
            }
            if(kind==CharacterPose.Paint || kind==CharacterPose.Stitch || kind==CharacterPose.Refuel)
            {
                if(kind==CharacterPose.Paint)
                {
                    Box(root,"Tela",new V(.11f,1.29f,.556f),new V(.52f,.585f,.035f),white);
                    for(int i=-1;i<=1;i+=2)
                        Rod(root,new V(.11f+i*.29f,0,.6f),new V(.11f+i*.045f,1.65f,.6f),.044f,wood);
                    Rod(root,new V(.11f,0,.97f),new V(.11f,1.45f,.6f),.04f,wood);
                    Box(root,"Travessa",new V(.11f,.987f,.55f),new V(.62f,.028f,.093f),wood);
                    Oval(root,new V(.02f,1.43f,.532f),new V(.115f,.115f,.006f),"#F2BB4F");
                    for(int j=0;j<8;j++)
                        Box(root,"Paisagem",new V(.11f,1.035f+j*.028f,.529f),new V(.46f-.014f*j,.032f,.005f),j<5?aqua:"#619661");
                    Rod(moving,V.back*.102f,V.forward*.155f,.014f,wood);
                    Oval(moving,V.forward*.17f,new V(.022f,.021f,.046f),aqua);
                    sticks=new[]{Prims.Cube(root,"Tinta",V.zero,V.one,Dye(aqua)).transform};
                }
                else if(kind==CharacterPose.Stitch)
                {
                    Box(root,"Bancada",new V(.09f,.948f,.44f),new V(.69f,.05f,.34f),wood);
                    foreach(float x in new[]{-.18f,.36f}) Box(root,"Pé",new V(x,.474f,.44f),new V(.046f,.948f,.24f),wood);
                    Box(root,"Tecido",new V(.09f,.98f,.424f),new V(.47f,.02f,.25f),aqua);
                    Rod(moving,new V(0,-.085f,.044f),new V(0,.025f,.044f),.005f,ink);
                    for(int i=0;i<9;i++) Box(root,"Costura",new V(-.088f+i*.026f,.993f,.43f),new V(.016f,.004f,.005f),white);
                }
                else
                {
                    Box(root,"Bomba",new V(-.57f,.663f,.52f),new V(.432f,1.325f,.32f),aqua);
                    Box(root,"Visor",new V(-.57f,1.12f,.35f),new V(.342f,.19f,.03f),ink);
                    Box(moving,"Gatilho",V.zero,new V(.042f,.092f,.113f),ink);
                    Box(moving,"Pistola",V.up*.046f,new V(.064f,.06f,.21f),"#CF4828");
                    Rod(moving,new V(0,.05f,.075f),new V(0,.02f,.23f),.026f,ink);
                    sticks=new Transform[10];
                    for(int i=0;i<10;i++) sticks[i]=Prims.Cylinder(root,"Mangueira",V.zero,1,1,Dye(ink)).transform;
                    Box(root,"Tanque",new V(.176f,.526f,.724f),new V(.362f,1.052f,.24f),wood);
                    Box(root,"Entrada",new V(.176f,1.047f,.637f),new V(.108f,.053f,.104f),ink);
                }
                return;
            }
            sticks=new Transform[2];
            keys=new Transform[2];
            for(int i=0;i<2;i++)
            {
                float side=i*2-1;
                var handle=sticks[i]=Prims.Empty(root,"Punho",V.zero).transform;
                Rod(handle,V.back*.095f,V.forward*.095f,.032f,ink);
                if(kind==CharacterPose.Snowshoe)
                {
                    Rod(handle,V.zero,V.down*1.13f,.022f,aqua);
                    keys[i]=Prims.Empty(root,"Raquete",V.zero).transform;
                    Oval(keys[i],V.zero,new V(.239f,.039f,.619f),wood);
                    Oval(keys[i],V.up*.014f,new V(.202f,.026f,.548f),ink);
                    for(int j=-3;j<=3;j++) Box(keys[i],"Trama",new V(0,.03f,j*.063f),new V(.164f,.007f,.009f),white);
                }
                else
                {
                    keys[i]=Prims.Cylinder(root,"Rédea",V.zero,1,1,Dye(wood)).transform;
                    if(kind==CharacterPose.Sled)
                    {
                        Box(root,"Patim",new V(.195f*side,.044f,.15f),new V(.038f,.065f,1.55f),ink);
                        Rod(root,new V(.195f*side,.044f,.9f),new V(.195f*side,.151f,1.034f),.044f,ink);
                        foreach(float z in new[]{-.28f,.31f}) Box(root,"Apoio",new V(.195f*side,.141f,z),new V(.038f,.217f,.044f),aqua);
                        for(int j=0;j<3;j++) Box(root,"Ripa",new V(side*(.04f+j*.08f),.235f,0),new V(.074f,.03f,.955f),wood);
                    }
                }
            }
            if(kind!=CharacterPose.Ride) return;
            const string coat="#8F482C",mane="#352726";
            for(int tuft=0;tuft<9;tuft++)
                Oval(root,new V(0,1.34f+.056f*tuft,.334f+.054f*tuft),new V(.134f,.195f,.117f),mane);
            Oval(root,new V(0,1.047f,0),new V(.58f,.618f,1.56f),coat);
            Oval(root,new V(0,1.313f,0),new V(.571f,.123f,.545f),mane);
            Rod(root,new V(0,1.185f,.435f),new V(0,1.666f,.857f),.343f,coat);
            Rod(root,new V(0,1.283f,.321f),new V(0,1.78f,.81f),.144f,mane);
            moving.localPosition=new V(0,1.682f,.859f);
            Oval(moving,V.zero,new V(.314f,.397f,.405f),coat);
            Rod(moving,V.zero,new V(0,-.218f,.315f),.239f,coat);
            Oval(moving,new V(0,-.23f,.32f),new V(.242f,.171f,.202f),mane);
            for(int i=-1;i<=1;i+=2)
            {
                Oval(moving,new V(i*.14f,.038f,.064f),new V(.037f,.042f,.04f),ink);
                Oval(moving,new V(i*.087f,.213f,-.066f),new V(.066f,.178f,.079f),coat);
            }
            wheels=new Transform[4];
            for(int i=0;i<4;i++)
            {
                var leg=wheels[i]=Prims.Empty(root,"Perna",new V(i%2==0?-.176f:.176f,.97f,i<2?-.465f:.465f)).transform;
                var knee=new V(0,-.47f,i<2?-.093f:.043f);
                Rod(leg,V.zero,knee,.146f,coat);
                Rod(leg,knee,V.down*.87f,.081f,coat);
                Oval(leg,V.down*.895f,new V(.138f,.151f,.171f),ink);
            }
            Rod(root,new V(0,1.14f,-.681f),new V(0,.38f,-.94f),.112f,mane);
        }

        static void Link(Transform rod,V a,V b,float width)
        {
            rod.localPosition=(a+b)*.5f;
            rod.localRotation=Quaternion.FromToRotation(V.up,b-a);
            rod.localScale=new V(width,(b-a).magnitude,width);
        }

        void MoveOutdoorTask(float t)
        {
            float s=Mathf.Sin(t*4),c=Mathf.Cos(t*4);
            switch(kind)
            {
                case CharacterPose.Paint:
                    float width=.112f*(1+s);
                    moving.localPosition=new V(.039f+width,1.308f+.02f*width,.35f);
                    sticks[0].localPosition=new V(.039f+width*.5f,1.308f,.532f);
                    sticks[0].localScale=new V(.005f+width,.021f,.005f);
                    break;
                case CharacterPose.Stitch:
                    moving.localPosition=new V(.119f+.061f*s,1.107f+.052f*Mathf.Cos(t*12),.386f);
                    break;
                case CharacterPose.Refuel:
                    moving.localPosition=new V(.176f,1.052f+.017f*s,.413f);
                    var last=moving.localPosition;
                    for(int i=0;i<sticks.Length;i++)
                    {
                        float u=(i+1)/10f;
                        var end=V.Lerp(moving.localPosition,new V(-.47f,.84f,.348f),u)-V.up*(.637f*Mathf.Sin(u*Mathf.PI));
                        Link(sticks[i],last,end,.027f);
                        last=end;
                    }
                    break;
                case CharacterPose.Surf:
                    moving.localPosition=V.up*.007f;
                    moving.localRotation=Quaternion.Euler(1.5f*s,62,3*c);
                    break;
                case CharacterPose.FreeThrow: break;
                default:
                    bool ride=kind==CharacterPose.Ride,shoe=kind==CharacterPose.Snowshoe;
                    if(ride)
                    {
                        moving.localRotation=Quaternion.Euler(7*s,6*c,0);
                        for(int i=0;i<4;i++) wheels[i].localRotation=Quaternion.Euler(16*Mathf.Sin(t*5+i*Mathf.PI*.5f),0,0);
                    }
                    for(int i=0;i<2;i++)
                    {
                        float side=i*2-1;
                        sticks[i].localPosition=new V(.154f*side,ride?1.609f+.032f*s:shoe?1.12f+.046f*c:.677f+.049f*c,
                            shoe?.364f+side*.096f*s:ride?.36f+.089f*s:.331f+.035f*s);
                        if(shoe)
                        {
                            sticks[i].localRotation=Quaternion.Euler(-9+side*14*s,0,7*side);
                        }
                        else Link(keys[i],sticks[i].localPosition,ride?moving.localPosition+moving.localRotation*new V(.11f*side,-.189f,.29f):new V(.195f*side,.15f,1.034f),.015f);
                    }
                    break;
            }
        }
    }
}
