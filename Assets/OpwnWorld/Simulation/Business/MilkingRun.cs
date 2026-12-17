using System;

namespace OpwnWorld.Sim
{
    // Transient session. Only a completed session may execute the milk option.
    public sealed class MilkingRun
    {
        double elapsed;
        public bool Running {get;private set;}
        public bool Cancelled {get;private set;}
        public bool Complete=>!Cancelled && elapsed>=6;
        public float Fraction=>(float)(elapsed/6);
        public void Toggle() { if(!Cancelled && !Complete) Running=!Running; }
        public void Pause()=>Running=false;
        public void Cancel()
        {
            if(Complete) return;
            Running=false;Cancelled=true;elapsed=0;
        }
        public void Step(float seconds)
        {
            if(!Running || !(seconds>0)) return;
            elapsed=Math.Min(6,elapsed+Math.Min(.12,seconds));
            if(Complete) Pause();
        }
    }
}
