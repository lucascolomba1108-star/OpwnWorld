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
            SceneGround.Verge(root);
            for(int side=-1;side<=1;side+=2)
            {
                Box(root,"Limite",side*5,.008f,0,.125f,.016f,100,"#EFC769");
                Box(root,"Defensa",side*5.55f,.34f,0,.25f,.68f,100,"#ADAFAC");
                for(int i=-6;i<=6;i++)
                {
                    float z=i*6;
                    Box(root,"Faixa",side*1.65f,.008f,z,.12f,.016f,3,"#EAE8D9");
                    Box(root,"Refletor",side*5.55f,.69f,z,.26f,.025f,.42f,"#FFA930");
                }
            }
        }
    }
}
