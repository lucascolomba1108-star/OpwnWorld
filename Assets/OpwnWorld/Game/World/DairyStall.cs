using UnityEngine;
using V=UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    internal sealed class DairyStall
    {
        readonly DairyCow cow;
        readonly Transform level,needle;
        readonly ColorAtlas atlas=new ColorAtlas();
        public void Release()=>atlas.Destroy();

        public DairyStall(Transform root)
        {
            var yard=Prims.Empty(root,"Curral",V.zero).transform;
            Material M(string hex,SurfaceKind kind)=>MaterialCache.Get(MaterialCache.Hex(hex),kind);
            var plank=M("#A77146",SurfaceKind.Wood);
            var wood=M("#694632",SurfaceKind.Wood);
            var steel=M("#BDC8C8",SurfaceKind.MetalPanel);
            var black=MaterialCache.Get("#283338");
            var green=M("#256A62",SurfaceKind.MetalPanel);
            var cream=MaterialCache.Get("#FFF3D1");
            void Box(V p,V size,Material m)=>Prims.Cube(yard,"Estrutura",p,size,m);
            Box(V.down*.16f,new V(64,.2f,64),M("#83A14C",SurfaceKind.Grass));
            Box(V.down*.065f,new V(3.35f,.13f,4.64f),M("#AB9071",SurfaceKind.Concrete));
            Box(new V(0,.001f,0),new V(1.37f,.009f,3.42f),M("#93704C",SurfaceKind.Bedding));
            for(int i=-2;i<=2;i++)
            {
                Box(new V(1.51f,1.47f,i*2.35f),new V(.16f,3.08f,.17f),wood);
                Box(new V(1.51f,.115f,i*2.35f),new V(.24f,.32f,.25f),steel);
            }
            for(int i=0;i<3;i++)
                Box(new V(1.52f,.35f+i*.42f,0),new V(.086f,.127f,10),plank);
            Box(new V(1.51f,2.89f,0),new V(.2f,.28f,10),wood);
            for(int i=-1;i<=1;i+=2)
            {
                Box(new V(.73f,.64f,i*1.4f),new V(.1f,1.28f,.1f),steel);
                Box(new V(.73f,1.21f,i*1.4f),new V(.13f,.09f,.13f),green);
            }
            for(int i=0;i<2;i++) Box(new V(.73f,.6f+i*.55f,0),new V(.075f,.074f,2.79f),steel);
            FieldLandscape.Barn().Spawn(yard,null,new V(13,0,7),1.2f,43);
            for(int i=0;i<5;i++)
                FarmModels.Mango(i%3==0).Spawn(yard,null,new V(4.5f+i%2*2,0,-7+4*i),1.23f,117*i);
            for(int i=0;i<3;i++)
                PropBuilder.Bale().Spawn(yard,null,new V(2.76f,0,2.88f+i*1.48f),.72f,10*i);
            var verge=Prims.Empty(yard,"Capim",V.zero).transform;
            verge.localScale=new V(.46f,.77f,.64f);
            FieldLandscape.Meadow().Spawn(verge);
            // Sealed can with a graduated sight tube and pressure gauge.
            V can=new V(-.91f,0,-1.08f);
            void Cylinder(V p,float width,float height,Material m)=>Prims.Cylinder(yard,"Leiteira",can+p,width,height,m,20);
            Cylinder(V.up*.32f,.454f,.606f,steel);
            foreach(float y in new[]{.05f,.578f,.635f}) Cylinder(V.up*y,.474f,.038f,green);
            Cylinder(V.up*.688f,.224f,.076f,black);
            var tube=can+new V(-.224f,0,-.084f);
            Box(tube+V.up*.316f,new V(.046f,.5f,.08f),black);
            for(int i=0;i<=4;i++) Box(tube+new V(-.023f,.09f+.111f*i,-.062f),new V(.025f,.008f,.041f),cream);
            level=Prims.Cube(root,"Nível",tube,V.one,cream).transform;
            Box(can+new V(0,.82f,0),new V(.047f,.26f,.045f),steel);
            var dial=Prims.Empty(yard,"Manômetro",can+V.up*.949f).transform;
            dial.localRotation=Quaternion.Euler(0,110,0);
            Prims.Cylinder(dial,"Aro",V.zero,.217f,.071f,black,20).transform.localRotation=Quaternion.Euler(90,0,0);
            Prims.Cylinder(dial,"Mostrador",V.back*.038f,.183f,.009f,cream,20).transform.localRotation=Quaternion.Euler(90,0,0);
            needle=Prims.Empty(root,"Ponteiro",can+V.up*.949f).transform;
            Prims.Cube(needle,"Indicador",new V(0,.033f,-.05f),new V(.012f,.083f,.012f),MaterialCache.Get("#CC472D"));
            var cluster=new V(0,.221f,-.43f);
            Prims.Cylinder(yard,"Coletor",cluster,.147f,.062f,steel);
            for(int x=-1;x<=1;x+=2)
            for(int z=-1;z<=1;z+=2)
            {
                var pos=cluster+new V(.086f*x,.119f,.062f*z);
                Prims.Cylinder(yard,"Copo",pos,.06f,.164f,steel);
                Prims.Cylinder(yard,"Borracha",pos+V.up*.077f,.065f,.039f,black);
                Hose(cluster,pos-V.up*.062f,.025f);
            }
            void Hose(V start,V end,float d)
            {
                var pipe=Prims.Cylinder(yard,"Mangueira",(start+end)*.5f,d,(end-start).magnitude+.017f,black,8);
                pipe.transform.localRotation=Quaternion.FromToRotation(V.up,end-start);
            }
            var last=cluster;
            for(int i=1;i<=14;i++)
            {
                float u=i/14f;
                var next=V.Lerp(cluster,can+V.up*.674f,u)+new V(-.33f,.0f,.15f)*Mathf.Sin(u*Mathf.PI);
                next.y-=.29f*Mathf.Sin(u*Mathf.PI);
                Hose(last,next,.039f);
                last=next;
            }
            if(MaterialCache.BlobShadow!=null)
                Prims.Quad(yard,"Sombra",can+V.up*.009f,.91f,.85f,MaterialCache.BlobShadow);
            MeshCombiner.Bake(yard,atlas);
            cow=new DairyCow(root,V.up*.007f,0,1,0);
            Frame(0,0);
        }

        public void Frame(float time,float fraction,bool running=true)
        {
            cow.Animate(time,false);
            float fill=Mathf.Clamp01(fraction)*.444f;
            level.localScale=new V(.022f,Mathf.Max(.002f,fill),.046f);
            level.localPosition=new V(-1.162f,.09f+fill*.5f,-1.164f);
            float pressure=running?Mathf.Clamp01(Mathf.Min(fraction,1-fraction)*10):0;
            needle.localRotation=Quaternion.Euler(0,110,66-pressure*(108+6*Mathf.Sin(time*11)));
        }
    }
}
