using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class PigState
    {
        public int kg,health=100,hunger,thirst;
        public long born;
        public int Welfare(int hygiene)=>Math.Min(health,(200-hunger-thirst+hygiene+health)/4);
    }

    public partial class FarmPlot
    {
        public List<PigState> herd=new List<PigState>();
        public int hygiene=100,manure,compostBags,meals;
        public long litterDue=-1;
        // Visible from booking to transfer. Day offsets survive saving and travel.
        public int Nursery(long day)=>litterDue<0?0:day<litterDue?1:day==litterDue?2:day==litterDue+1?3:4;

        public void StockPen(long day)
        {
            pigs=2; feeds=0; fed=-1;
            herd.Clear();
            EnsureHerd(day);
        }
        public void EnsureHerd(long day)
        {
            // Saves before individual weights stored just the number of shared meals.
            while(herd.Count<pigs)
                herd.Add(new PigState{kg=30+feeds*20+(herd.Count==0?-2:2),born=day-2-feeds});
        }
        public int LiveWeight=>herd.Count!=2?pigs*110:herd[0].kg+herd[1].kg;
        public void FeedPen(long day)
        {
            EnsureHerd(day);
            foreach(var a in herd)
            {
                if(feeds<4) a.kg+=a.health<60?12:a.thirst>=75?16:20;
                a.hunger=0;
                a.thirst=0;
            }
            feeds=Math.Min(4,feeds+1);fed=day;
        }
        public void PenMorning(long day)
        {
            if(pigs==0) return;
            EnsureHerd(day);
            hygiene=Math.Max(0,hygiene-16);
            for(int i=0;i<herd.Count;i++)
            {
                var a=herd[i];
                if(fed<day-1)
                {
                    a.hunger=Math.Min(100,a.hunger+26+i*3);
                    a.thirst=Math.Min(100,a.thirst+38+i*2);
                }
                if(a.hunger>65 || a.thirst>70 || hygiene<30)
                    a.health=Math.Max(10,a.health-12-i);
                else a.health=Math.Min(100,a.health+4);
            }
        }
    }
}
