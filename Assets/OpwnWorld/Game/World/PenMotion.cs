using UnityEngine;

namespace OpwnWorld.Game
{
    // Both animals share the same travelled distance, half a circuit apart.
    // The short pauses do not depend on frame rate or on the simulation RNG.
    public sealed class PenMotion : MonoBehaviour
    {
        readonly OutdoorModel[] models=new OutdoorModel[2];
        readonly Transform[] bodies=new Transform[2];
        readonly Transform[,] pivots=new Transform[2,7];
        float clock, distance, size, centerX;

        public void Build(int feeds,ColorAtlas atlas,float x=4.8f)
        {
            centerX=x;
            size=.64f+.095f*feeds;
            for(int i=0;i<2;i++)
            {
                var model=models[i]=FarmModels.Pig(i==0);
                var root=Prims.Empty(transform,"Porco",Vector3.zero).transform;
                bodies[i]=root;
                root.localScale=Vector3.one*size;
                var renderers=model.Spawn(root);
                for(int part=0;part<model.parts.Length;part++)
                {
                    int group=model.parts[part].group;
                    if(group!=0) pivots[i,group-1]=renderers[part].transform.parent;
                }
                if(MaterialCache.BlobShadow!=null)
                    Prims.Quad(root.Find("Static"),"Sombra",new Vector3(0,.008f,0),1.35f,2.25f,MaterialCache.BlobShadow);
                MeshCombiner.Bake(root.Find("Static"),atlas);
                for(int j=0;j<7;j++) MeshCombiner.Bake(pivots[i,j],atlas);
                var jaw=pivots[i,6];
                jaw.gameObject.name="Mandible";
                jaw.SetParent(pivots[i,5],false);
                jaw.localPosition=model.pivots[7]-model.pivots[6];
            }
            Step(0);
        }

        void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            clock+=dt;
            float t=Mathf.Repeat(clock+1.5f,8);
            float moving=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(t,5-t)*2));
            distance+=dt*.58f*moving;
            for(int i=0;i<2;i++)
            {
                float a=distance/.91f+i*Mathf.PI;
                var root=bodies[i];
                root.localPosition=new Vector3(centerX+.91f*Mathf.Cos(a),.052f,.26f+.91f*Mathf.Sin(a));
                root.localRotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,0);
                float step=distance*2*Mathf.PI/(.57f*size)+i*1.3f;
                for(int j=0;j<4;j++)
                {
                    // Hind and fore feet on one side touch down a quarter cycle apart.
                    float phase=step+(j>=2?Mathf.PI:0)+(j%2)*Mathf.PI*.5f;
                    float swing=Mathf.Sin(phase)*moving;
                    pivots[i,j].localRotation=Quaternion.Euler(18*swing,0,0);
                    var rest=models[i].pivots[j+1];
                    pivots[i,j].localPosition=rest+Vector3.up*(Mathf.Max(0,Mathf.Cos(phase))*.046f*moving-.021f*swing*swing);
                }
                float pause=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(t-4.4f,8-t)*1.5f));
                float chew=Mathf.Sin(clock*7+i);
                // The two sculpted heads already have 40 and 8 degrees of pitch.
                // Limit the combined pitch so the nose clears the bedding.
                float dip=i==0?5:37;
                float feeding=pause*(.5f+.5f*chew);
                pivots[i,6].localRotation=Quaternion.Euler(11*feeding,1.8f*feeding,0);
                pivots[i,4].localRotation=Quaternion.Euler(0,(22-16*pause)*Mathf.Sin(clock*8+i),0);
                pivots[i,5].localRotation=Quaternion.Euler(
                    pause*(dip+2*chew)+moving*3*Mathf.Sin(step*2),
                    7*Mathf.Sin(clock*1.7f+i),2*chew*pause);
            }
        }
    }
}
