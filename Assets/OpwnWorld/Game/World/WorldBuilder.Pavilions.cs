using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    public static partial class WorldBuilder
    {
        static bool HasPavilion(string use,BuildingDef b) =>
            use!="" && use!="home" && use!="mall" && b.w>=5 && b.d>=5 &&
            (b.floors<=1 || use=="hospital" || use=="city_hall" || use=="college" || use=="parliament" || use=="private_school");

        // The ground floor remains the navigable shop. Set back the upper volumes
        // behind the parapet so the entire terrace follows the roof cutaway.
        static float Pavilion(Transform root,float w,float d,string use,string zone,Look look)
        {
            bool popular=zone=="pobre" || zone=="gangue" || zone=="industrial";
            bool premium=zone=="nobre" || zone=="colina" || zone=="palmar";
            bool coast=zone=="orla" || zone=="porto";
            bool civic=use=="city_hall" || use=="palace" || use=="courthouse" || use=="parliament";
            bool school=use=="school" || use=="private_school" || use=="college" || use=="daycare";
            bool health=use=="hospital" || use=="clinic" || use=="health_post";
            bool dining=use=="restaurant" || use=="bar" || use=="pizzeria" || use=="cafe" || use=="bakery";
            Color C(string h)=>MaterialCache.Hex(h);
            Color face=popular?C("#B76343"):coast?C("#F4E9CC"):premium?C("#E1D6C0"):look.wall;
            Color cornice=popular?C("#554E4A"):coast?C("#178583"):premium?C("#956637"):C("#364854");
            if(civic){face=C("#F4E5C8");cornice=C("#27605D");}
            if(school){face=C("#F4CA72");cornice=C("#245876");}
            if(health){face=C("#F0F4EF");cornice=C("#147D84");}
            Color glass=C("#335969"),wood=C("#A76942");
            void Box(float x,float y,float z,float dx,float dy,float dz,Color c) =>
                Prims.Cube(root,"Pavilhão",new Vector3(x,y,z),new Vector3(dx,dy,dz),c);
            void Wing(float x,float z,float dx,float dz,float h)
            {
                Box(x,.18f+h*.5f,z,dx,h,dz,face);
                Box(x,h+.21f,z,dx+.18f,.16f,dz+.18f,cornice);
                Box(x,h+.31f,z,dx,.05f,dz,C("#D6D3C8"));
                Box(x,.18f+h*.55f,z-dz*.5f,dx*.85f,h*.46f,.05f,glass);
                Box(x-dx*.5f,.18f+h*.55f,z,.05f,h*.46f,dz*.78f,glass);
                int n=Mathf.Max(2,(int)(dx/1.28f));
                for(int i=1;i<n;i++)
                    Box(x+dx*.85f*(i/(float)n-.5f),.18f+h*.55f,z-dz*.5f-.04f,.09f,h*.48f,.09f,face);
            }
            if(use=="prison")
            {
                for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                {
                    float x=i*(w*.5f-2),z=j*(d*.5f-2);
                    Box(x,1.65f,z,2.4f,3,2.4f,C("#A5A397"));
                    Box(x,3.42f,z,3.1f,1,3.1f,glass);
                    Box(x,4,z,3.5f,.21f,3.5f,cornice);
                }
                for(int i=-1;i<=1;i+=2) Wing(0,i*d*.24f,w*.54f,d*.25f,2.4f);
                return 4.2f;
            }
            if(use=="transport" || use=="garment" || use=="garage" || use=="hideout" ||
                use=="supermarket" || use=="car_dealer" || use=="venue" || use=="cinema")
            {
                // Parallel daylit ridges, with a glazed clerestory under each slope.
                int n=w>14?3:2;
                float pitch=(w-1.2f)/n;
                for(int i=0;i<n;i++)
                {
                    float x=pitch*(i-(n-1)*.5f);
                    Box(x,.63f,0,pitch-.22f,.9f,d*.82f,glass);
                    var roof=Prims.Cube(root,"Lanternim",new Vector3(x,1.13f,0),
                        new Vector3(pitch-.04f,.16f,d*.86f),i%2==0?cornice:C("#859BA1"));
                    roof.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan(.88f/pitch)*Mathf.Rad2Deg);
                }
                return 1.72f;
            }
            if(use=="hospital")
            {
                // Recessed medical wing and a raised landing pad on the opposite side.
                Wing(-w*.26f,0,w*.36f,d*.78f,3.2f);
                float x=w*.19f,r=Mathf.Min(w*.47f,d*.83f);
                Prims.Cylinder(root,"Base",new Vector3(x,.65f,0),r*.72f,1,glass,false,20);
                Prims.Cylinder(root,"Heliponto",new Vector3(x,1.18f,0),r,.2f,Color.white,false,28);
                Prims.Cylinder(root,"Pista",new Vector3(x,1.3f,0),r*.91f,.06f,cornice,false,28);
                for(int i=-1;i<=1;i+=2) Box(x+i*r*.16f,1.35f,0,r*.076f,.04f,r*.49f,Color.white);
                Box(x,1.35f,0,r*.27f,.04f,r*.074f,Color.white);
                Box(-w*.26f,1.88f,-d*.39f-.1f,1.9f,.6f,.14f,Color.white);
                Box(-w*.26f,1.88f,-d*.39f-.1f,.6f,1.9f,.14f,Color.white);
                return 3.6f;
            }
            if(use=="courthouse" || use=="parliament")
            {
                Wing(0,d*.16f,w*.78f,d*.48f,2.9f);
                for(int i=0;i<7;i++)
                    Prims.Cylinder(root,"Colunata",new Vector3((i-3)*w*.11f,1.6f,-d*.28f),.32f,2.86f,face);
                Box(0,3.1f,-d*.2f,w*.79f,.3f,d*.32f,cornice);
                return 3.35f;
            }
            float height=school||civic||health?2.95f:premium?2.45f:popular?1.48f:2.04f;
            bool courtyard=civic || school || health || (!dining && look.hash>.69f);
            Wing(0,d*.26f,w*.84f,d*.32f,height);
            if(!dining || look.hash>.52f) Wing(w*.30f,-d*.15f,w*.24f,d*.50f,height*.8f);
            if(courtyard) Wing(-w*.30f,-d*.15f,w*.24f,d*.50f,height*.91f);
            if(courtyard)
            {
                Box(0,.22f,-d*.15f,w*.34f,.08f,d*.47f,C("#D4C3A4"));
                for(int i=-1;i<=1;i+=2)
                {
                    Box(i*w*.125f,.43f,-d*.16f,.45f,.4f,d*.29f,wood);
                    Box(i*w*.125f,.77f,-d*.16f,.43f,.3f,d*.28f,C("#568354"));
                }
            }
            if(civic)
            {
                float r=Mathf.Min(w,d)*.32f;
                Prims.Cylinder(root,"Rotunda",new Vector3(0,3.54f,d*.21f),r,.78f,face,false,16);
                Prims.Ball(root,"Cúpula",new Vector3(0,3.9f,d*.21f),new Vector3(r,r*.71f,r),cornice);
                Prims.Cylinder(root,"Pináculo",new Vector3(0,4+r*.36f,d*.21f),.14f,1,C("#C79442"));
                return 4.55f+r*.36f;
            }
            if(health || school)
            {
                float x=-w*.30f,z=-d*.23f;
                Box(x,2.31f,z,2.06f,4.3f,2.08f,face);
                Box(x,4.52f,z,2.32f,.19f,2.36f,cornice);
                if(health)
                {
                    Box(x,3.46f,z-1.06f,1.38f,.44f,.1f,cornice);
                    Box(x,3.46f,z-1.06f,.44f,1.38f,.1f,cornice);
                }
                else
                {
                    Prims.Cylinder(root,"Relógio",new Vector3(x,3.48f,z-1.06f),1.34f,.09f,Color.white,false,16)
                        .transform.localRotation=Quaternion.Euler(90,0,0);
                    Box(x,3.7f,z-1.13f,.08f,.51f,.06f,cornice);
                    Box(x+.17f,3.48f,z-1.13f,.41f,.08f,.06f,cornice);
                }
                return 4.7f;
            }
            if(dining)
            {
                float span=w*.49f;
                for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    Box(-w*.12f+i*span*.46f,1.26f,-d*.17f+j*d*.16f,.11f,2.18f,.11f,wood);
                for(int i=0;i<7;i++)
                    Box(-w*.12f,2.38f,-d*.17f+(i-3)*d*.06f,span,.13f,.19f,wood);
                Prims.Cylinder(root,"Mesa",new Vector3(-w*.12f,.95f,-d*.17f),1.18f,.1f,wood);
                Prims.Cylinder(root,"Pé",new Vector3(-w*.12f,.55f,-d*.17f),.2f,.74f,wood);
            }
            Box(0,.38f,-d*.39f,w*.32f,.36f,.47f,face);
            Box(0,.65f,-d*.39f,w*.31f,.35f,.44f,C("#608348"));
            return Mathf.Max(height+.4f,dining?2.5f:1);
        }
    }
}
