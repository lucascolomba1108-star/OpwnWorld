using System;
using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public class FarmEntry
    {
        public long day;
        public string label;
        public double gross,freight,cost;
    }

    public partial class FarmPlot
    {
        public List<FarmEntry> history=new List<FarmEntry>();
        public Dictionary<string,double> basis=new Dictionary<string,double>();
        public int version;
        public bool firstDelivery;
        public double Cost(string key)=>basis.TryGetValue(key,out double value)?value:0;

        public void Entry(long day,string label,double cost,double gross=0,double fee=0)
        {
            history.Add(new FarmEntry {day=day,label=label,cost=cost,gross=gross,freight=fee});
            if(history.Count>80) history.RemoveAt(0);
        }

        // Transfer the weighted cost of consumed stock. Capital purchases stay
        // in the cash ledger, outside the contribution margin of the next sale.
        public void MoveCost(string from,string to,int quantity=1,int available=1)
        {
            if(available<=0 || quantity<=0) return;
            double value=Cost(from)*Math.Min(quantity,available)/available;
            basis[from]=Math.Max(0,Cost(from)-value);
            if(to!=null) basis[to]=Cost(to)+value;
        }
        public void Allocate(string key,double cost)
        {
            void Add(string id)=>basis[id]=Cost(id)+cost;
            if(key.StartsWith("field") && cost>0 && !key.EndsWith("_buy") && !key.EndsWith("_lease") && !key.EndsWith("_renew"))
                Add(key.Substring(0,key.IndexOf('_')));
            switch(key)
            {
                case "buy_soy": case "buy_corn": Add(key.Substring(4)+"Seed"); break;
                case "seed_corn": MoveCost("corn","cornSeed",20,corn); break;
                case "seed_soy": MoveCost("soy","soySeed",20,soy); break;
                case "sow_corn": case "sow_soy": MoveCost(key.Substring(4)+"Seed","crop"); break;
                case "lease": Add("tractor"); break;
                case "till": if(tractorUses>0) MoveCost("tractor","crop",1,tractorUses); Add("crop"); break;
                case "pump": case "repair": case "water": case "insurance": case "compost": case "protect": case "assist": Add("crop"); break;
                case "harvest": MoveCost("crop",forwardPrice*Yield>0?null:crop); break;
                case "breed": Add("nursery"); break;
                case "mill_meal": MoveCost("corn","meals",16,corn); MoveCost("soy","meals",4,soy); break;
                case "use_meal": MoveCost("meals","pig",1,meals); break;
                case "vet": case "piglets": case "ration": Add("pig"); break;
                case "feed": MoveCost("corn","pig",20,corn); break;
                case "cow_corn": MoveCost("corn","feed",5,corn); break;
                case "cow_meal": Add("feed"); break;
                case "milk": MoveCost("feed","milk"); break;
                case "cheese": MoveCost("milk","cheese",20,Milk); Add("cheese"); break;
                case "grind": MoveCost("corn","flour",50,corn); Add("flour"); break;
                case "juice": MoveCost("mango","juice",36,mango); Add("juice"); break;
            }
        }
        public string Guide(long today)
        {
            if(firstDelivery || revenue>0) return "";
            if(transit.Count>0) return "4/4 · Aguarde o pagamento em "+FarmLogistics.Eta(transit[0].due);
            if(Stored()+corn+soy+Milk+Cheese+mango+flour+juice>0 || feeds==4) return "3/4 · Compare destinos em Mercado e fretes e despache sua produção.";
            if(crop=="") return cornSeed>0?"1/4 · Abra Lavoura e semeie o milho do kit inicial.":"1/4 · Abra Lavoura e escolha uma semente.";
            if(harvest<=today) return "2/4 · Colha a safra em Lavoura.";
            return "2/4 · Colheita em "+FormatDay(harvest)+(forwardPrice>0?" com envio automático.":" · irrigue nos dias secos.");
        }

        public UiPage Statement()
        {
            var page=new UiPage {title="Extrato do lote",subtitle="Últimos 80 lançamentos · valores de caixa"};
            for(int i=history.Count-1;i>=0;i--)
            {
                var e=history[i];
                page.Row(e.label,Money(e.gross-e.freight-e.cost),FormatDay(e.day)+(e.freight>0?" · frete "+Money(e.freight):""));
            }
            if(history.Count==0) page.Text("Os novos pagamentos e recebimentos aparecerão aqui.");
            return page;
        }
    }
}
