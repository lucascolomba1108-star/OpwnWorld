using OpwnWorld.Sim;
using UnityEngine;
using V = UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    internal static class CarView
    {
        static void Box(Transform root,string name,float x,float y,float z,float w,float h,float d,string color)
            => Prims.Cube(root,name,new V(x,y,z),new V(w,h,d),MaterialCache.Hex(color));

        public static void Workshop(Transform root)
        {
            Box(root,"Concreto",0,-.16f,0,50,.2f,50,"#69747B");
            Prims.Cylinder(root,"Plataforma",V.down*.06f,6,.10f,MaterialCache.Hex("#EBA83B"),false,64);
            Prims.Cylinder(root,"Bancada",V.down*.04f,5.8f,.08f,MaterialCache.Hex("#ABB4B7"),false,64);
            for (int i=0;i<24;i++)
            {
                var point=Prims.Empty(root,"Marcação",V.zero).transform;
                point.localRotation=Quaternion.Euler(0,i*15,0);
                Box(point,"Guia",0,.005f,2.7f,.032f,.01f,.18f,"#E7E9E5");
            }
        }

        public static void Road(Transform root)
        {
            Box(root,"Via",0,-.06f,0,11,.12f,100,"#444A50");
            for(int side=-1;side<=1;side+=2)
            {
                Box(root,"Canteiro",side*18,-.15f,0,25,.26f,100,"#778857");
                Box(root,"Limite",side*5,.008f,0,.125f,.016f,100,"#EFC769");
                Box(root,"Defensa",side*5.55f,.34f,0,.25f,.68f,100,"#ADAFAC");
                for(int i=-6;i<=6;i++)
                {
                    float z=i*6;
                    Box(root,"Faixa",side*1.65f,.008f,z,.12f,.016f,3,"#EAE8D9");
                    Box(root,"Refletor",side*5.55f,.69f,z,.26f,.025f,.42f,"#FFA930");
                    var tree=new V(side*7.7f,1,z);
                    Prims.Cylinder(root,"Tronco",tree,.31f,2,MaterialCache.Hex("#655342"));
                    Prims.Sphere(root,"Copa",tree+V.up*1.55f,new V(3.4f,3.7f,3.4f),MaterialCache.Hex(side>0?"#52714B":"#587B4C"));
                }
            }
        }
    }
}
