using System;
using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    // The cooperative grants one small plot per barn. The rest of the business
    // (employees, accounts and ownership) still belongs to BusinessSystem.
    public partial class FarmPlot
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
        public bool dairy;
        public long cowFed=-1, milked=-1;
        // One milking makes one 20 L lot. Processing always takes the oldest.
        public List<long> milkExpiry=new List<long>(), cheeseExpiry=new List<long>();
        public int milkLost, cheeseLost;
        public int Milk => milkExpiry.Count*20;
        public int Cheese => cheeseExpiry.Count*2;
        public bool tilled, silo, insured, mill, press;
        public bool coop, fold;
        public int layingDays, fleece, wool;
        public long hensFed=-1,sheepFed=-1;
        public List<long> eggs=new List<long>(); // expiry per packed dozen
        public bool tractorOwned;
        public int wear;
        public int tractorUses, flour, juice, damage;
        public long fairDay=-1;
        public double forwardPrice, claimPrice;
        public int Capacity => silo ? 2400 : 500;
        public int Potential => ((crop=="corn"?140:110)+care*30+(tilled?45:0))*fertility/100;
        public int Yield => Potential*(100-Loss)/100;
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
        public static readonly Dictionary<string,string> Products=new Dictionary<string,string>
        {
            {"eggs","Ovos"},{"wool","Lã"},{"corn","Milho"},{"soy","Soja"},{"mango","Manga"},{"pig","Porco"},
            {"cheese","Queijo"},{"milk","Leite"},{"juice","Suco"},{"flour","Fubá"}
        };
        static FarmMarket()
        {
            foreach(var product in CropSpec.All) Products.Add(product.id,product.name);
        }
        static (double,int,int) Other(string item)
        {
            var spec=CropSpec.Get(item) ?? throw new ArgumentException(nameof(item));
            return (spec.price,spec.season%4+1,spec.days);
        }
        public static string Unit(string item)=>item=="eggs"?"/dúzia":item=="pig"?"/un.":item=="juice" || item=="milk"?"/L":"/kg";
        static double Pressure(Simulation sim,string item)
        {
            if(!sim.state.farmSupply.TryGetValue(item,out var sale)) return 0;
            return sale.pressure*Math.Max(0,1-(sim.Today-sale.day)/3.0);
        }

        static double Capacity(string item) => item=="milk"?260:item=="cheese"?32:item=="pig" ? 16 : item=="mango" ? 360 : 1600;

        internal static void RecordSale(Simulation sim,string item,int amount)
        {
            FarmLogistics.Record(sim);
            var quotes=sim.state.farmQuotes;
            if(quotes.Count>0)
            {
                var volume=quotes[quotes.Count-1].volume;
                volume.TryGetValue(item,out int total);
                volume[item]=total+amount;
            }
            sim.state.farmSupply[item]=new CommoditySupply {day=sim.Today,
                pressure=Math.Min(.28,Pressure(sim,item)+amount/Capacity(item))};
        }

        // The other farm businesses harvest on staggered days. No RNG draws or
        // ledger entries when reading a quote. A family plot is not a competing farm.
        public static int RegionalHarvest(Simulation sim,string item)
        {
            int total=0;
            long day=sim.Today;
            long offset=Rng.StableHash(item)&int.MaxValue;
            foreach(string site in ProducerSites)
            {
                bool family=false;
                foreach(var plot in sim.state.farms) if(plot.placeId==site) { family=true; break; }
                if(family) continue;
                var grower=sim.BusinessAt(site);
                if(grower==null) continue;
                long age=(day+offset+(Rng.StableHash(site)&int.MaxValue))%5;
                if(age>2 || age>day) continue;
                long cut=day-age;
                double yield=FarmLogistics.Drought(cut)?.62:FarmLogistics.Hazard(cut)!=""?.75:1;
                double scale=Math.Min(1.4,.7+grower.employeeIds.Count*.08+grower.upgradeLevel*.1);
                total+=(int)Math.Round(Capacity(item)*.06*scale*yield*(3-age)/3);
            }
            return total;
        }

        static readonly string[] ProducerSites={"fazenda_1","fazenda_2","fazenda_3"};

        public static double RegionalDemand(Simulation sim)
        {
            var buyer=sim.BusinessAt("supermarket");
            double sales=(buyer?.lastRevenue??0)/Math.Max(.1,sim.state.economy.priceIndex);
            return 1+Math.Min(.06,Math.Max(0,sales)/500000)+(IsWeekend(sim.Today)?.03:0);
        }

        static double Availability(Simulation sim,string item)
            =>(1-Pressure(sim,item))*(1-Math.Min(.14,RegionalHarvest(sim,item)/Capacity(item)));

        // Only part of a household basket is purchased directly from the cooperative.
        public static double BasketFactor(Simulation sim)
        {
            if(sim.state.farms.Count==0) return 1;
            double wholesale=.45*Availability(sim,"corn")+.3*Availability(sim,"soy")+
                .15*Availability(sim,"milk")+.1*Availability(sim,"mango");
            return .7+.3*wholesale*RegionalDemand(sim);
        }

        public static double Price(Simulation sim, string item)
        {
            int season = SeasonOf(sim.Today);
            var (price, peak, offset) = item switch {
                "eggs" => (27.0,3,1), "wool" => (18.5,1,3),
                "milk" => (3.85,1,8), "cheese" => (54.0,1,6),
                "flour" => (3.35,3,5), "juice" => (12.8,2,9),
                "corn" => (1.25, 3, 2), "soy" => (2.35, 1, 7),
                "mango" => (4.8, 2, 11), "pig" => (495.0, 4, 5),
                _ => Other(item)
            };
            var e = sim.state.economy;
            double demand = Math.Max(.7, Math.Min(1.3, 1 + e.growth - .5*e.unemployment + (1-e.phase)*.06));
            double daily = 1 + ((sim.Today*7 + offset)%17 - 8)*.01;
            return Math.Max(0,MathUtil.Round2(price * Availability(sim,item) * RegionalDemand(sim) * e.priceIndex * demand * daily * (peak == season ? .85 : 1.05)));
        }

        public static double Freight(Simulation sim,int kg,bool capital,string site="fazenda_1") =>
            FreightForKm(sim,kg,FarmLogistics.RoadKm(sim,site,capital,sim.Today));

        public static double FreightForKm(Simulation sim,int kg,int km)
        {
            if(kg<=0) return 0;
            int trucks = 1+(kg-1)/500;
            return Math.Max(0,sim.economy.Price(trucks * (8 + km*.32) + kg*(double)km*.0018));
        }
    }

    partial class FarmInteractions : ProviderBase
    {
        public FarmInteractions(Simulation sim) : base(sim) {}

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Object && t.objectType!="farm_plot" && t.objectType!="tractor") return;
            if (t.kind == TargetKind.Npc || TypeId(t.placeId) != "farm") return;
            into.Add(new InteractionOption { id="farm", label="Lote da cooperativa",
                detail="Plantio, pomar, porcos, leite e fretes", children=()=>Menu(t.placeId) });
        }

        List<InteractionOption> Menu(string site)
        {
            var list = new List<InteractionOption>();
            var plots = sim.state.farms;
            var p = plots.Find(x=>x.placeId==site && x.ownerId==sim.Player.id);
            long day = sim.Today;
            var prices=new Dictionary<string,double>();
            double Price(string key)
            {
                if(!prices.TryGetValue(key,out double value)) prices[key]=value=FarmMarket.Price(sim,key);
                return value;
            }
            int localKm=0,cityKm=0;
            int Distance(bool capital)
            {
                if(capital && cityKm==0) cityKm=FarmLogistics.RoadKm(sim,site,true,day);
                if(!capital && localKm==0) localKm=FarmLogistics.RoadKm(sim,site,false,day);
                return capital?cityKm:localKm;
            }
            double Fee(int kg,bool capital)=>FarmMarket.FreightForKm(sim,kg,Distance(capital));
            string section="Mercado e fretes";
            void Info(string name,string note)
            {
                var row=InteractionOption.Disabled(name,note);
                row.section=section;
                list.Add(row);
            }
            Info("Cotação local · "+FormatDay(day),
                $"Milho {Money(Price("corn"))}/kg · Soja {Money(Price("soy"))}/kg");
            Info("Frutas e animais",$"Manga {Money(Price("mango"))}/kg · Porco {Money(Price("pig"))}/cabeça");
            if (sim.world.DistrictId!=sim.world.DistrictOf(site)) { Info("Lote distante","Visite Willow Creek."); return list; }
            if (sim.PlayerAge < 18) { Info("Associação","A partir de 18 anos."); return list; }
            if (!sim.interactions.IsOpen(site)) { Info("Fechado","Volte entre 6h e 18h."); return list; }

            // Rebuild the quote when an option is invoked. A queued or double
            // tap cannot spend twice on a plot, harvest twice or sell stale stock.
            void Action(string key,string title,string detail,string verb,int minutes,double cost,
                        System.Action apply, double gross=0,double freight=0,int kg=0,double direct=0)
            {
                FarmShipment Delivery()=>FarmLogistics.Quote(p,sim.Now+(key=="harvest"?minutes:0),kg,key.EndsWith("_city"),day,
                    Distance(key.EndsWith("_city")));
                if(gross>0)
                {
                    var quote=Delivery();
                    detail+=" · "+quote.km+" km"+(quote.detour?" · oeste fechado":"")+" · "+quote.trucks+" veículo(s) · prazo "+(quote.due-sim.Now)+" min";
                }
                int version=p?.version??0;
                string id="farm_"+key;
                if(cost>0) detail+=" · "+Money(cost);
                bool affordable=sim.PlayerMoney>=cost;
                if(!affordable) detail+=" · saldo insuficiente";
                list.Add(new InteractionOption { id=id,section=section,label=title,detail=detail,progressVerb=verb,
                    enabled=affordable,execute=()=>{
                        var current=Menu(site).Find(o=>o.id==id);
                        if((p!=null && (p.version!=version || p.ownerId!=sim.Player.id)) || sim.Today!=day || current==null || !current.enabled || current.detail!=detail || current.label!=title)
                            return ActionResult.Fail("O lote ou a cotação mudou. Abra o celeiro novamente.");
                        bool cooperative=key=="cashcover" || key=="insurance" || key=="hire" || key=="train" || key=="buytractor" || key=="service";
                        if(cost>0 && !(cooperative
                            ? sim.economy.Transfer(sim.Player.accountId,sim.state.economy.worldAccountId,cost,title)
                            : sim.economy.PlayerPay(cost,site,title)))
                            return ActionResult.Fail("Saldo insuficiente.");
                        if(direct>0)
                        {
                            if(!sim.economy.Transfer(sim.state.economy.worldAccountId,sim.Player.accountId,direct,title))
                                return ActionResult.Fail("A feira não conseguiu pagar. O produto continua em estoque.");
                            p.fairDay=day;
                            p.revenue+=direct;
                            p.Entry(day,title,0,direct);
                        }
                        if(gross>0)
                        {
                            var load=Delivery();
                            load.label=title;
                            load.livestock=key.StartsWith("sell_pig");
                            load.gross=gross;
                            load.freight=freight;
                            p.transit.Add(load);
                        }
                        if(p!=null)
                        {
                            p.version++;
                            if(cost>0) p.Entry(day,title,cost);
                            if(key=="harvest" && gross==0) p.MoveCost("crop",p.crop);
                            else p.Allocate(key,cost);
                        }
                        apply();
                        if(key=="join" || key=="coop" || key=="fold" || key=="tree" || key=="cold" || key=="silo" || key=="breed" || key=="wean") sim.world.Reload();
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
                    ()=>{
                        var plot=new FarmPlot {placeId=site,ownerId=sim.Player.id,cornSeed=1,costs=fee};
                        plot.Entry(day,"Adesão",fee);
                        plots.Add(plot);
                    });
                return list;
            }
            string guide=p.Guide(day);
            if(guide!="") Info("Primeira entrega",guide);
            Info("Caixa do lote · "+Money(p.revenue-p.costs-p.freight),
                $"Vendas {Money(p.revenue)} · custos {Money(p.costs)} · frete {Money(p.freight)}");
            foreach(var load in p.transit) Info(load.Status(sim.Now)+" · "+load.label,FarmLogistics.Eta(load.due)+" · "+Money(load.gross-load.freight));
            for(int i=0;i<2;i++)
            {
                section=i==0?"Talhão oeste":"Talhão leste";
                North(p,i,(id,name,note,verb,time,cost,execute)=>Action(id,name,note,verb,time,cost,execute),Info);
            }
            section="Pomar";
            if(p.mango>0 && p.spoils>=0) Info("Mangas · "+p.mango+" kg","Primeiro vencimento em "+FormatDay(p.spoils));
            section="Lavoura";
            Info("Solo · "+p.fertility+"% de fertilidade",FarmLogistics.Forecast(day));
            Info("Talhão · "+p.fallowDays+" d de pousio",p.SoilDetail);
            if(!p.well)
                Action("well","Instalar poço, bomba e caixa","6 regas · capta chuva · energia por uso","Instalando",90,sim.economy.Price(155),()=>p.well=true);
            else
            {
                Info("Reservatório · "+p.reserve+" / "+p.TankSize+" regas",p.PumpReady?
                    "Bomba · "+(12-p.pumpUses)+" usos restantes":"Manutenção necessária · rede disponível");
                if(!p.PumpReady)
                    Action("repair","Revisar bomba","Recupera 12 usos","Revisando",35,sim.economy.Price(12),()=>p.pumpUses=0);
                if(p.PumpReady && p.reserve<p.TankSize)
                {
                    int doses=Math.Min(p.TankSize-p.reserve,12-p.pumpUses);
                    Action("pump","Encher reservatório",doses+" regas · energia","Bombeando",20,sim.economy.Price(2*doses),()=>{
                        p.pumpUses+=doses; p.reserve+=doses;
                    });
                }
                if(p.installed && !p.pivot)
                    Action("pivot","Instalar pivô e ampliar caixa","12 regas · reduz compactação do manejo manual","Instalando",95,sim.economy.Price(225),()=>{p.pivot=true;p.compaction=Math.Max(0,p.compaction-8);});
            }
            if(p.installed && !p.sprinkler)
                Action("auto","Ligar irrigação","Cobrança por dia seco cultivado","Regulando",5,0,()=>p.sprinkler=true);
            else if(!p.sprinkler)
                Action("sprinkler","Instalar irrigação automática","Até "+Money(sim.economy.Price(7))+" por dia seco de cultivo","Instalando",60,sim.economy.Price(110),()=>{p.installed=true;p.sprinkler=true;});
            else Action("manual","Desligar irrigação","Voltar ao controle manual","Regulando",5,0,()=>p.sprinkler=false);
            section="Equipe";
            if(!p.helper)
                Action("hire","Contratar ajudante da cooperativa","Ativação única · "+Money(sim.economy.Price(19))+" por dia trabalhado. Escolha as tarefas após contratar.","Assinando",15,sim.economy.Price(35),()=>p.helper=true);
            else
            {
                Info(p.trained?"Ajudante treinado":"Ajudante",Money(p.ShiftCost(sim))+" por dia com serviço · "+
                    (p.trained?"até duas tarefas":"uma tarefa · trato prioritário"));
                Action("delegate_feed",p.delegateFeed?"Suspender trato":"Delegar trato","Somente ração em reserva · sem compras automáticas","Organizando",5,0,()=>p.delegateFeed=!p.delegateFeed);
                Action("delegate_harvest",p.delegateHarvest?"Suspender colheita":"Delegar colheita","Milho e soja sem contrato · requer espaço no armazém","Organizando",5,0,()=>p.delegateHarvest=!p.delegateHarvest);
                if(!p.trained) Action("train","Treinar ajudante","Trato e colheita no mesmo dia · diária de "+Money(sim.economy.Price(27)),"Ensinando",60,sim.economy.Price(54),()=>p.trained=true);
                Action("dismiss","Encerrar contrato","Suspende as próximas diárias","Assinando",10,0,()=>p.helper=p.trained=p.delegateFeed=p.delegateHarvest=false);
            }
            section="Máquinas";
            if(p.tractorOwned)
            {
                Info("Trator próprio","Desgaste "+p.wear+"% · revisão obrigatória a 100%");
                if(p.wear>0)
                    Action("service","Revisar trator","Troca de óleo e peças","Revisando",40,sim.economy.Price(8+p.wear*.45),()=>p.wear=0);
                double value=sim.economy.Price(345-1.4*p.wear);
                Action("selltractor","Revender trator","Receber "+Money(value),"Assinando",25,0,()=>{
                    sim.economy.Transfer(sim.state.economy.worldAccountId,sim.Player.accountId,value,"Revenda do trator");
                    p.Entry(day,"Revenda do trator",0,value);
                    p.costs-=value;
                    p.tractorOwned=false;p.wear=0;
                });
            }
            else if(p.tractorUses==0)
                Action("buytractor","Comprar trator","Diesel por uso e revisão por desgaste","Assinando",30,sim.economy.Price(510),()=>p.tractorOwned=true);
            else Info("Trator reservado",p.tractorUses+" preparos restantes");
            section="Lavoura";
            if(p.crop=="")
            {
                if(!p.tilled)
                {
                    bool owned=p.tractorUses>0 || p.tractorOwned;
                    string rental=p.tractorOwned?"Diesel · desgaste +10%":owned?"Diesel · "+p.tractorUses+" usos restantes":"Aluguel e diesel";
                    if(p.tractorOwned && p.wear>=100) Info("Revisão necessária","Abra Máquinas para revisar o trator.");
                    else
                    Action("till","Dirigir trator",rental+" · +45 kg antes do ajuste do solo","Preparando",40,sim.economy.Price(owned?7:24),()=>{
                        p.tilled=true; p.compaction=Math.Min(80,p.compaction+(p.moisture>75?15:8));
                        if(p.tractorOwned) p.wear=Math.Min(100,p.wear+10);
                        else if(owned) p.tractorUses--;
                    });
                    if(!owned)
                        Action("lease","Reservar trator","Pacote de 8 preparos · diesel à parte","Contratando",15,sim.economy.Price(96),()=>p.tractorUses=8);
                }
                else Info("Solo preparado","Bônus ativo até a colheita");
                if(p.fertility<100)
                    Action("compost","Aplicar composto","Restaurar fertilidade para 100%","Adubando",35,p.compostBags>0?0:sim.economy.Price(24),()=>{if(p.compostBags>0)p.compostBags--;p.fertility=100;});
                void Sow(bool corn)
                {
                    string key=corn?"corn":"soy", name=corn?"milho":"soja";
                    int days=corn?3:4;
                    if((corn?p.cornSeed:p.soySeed)==0)
                        Action("buy_"+key,"Comprar sementes de "+name,"1 saco","Comprando",10,sim.economy.Price(corn?35:65),
                            ()=>{if(corn)p.cornSeed++;else p.soySeed++;});
                    else
                    {
                        void Plant()
                        {
                            if(corn)p.cornSeed--;else p.soySeed--;
                            if(p.lastCrop!="" && p.lastCrop!=key) p.fertility=Math.Min(100,p.fertility+16);
                            p.ResetSeason();p.crop=key;p.harvest=day+days;p.care=0;p.watered=-1;
                        }
                        Action("sow_"+key,"Semear "+name,$"1 saco · {days} dias","Semeando",50,0,Plant);
                        if(!p.tractorOwned || p.wear<100)
                            Action("planter_"+key,"Plantadeira · "+name,"1 saco · "+days+" dias · "+
                                (p.tractorOwned?"engate e diesel":"aluguel com trator e diesel"),"Plantando",20,sim.economy.Price(p.tractorOwned?8:21),()=>{
                                Plant();
                                if(p.tractorOwned) p.wear=Math.Min(100,p.wear+7);
                            });
                    }
                }
                Sow(true); Sow(false);
            }
            else
            {
                bool corn=p.crop=="corn";
                string name=corn?"milho":"soja";
                int kg=p.Yield;
                if(day<p.harvest)
                {
                    if(p.inspected!=day)
                        Action("inspect","Inspecionar folhas","Identifica pragas e permite pedir assistência","Inspecionando",15,0,()=>p.inspected=day);
                    if(p.inspected==day) Info("Inspeção",p.pests>0?"Infestação · nível "+p.pests:"Sem focos ativos");
                    if(!p.protectedCrop && p.pests==0)
                        Action("protect","Prevenir pragas","Protege as plantas até a colheita","Aplicando",20,sim.economy.Price(8),()=>p.protectedCrop=true);
                    if(p.pests>0 && p.inspected==day)
                        Action("assist","Chamar agrônomo","Controla o foco sem recuperar perdas anteriores","Tratando",35,sim.economy.Price(18),()=>{p.pests=0;p.protectedCrop=true;});
                    if(!p.insured && p.claimPrice==0 && p.damage<60)
                    {
                        double cover=MathUtil.Round2(Price(p.crop)*.6);
                        if(cover>0) Action("cashcover","Seguro em dinheiro · "+name,
                            Money(cover)+"/kg perdido por geada ou granizo daqui em diante. A perda reduz a colheita.",
                            "Contratando",10,sim.economy.Price(8),()=>p.claimPrice=cover);
                        Action("insurance","Proteger "+name,"Cobre danos futuros de geada e granizo nesta safra","Contratando",10,sim.economy.Price(12),()=>p.insured=true);
                    }
                    if(p.forwardPrice==0)
                    {
                        double fixedPrice=MathUtil.Round2(Price(p.crop)*.96);
                        Action("forward","Venda antecipada · "+name,Money(fixedPrice)+"/kg · toda a safra à cooperativa local na colheita, com frete","Assinando",10,0,()=>p.forwardPrice=fixedPrice);
                    }
                }
                Info("Estimativa · "+kg+" kg",p.LossDetail+(p.insured?" · reposição ativa":p.claimPrice>0?" · cobertura "+Money(p.claimPrice)+"/kg":"")+(p.forwardPrice>0?" · contrato "+Money(p.forwardPrice)+"/kg":""));
                if(day>=p.harvest)
                {
                    double gross=MathUtil.Round2(p.forwardPrice*kg);
                    double fee=gross>0?Fee(kg,false):0;
                    bool contract=gross>fee;
                    if(!contract && p.Used+kg>p.Capacity)
                        Info("Armazém sem espaço","Venda ou processe grãos antes de colher.");
                    else Action("harvest","Colher "+name,kg+" kg"+(contract?" · contrato local · líquido "+Money(gross-fee):""),"Colhendo",60,0,()=>{
                        if(contract) FarmMarket.RecordSale(sim,p.crop,kg);
                        p.FinishGrain(contract);
                    },contract?gross:0,fee,kg);
                }
                else if(day!=p.watered && FarmLogistics.Rain(day))
                    Info("Chuva · "+name,"Irrigação natural ao fim do dia · colheita em "+(p.harvest-day)+" d");
                else if(day!=p.watered)
                    Action("water","Irrigar "+name,"+30 kg · colheita em "+(p.harvest-day)+" d","Irrigando",25,p.WaterFee(sim),
                        ()=>p.UseWater(day));
                else Info("Lavoura irrigada · "+kg+" kg","Colheita em "+(p.harvest-day)+" d");
            }
            section="Pomar";
            if(p.fruit<0)
                Action("tree","Plantar mangueira","Primeira safra em 6 dias","Plantando",45,sim.economy.Price(95),()=>p.fruit=day+6);
            else if(day>=p.fruit && p.Used+36>p.Capacity) Info("Armazém cheio","Libere espaço para 36 kg.");
            else if(day>=p.fruit)
                Action("pick","Colher mangas","36 kg · nova safra em 5 dias","Colhendo",30,0,()=>{p.mango+=36;p.fruit=day+5;p.mangoExpiry.Add(day+(p.coldStore?7:3));});
            else Info("Pomar","Mangas em "+(p.fruit-day)+" d");
            section="Aves e ovelhas";
            if(!p.coop)
                Action("coop","Montar galinheiro","Seis poedeiras · uma dúzia a cada dois tratos","Montando",50,sim.economy.Price(155),()=>p.coop=true);
            else
            {
                Info("Seis poedeiras",p.layingDays+"/2 tratos · "+p.eggs.Count+" dúzia(s) no estoque");
                if(p.layingDays==2)
                {
                    if(p.Used>=p.Capacity) Info("Sem espaço","Libere 1 kg para a caixa de ovos");
                    else Action("collect_eggs","Recolher ovos","Uma dúzia · validade de 5 dias","Coletando",10,0,()=>{
                        p.eggs.Add(day+5); p.layingDays=0;
                    });
                }
                else if(day!=p.hensFed)
                    Action("feed_hens","Tratar galinhas",p.corn>=2?"Usar 2 kg de milho e água":"Comprar grãos e repor água","Alimentando",10,
                        p.corn>=2?0:sim.economy.Price(4),()=>{
                            if(p.corn>=2) p.corn-=2;
                            p.hensFed=day;p.layingDays++;
                        });
            }
            if(!p.fold)
                Action("fold","Construir aprisco","Duas ovelhas · 6 kg de lã a cada três tratos","Montando",60,sim.economy.Price(345),()=>p.fold=true);
            else
            {
                Info("Duas ovelhas",p.fleece+"/3 tratos · "+p.wool+" kg de lã");
                if(p.fleece==3)
                {
                    if(p.Used+6>p.Capacity) Info("Sem espaço","Libere 6 kg para a lã");
                    else Action("shear","Tosquiar ovelhas","Guardar 6 kg de lã","Tosquiando",35,0,()=>{p.wool+=6;p.fleece=0;});
                }
                else if(day!=p.sheepFed)
                    Action("graze","Levar ao pasto","Água e suplemento mineral · feno extra em seca","Cuidando",20,
                        sim.economy.Price(FarmLogistics.Drought(day)?14:6),()=>{p.sheepFed=day;p.fleece++;});
            }
            section="Criação";
            Info("Baia · "+p.pigs+"/2 animais","Higiene "+p.hygiene+"% · "+p.meals+" porções em reserva · "+p.compostBags+" sacos de composto");
            if(p.hygiene<100)
                Action("clean_pen","Limpar baia","Recolher resíduos para compostagem","Limpando",20,0,()=>{
                    p.manure+=100-p.hygiene;p.hygiene=100;
                });
            if(p.manure>=64)
                Action("recycle","Compostar resíduos","Quatro dias de criação → 1 saco","Compostando",25,0,()=>{
                    p.manure-=64;p.compostBags++;
                });
            if(p.corn>=16 && p.soy>=4)
                Action("mill_meal","Moer e misturar ração","16 kg de milho e 4 kg de soja → uma porção para dois","Misturando",15,0,()=>{
                    p.corn-=16;p.soy-=4;p.Produce("meals",1,day);
                });
            if(p.litterDue>=0)
            {
                if(day<p.litterDue) Info("Maternidade da cooperativa","Nascimento em "+(p.litterDue-day)+" d");
                else if(day<p.litterDue+2) Info("Dois leitões nascidos","Desmame em "+(p.litterDue+2-day)+" d");
                else if(p.pigs>0) Info("Leitões desmamados","Venda o par adulto para liberar a baia.");
                else Action("wean","Receber dois leitões desmamados","Transferência da maternidade","Alojando",30,0,()=>{
                    p.StockPen(day);foreach(var pig in p.herd) pig.born=p.litterDue;
                    p.litterDue=-1;p.MoveCost("nursery","pig");
                });
            }
            if(p.pigs==0 && p.litterDue<0)
                Action("piglets","Comprar dois leitões","Engorda em 4 dias de trato","Alojando leitões",30,sim.economy.Price(360),()=>p.StockPen(day));
            if(p.pigs>0)
            {
                for(int i=0;i<p.herd.Count;i++)
                {
                    var a=p.herd[i];
                    Info($"Animal {i+1} · {a.kg} kg · {day-a.born} d · bem-estar {a.Welfare(p.hygiene)}%",
                        $"Saúde {a.health}% · fome {a.hunger}% · sede {a.thirst}%");
                }
                if(p.herd.Exists(a=>a.thirst>0))
                    Action("trough","Encher bebedouro","Água para os dois animais","Abastecendo",10,0,()=>p.herd.ForEach(a=>a.thirst=0));
                if(p.herd.Exists(a=>a.health<100))
                    Action("vet","Chamar veterinário","Recuperar a saúde do par","Examinando",35,sim.economy.Price(48),()=>p.herd.ForEach(a=>a.health=100));
                if(p.feeds==4)
                {
                    Info("Porcos prontos · "+p.LiveWeight+" kg","Abra Mercado e fretes para despachar.");
                    if(p.litterDue<0 && p.herd.TrueForAll(a=>a.health>=80))
                        Action("breed","Reprodução assistida","Maternidade do lote · 4 dias até o parto e 2 até o desmame","Registrando",25,sim.economy.Price(195),()=>p.litterDue=day+4);
                }
                if(day==p.fed) Info("Dois porcos alimentados",p.feeds+"/4 tratos · volte amanhã");
                else if(p.feeds<4 || p.herd.Exists(a=>a.hunger>0))
                {
                    string note=p.feeds+"/4 tratos · inclui água";
                    if(p.meals>0) Action("use_meal","Servir ração da reserva",note,"Alimentando",25,0,()=>{p.Consume("meals",1,day);p.FeedPen(day);});
                    if(p.corn>=20) Action("feed","Usar 20 kg de milho",note,"Alimentando",25,0,
                        ()=>{p.corn-=20;p.FeedPen(day);});
                    Action("ration","Comprar e servir ração",note,"Alimentando",25,MathUtil.Round2(Price("corn")*27),()=>p.FeedPen(day));
                }
            }
            section="Lavoura";
            if(p.corn>=20 && p.cornSeed==0)
                Action("seed_corn","Separar sementes de milho","20 kg → 1 saco","Selecionando grãos",20,0,
                    ()=>{p.corn-=20;p.cornSeed++;});
            if(p.soy>=20 && p.soySeed==0)
                Action("seed_soy","Separar sementes de soja","20 kg → 1 saco","Selecionando grãos",20,0,
                    ()=>{p.soy-=20;p.soySeed++;});
            section="Leiteria";
            if(!p.dairy)
                Action("cow","Comprar vaca leiteira","Inclui pasto e uso da ordenhadeira · até 20 L por dia","Registrando",40,sim.economy.Price(540),()=>p.dairy=true);
            else
            {
                Info(p.milked==day?"Ordenha concluída":p.cowFed==day?"Pronta para ordenha":"Vaca aguardando trato",
                    "Leite "+p.Milk+" L · queijo "+p.Cheese+" kg");
                if(p.cowFed!=day)
                {
                    if(p.corn>=5)
                        Action("cow_corn","Servir milho e água","5 kg de milho do lote","Alimentando",15,0,()=>{p.corn-=5;p.cowFed=day;});
                    Action("cow_meal","Comprar ração e servir água","Um trato por dia","Alimentando",15,MathUtil.Round2(Price("corn")*7),()=>p.cowFed=day);
                }
                else if(p.milked!=day && p.Used+20>p.Capacity) Info("Armazém cheio","Libere espaço para 20 L.");
                else if(p.milked!=day)
                    Action("milk","Ordenhar","20 L · validade de "+(p.coldStore?3:1)+" dia(s)","Ordenhando",25,0,()=>{
                        p.milked=day;
                        p.milkExpiry.Add(day+(p.coldStore?3:1));
                    });
                if(p.Milk>0)
                    Action("cheese","Produzir queijo","20 L mais antigos → 2 kg · validade de 10 dias","Preparando",45,sim.economy.Price(12),()=>{
                        p.milkExpiry.RemoveAt(0);
                        p.cheeseExpiry.Add(day+10);
                    });
                if(p.Milk>0) Info("Leite · "+Money(Price("milk"))+"/L","Primeiro vencimento em "+FormatDay(p.milkExpiry[0]));
                if(p.Cheese>0) Info("Queijo · "+Money(Price("cheese"))+"/kg","Primeiro vencimento em "+FormatDay(p.cheeseExpiry[0]));
            }
            section="Armazém e produção";
            if((p.fruit>=0 || p.dairy || p.fields.Count>0) && !p.coldStore)
                Action("cold","Instalar câmara fria","Manga de 3 para 7 dias · leite de 1 para 3 dias","Instalando",60,sim.economy.Price(160),()=>{
                    p.coldStore=true;
                    foreach(var lot in p.batches) if(lot.expires>=0) lot.expires+=4;
                    foreach(var lot in p.processed) if(lot.item=="juice") lot.expires+=4;
                    for(int i=0;i<p.mangoExpiry.Count;i++) p.mangoExpiry[i]+=4;
                    for(int i=0;i<p.milkExpiry.Count;i++) p.milkExpiry[i]+=2;
                });
            Info("Armazém · "+p.Used+" / "+p.Capacity+" kg","Cada litro ocupa uma unidade de capacidade.");
            foreach(var lot in p.batches)
                Info(CropSpec.Get(lot.item).name+" · "+lot.kg+" kg · "+FormatDay(lot.harvested),
                    "Qualidade "+lot.quality+"% · umidade "+lot.humidity+"%"+(lot.expires<0?"":" · vence "+FormatDay(lot.expires)));
            foreach(var spec in CropSpec.All)
            {
                if(spec.regrow>0 || p.Stored(spec.id)<10 || (p.seedBags.TryGetValue(spec.id,out int bags) && bags>0)) continue;
                Action("keep_"+spec.id,"Guardar sementes de "+spec.name,"10 kg para um novo plantio","Ensacando",15,0,()=>{
                    p.MoveCost(spec.id,spec.id+"Seed",10,p.Stored(spec.id));
                    p.TakeFieldStock(spec.id,10);
                    p.seedBags[spec.id]=1;
                });
            }
            if(!p.silo)
                Action("silo","Instalar silo","Capacidade total de 2.400 kg","Ampliando",75,sim.economy.Price(340),()=>p.silo=true);
            if(p.mill)
            {
                var loan=sim.state.credit.loans.Find(q=>q.kind=="rural" && q.placeId==site);
                if(loan!=null) Info("Moinho em garantia",Money(loan.balance)+" · "+loan.left+" parcelas restantes");
                else
                {
                    var quote=sim.bank.RuralQuote(p);
                    bool available=sim.bank.CanFinance(p);
                    string detail=Money(quote.balance)+" · 4 parcelas de "+Money(quote.installment)+" · juros de "+
                        (100*quote.rate).ToString("0.0")+"% por estação · após 3 atrasos o banco toma o moinho e abate seu valor da dívida.";
                    list.Add(new InteractionOption {id="farm_credit",section=section,label="Crédito rural",progressVerb="Assinando",
                        detail=available?detail:"Regularize as parcelas em atraso no banco.",enabled=available,execute=()=>{
                            if(!available || sim.Today!=day || !sim.interactions.IsOpen(site) || sim.world.DistrictId!=sim.world.DistrictOf(site))
                                return ActionResult.Fail("Reabra a cooperativa para renovar a proposta.");
                            return sim.bank.FinanceFarm(p,quote);
                        }});
                }
            }
            if(!p.mill)
                Action("mill","Instalar moinho","Transforma 50 kg de milho em 38 kg de fubá","Instalando",60,sim.economy.Price(185),()=>p.mill=true);
            else if(p.corn>=50)
                Action("grind","Moer 50 kg de milho","38 kg de fubá · energia e embalagem","Moendo",45,sim.economy.Price(14),()=>{p.corn-=50;p.Produce("flour",38,day);});
            if(p.fruit>=0 && !p.press)
                Action("press","Instalar prensa","Conserva a produção como suco pasteurizado","Instalando",60,sim.economy.Price(220),()=>p.press=true);
            else if(p.press && p.mango>=36 && p.mangoExpiry.Count>0)
                Action("juice","Processar mangas","36 kg mais antigos → 24 litros de suco · energia e garrafas","Engarrafando",55,sim.economy.Price(32),()=>{
                    p.mango-=36;p.mangoExpiry.RemoveAt(0);p.Produce("juice",24,day);
                });
            section="Feira do sábado";
            bool fair=Weekday(day)==5 && p.fairDay!=day && MinuteOfDay(sim.Now)<=11*60;
            if(fair) Info("Banca da cooperativa","Escolha um produto por lote. Venda em uma hora, sem frete, com 18% sobre a cotação local.");
            else Info("Próxima feira",FormatDay(day+(Weekday(day)==5?7:(12-Weekday(day))%7))+" · chegue entre 6h e 11h");
            void Fair(string id,string label,int amount,int total,System.Action take)
            {
                if(!fair || amount<=0 || total<amount) return;
                double direct=MathUtil.Round2(Price(id)*amount*1.18);
                if(direct<=0) return;
                Action("fair_"+id,label,Money(direct)+" · direto ao consumidor","Atendendo",60,0,()=>{
                    FarmMarket.RecordSale(sim,id,amount);
                    p.MoveCost(id,null,amount,total);
                    take();
                },direct:direct);
            }
            Fair("eggs","Ovos · 1 dúzia",1,p.eggs.Count,()=>p.eggs.RemoveAt(0));
            Fair("cheese","Queijo · 2 kg",2,p.Cheese,()=>p.cheeseExpiry.RemoveAt(0));
            Fair("juice","Suco · 12 L",12,p.juice,()=>p.Consume("juice",12,day));
            Fair("flour","Fubá · 10 kg",10,p.flour,()=>p.Consume("flour",10,day));
            section="Mercado e fretes";
            var route=FarmShipment.Next(p,sim.Now);
            if(route!=null)
            {
                long eta=route.due;
                list.Add(new InteractionOption {id="farm_route",section=section,label="Acompanhar entrega",
                    detail=route.label+" · "+route.trucks+" veículo(s) · avançar até "+FarmLogistics.Eta(eta),
                    progressVerb="Acompanhando o frete",enabled=true,execute=()=>{
                        if(p.ownerId!=sim.Player.id || route.due!=eta || FarmShipment.Next(p,sim.Now)!=route ||
                           sim.world.DistrictOf(site)!=sim.world.DistrictId)
                            return ActionResult.Fail("A entrega mudou. Consulte a cooperativa.");
                        sim.time.Advance((int)(eta-sim.Now));
                        return p.transit.Contains(route)
                            ?ActionResult.Ok("Pagamento pendente. Consulte a transportadora.")
                            :ActionResult.Ok("Entrega concluída · "+Money(route.gross-route.freight)+" · recibo na cooperativa");
                    }});
            }
            // Reuse the individual lot quotes and FIFO callbacks. Only complete,
            // compatible batches may share the same vehicle.
            var loads=new Dictionary<string,List<(string id,int amount,double value,System.Action take)>>();
            void Sell(string item,string name,int count,System.Action empty,double factor=1,int available=0)
            {
                if(count<=0)return;
                bool partialLoad=available>count;
                int total=partialLoad?available:count;
                double basis=p.Cost(item)*count/total;
                if(!partialLoad)
                {
                    string group=item switch {
                        "milk" or "cheese" or "juice"=>"cold",
                        "banana" or "orange" or "grape" or "greens" or "mango"=>"fresh",
                        "corn" or "soy" or "wheat" or "coffee" or "flour"=>"dry",
                        _=>""
                    };
                    if(group!="")
                    {
                        if(!loads.TryGetValue(group,out var parts))
                            loads[group]=parts=new List<(string,int,double,System.Action)>();
                        parts.Add((item,count,Price(item)*count*factor,empty));
                    }
                }
                foreach(bool capital in new[]{false,true})
                {
                    double gross=MathUtil.Round2(Price(item)*count*factor*(capital?1.34:1));
                    double fee=Fee(item=="pig"?p.LiveWeight:count,capital);
                    string label=name+" · "+count+(item=="eggs"?" dúzia(s)":item=="pig"?" un.":(item=="juice" || item=="milk")?" L":" kg")+" → "+(capital?"Northvale":"Willow Creek");
                    string note=$"{Money(gross)} − frete {Money(fee)} = {Money(gross-fee)}";

                    if(gross>fee) note+=" · líquido "+Money((gross-fee)/count)+FarmMarket.Unit(item);
                    if(gross>fee) note+=" · margem direta "+Money((gross-fee-basis)/count)+FarmMarket.Unit(item);
                    if(gross<=fee) Info(label,note);
                    else Action("sell_"+item+(partialLoad?"_part":"")+(capital?"_city":""),label,note,"Despachando",30,0,()=>{
                        FarmMarket.RecordSale(sim,item,count);
                        p.MoveCost(item,null,count,total);
                        empty();
                    },gross,fee,item=="pig"?p.LiveWeight:count);
                }
            }
            foreach(var spec in CropSpec.All)
            {
                int amount=p.Stored(spec.id);
                if(amount==0) continue;
                void Offer(int kg)
                {
                    int left=kg;
                    double premium=0;
                    foreach(var lot in p.batches)
                    {
                        if(lot.item!=spec.id) continue;
                        int take=Math.Min(lot.kg,left);
                        premium+=take*(lot.quality-80-(lot.humidity>18?5:0));
                        left-=take;
                        if(left==0) break;
                    }
                    Sell(spec.id,spec.name+(kg<amount?" parcial":""),kg,()=>p.TakeFieldStock(spec.id,kg),1+premium/(kg*100),amount);
                }
                Offer(amount);
                if(amount>=2) Offer(Portion(amount));
            }
            void Lots(string id,string name,List<long> dates,int size)
            {
                if(dates.Count==0) return;
                int amount=dates.Count*size;
                void Remove(int n)
                {
                    dates.RemoveRange(0,n);
                    if(id=="mango") p.mango-=n*size;
                }
                Sell(id,name,amount,()=>Remove(amount/size));
                if(dates.Count>=2)
                {
                    int n=Math.Max(1,Portion(amount)/size);
                    Sell(id,name+" parcial",n*size,()=>Remove(n),1,amount);
                }
            }
            Lots("eggs","Ovos",p.eggs,1);
            Sell("wool","Lã",p.wool,()=>p.wool=0);
            Lots("milk","Leite",p.milkExpiry,20);
            Lots("cheese","Queijo",p.cheeseExpiry,2);
            Lots("mango","Mangas",p.mangoExpiry,36);
            void Processed(string id,string name,int amount)
            {
                Sell(id,name,amount,()=>p.Consume(id,amount,day));
                if(amount>=2)
                {
                    int part=Portion(amount);
                    Sell(id,name+" parcial",part,()=>p.Consume(id,part,day),1,amount);
                }
            }
            Processed("flour","Fubá",p.flour);
            Processed("juice","Suco de manga",p.juice);
            Sell("corn","Milho",p.corn,()=>p.corn=0);
            Sell("soy","Soja",p.soy,()=>p.soy=0);
            // Keep one full truck if possible, otherwise offer half the grain stock.
            int Portion(int kg)=>kg>500?500:kg/2;
            if(p.corn>=2)
            {
                int kg=Portion(p.corn);
                Sell("corn","Milho parcial",kg,()=>p.corn-=kg,1,p.corn);
            }
            if(p.soy>=2)
            {
                int kg=Portion(p.soy);
                Sell("soy","Soja parcial",kg,()=>p.soy-=kg,1,p.soy);
            }
            if(p.corn>0 && p.soy>0)
            {
                int corn=p.corn,soy=p.soy;
                foreach(bool city in new[]{false,true})
                {
                    double gross=MathUtil.Round2((Price("corn")*corn+Price("soy")*soy)*(city?1.34:1));
                    double fee=Fee(corn+soy,city);
                    string label=$"Milho {corn} kg + soja {soy} kg → "+(city?"Northvale":"Willow Creek");
                    string note=Money(gross)+" − frete "+Money(fee)+" = "+Money(gross-fee)+
                        " · margem total "+Money(gross-fee-p.Cost("corn")-p.Cost("soy"));
                    if(gross<=fee) Info(label,note);
                    else Action("sell_grains"+(city?"_city":""),label,note,"Despachando",30,0,()=>{
                        FarmMarket.RecordSale(sim,"corn",corn);
                        FarmMarket.RecordSale(sim,"soy",soy);
                        p.MoveCost("corn",null);p.MoveCost("soy",null);
                        p.corn=p.soy=0;
                    },gross,fee,corn+soy);
                }
            }
            foreach(var pair in loads)
            {
                var parts=pair.Value;
                if(parts.Count<2 || (pair.Key=="dry" && parts.Count==2 && p.corn>0 && p.soy>0)) continue;
                int weight=0;
                double value=0,basis=0;
                string manifest="";
                foreach(var part in parts)
                {
                    weight+=part.amount;
                    value+=part.value;
                    basis+=p.Cost(part.id);
                    if(manifest!="") manifest+=", ";
                    manifest+=FarmMarket.Products[part.id]+" "+part.amount+FarmMarket.Unit(part.id).Substring(1);
                }
                string name=pair.Key=="cold"?"Refrigerados":pair.Key=="fresh"?"Hortifruti":"Carga seca";
                foreach(bool city in new[]{false,true})
                {
                    double gross=MathUtil.Round2(value*(city?1.34:1));
                    double fee=Fee(weight,city);
                    string label=name+" · "+weight+" kg → "+(city?"Northvale":"Willow Creek");
                    string note=manifest+" · frete "+Money(fee)+" · líquido "+Money(gross-fee)+" · margem "+Money(gross-fee-basis);
                    if(gross<=fee) Info(label,note);
                    else Action("sell_mix_"+pair.Key+(city?"_city":""),label,note,"Despachando",30,0,()=>{
                        foreach(var part in parts)
                        {
                            FarmMarket.RecordSale(sim,part.id,part.amount);
                            p.MoveCost(part.id,null);
                            part.take();
                        }
                    },gross,fee,weight);
                }
            }
            if(p.feeds==4) Sell("pig","Porcos",p.pigs,()=>{p.herd.Clear();p.pigs=0;p.feeds=0;},p.LiveWeight/220.0);
            return list;
        }
    }
}
