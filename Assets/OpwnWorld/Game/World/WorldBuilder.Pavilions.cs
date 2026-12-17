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
        static float Pavilion(Transform root,float w,float d,string use,string zone,Look look,int variant)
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
            Color glass=C("#70929F"),wood=C("#A76942");
            void Box(float x,float y,float z,float dx,float dy,float dz,Color c) =>
                Prims.Cube(root,"Pavilhão",new Vector3(x,y,z),new Vector3(dx,dy,dz),c);
            var masonry=MaterialCache.Get(face, popular && !school && !health ? SurfaceKind.Brick : SurfaceKind.Stucco);
            var glazing=MaterialCache.Get(glass,SurfaceKind.Glass);
            var cap=MaterialCache.Get(C("#ACA99F"),SurfaceKind.RoofGravel);
            var flashing=MaterialCache.Get(cornice,SurfaceKind.MetalPanel);
            var bronze=C("#50473F");
            void Panel(float x,float y,float z,float dx,float dy,float dz,Material mat) =>
                Prims.Cube(root,"Revestimento",new Vector3(x,y,z),new Vector3(dx,dy,dz),mat);
            Panel(0,.187f,0,w-.32f,.014f,d-.32f,MaterialCache.Get(C("#CABCA7"),SurfaceKind.PlazaTiles));
            void Wing(float x,float z,float dx,float dz,float h)
            {
                Panel(x,.18f+h*.5f,z,dx,h,dz,masonry);
                Panel(x,h+.21f,z,dx+.20f,.16f,dz+.20f,flashing);
                Panel(x,h+.31f,z,dx-.19f,.05f,dz-.19f,cap);
                // Dark reveals, stone sills and mullions on both street elevations.
                void Windows(bool side, int sign=-1)
                {
                    float span=(side?dz:dx)*.83f;
                    float mid=.18f+h*.54f;
                    void Strip(float u,float y,float depth,float width,float height,float thickness,Material mat)
                    {
                        if(side) Panel(x+sign*(dx*.5f+depth),y,z+u,thickness,height,width,mat);
                        else Panel(x+u,y,z+sign*(dz*.5f+depth),width,height,thickness,mat);
                    }
                    var frame=MaterialCache.Get(bronze);
                    Strip(0,mid,.022f,span+.12f,h*.54f,.06f,frame);
                    Strip(0,mid,.056f,span,h*.48f,.027f,glazing);
                    int panes=Mathf.Max(2,(int)(span/1.06f));
                    for(int i=1;i<panes;i++)
                        Strip(span*(i/(float)panes-.5f),mid,.085f,.052f,h*.50f,.065f,frame);
                    if(!GraphicsQuality.RoofRelief) return;
                    Strip(0,mid+h*.125f,.08f,span,.052f,.046f,frame);
                    Strip(0,mid-h*.275f,.074f,span+.25f,.09f,.18f,look.trimMat);
                    Strip(0,mid+h*.29f,.14f,span+.25f,.085f,.32f,flashing);
                }
                Windows(false);
                Windows(true);
                Windows(false,1);
                Windows(true,1);
                if(GraphicsQuality.RoofRelief)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        Box(x,h+.37f,z+side*(dz*.5f-.03f),dx,.15f,.085f,cornice);
                        Box(x+side*(dx*.5f-.03f),h+.37f,z,.085f,.15f,dz,cornice);
                    }
                }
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
                    Panel(x,.63f,0,pitch-.22f,.9f,d*.82f,glazing);
                    var roof=Prims.Cube(root,"Lanternim",new Vector3(x,1.13f,0),
                        new Vector3(pitch-.04f,.16f,d*.86f),MaterialCache.Get(i%2==0?cornice:C("#859BA1"),SurfaceKind.MetalPanel));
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
                float front=-d*.36f;
                var limestone=C("#F5EAD0");
                var brass=C("#C59949");
                for(int i=0;i<6;i++)
                {
                    float x=(i-2.5f)*w*.126f;
                    Prims.Cylinder(root,"Colunata",new Vector3(x,1.6f,-d*.28f),.41f,2.86f,limestone);
                    foreach(float y in new[]{.36f,2.83f})
                    {
                        Box(x,y,-d*.28f,.63f,.22f,.63f,limestone);
                        Prims.Cylinder(root,"Anel",new Vector3(x,y+(y>1?-.14f:.14f),-d*.28f),.52f,.09f,brass);
                    }
                }
                Box(0,3.1f,-d*.2f,w*.79f,.3f,d*.32f,cornice);
                Box(0,3.25f,-d*.2f,w*.82f,.12f,d*.34f,limestone);
                Prims.GableRoof(root,"Frontão",new Vector3(0,3.31f,-d*.2f),w*.8f,d*.34f,1.66f,false,limestone);
                Prims.GableRoof(root,"Tímpano",new Vector3(0,3.32f,front-d*.012f),w*.68f,.06f,1.37f,false,cornice);
                float z=front-d*.012f-.06f;
                Box(0,3.89f,z,.07f,.91f,.08f,brass);
                Box(0,4.14f,z,1.63f,.07f,.08f,brass);
                for(int i=-1;i<=1;i+=2)
                {
                    Box(.68f*i,3.91f,z,.04f,.43f,.05f,brass);
                    Prims.Ball(root,"Prato",new Vector3(.68f*i,3.68f,z),new Vector3(.55f,.16f,.13f),brass);
                }
                return 4.98f;
            }
            float height=school||civic||health?2.95f:premium?2.45f:popular?1.48f:2.04f;
            if(!civic && !school && !health)
            {
                if(variant==2)
                {
                    Wing(0,d*.12f,w*.59f,d*.54f,height*1.18f);
                    for(int i=-1;i<=1;i+=2)
                    {
                        Box(i*w*.32f,.68f,-d*.318f,.09f,.97f,.09f,wood);
                        Box(i*w*.32f,.68f,-d*.185f,.09f,.97f,.09f,wood);
                    }
                    for(int i=-5;i<=5;i++)
                        Box(i*w*.067f,1.22f,-d*.25f,.107f,.11f,d*.23f,wood);
                    for(int i=-1;i<=1;i+=2) Box(0,1.14f,d*(-.25f+i*.066f),w*.72f,.135f,.098f,wood);
                    return height*1.18f+.46f;
                }
                if(variant==3)
                {
                    Wing(-w*.25f,0,w*.31f,d*.79f,height);
                    Wing(w*.17f,d*.19f,w*.43f,d*.32f,height*.72f);
                    for(int i=-1;i<=1;i+=2)
                    {
                        float x=w*(.16f+i*.108f);
                        Panel(x,.51f,-d*.19f,w*.19f,.62f,d*.32f,glazing);
                        Panel(x,.89f,-d*.19f,w*.206f,.14f,d*.34f,flashing);
                    }
                    return height+.46f;
                }
                if(variant==4)
                {
                    Wing(0,d*.235f,w*.79f,d*.348f,height*.8f);
                    for(int i=-1;i<=1;i+=2)
                    {
                        float x=i*w*.185f;
                        Box(x,.55f,-d*.18f,w*.24f,.63f,.12f,bronze);
                        var panel=Prims.Cube(root,"Painel solar",new Vector3(x,.86f,-d*.18f),new Vector3(w*.338f,.073f,d*.318f),MaterialCache.Get(C("#284866"),SurfaceKind.Glass));
                        panel.transform.localRotation=Quaternion.Euler(-12,0,0);
                        for(int j=-2;j<=2;j++)
                            Prims.Cube(root,"Perfil",new Vector3(x+j*w*.079f,.905f,-d*.18f),new Vector3(.032f,.028f,d*.32f),look.trimMat).transform.localRotation=panel.transform.localRotation;
                    }
                    return height*.8f+.46f;
                }
                if(variant==5)
                {
                    float rise=.154f*w;
                    Wing(0,0,w*.68f,d*.72f,height*.71f);
                    float baseY=height*.71f+.46f;
                    for(int i=-1;i<=1;i+=2)
                    {
                        Prims.Cube(root,"Água do telhado",new Vector3(i*w*.186f,baseY+rise*.5f,0),
                            new Vector3(w*.407f,.15f,d*.793f),MaterialCache.Get(look.roofSurface,SurfaceKind.MetalPanel))
                            .transform.localRotation=Quaternion.Euler(0,0,-i*22.5f);
                        for(int j=0;j<5;j++)
                            Panel(0,baseY+rise*(j+.5f)/5,i*d*.348f,w*.693f*(1-j*.2f),rise/5,.09f,masonry);
                    }
                    Box(0,baseY+rise,0,.19f,.17f,d*.801f,cornice);
                    return baseY+rise+.11f;
                }
            }
            bool courtyard=civic || school || health || (!dining && variant==1);
            Wing(0,d*.26f,w*.84f,d*.32f,height);
            if(!dining || look.hash>.52f) Wing(w*.30f,-d*.15f,w*.24f,d*.50f,height*.8f);
            if(courtyard) Wing(-w*.30f,-d*.15f,w*.24f,d*.50f,height*.91f);
            if(courtyard)
            {
                Box(0,.22f,-d*.15f,w*.34f,.08f,d*.47f,C("#D4C3A4"));
                for(int i=-1;i<=1;i+=2)
                {
                    Box(i*w*.125f,.43f,-d*.16f,.45f,.4f,d*.29f,wood);
                    for(int k=-2;k<=2;k++)
                        Prims.MeshObject(root,"Jardineira",Prims.BeadMesh,
                            MaterialCache.Get(C(k%2==0?"#54743A":"#66844A"),SurfaceKind.Canopy),
                            new Vector3(i*w*.125f,.8f,d*(-.16f+k*.054f)),Quaternion.identity,new Vector3(.54f,.52f,d*.08f));
                }
            }
            if(civic)
            {
                float r=Mathf.Min(w,d)*.32f;
                Color brass=C("#B49253");
                Prims.Cylinder(root,"Cornija",new Vector3(0,3.89f,d*.21f),r+.14f,.125f,brass,false,24);
                Prims.Cylinder(root,"Base",new Vector3(0,3.26f,d*.21f),r+.19f,.15f,cornice,false,24);
                for(int i=0;i<12;i++)
                {
                    float a=i*Mathf.PI/6;
                    var pos=new Vector3(Mathf.Sin(a)*r*.49f,3.565f,d*.21f+Mathf.Cos(a)*r*.49f);
                    Prims.Cube(root,"Clerestório",pos,new Vector3(r*.132f,.4f,.14f),glazing)
                        .transform.localRotation=Quaternion.Euler(0,i*30,0);
                }
                Prims.Cylinder(root,"Rotunda",new Vector3(0,3.54f,d*.21f),r,.78f,face,false,16);
                Prims.Ball(root,"Cúpula",new Vector3(0,3.9f,d*.21f),new Vector3(r,r*.71f,r),cornice);
                Prims.Cylinder(root,"Pináculo",new Vector3(0,4+r*.36f,d*.21f),.14f,1,C("#C79442"));
                return 4.55f+r*.36f;
            }
            if(health || school)
            {
                float x=-w*.30f,z=-d*.23f;
                Panel(x,2.68f,z,2.06f,5.04f,2.08f,masonry);
                Box(x,3.39f,z,2.17f,.13f,2.17f,cornice);
                Box(x,5.26f,z,2.32f,.19f,2.36f,cornice);
                if(health)
                {
                    Box(x,4.2f,z-1.06f,1.38f,.44f,.1f,cornice);
                    Box(x,4.2f,z-1.06f,.44f,1.38f,.1f,cornice);
                }
                else
                {
                    Prims.GableRoof(root,"Campanário",new Vector3(x,5.35f,z),2.44f,2.42f,1.18f,false,C("#B34D32"));
                    var screens=new[]{C("#A44231"),C("#F4AB3F"),C("#1A7C83")};
                    for(int i=0;i<9;i++)
                    {
                        float u=w*(.19f+.029f*i);
                        Box(u,1.65f,-d*.41f,.095f,2.6f,.31f,screens[i%3]);
                    }
                    Prims.Cylinder(root,"Relógio",new Vector3(x,4.22f,z-1.06f),1.34f,.09f,Color.white,false,16)
                        .transform.localRotation=Quaternion.Euler(90,0,0);
                    for(int k=0;k<12;k++)
                    {
                        float a=k*Mathf.PI/6;
                        Prims.Cube(root,"Horas",new Vector3(x+.56f*Mathf.Sin(a),4.22f+.56f*Mathf.Cos(a),z-1.12f),
                            new Vector3(.043f,.125f,.044f),cornice).transform.localRotation=Quaternion.Euler(0,0,-30*k);
                    }
                    Box(x,4.44f,z-1.13f,.08f,.51f,.06f,cornice);
                    Box(x+.17f,4.22f,z-1.13f,.41f,.08f,.06f,cornice);
                }
                return health?5.42f:6.54f;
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
            return Mathf.Max(height+.45f,dining?2.5f:1);
        }
    }
}
