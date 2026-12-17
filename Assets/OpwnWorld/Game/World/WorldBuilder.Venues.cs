using UnityEngine;

namespace OpwnWorld.Game
{
    public static partial class WorldBuilder
    {
        static void MallPortal(Transform door,float width,float height)
        {
            void Part(float x,float y,float z,float w,float h,float d,string color) =>
                Prims.Cube(door,"Galeria",new Vector3(x,y,z),new Vector3(w,h,d),MaterialCache.Hex(color));
            const string stone="#F0E3CB", copper="#B87848", dark="#183649";
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<7;i++)
                    Part(s*(width*.5f+.5f+i*.26f),height*.5f,-.44f,.115f,height,.76f,copper);
                Part(s*7.95f,3.18f,-.57f,8.3f,.3f,1.08f,stone);
                for(int i=0;i<4;i++)
                    Part(s*(4.25f+i*2.48f),1.58f,-.48f,.16f,3.16f,.3f,dark);
            }
            Part(0,3.14f,-1,7.7f,.22f,2.1f,stone);
            Part(0,3.26f,-2,7.7f,.18f,.18f,copper);
            Part(0,4.6f,-.97f,9.5f,1.32f,.42f,dark);
            Prims.Text(door,"Letreiro","GOLDEN HILLS",new Vector3(0,4.6f,-1.205f),Quaternion.identity,.78f,Color.white);
        }

        static float MallGallery(Transform roof,float w,float d)
        {
            // A barrel skylight over the central aisle, setback shop wings and planted terraces.
            const string stone="#E6DAC4", dark="#24404F", bronze="#BC854A";
            Transform Part(float x,float y,float z,float dx,float dy,float dz,string color) =>
                Prims.Cube(roof,"Átrio",new Vector3(x,y,z),new Vector3(dx,dy,dz),MaterialCache.Get(MaterialCache.Hex(color),
                    color==stone ? SurfaceKind.Stone : color==bronze ? SurfaceKind.MetalPanel : SurfaceKind.Glass)).transform;
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*w*.275f,h=side<0?2.2f:3.35f;
                Part(x,.18f+h*.5f,.8f,w*.305f,h,d*.72f,stone);
                Part(x,h*.54f,.74f-d*.36f,w*.298f,h*.63f,.16f,dark);
                float rear=.8f+d*.36f, outer=x+side*w*.1525f;
                Part(x,h*.57f,rear+.03f,w*.267f,h*.56f,.11f,dark);
                Part(outer+side*.03f,h*.57f,.8f,.11f,h*.56f,d*.66f,dark);
                for(int i=-3;i<=3;i++)
                {
                    Part(x+i*w*.041f,h*.57f,rear+.16f,.10f,h*.75f,.36f,bronze);
                    Part(outer+side*.16f,h*.57f,.8f+i*d*.098f,.36f,h*.75f,.115f,bronze);
                }
                Part(x,h*.91f,rear+.16f,w*.29f,.105f,.58f,stone);
                Part(outer+side*.16f,h*.91f,.8f,.58f,.105f,d*.69f,stone);
                Part(x,h+.23f,.8f,w*.32f,.22f,d*.75f,bronze);
                Part(x,h+.38f,.8f,w*.30f,.10f,d*.71f,stone);
                for(int i=0;i<3;i++)
                for(int j=0;j<3;j++)
                {
                    float px=x+(i-1)*1.77f, pz=.8f+(j-1)*2.38f;
                    Part(px,h+.51f,pz,1.72f,.14f,2.25f,dark);
                    for(int cell=-1;cell<=1;cell++)
                        Part(px+cell*.54f,h+.59f,pz,.5f,.03f,2.09f,"#466686");
                }
                for(int i=-3;i<=3;i++)
                    Part(x+i*1.04f,h*.57f,.56f-d*.36f,.14f,h*.94f,.48f,stone);
                Part(x,.45f,-d*.39f,w*.31f,.55f,1.05f,stone);
                for(int i=-3;i<=3;i++)
                    Prims.Ball(roof,"Jardim",new Vector3(x+i*1.04f,.9f,-d*.39f),
                        new Vector3(1.3f,.76f,1.06f),MaterialCache.Hex(i%2==0?"#537B47":"#729E56"));
            }
            Part(0,.8f,0,6.4f,1.3f,d*.95f,dark);
            for(int k=-5;k<=5;k++)
            {
                float a=k*.232f;
                float x=3.26f*Mathf.Sin(a),y=.5f+3.26f*Mathf.Cos(a);
                var q=Quaternion.Euler(0,0,-a*Mathf.Rad2Deg);
                Part(x,y,0,.77f,.12f,d*.94f,k%2==0?"#71B6C8":"#609EBB").localRotation=q;
                for(int j=-4;j<=4;j++)
                    Part(x,y+.05f,j*d*.116f,.79f,.19f,.095f,stone).localRotation=q;
                Part(x,y,-d*.47f,.78f,.14f,.16f,bronze).localRotation=q;
                Part(x,(y+.5f)*.5f,-d*.465f,.78f,y-.5f,.09f,"#5189A2");
            }
            return 3.94f;
        }

        static void CivicEntrance(Transform door,float width)
        {
            const string stone="#F5E6CC", bronze="#CC9440", navy="#164154";
            void Block(float x,float y,float z,float w,float h,float d,string color) =>
                Prims.Cube(door,"Pórtico",new Vector3(x,y,z),new Vector3(w,h,d),MaterialCache.Hex(color));
            float span=width+3.6f;
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*(span*.5f-.4f);
                Block(x,1.4f,-.42f,.36f,2.8f,.43f,stone);
                Block(x,.28f,-.42f,.52f,.56f,.55f,navy);
                Block(x,2.64f,-.42f,.54f,.14f,.55f,bronze);
            }
            Block(0,2.98f,-.64f,span,.55f,1.27f,navy);
            Block(0,3.28f,-.64f,span+.12f,.09f,1.36f,bronze);
            Prims.Text(door,"Paço","PREFEITURA",new Vector3(0,2.98f,-1.29f),Quaternion.identity,.32f,Color.white);
        }

        // Compact city representation. The playable match uses its own pitch dimensions.
        static void BuildStands(WorldView view,Transform parent,Rect bounds,int style,string id,bool north)
        {
            float hx=bounds.width*.5f,hz=bounds.height*.5f;
            var root=Prims.Empty(parent,"Estádio",new Vector3(bounds.x+hx,0,bounds.y+hz)).transform;
            const string frame="#223649",concrete="#A7B4BA",white="#FFF6DB",gold="#F4B547";
            string team=style==0?"#BA3942":style==1?"#14787B":style==2?"#E76A30":style==3?"#794267":"#3165A4";
            void Box(float x,float y,float z,float w,float h,float d,string color) =>
                Prims.Cube(root,"Arena",new Vector3(x,y,z),new Vector3(w,h,d),MaterialCache.Hex(color));

            float l=hx-5.5f,r=hz-5;
            bool basket=style==1;
            for(int i=0;i<12;i++)
                Box((i-5.5f)*l/6,.09f,0,l/6,.04f,r*2,
                    basket?(i%2==0?"#D69A62":"#E1B27E"):(i%2==0?"#358756":"#429661"));
            Box(0,.12f,0,.08f,.02f,2*r,white);
            for(int i=0;i<28;i++)
            {
                float angle=i*Mathf.PI/14;
                Prims.Cube(root,"Círculo",new Vector3(2*Mathf.Cos(angle),.12f,2*Mathf.Sin(angle)),
                    new Vector3(.09f,.02f,.46f),MaterialCache.Hex(white)).transform.localRotation=Quaternion.Euler(0,-i*360f/28,0);
            }
            for(int s=-1;s<=1;s+=2)
            {
                Box(0,.12f,s*r,l*2,.02f,.09f,white);
                Box(s*l,.12f,0,.09f,.02f,r*2,white);
                Box(s*(l-3),.12f,0,.09f,.02f,6,white);
                for(int k=-1;k<=1;k+=2) Box(s*(l-1.5f),.12f,3*k,3,.02f,.09f,white);
                if(basket)
                {
                    Box(s*(l+.63f),1.65f,0,.15f,3.3f,.15f,frame);
                    Box(s*(l+.28f),3.35f,0,.68f,.14f,.14f,frame);
                    Box(s*l,3.35f,0,.1f,1,1.8f,white);
                    Box(s*(l-.26f),3.05f,0,.5f,.06f,.5f,team);
                }
                else
                {
                    Box(s*l,2,0,.1f,.1f,4,white);
                    for(int k=-1;k<=1;k+=2) Box(s*l,1,k*2,.1f,2,.1f,white);
                    if(DetailedProps)
                    {
                        for(int k=-5;k<=5;k++) Box(s*(l+.77f),1,k*.39f,.026f,2,.026f,white);
                        for(int j=1;j<=5;j++) Box(s*(l+.77f),j*.35f,0,.026f,.026f,4,white);
                    }
                }
            }

            // The four openings correspond to the corridors in WorldMap.Load.
            for(int side=0;side<4;side++)
            {
                bool end=side%2==1;
                float half=end?hz-4:hx, edge=end?hx:hz;
                var bank=Prims.Empty(root,"Arquibancada",Vector3.zero).transform;
                bank.localRotation=Quaternion.Euler(0,side*90,0);
                void Part(float x,float y,float z,float w,float h,float d,string color) =>
                    Prims.Cube(bank,"Setor",new Vector3(x,y,z),new Vector3(w,h,d),MaterialCache.Hex(color));
                for(int s=-1;s<=1;s+=2)
                {
                    float len=half-2,c=s*(half+2)*.5f;
                    for(int row=0;row<5;row++)
                    {
                        float height=.57f+row*.6f,z=edge-3.6f+row*.8f;
                        Part(c,height*.5f,z,len,height,.8f,concrete);
                        int blocks=DetailedProps?Mathf.CeilToInt(len/3.5f):1;
                        for(int j=0;j<blocks;j++)
                            Part(c-len*.5f+(j+.5f)*len/blocks,height+.19f,z+.12f,
                                len/blocks-.32f,.38f,.48f,(row+j+side)%5==0?white:team);
                    }
                    Part(c,1.97f,edge-.12f,len,3.88f,.22f,frame);
                    Part(c,3.62f,edge-.15f,len,.36f,.33f,team);
                    for(int i=0;i<=3;i++)
                        Part(c+len*(i-1.5f)*.31f,2.86f,edge-.17f,.18f,5.6f,.35f,concrete);
                    if(!end || style==4)
                    {
                        Part(c,5.62f,edge-1.65f,len,.23f,3.4f,white);
                        Part(c,5.51f,edge-3.3f,len,.26f,.18f,team);
                    }
                }
                Part(0,3.66f,edge-.56f,4.1f,.76f,1.1f,team);
                if(side==2)
                    Prims.Text(bank,"Portão","ARENA",new Vector3(0,3.65f,edge+.012f),Quaternion.Euler(0,180,0),.45f,Color.white);
            }
            for(int x=-1;x<=1;x+=2)
            for(int z=-1;z<=1;z+=2)
            {
                float a=x*(hx-1),b=z*(hz-1);
                Box(a,4.42f,b,.19f,8.8f,.19f,frame);
                Box(a,8.78f,b,2,1,.24f,frame);
                for(int i=-1;i<=1;i++) Box(a+i*.6f,8.78f,b,.5f,.75f,.29f,white);
            }
            Box(0,5,hz-.65f,5.4f,2,.4f,frame);
            for(int i=-1;i<=1;i+=2) Box(i*1.3f,5,hz-.88f,1.5f,1.15f,.1f,i<0?team:gold);
            int front=north?1:-1;
            var gate=Prims.Empty(root,"Bilheteria",new Vector3(-3.5f,1.36f,front*(hz-.7f)));
            Box(-3.5f,1.4f,front*(hz-.43f),2.45f,2.8f,.89f,white);
            Box(-3.5f,1.6f,front*hz,2,.96f,.13f,frame);
            Box(-3.5f,2.67f,front*hz,2.66f,.38f,.7f,gold);
            gate.AddComponent<BoxCollider>().size=new Vector3(2.6f,2.9f,1.65f);
            var venue=gate.AddComponent<Interactable>();
            venue.kind=InteractableKind.Place;
            venue.placeId=id;
            venue.focusPoint=new Vector3(bounds.x+hx-.5f,0,bounds.y+(north?bounds.height-1.5f:1.5f));
            view.interactables.Add(venue);
            view.placeInteractables.Add(venue);
        }
    }
}
