using System;

namespace OpwnWorld.Sim
{
    // Ground contact only. Ignore overhangs such as the lamp arm and shelter roof.
    public static class StreetFootprint
    {
        public static bool Mark(NavGrid grid, PropDef prop)
        {
            float width, depth;
            switch(prop.type)
            {
                case "lounger": width=.8f; depth=prop.placeId=="clube" ? 1.5f : 2f; break;
                case "fence_wood": case "snow_fence": width=4; depth=.4f; break;
                case "hay_bale": width=depth=1.4f; break;
                case "tyre_stack": case "rock": width=1.6f; depth=1.4f; break;
                case "cow": width=1; depth=2.4f; break;
                case "water_trough": width=2.2f; depth=.9f; break;
                case "tree_ipe": case "parasol": case "windsock": case "scarecrow":
                case "lamp": case "floodlight": width=depth=.32f; break;
                case "busstop": width=3.2f; depth=1.5f; break;
                case "car": width=1.85f; depth=4.15f; break;
                case "bench": width=1.6f; depth=.7f; break;
                case "dumpster": width=1.8f; depth=1.1f; break;
                case "crate_stack": width=2.1f; depth=1.2f; break;
                case "container": width=6.1f; depth=2.45f; break;
                default: return false;
            }
            double yaw=prop.rot*Math.PI/180;
            float c=(float)Math.Cos(yaw),s=(float)Math.Sin(yaw);
            int span=(int)Math.Ceiling((width+depth)/2);
            int x=(int)Math.Floor(prop.x),z=(int)Math.Floor(prop.z);
            for(int i=x-span;i<=x+span;i++)
                for(int j=z-span;j<=z+span;j++)
                {
                    float dx=i+.5f-prop.x,dz=j+.5f-prop.z;
                    if((i==x && j==z) || (Math.Abs(dx*c-dz*s)<width*.5f+.21f && Math.Abs(dx*s+dz*c)<depth*.5f+.21f))
                        grid.SetCost(i,j,0);
                }
            return true;
        }

        // Signed clearance from an oriented rectangle, including the pedestrian's radius.
        public static float Clearance(float dx,float dz,float forwardX,float forwardZ,float halfLength,float halfWidth)
        {
            float side=Math.Abs(dx*forwardZ-dz*forwardX)-halfWidth;
            float along=Math.Abs(dx*forwardX+dz*forwardZ)-halfLength;
            return Math.Max(side,along)-.24f;
        }
    }
}
