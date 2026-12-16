using UnityEngine;

namespace OpwnWorld.Game
{
    internal sealed class PetScene
    {
        readonly Transform animal,tail;
        readonly Transform[] feet=new Transform[4];
        readonly bool walk,fish,bird,rabbit;

        public PetScene(Transform owner,string species,bool walking)
        {
            walk=walking;
            fish=species=="peixe";
            bird=species=="passaro";
            rabbit=species=="coelho";
            bool cat=species=="gato";
            animal=Prims.Empty(owner,"Pet",Vector3.zero).transform;
            string coat=cat?"#717481":rabbit?"#FFF6E5":bird?"#4FAC8B":fish?"#FFA84C":"#B37041";
            Transform Part(string name,float x,float y,float z,float w,float h,float l,string color) =>
                Prims.Ball(animal,name,new Vector3(x,y,z),new Vector3(w,h,l),MaterialCache.Hex(color)).transform;
            Part("Corpo",0,.29f,0,.29f,.29f,.5f,coat);
            Part("Cabeça",0,.41f,.23f,.29f,.28f,.25f,coat);
            Part("Focinho",0,.38f,.335f,.15f,.11f,.11f,bird?"#FEC440":"#F3DEC3");
            for(int d=-1;d<=1;d+=2)
            {
                Part("Olho",d*.078f,.45f,.33f,.031f,.035f,.03f,"#172334");
                if(!fish && !bird)
                    Part("Orelha",d*.104f,cat||rabbit?.56f:.415f,.2f,.085f,rabbit?.27f:.19f,.08f,coat)
                        .localRotation=Quaternion.Euler(0,0,-d*18);
                else Part("Asa",d*.14f,.29f,0,.068f,.175f,.32f,coat);
            }
            if(!fish && !bird)
            {
                Part("Nariz",0,.403f,.386f,.055f,.04f,.034f,"#2E2530");
                for(int i=0;i<4;i++) feet[i]=Part("Pata",i%2==0?-.086f:.086f,.135f,i<2?-.15f:.15f,.09f,.26f,.095f,coat);
            }
            tail=Part("Cauda",0,.36f,-.27f,.077f,.09f,rabbit?.1f:.32f,coat);
            animal.localScale=Vector3.one*(species=="cachorro"?1:cat?.76f:species=="hamster"?.25f:.53f);
            Tick(0);
        }

        public void Tick(float t)
        {
            float s=Mathf.Sin(9*t);
            tail.localRotation=Quaternion.Euler(32,42*s,0);
            for(int i=0;i<4;i++) if(feet[i]!=null)
                feet[i].localRotation=Quaternion.Euler((i==1||i==2?-1:1)*s*(walk?37:4),0,0);
            animal.localPosition=new Vector3(walk?.61f:.08f,(fish||bird?.64f:.005f)+Mathf.Abs(s)*(walk?.052f:.015f),walk?.19f:.78f);
            animal.localRotation=Quaternion.Euler(0,(walk?0:180)+Mathf.Sin(t*3)*11,0);
        }

        public void End() { animal.gameObject.SetActive(false); Object.Destroy(animal.gameObject); }
    }
}
