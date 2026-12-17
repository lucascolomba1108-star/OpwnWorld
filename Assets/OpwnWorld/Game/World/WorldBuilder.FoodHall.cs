using UnityEngine;
using OpwnWorld.Sim;
using V=UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    public static partial class WorldBuilder
    {
        static void ReceivingBay(Transform frame)
        {
            var steel=MaterialCache.Get(MaterialCache.Hex("#364447"),SurfaceKind.MetalPanel);
            var yellow=MaterialCache.Get("#F1B638");
            Prims.Cube(frame,"Marquise",new V(0,2.86f,-.45f),new V(3.4f,.175f,1.48f),steel);
            for(int side=-1;side<=1;side+=2)
            {
                Prims.Cube(frame,"Trilho",new V(side*1.11f,1.25f,-.18f),new V(.13f,2.5f,.14f),steel);
                for(int i=0;i<5;i++)
                    Prims.Cube(frame,"Sinalização",new V(side*1.11f,.17f+i*.34f,-.252f),new V(.132f,.18f,.02f),yellow);
                Prims.Cube(frame,"Faixa",new V(side*1.12f,.059f,-.67f),new V(.085f,.015f,1.1f),yellow);
            }
            Prims.Cube(frame,"Verga",new V(0,2.31f,-.19f),new V(2.46f,.51f,.165f),steel);
            Prims.Text(frame,"Acesso","ENTREGAS",new V(0,2.31f,-.28f),Quaternion.identity,.22f,Color.white);
        }

        static void FoodHall(Transform room,BuildingDef b)
        {
            var hall=Prims.Empty(room,"Praça de alimentação",new V(b.x,0,b.z)).transform;
            var brass=MaterialCache.Get(MaterialCache.Hex("#BB8C44"),SurfaceKind.MetalPanel);
            var wood=MaterialCache.Get(MaterialCache.Hex("#B06C43"),SurfaceKind.Wood);
            var light=MaterialCache.Get("#FFE3AD");
            var dark=MaterialCache.Get("#234744");
            // Furniture remains the source of both collision and interaction.
            // Decorations follow the actual table positions, including after a layout edit.
            foreach(var o in b.objects)
            {
                if(o.type!="table" || o.x<18) continue;
                V p=new V(o.x+o.w*.5f,.0f,o.z+o.d*.5f);
                Prims.Cylinder(hall,"Cabo",p+V.up*4.31f,.022f,2.56f,brass);
                Prims.Cylinder(hall,"Luminária",p+V.up*3.014f,.51f,.193f,dark,18);
                Prims.Cylinder(hall,"Difusor",p+V.up*2.912f,.44f,.029f,light,18);
            }
            for(int j=0;j<3;j++)
            {
                V p=new V(20+j*1.85f,2.78f,14.83f);
                Prims.Cube(hall,"Cardápio",p,new V(1.74f,1.16f,.09f),dark);
                for(int i=-2;i<=2;i++)
                {
                    Prims.Cube(hall,"Chapas",p+new V(-.19f,i*.144f,-.056f),new V(.87f-.093f*Mathf.Abs(i),.042f,.017f),light);
                    Prims.Cube(hall,"Preço",p+new V(.558f,i*.144f,-.056f),new V(.23f,.042f,.017f),brass);
                }
            }
            for(int i=0;i<23;i++)
                Prims.Cube(hall,"Ripado",new V(19.26f+i*.237f,3.68f,14.85f),new V(.088f,.51f,.127f),wood);
            for(int j=0;j<2;j++)
                Prims.Cube(hall,"Guia de piso",new V(11.22f+j*2.56f,.053f,4.88f),new V(.083f,.009f,8.61f),brass);
            Prims.Cube(hall,"Piso da praça",new V(21.46f,.051f,8.4f),new V(6.1f,.007f,3.12f),
                MaterialCache.Get(MaterialCache.Hex("#CEB598"),SurfaceKind.PlazaTiles));
        }
    }
}
