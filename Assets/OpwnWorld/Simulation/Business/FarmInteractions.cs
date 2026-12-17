using System;
using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    // The cooperative grants one small plot per barn. The rest of the business
    // (employees, accounts and ownership) still belongs to BusinessSystem.
    public class FarmPlot
    {
        public string placeId, ownerId;
        public int corn, soy, mango, cornSeed, soySeed, pigs, feeds;
        public string crop = "";
        public long harvest, watered = -1, fruit = -1, fed = -1;
        public int care, lost;
        public long lastMorning=-1;
        public List<long> mangoExpiry=new List<long>();
        public long spoils => mangoExpiry.Count==0?-1:mangoExpiry[0];
        public bool coldStore, sprinkler, installed;
        public int fertility=100;
        public string lastCrop="";
        public List<FarmShipment> transit=new List<FarmShipment>();
        public double costs, revenue, freight;
    }

    public class CommoditySupply
    {
        public long day;
        public double pressure;
    }

    public static class FarmMarket
    {
        // Prices in game currency per kg, or per finished animal. Supply peaks in
        // different seasons. Daily changes must not consume the world's RNG.
        // Supply pressure decays over three days. No per-frame or catch-up loop.
        static double Pressure(Simulation sim,string item)
        {
            if(!sim.state.farmSupply.TryGetValue(item,out var sale)) return 0;
            return sale.pressure*Math.Max(0,1-(sim.Today-sale.day)/3.0);
        }

        static double Capacity(string item) => item=="pig" ? 16 : item=="mango" ? 360 : 1600;

        internal static void RecordSale(Simulation sim,string item,int amount)
        {
            sim.state.farmSupply[item]=new CommoditySupply {day=sim.Today,
                pressure=Math.Min(.28,Pressure(sim,item)+amount/Capacity(item))};
        }

        public static double Price(Simulation sim, string item)
        {
            int season = SeasonOf(sim.Today);
            var (price, peak, offset) = item switch {
                "corn" => (1.25, 3, 2), "soy" => (2.35, 1, 7),
                "mango" => (4.8, 2, 11), "pig" => (495.0, 4, 5),
                _ => throw new ArgumentException(nameof(item))
            };
            var e = sim.state.economy;
            double demand = Math.Max(.7, Math.Min(1.3, 1 + e.growth - .5*e.unemployment + (1-e.phase)*.06));
            double daily = 1 + ((sim.Today*7 + offset)%17 - 8)*.01;
            return MathUtil.Round2(price * (1-Pressure(sim,item)) * e.priceIndex * demand * daily * (peak == season ? .85 : 1.05));
        }

        public static double Freight(Simulation sim, int kg, bool capital)
        {
            int km = capital ? 138 : 12;
            int trucks = (kg + 499)/500;
            return sim.economy.Price(trucks * (8 + km*.32) + kg*km*.0018);
        }
    }

    class FarmInteractions : ProviderBase
    {
        public FarmInteractions(Simulation sim) : base(sim) {}

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Object && t.objectType!="farm_plot" && t.objectType!="tractor") return;
            if (t.kind == TargetKind.Npc || TypeId(t.placeId) != "farm") return;
            into.Add(new InteractionOption { id="farm", label="Lote da cooperativa",
                detail="Plantio, pomar, porcos e fretes", children=()=>Menu(t.placeId) });
        }

        List<InteractionOption> Menu(string site)
        {
            var list = new List<InteractionOption>();
            var plots = sim.state.farms;
            var p = plots.Find(x=>x.placeId==site && x.ownerId==sim.Player.id);
            long day = sim.Today;
            double Price(string key) => FarmMarket.Price(sim,key);
            void Info(string name,string note) => list.Add(InteractionOption.Disabled(name,note));
            Info("Cotação local · "+FormatDay(day),
                $"Milho {Money(Price("corn"))}/kg · Soja {Money(Price("soy"))}/kg");
            Info("Frutas e animais",$"Manga {Money(Price("mango"))}/kg · Porco {Money(Price("pig"))}/cabeça");
            if (sim.world.DistrictId!=sim.world.DistrictOf(site)) { Info("Lote distante","Visite Willow Creek."); return list; }
            if (sim.PlayerAge < 18) { Info("Associação","A partir de 18 anos."); return list; }
            if (!sim.interactions.IsOpen(site)) { Info("Fechado","Volte entre 6h e 18h."); return list; }

            // Rebuild the quote when an option is invoked. A queued or double
            // tap cannot spend twice on a plot, harvest twice or sell stale stock.
            void Action(string key,string title,string detail,string verb,int minutes,double cost,
                        System.Action apply, double gross=0,double freight=0)
            {
                string id="farm_"+key;
                if(cost>0) detail+=" · "+Money(cost);
                bool affordable=sim.PlayerMoney>=cost;
                if(!affordable) detail+=" · saldo insuficiente";
                list.Add(new InteractionOption { id=id,label=title,detail=detail,progressVerb=verb,
                    enabled=affordable,execute=()=>{
                        var current=Menu(site).Find(o=>o.id==id);
                        if(sim.Today!=day || current==null || !current.enabled || current.detail!=detail || current.label!=title)
                            return ActionResult.Fail("O lote ou a cotação mudou. Abra o celeiro novamente.");
                        if(cost>0 && !sim.economy.PlayerPay(cost,site,title))
                            return ActionResult.Fail("Saldo insuficiente.");
                        if(gross>0)
                            p.transit.Add(new FarmShipment { label=title,gross=gross,freight=freight,
                                due=sim.Now+FarmLogistics.Duration(key.EndsWith("_city")) });
                        apply();
                        if(p!=null) p.costs+=cost;
                        FarmLogistics.Record(sim);
                        sim.time.Advance(minutes);
                        return ActionResult.Ok(title+" · "+detail);
                    }});
            }
            if(p==null)
            {
                double fee=sim.BusinessAt(site)?.ownerId==sim.Player.id ? 0 : sim.economy.Price(120);
                Action("join","Ativar lote","Taxa única · inclui sementes de milho","Associando",15,fee,
                    ()=>plots.Add(new FarmPlot {placeId=site,ownerId=sim.Player.id,cornSeed=1,costs=fee}));
                return list;
            }
            Info("Caixa do lote · "+Money(p.revenue-p.costs-p.freight),
                $"Vendas {Money(p.revenue)} · custos {Money(p.costs)} · frete {Money(p.freight)}");
            foreach(var load in p.transit) Info("Em trânsito · "+load.label,FarmLogistics.Eta(load.due)+" · "+Money(load.gross-load.freight));
            if(p.mango>0 && p.spoils>=0) Info("Mangas · "+p.mango+" kg","Primeiro vencimento em "+FormatDay(p.spoils));
            if(p.fruit>=0 && !p.coldStore)
                Action("cold","Instalar câmara fria","Validade de 3 para 7 dias","Instalando",60,sim.economy.Price(160),()=>{
                    p.coldStore=true;
                    for(int i=0;i<p.mangoExpiry.Count;i++) p.mangoExpiry[i]+=4;
                });
            Info("Solo · "+p.fertility+"% de fertilidade",FarmLogistics.Rain(day)?"Chuva prevista · sem custo de irrigação":"Dia seco");
            if(p.installed && !p.sprinkler)
                Action("auto","Ligar irrigação","Cobrança por dia seco cultivado","Regulando",5,0,()=>p.sprinkler=true);
            else if(!p.sprinkler)
                Action("sprinkler","Instalar irrigação automática","Até "+Money(sim.economy.Price(7))+" por dia seco de cultivo","Instalando",60,sim.economy.Price(110),()=>{p.installed=true;p.sprinkler=true;});
            else Action("manual","Desligar irrigação","Voltar ao controle manual","Regulando",5,0,()=>p.sprinkler=false);
            if(p.crop=="")
            {
                if(p.fertility<100)
                    Action("compost","Aplicar composto","Restaurar fertilidade para 100%","Adubando",35,sim.economy.Price(24),()=>p.fertility=100);
                void Sow(bool corn)
                {
                    string key=corn?"corn":"soy", name=corn?"milho":"soja";
                    int days=corn?3:4;
                    if((corn?p.cornSeed:p.soySeed)==0)
                        Action("buy_"+key,"Comprar sementes de "+name,"1 saco","Comprando",10,sim.economy.Price(corn?35:65),
                            ()=>{if(corn)p.cornSeed++;else p.soySeed++;});
                    else Action("sow_"+key,"Semear "+name,$"1 saco · {days} dias","Semeando",50,0,()=>{
                        if(corn)p.cornSeed--;else p.soySeed--;
                        if(p.lastCrop!="" && p.lastCrop!=key) p.fertility=Math.Min(100,p.fertility+16);
                        p.crop=key;p.harvest=day+days;p.care=0;p.watered=-1;});
                }
                Sow(true); Sow(false);
            }
            else
            {
                bool corn=p.crop=="corn";
                string name=corn?"milho":"soja";
                int kg=((corn?140:110)+p.care*30)*p.fertility/100;
                if(day>=p.harvest)
                    Action("harvest","Colher "+name,kg+" kg","Colhendo",60,0,()=>{
                        if(corn)p.corn+=kg;else p.soy+=kg;
                        p.lastCrop=p.crop;p.fertility=Math.Max(50,p.fertility-(corn?18:10));p.crop="";});
                else if(day!=p.watered && FarmLogistics.Rain(day))
                    Info("Chuva · "+name,"Irrigação natural ao fim do dia · colheita em "+(p.harvest-day)+" d");
                else if(day!=p.watered)
                    Action("water","Irrigar "+name,"+30 kg · colheita em "+(p.harvest-day)+" d","Irrigando",25,sim.economy.Price(7),
                        ()=>{p.care++;p.watered=day;});
                else Info("Lavoura irrigada · "+kg+" kg","Colheita em "+(p.harvest-day)+" d");
            }
            if(p.fruit<0)
                Action("tree","Plantar mangueira","Primeira safra em 6 dias","Plantando",45,sim.economy.Price(95),()=>p.fruit=day+6);
            else if(day>=p.fruit)
                Action("pick","Colher mangas","36 kg · nova safra em 5 dias","Colhendo",30,0,()=>{p.mango+=36;p.fruit=day+5;p.mangoExpiry.Add(day+(p.coldStore?7:3));});
            else Info("Pomar","Mangas em "+(p.fruit-day)+" d");
            if(p.pigs==0)
                Action("piglets","Comprar dois leitões","Engorda em 4 dias de trato","Alojando leitões",30,sim.economy.Price(360),
                    ()=>{p.pigs=2;p.feeds=0;p.fed=-1;});
            else if(p.feeds<4)
            {
                if(day==p.fed) Info("Dois porcos alimentados",p.feeds+"/4 tratos · volte amanhã");
                else {
                    string note=p.feeds+"/4 tratos · uma vez ao dia";
                    if(p.corn>=20) Action("feed","Usar 20 kg de milho",note,"Alimentando",25,0,
                        ()=>{p.corn-=20;p.feeds++;p.fed=day;});
                    Action("ration","Comprar e servir ração",note,"Alimentando",25,MathUtil.Round2(Price("corn")*27),
                        ()=>{p.feeds++;p.fed=day;});
                }
            }
            if(p.corn>=20 && p.cornSeed==0)
                Action("seed_corn","Separar sementes de milho","20 kg → 1 saco","Selecionando grãos",20,0,
                    ()=>{p.corn-=20;p.cornSeed++;});
            if(p.soy>=20 && p.soySeed==0)
                Action("seed_soy","Separar sementes de soja","20 kg → 1 saco","Selecionando grãos",20,0,
                    ()=>{p.soy-=20;p.soySeed++;});
            void Sell(string item,string name,int count,System.Action empty)
            {
                if(count<=0)return;
                foreach(bool capital in new[]{false,true})
                {
                    double gross=MathUtil.Round2(Price(item)*count*(capital?1.34:1));
                    double fee=FarmMarket.Freight(sim,item=="pig"?count*110:count,capital);
                    string label=name+" · "+count+(item=="pig"?" un.":" kg")+" → "+(capital?"Northvale":"Willow Creek");
                    string note=$"{Money(gross)} − frete {Money(fee)} = {Money(gross-fee)}"+(capital?" · 3h30":" · 1h");
                    if(gross<=fee) Info(label,note);
                    else Action("sell_"+item+(capital?"_city":""),label,note,"Despachando",30,0,()=>{
                        FarmMarket.RecordSale(sim,item,count);
                        empty();
                    },gross,fee);
                }
            }
            Sell("corn","Milho",p.corn,()=>p.corn=0);
            Sell("soy","Soja",p.soy,()=>p.soy=0);
            Sell("mango","Mangas",p.mango,()=>{p.mango=0;p.mangoExpiry.Clear();});
            if(p.feeds==4) Sell("pig","Porcos",p.pigs,()=>{p.pigs=0;p.feeds=0;});
            return list;
        }
    }
}
