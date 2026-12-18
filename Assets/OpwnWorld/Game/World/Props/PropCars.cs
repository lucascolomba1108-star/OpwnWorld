using System;
using UnityEngine;
using S = OpwnWorld.Game.OutdoorSurface;

namespace OpwnWorld.Game
{
    public static partial class PropBuilder
    {
        internal const int Supercar = 6;

        // One continuous section through each wheel opening. All cars fit the same
        // parking space and use the same axle centres as the existing traffic.
        internal static void OwnedCar(Transform parent, Sim.VehicleState car)
        {
            int variant = car.defId == "supercar" ? Supercar : car.defId == "luxury" ? Luxury :
                car.defId == "sports" ? 3 : car.defId == "pickup" ? 2 : car.defId == "suv" ? 1 : 0;
            BuildVehicle(parent,variant,.17f,0,false,car);
        }

        static OutdoorModel CarModel(int variant, bool light, bool dented, int rims)
        {
            string key = (light ? "car_low_" : "car_") + variant + "_r" + rims + (dented ? "_dent" : "");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            bool luxury = variant == Luxury, wagon = variant == 1, pickup = variant == 2;
            bool exotic = variant == Supercar, sport = variant == 3 || exotic;
            var s = new OutdoorSculpt().Palette(CarPaints[0], Hex("#374D5A"), CRubber,
                Hex("#C9CED6"), CMetalDark, Hex("#FFF1D5"), Hex("#BE2431"), CWhite, Hex("#C9CED6"));

            // Sample each panel once, sharing vertices and smoothing normals inside
            // the panel. Adjacent panels meet with a crisp crease along their seam.
            void Panel(S surface, int color, int nx, int ny, Vector3 outward, Func<float,float,Vector3> position)
            {
                var b = s.Use(surface,color).Xf();
                int first = b.VertexCount, stride = nx+1;
                var points = new Vector3[stride*(ny+1)];
                for(int j=0;j<=ny;j++)
                    for(int i=0;i<=nx;i++) {
                        var point = position((float)i/nx,(float)j/ny);
                        if (dented && point.z > 1.45f)
                        {
                            float lateral = (point.x+.41f)/.42f;
                            float crush = Mathf.Clamp01((point.z-1.45f)*2) * Mathf.Exp(-lateral*lateral);
                            point.y += crush*(1.78f-point.z)*.6f;
                            point.z -= crush*.24f;
                        }
                        points[j*stride+i] = point;
                    }
                int mid = ny/2*stride + nx/2;
                bool flip = Vector3.Dot(Vector3.Cross(points[mid+1]-points[mid],points[mid+stride]-points[mid]),outward)<0;
                for(int j=0;j<=ny;j++)
                for(int i=0;i<=nx;i++)
                {
                    int k = j*stride+i;
                    var dx = points[i==nx?k:k+1]-points[i==0?k:k-1];
                    var dy = points[j==ny?k:k+stride]-points[j==0?k:k-stride];
                    var normal = Vector3.Cross(dx,dy);
                    b.Vert(points[k],flip ? -normal : normal,V((float)i/nx,(float)j/ny));
                    if(i==0 || j==0) continue;
                    int a = first+k;
                    if(flip) b.Quad(a-stride-1,a-1,a,a-stride);
                    else b.Quad(a-stride-1,a-stride,a,a-1);
                }
            }

            const float end = 1.955f;
            const S paint = S.CarPaint;
            float waist = pickup ? .96f : wagon ? .895f : exotic ? .753f : sport ? .79f : .855f;
            float roof = pickup ? 1.53f : wagon ? 1.47f : exotic ? 1.105f : sport ? 1.21f : luxury ? 1.365f : 1.4f;
            float tail = pickup ? -.42f : wagon ? -1.81f : exotic ? -.98f : -1.60f;
            float nose = pickup ? 1.06f : exotic ? 1.39f : luxury ? .91f : 1.09f;
            float roofBack = pickup ? -.29f : wagon ? -1.48f : exotic ? -.38f : sport ? -.61f : -.87f;
            float roofFront = pickup ? .55f : exotic ? .56f : luxury ? .23f : .34f;
            float drop = pickup ? .115f : exotic ? .235f : sport ? .19f : .155f;
            float bottom = pickup ? .315f : sport ? .146f : .218f;
            int steps = light ? 24 : 48, across = light ? 8 : 16;
            float Sq(float f) => f*f;
            float EndBlend(float z) => Sq(Mathf.Clamp01((Mathf.Abs(z)-1.5f)/.455f));
            float Fender(float z) => Mathf.Exp(-Sq((Mathf.Abs(z)-1.22f)/.41f));
            float Width(float z) => .841f+(sport?.049f:.033f)*Fender(z)-.061f*EndBlend(z);
            float Tip(float x,float z) => z-Mathf.Sign(z)*EndBlend(z)*(.047f*x*x+.127f*Sq(x*x));
            float Deck(float x,float z)
            {
                float hood = Sq(Mathf.Clamp01((z-.72f)/1.235f));
                float trunk = Sq(Mathf.Clamp01((-z-1.28f)/.675f));
                return waist+.018f-drop*hood-(pickup?.01f:.059f)*trunk-.057f*Sq(x*x)
                    + Fender(z)*Sq(x)*(sport?.115f:.058f) + (z>.7f ? .016f*hood*Mathf.Cos(7*x) : 0);
            }
            Vector3 Top(float x,float z) => V(x*(Width(z)-.067f),Deck(x,z),Tip(x,z));
            float Sill(float z)
            {
                float dz = Mathf.Abs(Mathf.Abs(z)-1.22f);
                return Mathf.Max(bottom+.043f*EndBlend(z),.34f+Mathf.Sqrt(Mathf.Max(0,.378f*.378f-dz*dz))-
                    3*Mathf.Max(0,dz-.378f));
            }
            Vector3 Side(int sign,float z,float v)
            {
                float x = Width(z)-.046f*Sq(1-v)-.067f*Mathf.Pow(v,8);
                float y = Mathf.Lerp(Sill(z),Deck(1,z),v);
                return V(sign*x,y,Tip(1,z));
            }
            Panel(paint,0,across,steps,Vector3.up,(u,v)=>Top(2*u-1,(2*v-1)*end));
            s.Use(S.Rubber,2).Box(V(0,bottom+.045f,0),V(1.34f,.104f,3.56f));
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 outSide = Vector3.right*side;
                Panel(paint,0,steps,light?5:9,outSide,(u,v)=>Side(side,(2*u-1)*end,v));
                Panel(S.Rubber,2,steps,1,Vector3.down,(u,v)=>{
                    var a=Side(side,(2*u-1)*end,0);
                    return Vector3.Lerp(a,V(side*.64f,a.y-.016f,a.z),v);
                });
                // Sculpted rocker panel between the tyres.
                Panel(sport?S.Rubber:paint,sport?2:0,8,3,outSide,(u,v)=>{
                    float z=(2*u-1)*.81f;
                    return V(side*(.839f+.02f*Mathf.Sin(v*Mathf.PI)-.025f*Sq(z)),bottom-.024f+.116f*v+.04f*z*z,z);
                });
                if(exotic)
                {
                    Panel(S.Rubber,2,7,5,outSide,(u,v)=>{
                        float z=-.793f+u*(.21f+.32f*v);
                        return Side(side,z,.24f+v*.59f)+outSide*(.009f+.03f*(1-u));
                    });
                }
                if(!light)
                {
                    for(int seam=0;seam<(sport||pickup?1:2);seam++)
                    {
                        float z=seam==0 ? (sport?-.43f:-.12f) : .735f;
                        Panel(S.Plastic,4,1,6,outSide,(u,v)=>Side(side,z+.013f*u-.036f*Mathf.Sin(Mathf.PI*v),.15f+.76f*v)+outSide*.005f);
                    }
                    int handles = pickup||sport ? 1 : 2;
                    for(int k=0;k<handles;k++)
                    {
                        float z=(sport?-.30f:.02f)-k*.72f;
                        s.Use(S.Metal,luxury?3:4).RBox(Side(side,z,.806f)+outSide*.011f,V(.033f,.027f,.143f),.012f);
                    }
                }
            }

