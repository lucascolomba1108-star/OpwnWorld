using UnityEngine;

namespace OpwnWorld.Game
{
    public static partial class WorldBuilder
    {
        // All dimensions are relative to the slab. Keep the parapet and rain channels clear.
        static float HomeTerrace(Transform roof, float w, float d, Look look, int lot, bool popular)
        {
            var deck = Prims.Empty(roof, "Terrace", Vector3.up * .19f).transform;
            int seed = look.variant + lot;
            deck.localRotation = Quaternion.Euler(0, (seed / 3) % 2 * 180, 0);
            bool detail = GraphicsQuality.PropDetail < 2;
            var wood = MaterialCache.Get(MaterialCache.Hex("#AA724B"), SurfaceKind.Planks);
            var iron = MaterialCache.Get(MetalDark);
            var masonry = MaterialCache.Get(MaterialCache.Hex("#BA684A"), SurfaceKind.Brick);
            var cream = MaterialCache.Hex("#EFE0C6");
            float x = w * .22f, z = d * .21f;
            if (popular)
            {
                var p = new Vector3(-x, 0, z);
                float h = seed % 3 == 0 ? .45f : 1.93f;
                Prims.Cube(deck, "TankBase", p + Vector3.up * (h/2), new Vector3(2, h, 1.8f), masonry);
                if (h > 1)
                    Prims.Cube(deck, "AccessDoor", p + new Vector3(0,.9f,-.92f), new Vector3(.85f,1.8f,.06f), wood);
                p += Vector3.up * h;
                Prims.Cube(deck, "Lintel", p, new Vector3(2.15f,.12f,1.95f), Metal);
                Prims.Cylinder(deck, "Cistern", p + Vector3.up * .55f, 1.35f, 1, TankBlue, false, 16);
                Prims.Cone(deck, "Lid", p + Vector3.up * 1.05f, 1.5f,.22f,TankBlue,16);
                if (detail)
                {
                    for (int i=0;i<3;i++)
                        Prims.Cylinder(deck,"Hoop",p + Vector3.up * (.16f+i*.44f),1.42f,.06f,MaterialCache.Shade(TankBlue,.75f),false,16);
                    Prims.Cylinder(deck,"Riser",p + new Vector3(1.12f,.45f-h/2,0),.09f,h+.9f,Metal,false,8);
                    Prims.Cube(deck,"Inlet",p + new Vector3(.91f,.9f,0),new Vector3(.51f,.09f,.09f),Metal);
                }
                float len = Mathf.Min(4.8f, w*.55f);
                for (int s=-1;s<=1;s+=2)
                    Prims.Cylinder(deck,"LinePost", new Vector3(s*len/2,.9f,-z),.075f,1.8f,MetalDark,false,8);
                Prims.Cube(deck,"Line",new Vector3(0,1.7f,-z),new Vector3(len,.028f,.028f),iron);
                for (int i=0;i<5;i++)
                {
                    int n = (seed+i)%5;
                    float drop = .57f + .12f*n;
                    var cloth = new Vector3((i-2)*len*.18f,1.7f-drop/2,-z);
                    var dye = n == 1 ? Terracotta : n == 2 ? MetalDark : n == 4 ? TankBlue : cream;
                    Prims.Cube(deck,"Laundry",cloth,new Vector3(.54f,drop,.055f),dye);
                    if(detail) Prims.Cube(deck,"Hem",cloth-Vector3.up*(drop*.5f-.09f),new Vector3(.54f,.055f,.064f),MaterialCache.Shade(dye,.68f));
                }
            }
            else
            {
                Prims.Cube(deck,"SunDeck",Vector3.up*.055f,new Vector3(w-1.3f,.11f,d-1.3f),wood);
                float length = w*.39f;
                var p = new Vector3(-x,0,0);
                if (seed%2 == 0)
                {
                    Prims.Cube(deck,"PoolRim",p+Vector3.up*.28f,new Vector3(length,.38f,d*.59f),cream);
                    Prims.Cube(deck,"Water",p+Vector3.up*.47f,new Vector3(length-.32f,.025f,d*.59f-.32f),
                        MaterialCache.Get(MaterialCache.Hex("#339DA1"), SurfaceKind.Glass));
                }
                else
                {
                    for(int i=-1;i<=1;i++)
                    {
                        var seat = p + new Vector3(i*length*.31f,.24f,0);
                        Prims.RoundedCube(deck,"Lounger",seat,new Vector3(.78f,.28f,2),.08f,cream);
                        Prims.RoundedCube(deck,"Headrest",seat+new Vector3(0,.2f,.7f),new Vector3(.67f,.16f,.39f),.06f,look.trim);
                    }
                }
            }

            // Shaded outdoor seating, with open slats or a sheet-metal canopy.
            float width = Mathf.Min(w*.4f,5f), depth = Mathf.Min(d*.39f,3.6f);
            var centre = new Vector3(x,0,z);
            for(int s=-1;s<=1;s+=2)
            {
                for(int t=-1;t<=1;t+=2)
                    Prims.Cube(deck,"Post",centre+new Vector3(s*(width/2-.15f),1.15f,t*(depth/2-.15f)),new Vector3(.12f,2.3f,.12f),iron);
                Prims.Cube(deck,"Beam",centre+new Vector3(0,2.25f,s*(depth/2-.15f)),new Vector3(width,.16f,.13f),iron);
            }
            if(popular || !detail)
                Prims.Cube(deck,"Awning",centre+Vector3.up*2.38f,new Vector3(width,.12f,depth),
                    popular ? MaterialCache.Get(seed%3==1 ? Terracotta : Metal,SurfaceKind.MetalPanel) : wood);
            else
                for(int i=0;i<13;i++)
                    Prims.Cube(deck,"Slat",centre+new Vector3(width*(i-6)/13,2.38f,0),new Vector3(width/20,.12f,depth),wood);
            Prims.Cube(deck,"Bench",centre+Vector3.up*.32f,new Vector3(width*.69f,.43f,.81f),wood);
            Prims.RoundedCube(deck,"Seat",centre+Vector3.up*.61f,new Vector3(width*.69f,.17f,.8f),.06f,cream);
            if(detail)
                for(int i=-1;i<=1;i++)
                {
                    var pot = new Vector3(w*.5f-.96f,.3f,-z+i*.72f);
                    Prims.Cylinder(deck,"Pot",pot,.5f,.49f,Terracotta,false,8);
                    Prims.Ball(deck,"Foliage",pot+Vector3.up*.44f,new Vector3(.72f,i==0?1.2f:.8f,.72f),MaterialCache.Hex("#497646"));
                }
            return popular && seed%3!=0 ? 3.4f : 2.7f;
        }

