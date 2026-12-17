using System;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public partial class FarmPlot
    {
        public int moisture=65,compaction,erosion,pests,pestLoss,heatLoss;
        public bool protectedCrop, well, pivot;
        public int reserve, pumpUses, fallowDays;
        public long inspected=-1;
        public int TankSize=>pivot?12:6;
        public int SoilLoss=>Math.Min(35,erosion+Math.Max(0,compaction-15)/2);
        public int Loss=>Math.Min(90,damage+pestLoss+heatLoss+SoilLoss);
        public string LossDetail=>"Clima "+(damage+heatLoss)+"% · pragas "+pestLoss+"% · solo "+SoilLoss+"%";
        public string SoilDetail=>"Umidade "+moisture+"% · nutrientes "+fertility+"% · compactação "+compaction+"% · erosão "+erosion+"%";
        public bool PumpReady=>well && pumpUses<12;
        public double WaterFee(Simulation sim)=>sim.economy.Price(reserve>0?1:PumpReady?3:7);

        public void UseWater(long day)
        {
            if(reserve>0) reserve--;
            else if(PumpReady) pumpUses++;
            care++;
            watered=day;
        }

        public void SettleField(Simulation sim,long day)
        {
            bool rain=FarmLogistics.Rain(day),hot=FarmLogistics.Heat(day);
            if(well && rain) reserve=Math.Min(TankSize,reserve+2);
            bool irrigated=watered==day || rain;
            moisture=Math.Max(0,Math.Min(100,moisture+(irrigated?34:0)-(hot?32:16)));
            if(crop=="")
            {
                if(!tilled && lastCrop!="")
                {
                    fallowDays++;
                    fertility=Math.Min(100,fertility+3);
                    compaction=Math.Max(0,compaction-3);
                    erosion=Math.Max(0,erosion-1);
                }
                return;
            }
            if(harvest<sim.Today) return;
            var name=sim.content.PlaceName(placeId);
            if(!irrigated && moisture<20 && (hot || FarmLogistics.Drought(day)))
            {
                heatLoss=Math.Min(30,heatLoss+8);
                sim.Notify(name+" · estresse hídrico, perda acumulada de "+heatLoss+"%.");
            }
            if(rain && moisture>=95 && compaction>=18)
            {
                erosion=Math.Min(25,erosion+2);
                sim.Notify(name+" · erosão em solo compactado. Deixe o talhão em pousio.");
            }
            if(!protectedCrop)
            {
                if(pests==0 && (lastCrop==crop || hot) && FarmLogistics.WeatherRoll(day*11+13)<38)
                {
                    pests=1;
                    sim.Notify(name+" · folhas manchadas. Inspecione a lavoura antes de amanhã.");
                }
                else if(pests>0)
                {
                    pests=Math.Min(4,pests+1);
                    pestLoss=Math.Min(30,pestLoss+2*pests);
                    sim.Notify(name+" · pragas reduziram a produção em "+pestLoss+"% até agora.");
                }
            }
        }
        public void ResetSeason()
        {
            protectedCrop=false;
            pests=pestLoss=heatLoss=0;
            inspected=-1;
            fallowDays=0;
        }
    }
}
