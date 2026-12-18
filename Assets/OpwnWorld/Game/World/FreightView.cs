using UnityEngine;
using V=UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    // A condensed route. Movement follows distance, including wheel rotation and the two stops.
    public sealed class FreightView
    {
        readonly ColorAtlas atlas=new ColorAtlas();
        readonly Transform truck,load,bridge;
        readonly Transform[] wheels=new Transform[6];
        public void Release()=>atlas.Destroy();

        public FreightView(Transform stage,bool city,int kg)
        {
            Material Mat(string hex,SurfaceKind surface=SurfaceKind.Flat)=>MaterialCache.Get(MaterialCache.Hex(hex),surface);
            var rubber=Mat("#242934");
            var rim=Mat("#B4C1C0");
            var frame=Mat("#48525A");
            var ivory=Mat("#EFEADE");
            var red=Mat("#BF5131");
            var glass=Mat("#294355",SurfaceKind.Glass);
            var steel=Mat("#597B76",SurfaceKind.MetalPanel);
            var amber=Mat("#F7B343");
            var wood=Mat("#A67141",SurfaceKind.Planks);
            void Box(Transform root,string name,float x,float y,float z,float w,float h,float d,Material m)=>
                Prims.Cube(root,name,new V(x,y,z),new V(w,h,d),m);
            var land=Prims.Empty(stage,"Estrada",V.zero).transform;
            Box(land,"Pasto",0,-.13f,23,84,.2f,112,Mat("#829755",SurfaceKind.Grass));
            Box(land,"Pista",-1.65f,-.035f,23,7,.08f,112,Mat("#626467",SurfaceKind.Asphalt));
            for(int i=-4;i<19;i++) Box(land,"Faixa",-1.65f,.009f,i*3.5f,.12f,.008f,1.65f,amber);
            foreach(float z in new[]{0f,46f})
            {
                Box(land,"Pátio",5.5f,-.02f,z,7.4f,.06f,11,Mat("#A89D8D",SurfaceKind.Concrete));
                Box(land,"Plataforma",6.2f,.48f,z,4,.95f,6,frame);
                Box(land,"Borda",4.18f,.92f,z,.12f,.12f,6,amber);
                Box(land,"Depósito",9.4f,2.44f,z,6,4.9f,9,z==0?red:steel);
                Box(land,"Porta",6.36f,2.45f,z,.12f,3.1f,4,rubber);
                Box(land,"Cobertura",7.5f,5,z,10.4f,.24f,9.6f,steel);
                for(int j=-1;j<=1;j+=2)
                {
                    Box(land,"Pilar",3.1f,2.49f,z+j*3.65f,.16f,5,.16f,frame);
                    Box(land,"Luminária",4.8f,4.83f,z+j*1.9f,.36f,.12f,2,ivory);
                    for(int k=0;k<3;k++)
                        Box(land,"Caixa",5.1f,1.29f+k*.66f,z+j*2.51f,1,.64f,.83f,wood);
                }
            }
            for(int i=0;i<16;i++)
            {
                float z=-6+i*4;
                float x=i%2==0?-7.7f:6.2f;
                if(x>0 && (z<8 || z>38)) continue;
                if(city && z>=30 && x>0)
                {
                    float height=6+i%5;
                    Box(land,"Centro",x*1.6f,height*.5f,z,6,height,6,Mat("#CABDA8",SurfaceKind.ConcretePanel));
                    for(int j=2;j<height;j+=2) Box(land,"Vidro",x*1.6f-Mathf.Sign(x)*3,j,z,.1f,1,5,glass);
                }
                else
                {
                    var prop=Prims.Empty(land,"Acostamento",new V(x,0,z)).transform;
                    PropBuilder.BuildWithDetail(prop,x<0?"bush":i%3==0?"tree_ipe":"tree_shade",x,z,0,GraphicsQuality.PropDetail);
                }
            }
            MeshCombiner.Bake(land,atlas);
            truck=Prims.Empty(stage,"Caminhão",V.zero).transform;
            var body=Prims.Empty(truck,"Carroceria",V.zero).transform;
            Box(body,"Longarina",0,.61f,.68f,1.61f,.27f,5.68f,frame);
            Box(body,"Prancha",0,.86f,0,2.24f,.2f,4.15f,steel);
            Box(body,"Cabine",0,1.21f,2.89f,2.18f,.92f,1.52f,red);
            Box(body,"Para-brisa",0,2.04f,2.86f,2.02f,.78f,1.39f,glass);
            Prims.RoundedCube(body,"Teto",new V(0,2.53f,2.86f),new V(2.19f,.25f,1.61f),.09f,ivory);
            Box(body,"Grade",0,1.2f,3.66f,1.21f,.55f,.05f,rubber);
            for(int j=0;j<4;j++) Box(body,"Friso",0,1.01f+j*.125f,3.7f,1.14f,.035f,.04f,rim);
            Box(body,"Para-choque",0,.76f,3.66f,2.18f,.22f,.18f,rim);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Box(body,"Farol",sign*.84f,1.12f,3.67f,.39f,.24f,.08f,ivory);
                Box(body,"Seta",sign*.89f,.93f,3.67f,.27f,.085f,.08f,amber);
                Box(body,"Coluna",sign*1.015f,2.06f,3.51f,.09f,.83f,.1f,red);
                Box(body,"Retrovisor",sign*1.19f,2.12f,3.35f,.16f,.32f,.14f,rubber);
                Box(body,"Haste",sign*1.09f,2,3.36f,.23f,.053f,.06f,frame);
                Box(body,"Lanterna",sign*.83f,.8f,-2.12f,.33f,.16f,.065f,red);
                for(int i=0;i<3;i++)
                {
                    var wheel=Prims.Empty(truck,"Roda",new V(sign*.965f,.434f,i==2?2.76f:-1.37f+i*1.06f)).transform;
                    wheels[i+(sign==1?3:0)]=wheel;
                    void Disc(float x,float radius,float depth,Material m)=>
                        Prims.Cylinder(wheel,"Aro",new V(sign*x,0,0),radius,depth,m,18).transform.localRotation=Quaternion.Euler(0,0,90);
                    Disc(0,.86f,.32f,rubber);Disc(.16f,.51f,.05f,rim);Disc(.19f,.21f,.09f,frame);
                    for(int n=0;n<6;n++)
                        Box(wheel,"Parafuso",sign*.19f,.18f*Mathf.Cos(n*1.0472f),.18f*Mathf.Sin(n*1.0472f),.04f,.047f,.047f,rubber);
                    MeshCombiner.Bake(wheel,atlas);
                }
            }
            MeshCombiner.Bake(body,atlas);
            bridge=Prims.Empty(stage,"Esteira retrátil",V.zero).transform;
            for(int sign=-1;sign<=1;sign+=2)
                Box(bridge,"Trilho",1.55f,.8f,sign*1.8f,3.1f,.17f,.12f,frame);
            for(int i=0;i<13;i++)
                Prims.Cylinder(bridge,"Rolete",new V(.13f+.236f*i,.86f,0),.19f,3.5f,rim,12)
                    .transform.localRotation=Quaternion.Euler(90,0,0);
            MeshCombiner.Bake(bridge,atlas);
            load=Prims.Empty(stage,"Palete",V.zero).transform;
            for(int j=-1;j<=1;j++) Box(load,"Base",j*.78f,.063f,0,.16f,.12f,3.62f,wood);
            Box(load,"Estrado",0,.15f,0,1.96f,.07f,3.65f,wood);
            int layers=kg>300?3:kg>120?2:1;
            for(int i=0;i<layers;i++)
            for(int j=0;j<4;j++)
            for(int k=0;k<2;k++)
            {
                float z=j*.89f-1.335f;
                Box(load,"Caixote",k*.94f-.47f,.46f+i*.56f,z,.91f,.54f,.85f,wood);
                Box(load,"Etiqueta",k*1.86f-.93f,.46f+i*.56f,z,.026f,.17f,.28f,ivory);
            }
            for(int i=-1;i<=1;i+=2)
            {
                float h=layers*.56f+.2f;
                Box(load,"Cinta",0,h,i*.91f,1.94f,.045f,.083f,steel);
                for(int k=-1;k<=1;k+=2) Box(load,"Cinta",k*.954f,h*.5f,i*.91f,.035f,h,.083f,steel);
            }
            MeshCombiner.Bake(load,atlas);
            Draw(0);
        }

        public V Draw(float t)
        {
            float Ramp(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.Clamp01((t-a)/(b-a)));
            float z=-7+7*Ramp(0,.16f)+46*Ramp(.33f,.8f)+7*Ramp(.96f,1);
            truck.localPosition=V.forward*z;
            foreach(var wheel in wheels) wheel.localRotation=Quaternion.Euler((z+7)/.43f*Mathf.Rad2Deg,0,0);
            float extension=Ramp(.16f,.19f)-Ramp(.30f,.33f)+Ramp(.80f,.83f)-Ramp(.93f,.96f);
            bridge.localPosition=new V(4.2f-3.07f*extension,0,t<.5f?0:46);
            float x=5.3f*(1-Ramp(.19f,.30f)+Ramp(.83f,.93f));
            load.localPosition=new V(x,.966f,Mathf.Clamp(z,0,46));
            return new V(x*.39f,1.1f,z+.65f);
        }
    }
}
