using System;

namespace OpwnWorld.Sim
{
    // During a run the implement covers one three-metre strip. Only the final
    // result goes to the save, so leaving the field has no economic side effects.
    public sealed class FieldRun
    {
        public const int Lanes=4, Rows=8;
        readonly bool[,] covered=new bool[Lanes,Rows];
        public int Target {get; private set;}
        public float Lane {get; private set;}
        public float Steering {get; private set;}
        public float Distance {get; private set;}
        public int Direction {get; private set;}=1;
        public int Count {get; private set;}
        public bool AutoLane {get;set;}
        public bool Complete => Count==Rows*Lanes;
        public bool Worked(int lane,int row) => covered[lane,row];
        public void Steer(int delta) => Target=Math.Max(0,Math.Min(Lanes-1,Target+delta));
        public void Step(float seconds)
        {
            // Small substeps keep a dropped frame from skipping a strip.
            for(float left=Math.Min(seconds,.5f); left>0 && !Complete; left-=.025f)
            {
                float dt=Math.Min(left,.025f);
                float error=Target-Lane;
                float desired=Math.Max(-1f,Math.Min(1f,error*3.5f))*Direction;
                Steering+=(desired-Steering)*Math.Min(1,dt*8);
                // Ease into and out of the next row. Avoid overshooting when
                // the player changes lanes as the automatic reverse engages.
                float sideRate=.28f+1.42f*Math.Abs(Steering);
                Lane+=Math.Sign(error)*Math.Min(Math.Abs(error),dt*sideRate);
                Distance+=Direction*dt*4f;
                if(Distance>=Rows*2+2 || Distance<=-2)
                {
                    Distance=Direction>0?Rows*2+2:-2;
                    Direction=-Direction;
                    if(AutoLane)
                    {
                        // Revisit skipped rows after manual steering, including the last strip.
                        for(int n=1;n<=Lanes;n++)
                        {
                            int lane=(Target+n)%Lanes;
                            bool missing=false;
                            for(int r=0;r<Rows;r++) if(!Worked(lane,r)) { missing=true; break; }
                            if(missing) { Target=lane;break; }
                        }
                    }
                }
                int row=(int)Math.Floor(Distance*.5f);
                if(row<0 || row>=Rows || Math.Abs(Target-Lane)>.2f || covered[Target,row]) continue;
                covered[Target,row]=true;
                Count++;
            }
        }
    }
}