            // Curved windscreen, side glass and backlight share the same belt and roof rails.
            Vector3 Cabin(float x,float z,float v)
            {
                float t = v*(.84f+.16f*v);
                float rear = Mathf.Lerp(tail,roofBack,t), front = Mathf.Lerp(nose,roofFront,t);
                float width = Mathf.Lerp(.777f,exotic?.556f:.631f,t) + .027f*Mathf.Sin(Mathf.PI*v);
                float along = Mathf.Lerp(rear,front,z)-Sq(x)*(2*z-1)*Mathf.Lerp(.175f,.095f,v);
                float baseY = waist-.06f+.046f*Sq(1-z);
                float crown = roof-.074f*Sq(2*z-1)-.064f*Sq(x)-.029f*Sq(Sq(x));
                return V(x*width,Mathf.Lerp(baseY,crown,v)+.043f*Mathf.Sin(Mathf.PI*v),along);
            }
            int curves = light ? 4 : 8;
            Panel(paint,0,across,curves,Vector3.up,(u,v)=>Cabin(2*u-1,v,1));
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 normal=Vector3.right*side;
                float edge = side>0 ? 1 : 0;
                Panel(S.Glass,1,across,curves,Vector3.forward*side,(u,v)=>Cabin(2*u-1,edge,v));
                Panel(S.Glass,1,across,curves,normal,(u,v)=>Cabin(side,u,v));
                // Body-coloured C and A pillars round over the corners of the glazing.
                for(int post=0;post<=1;post++)
                {
                    float direction=post==0?1:-1;
                    Panel(paint,0,4,curves,normal-direction*Vector3.forward,(u,v)=>{
                        float band = post==1?.046f:pickup?.12f:wagon?.073f:sport?.21f:.136f;
                        float wrap = Mathf.Max(0,1-2*u);
                        var a = Cabin(side*(1-.084f*wrap),post+direction*band*Mathf.Max(0,2*u-1),v);
                        return a+(normal-direction*Vector3.forward)*(.009f+.013f*Mathf.Sin(u*Mathf.PI));
                    });
                }
                if(!pickup && !exotic)
                {
                    int count=wagon?2:1;
                    for(int j=0;j<count;j++)
                        Panel(S.Rubber,2,1,curves,normal,(u,v)=>Cabin(side,(j==0?.55f:.237f)+.037f*u-.025f*v,v)+normal*.008f);
                }
                for(int rail=0;rail<2;rail++)
                {
                    int r=rail;
                    Panel(rail==1?paint:S.Metal,rail==1?0:luxury?3:4,across,2,normal,(u,v)=>
                        Cabin(side,u,r==1?.92f+.08f*v:.085f+.052f*v)+normal*.011f);
                }
                if(wagon)
                    Panel(S.Metal,4,8,3,Vector3.up,(u,v)=>Cabin(side*(.79f+.08f*v),.08f+.84f*u,1)+Vector3.up*(.015f+.026f*Mathf.Sin(v*Mathf.PI)));
                var mount=Cabin(side,.86f,.19f);
                var mirror=mount+normal*.155f+V(0,.046f,-.026f);
                s.Use(S.Rubber,2).Rod(mount,mirror,.027f,5);
                s.Use(paint,0).Ball(mirror,V(.097f,.052f,.083f),light?1:2);
                if(!light) s.Use(S.Glass,1).Ball(mirror-Vector3.forward*.056f,V(.071f,.039f,.024f),1);
            }
            if(pickup)
            {
                s.Use(S.Rubber,2).RBox(V(0,waist+.026f,-1.14f),V(1.45f,.035f,1.41f),.015f);
                for(int side=-1;side<=1;side+=2)
                    s.Use(paint,0).RBox(V(side*.738f,waist+.038f,-1.124f),V(.136f,.176f,1.46f),.06f);
                s.RBox(V(0,waist+.041f,-1.81f),V(1.45f,.165f,.14f),.054f);
                if(!light) for(int i=-5;i<=5;i++)
                    s.Use(S.Plastic,4).Box(V(i*.115f,waist+.05f,-1.14f),V(.044f,.018f,1.27f));
            }
            if(exotic)
            {
                for(int i=0;i<6;i++)
                    s.Use(S.Rubber,2).RBox(V(0,Deck(0,-1.05f-.111f*i)+.011f,-1.05f-.111f*i),V(1.09f-.044f*i,.03f,.069f),.014f);
                s.Use(paint,0).RBox(V(0,.811f,-1.77f),V(1.54f,.045f,.148f),.02f);
                for(int side=-1;side<=1;side+=2) s.Box(V(side*.5f,.766f,-1.77f),V(.04f,.086f,.076f));
            }

