using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    public sealed class TillageView
    {
        readonly GameObject[,] furrows=new GameObject[FieldRun.Lanes,FieldRun.Rows];
        readonly GameObject[,] straw=new GameObject[FieldRun.Lanes,FieldRun.Rows];
        readonly Transform tractor;
        readonly DairyCow[] herd;
        readonly Transform[] wheels=new Transform[4];
        int drawn=-1;
        readonly ColorAtlas atlas=new ColorAtlas();
        public void Release()=>atlas.Destroy();
        public TillageView(Transform field,Appearance appearance,Gender gender,int age,bool dairy,bool planting=false)
        {
            Material Surface(string color,SurfaceKind kind)=>MaterialCache.Get(MaterialCache.Hex(color),kind);
            var land=Prims.Empty(field,"Sítio",Vector3.zero).transform;
            Prims.Cube(land,"Pasto",Vector3.down*.15f,new Vector3(96,.2f,100),Surface("#86974A",SurfaceKind.Grass));
            Prims.Cube(land,"Cabeceira",new Vector3(0,-.045f,1.5f),new Vector3(12.42f,.057f,24),Surface("#996C48",SurfaceKind.Dirt));
            Prims.Cube(land,"Terra",Vector3.down*.03f,new Vector3(12.04f,.06f,16.08f),Surface("#AE793D",SurfaceKind.Bedding));
            var rail=Surface("#805435",SurfaceKind.Wood);
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=-3;j<=3;j++)
                    Prims.Cube(land,"Mourão",new Vector3(side*7.1f,.53f,j*4),new Vector3(.19f,1.21f,.19f),rail);
                for(int k=0;k<2;k++)
                    Prims.Cube(land,"Cerca",new Vector3(side*7.1f,.35f+k*.46f,0),new Vector3(.1f,.13f,24),rail);
            }
            FieldLandscape.Boundary().Spawn(land);
            if(MaterialCache.BlobShadow!=null)
            {
                Prims.Quad(land,"Sombra",new Vector3(-5,-.031f,15.9f),13,8,MaterialCache.BlobShadow);
                Prims.Quad(land,"Sombra",new Vector3(-9.42f,-.031f,8.4f),6.2f,6,MaterialCache.BlobShadow);
            }
            FieldLandscape.Meadow().Spawn(land);
            FieldLandscape.Barn().Spawn(land,null,new Vector3(-4.3f,0,17.5f),1.18f,10);
            PropBuilder.FieldOrchard(land);
            for(int side=-1;side<=1;side+=2)
                for(int j=0;j<4;j++)
                    Prims.Ball(land,"Colina",new Vector3(side*(13+j*7),-2,29+j%2*8),
                        new Vector3(26,10+j%3*2,20),MaterialCache.Hex("#7F9346"));
            MeshCombiner.Bake(land,atlas);
            herd=new DairyCow[dairy?1:0];
            for(int i=0;i<herd.Length;i++)
                herd[i]=new DairyCow(field,new Vector3(9.45f+Prims.Hash(i,2,18)*2.62f,-.045f,-4+i*3.85f),35+i*151,.91f,i);
            for(int i=0;i<FieldRun.Lanes;i++)
            for(int j=0;j<FieldRun.Rows;j++)
            {
                var pos=new Vector3(i*3-4.5f,0,j*2-7);
                int seed=(i*3+j)%4;
                var cover=straw[i,j]=Prims.Empty(field,"Restolho",pos);
                FieldLandscape.Patch(false,seed).Spawn(cover.transform);
                var stripe=furrows[i,j]=Prims.Empty(field,"Sulco",pos);
                FieldLandscape.Patch(true,seed).Spawn(stripe.transform);
                stripe.SetActive(false);
            }
            tractor=Prims.Empty(field,"Trator",Vector3.zero).transform;
            var driver=CharacterModel.Create(tractor,appearance,gender,age);
            driver.PresentationClock=true;
            driver.SetDetail(GraphicsQuality.PropDetail==2?2:1);
            driver.faceCameraWhenIdle=false;
            driver.Seated=true;
            driver.transform.localPosition=new Vector3(0,.89f,-.68f);
            driver.Face(Vector3.forward);
            driver.SetPose(CharacterPose.Drive);
            var model=PropBuilder.TractorModel(true);
            var parts=model.Spawn(tractor);
            for(int i=0;i<parts.Length;i++)
                if(model.parts[i].group>0) wheels[model.parts[i].group-1]=parts[i].transform.parent;
            var metal=Surface("#BC5639",SurfaceKind.MetalPanel);
            Prims.Cube(tractor,"Engate",new Vector3(0,.44f,-1.92f),new Vector3(.15f,.16f,1.4f),metal);
            Prims.Cube(tractor,"Grade",new Vector3(0,.38f,-2.5f),new Vector3(2.94f,.15f,.26f),metal);
            for(int k=-1;k<=1;k+=2)
                Prims.Cube(tractor,"Tirante",new Vector3(k*.52f,.52f,-2.08f),new Vector3(.065f,.075f,1.25f),metal)
                    .transform.localRotation=Quaternion.Euler(-20,-k*42,0);
            if(MaterialCache.BlobShadow!=null)
                Prims.Quad(tractor,"Sombra",new Vector3(0,.086f,-.25f),3,4.6f,MaterialCache.BlobShadow);
            if(planting)
            {
                var enamel=Surface("#D0AC49",SurfaceKind.MetalPanel);
                var dark=Surface("#263A38",SurfaceKind.MetalPanel);
                for(int i=-1;i<=1;i++)
                {
                    float x=i*.93f;
                    Prims.RoundedCube(tractor,"Depósito de sementes",new Vector3(x,.76f,-2.55f),new Vector3(.76f,.6f,.65f),.08f,enamel);
                    Prims.RoundedCube(tractor,"Tampa",new Vector3(x,1.09f,-2.55f),new Vector3(.8f,.08f,.68f),.03f,dark);
                    Prims.Cylinder(tractor,"Condutor",new Vector3(x,.22f,-2.55f),.13f,.42f,dark,10);
                    Prims.Cylinder(tractor,"Disco",new Vector3(x,.16f,-2.91f),.43f,.075f,dark,12)
                        .transform.localRotation=Quaternion.Euler(0,0,90);
                }
            }
            else for(int i=-4;i<=4;i++)
                Prims.Cube(tractor,"Dente",new Vector3(i*.32f,.21f,-2.5f),new Vector3(.085f,.42f,.09f),metal);
        }

        public void Draw(FieldRun run,float time=0)
        {
            foreach(var cow in herd) cow.Animate(time,true);
            float heading=run.Steering*21;
            tractor.localRotation=Quaternion.Euler(0,heading,0);
            // Keep the hitch aligned with the active strip through a turn.
            tractor.localPosition=new Vector3(run.Lane*3-4.5f,.065f,run.Distance-8f)+tractor.localRotation*Vector3.forward*2.5f;
            for(int i=0;i<4;i++)
            {
                float radius=i%2==0?.78f:.44f;
                float steer=i%2==0?0:run.Steering*19;
                wheels[i].localRotation=Quaternion.Euler(run.Distance/radius*Mathf.Rad2Deg,steer,0);
            }
            if(drawn==run.Count) return;
            drawn=run.Count;
            for(int i=0;i<FieldRun.Lanes;i++)
            for(int j=0;j<FieldRun.Rows;j++)
            {
                bool done=run.Worked(i,j);
                furrows[i,j].SetActive(done);
                straw[i,j].SetActive(!done);
            }
        }
    }
}
