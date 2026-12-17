using UnityEngine;
using V=UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    internal sealed partial class ActivityProps
    {
        static bool IsFieldTask(CharacterPose action) =>
            action==CharacterPose.Sow || action==CharacterPose.Feed || action==CharacterPose.Reap ||
            action==CharacterPose.Curd || action==CharacterPose.Bag || action==CharacterPose.Haul;

        void BuildFieldTools()
        {
            moving=Prims.Empty(root,"Ferramenta",V.zero).transform;
            const string wood="#985A33", steel="#BCC7C3", grain="#E6AB45", rim="#405759";
            void Cylinder(Transform frame,V p,float width,float height,string color) =>
                Prims.Cylinder(frame,"Recipiente",p,width,height,Dye(color),false,16);
            void Handle(float x) =>
                Prims.Cylinder(moving,"Cabo",V.right*x,.032f,.213f,Dye(wood)).transform.localRotation=Quaternion.Euler(90,0,0);
            Handle(0);
            if(kind==CharacterPose.Haul)
            {
                Handle(-.358f);
                Box(moving,"Fundo",new V(-.179f,-.17f,0),new V(.36f,.024f,.33f),wood);
                for(int side=-1;side<=1;side+=2)
                for(int j=0;j<3;j++)
                {
                    float y=-.139f+j*.053f;
                    Box(moving,"Ripa",new V(-.179f+side*.167f,y,0),new V(.023f,.045f,.32f),wood);
                    Box(moving,"Ripa",new V(-.179f,y,.157f*side),new V(.36f,.045f,.021f),wood);
                    if(j!=1) Box(moving,"Alça",new V(-.179f+side*.179f,-.058f,(j-1)*.098f),new V(.026f,.125f,.022f),rim);
                }
                return;
            }
            if(kind==CharacterPose.Curd)
            {
                var center=new V(.135f,.805f,.454f);
                Cylinder(root,new V(.135f,.364f,.454f),.266f,.728f,wood);
                Cylinder(root,center,.323f,.174f,steel);
                Cylinder(root,center+V.up*.089f,.34f,.013f,rim);
                Cylinder(root,center+V.up*.097f,.299f,.01f,"#FFF0CA");
                Box(moving,"Pá",new V(0,-.135f,.095f),new V(.033f,.29f,.019f),wood);
                Box(moving,"Espátula",new V(0,-.244f,.095f),new V(.065f,.086f,.022f),wood);
                return;
            }
            if(kind==CharacterPose.Reap)
            {
                for(int i=0;i<8;i++)
                {
                    float a=i*.31f;
                    var blade=Prims.Cube(moving,"Foice",new V(.169f*(Mathf.Cos(a)-1),0,.115f+.169f*Mathf.Sin(a)),
                        new V(.035f,.008f,.062f),Dye(steel));
                    blade.transform.localRotation=Quaternion.Euler(0,-a*57.296f,0);
                }
                return;
            }
            bool sow=kind==CharacterPose.Sow;
            float width=sow?.098f:.168f;
            Cylinder(moving,new V(0,0,.17f),width,.074f,steel);
            Cylinder(moving,new V(0,.035f,.17f),width*.91f,.012f,grain);
            if(kind==CharacterPose.Bag)
            {
                Cylinder(root,new V(.146f,.35f,.61f),.34f,.70f,"#BD9766");
                Cylinder(root,new V(.146f,.70f,.61f),.36f,.036f,wood);
                Cylinder(root,new V(.146f,.72f,.61f),.307f,.008f,grain);
            }
            if(kind==CharacterPose.Feed)
            {
                Box(root,"Cocho",new V(.17f,.19f,.66f),new V(.58f,.38f,.36f),wood);
                Box(root,"Ração",new V(.17f,.384f,.66f),new V(.535f,.012f,.314f),grain);
            }
            sticks=new Transform[12];
            for(int i=0;i<sticks.Length;i++)
                sticks[i]=Prims.Cube(root,"Grão",V.zero,V.one,Dye(i%2==0?grain:"#FFE196")).transform;
        }

        void MoveFieldTools(float t)
        {
            float phase=t*3.2f, wave=Mathf.Sin(phase),lift=.5f-.5f*Mathf.Cos(phase);
            if(kind==CharacterPose.Haul)
                moving.localPosition=new V(.179f,.94f+.21f*lift,.391f+.042f*wave);
            else if(kind==CharacterPose.Curd)
                moving.localPosition=new V(.135f+.076f*wave,1.127f+.033f*wave,.359f+.057f*Mathf.Cos(phase));
            else if(kind==CharacterPose.Reap)
            {
                moving.localPosition=new V(.19f+.167f*wave,.962f-.126f*lift,.415f+.079f*lift);
                moving.localRotation=Quaternion.Euler(25+18*lift,31*wave,0);
            }
            else
            {
                bool sow=kind==CharacterPose.Sow;
                moving.localPosition=new V(.16f+(sow?.19f:.04f)*wave,1.15f-.095f*lift,.36f+.109f*lift);
                moving.localRotation=Quaternion.Euler(lift*59,sow?24*wave:0,0);
                float ground=sow?.012f:kind==CharacterPose.Bag?.735f:.397f;
                for(int i=0;i<sticks.Length;i++)
                {
                    float u=Mathf.Repeat(phase/(2*Mathf.PI)-.35f-i*.017f,1)*4;
                    var point=moving.localPosition+moving.localRotation*new V(.031f*Mathf.Sin(i*4),.036f,.214f);
                    sticks[i].localPosition=new V(point.x,Mathf.Lerp(point.y,ground,u*u),point.z+u*(sow?.42f:.031f));
                    sticks[i].localScale=V.one*(u<1?.013f:0);
                }
            }
        }
    }
}
