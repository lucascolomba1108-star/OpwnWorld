using System;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public partial class FarmPlot
    {
        // Seasonal service contracted with the cooperative. Never use the barn
        // company's balance or change the job of an existing resident.
        public bool helper, trained, delegateFeed, delegateHarvest;
        public long shiftDay=-1;
        public string shift="";
        public double ShiftCost(Simulation sim)=>sim.economy.Price(trained?27:19);

        public void FinishGrain(bool contract)
        {
            bool maize=crop=="corn";
            if(!contract)
            {
                if(maize) corn+=Yield;
                else soy+=Yield;
            }
            lastCrop=crop;
            fertility=Math.Max(50,fertility-(maize?18:10));
            crop="";
            ResetSeason();
            insured=tilled=false;
            damage=0;
            claimPrice=forwardPrice=0;
        }

        public void WorkShift(Simulation sim)
        {
            if(!helper || shiftDay>=sim.Today || ownerId!=sim.Player.id) return;
            bool feed=delegateFeed && pigs>0 && fed<sim.Today &&
                (feeds<4 || herd.Exists(a=>a.hunger>0));
            if(feed && meals==0)
            {
                sim.Notify("Sem ração em reserva · a equipe não pode tratar os porcos.");
                feed=false;
            }
            bool harvest=delegateHarvest && crop!="" && sim.Today>=this.harvest && forwardPrice<=0;
            if(harvest && Used-(feed?20:0)+Yield>Capacity)
            {
                sim.Notify("Colheita adiada · sem espaço no armazém.");
                harvest=false;
            }
            if(feed && !trained) harvest=false;
            if(!feed && !harvest) return;
            double wage=ShiftCost(sim);
            if(!sim.economy.Transfer(sim.Player.accountId,sim.state.economy.worldAccountId,wage,"Diária rural"))
            {
                sim.Notify("Saldo insuficiente para a diária rural. As tarefas continuam pendentes.");
                return;
            }
            shiftDay=sim.Today;
            costs+=wage;
            double feeding=feed?(harvest?MathUtil.Round2(wage/2):wage):0;
            if(feed)
            {
                Allocate("use_meal",0);
                Consume("meals",1,sim.Today);
                FeedPen(sim.Today);
                basis["pig"]=Cost("pig")+feeding;
            }
            if(harvest)
            {
                basis["crop"]=Cost("crop")+wage-feeding;
                MoveCost("crop",crop);
                FinishGrain(false);
            }
            shift=feed?(harvest?"Trato e colheita":"Trato"):"Colheita";
            Entry(sim.Today,"Equipe · "+shift,wage);
            version++;
            sim.Notify(sim.content.PlaceName(placeId)+" · "+shift+" · diária de "+Money(wage));
        }

    }
}