            // Wrap the lights and air intakes onto the actual curved bumper surface.
            for(int face=-1;face<=1;face+=2)
            {
                bool front=face>0;
                var normal=Vector3.forward*face;
                Vector3 Fascia(float x,float v,float lift)
                {
                    var a=Side(1,end*face,v);
                    float y=Mathf.Lerp(Sill(end),Deck(x,end*face),v);
                    return V(a.x*x,y,Tip(x,end*face)+face*lift);
                }
                Panel(paint,0,across,6,normal,(u,v)=>Fascia(2*u-1,v,0));
                Panel(S.Rubber,2,across,2,normal,(u,v)=>Fascia(2*u-1,.023f+.11f*v,.012f));
                if(front)
                {
                    float depth=luxury||pickup?.65f:sport?.32f:.50f;
                    float w=sport?.57f:.51f;
                    Panel(S.Rubber,2,10,5,normal,(u,v)=>{
                        float x=(2*u-1)*w*(.95f-.08f*Sq(2*v-1));
                        return Fascia(x,.18f+depth*v,.012f);
                    });
                    if(!light)
                    {
                        int bars = luxury?13:pickup?7:3;
                        for(int k=0;k<bars;k++)
                        {
                            float f=(k+.5f)/bars;
                            if(luxury||pickup)
                                Panel(S.Metal,3,1,4,normal,(u,v)=>Fascia((f-.5f)*.86f+.013f*u,.20f+.60f*v,.019f));
                            else Panel(S.Plastic,4,6,1,normal,(u,v)=>Fascia((u-.5f)*.86f,.18f+depth*f+.022f*v,.019f));
                        }
                    }
                }
                else if(exotic)
                    Panel(S.Rubber,2,12,3,normal,(u,v)=>Fascia(1.7f*u-.85f,.41f+.42f*v,.012f));
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 Light(float u,float v,float lift)
                    {
                        float x=(front?.50f:.36f)+(front?.466f:.61f)*u;
                        float band=front?(pickup?.26f:.17f):.19f;
                        return Fascia(side*x,.608f+.134f*u+band*v*(1-.53f*u),lift);
                    }
                    Panel(S.Plastic,4,6,2,normal,(u,v)=>Light(u,v,.022f));
                    Panel(front?S.Lamp:S.Plastic,front?5:6,6,2,normal,(u,v)=>Light(u,.14f+.43f*v,.029f));
                    if(front && sport)
                        Panel(S.Rubber,2,6,2,normal,(u,v)=>Fascia(side*(.56f+.33f*u),.19f+v*(.27f-.1f*u),.016f));
                    if(!front && !light)
                        s.Use(S.Metal,4).Drum(V(side*.53f,bottom+.092f,-1.918f),Vector3.forward,.059f,.13f,10);
                }
                s.Use(S.Plastic,7).RBox(V(0,bottom+.172f,face*1.983f),V(.39f,.099f,.028f),.012f);
            }

            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 c = V(sx * 0.78f, 0.34f, sz * 1.22f);
                    s.Use(OutdoorSurface.Rubber, 2).Torus(c, OutdoorSculpt.Along(Vector3.right), 0.22f, 0.115f, light ? 10 : 16, light ? 4 : 6, 1.15f);
                    s.Use(OutdoorSurface.Rubber, 2).Drum(c - Vector3.right * (sx * 0.06f), Vector3.right, 0.33f, 0.1f, light ? 10 : 14);   // dark arch behind the wheel
                    s.Use(OutdoorSurface.Metal, 8).Drum(c + Vector3.right * (sx * 0.085f), Vector3.right, 0.16f, 0.07f, light ? 8 : 12);
                    if (light) continue;
                    var hub = c + Vector3.right * (sx*.124f);
                    s.Use(OutdoorSurface.Metal,4).Drum(hub,Vector3.right,.133f,.011f,12);
                    s.Use(OutdoorSurface.Metal,8).Drum(hub,Vector3.right,.05f,.042f,8);
                    int spokes = rims == 1 ? 6 : rims == 2 ? 10 : luxury ? 8 : 5;
                    for (int i=0;i<spokes;i++)
                    {
                        float angle = 2*Mathf.PI*i/spokes;
                        var normal = V(0,Mathf.Cos(angle),Mathf.Sin(angle));
                        s.Rod(hub + V(sx*.012f,0,0),hub + normal*.143f,rims == 1 ? .038f : .022f,.012f,4,false);
                    }
                }
            return s.Bake(key);
        }
    }
}