        // Work on the street slope in ridge space, keeping the flue on the opposite side.
        static void RoofWindows(Transform g, Look look, float length, float run, float rise, float angle, bool reverse, bool snow, bool metal, int lot)
        {
            var front = Prims.Empty(g,"RoofFront",Vector3.zero).transform;
            if(reverse) front.localRotation = Quaternion.Euler(0,180,0);
            int seed = look.variant + lot;
            if (!snow && seed % 5 == 0) return;
            int count = length > 9 && seed%2 == 0 ? 2 : 1;
            var frame = MaterialCache.Get(MaterialCache.Hex("#423A35"));
            var glass = MaterialCache.Get(MaterialCache.Hex("#41617A"),SurfaceKind.Glass);
            bool dormer = snow || (!metal && seed%3 == 0) || look.klass=="townhouse";
            for(int i=0;i<count;i++)
            {
                float x = (count==1 ? (seed%3-1)*.17f : i==0 ? -.23f : .23f)*length;
                if(dormer)
                {
                    float depth = run*.74f;
                    var bay = Prims.Empty(front,"Dormer",new Vector3(x,rise*.26f,-run*.74f)).transform;
                    float h = snow ? Mathf.Min(1.9f,rise*.74f) : 1.44f;
                    Prims.Cube(bay,"Cheeks",new Vector3(0,h/2,depth/2),new Vector3(1.92f,h,depth),look.wallMat);
                    Prims.GableRoof(bay,"Pediment",new Vector3(0,h,depth/2),1.92f,depth,.64f,false,look.trimMat);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var rot = Quaternion.Euler(0,0,-s*33.69f);
                        var p = new Vector3(.56f*s,h+.32f,depth/2);
                        Prims.MeshObject(bay,"Bargeboard",Prims.CubeMesh,frame,p,rot,new Vector3(1.4f,.14f,depth+.48f));
                        Prims.MeshObject(bay,"Cap",Prims.CubeMesh,snow ? MaterialCache.Get(Snow) : look.trimMat,
                            p+Vector3.up*.16f,rot,new Vector3(1.42f,.15f,depth+.5f));
                    }
                    float y=h-.54f;
                    Prims.Cube(bay,"Casing",new Vector3(0,y,-.045f),new Vector3(1.46f,1.04f,.11f),frame);
                    Prims.Cube(bay,"Pane",new Vector3(0,y,-.11f),new Vector3(1.24f,.84f,.04f),look.glassMat);
                    Prims.Cube(bay,"Mullion",new Vector3(0,y,-.14f),new Vector3(.08f,.9f,.06f),frame);
                    Prims.Cube(bay,"Sill",new Vector3(0,y-.5f,-.12f),new Vector3(1.62f,.1f,.31f),look.trimMat);
                }
                else
                {
                    var pane = Prims.Empty(front,"Collector",new Vector3(x,rise*.51f,-run*.49f)).transform;
                    pane.localRotation = Quaternion.Euler(-angle,0,0);
                    float width = metal ? 3.2f : 2.12f;
                    if (seed%4 == 1) width *= .62f;
                    Prims.Cube(pane,"Flashing",Vector3.up*.18f,new Vector3(width,.16f,1.83f),frame);
                    Prims.Cube(pane,"Glazing",Vector3.up*.27f,new Vector3(width-.14f,.04f,1.67f),glass);
                    for(int j=-1;j<=1;j++)
                        Prims.Cube(pane,"Division",new Vector3(j*width*.25f,.31f,0),new Vector3(.035f,.04f,1.7f),Metal);
                    Prims.Cube(pane,"Rail",Vector3.up*.31f,new Vector3(width,.04f,.045f),Metal);
                }
            }
        }
    }
}
