using System;
using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public class ProcessedLot
    {
        public string item, origin;
        public int units;
        public long made, expires;
        public string Label => item=="juice"?"Suco de manga":item=="flour"?"Fubá":"Ração";
        public string Quantity => units+(item=="juice"?" L":item=="flour"?" kg":" porções");
    }

    public partial class FarmPlot
    {
        public List<ProcessedLot> processed=new List<ProcessedLot>();

        int Quantity(string item)=>item=="flour"?flour:item=="juice"?juice:meals;

        void Adjust(string item,int delta)
        {
            if(item=="flour") flour+=delta;
            else if(item=="juice") juice+=delta;
            else meals+=delta;
        }

        void Track(string item,int units,long day,bool legacy)
        {
            if(units<=0) return;
            int life=item=="flour"?14:item=="meals"?10:coldStore?7:3;
            string origin=legacy?"Estoque anterior":item=="flour"?"Moinho · milho":
                item=="juice"?"Prensa · manga":"Misturador · milho e soja";
            var lot=processed.Find(q=>q.item==item && q.made==day && q.origin==origin);
            if(lot==null)
            {
                lot=new ProcessedLot{item=item,origin=origin,made=day,expires=day+life};
                processed.Add(lot);
            }
            lot.units+=units;
        }

        // Existing saves hold totals only. Date these once, without inventing an earlier harvest.
        public void RestoreStock(long today)
        {
            void Restore(string item,int quantity)
            {
                if(quantity==0) return;
                foreach(var lot in processed) if(lot.item==item) quantity-=lot.units;
                Track(item,quantity,today,true);
            }
            Restore("flour",flour);
            Restore("juice",juice);
            Restore("meals",meals);
        }

        public void Produce(string item,int units,long day)
        {
            RestoreStock(day);
            Track(item,units,day,false);
            Adjust(item,units);
        }

        // Cost allocation runs before this method and uses the pre-sale stock.
        public void Consume(string item,int units,long day)
        {
            RestoreStock(day);
            foreach(var lot in processed)
            {
                if(lot.item!=item) continue;
                int take=Math.Min(units,lot.units);
                lot.units-=take;
                Adjust(item,-take);
                units-=take;
                if(units==0) break;
            }
            processed.RemoveAll(q=>q.units==0);
        }

        public void ExpireStock(Simulation sim)
        {
            RestoreStock(sim.Today);
            foreach(var lot in processed)
            {
                if(lot.expires>sim.Today) continue;
                MoveCost(lot.item,null,lot.units,Quantity(lot.item));
                Adjust(lot.item,-lot.units);
                string msg=lot.Label+" · perda por validade de "+lot.Quantity;
                sim.Notify(sim.content.PlaceName(placeId)+" · "+msg);
                Entry(sim.Today,msg,0);
                lot.units=0;
            }
            processed.RemoveAll(q=>q.units==0);
        }

        public void TakeFieldStock(string item,int amount)
        {
            foreach(var lot in batches)
            {
                if(lot.item!=item) continue;
                int take=Math.Min(amount,lot.kg);
                lot.kg-=take;
                amount-=take;
                if(amount==0) break;
            }
            batches.RemoveAll(q=>q.kg==0);
        }
    }
}
