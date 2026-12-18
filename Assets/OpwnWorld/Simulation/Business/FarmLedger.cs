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

        public List<FarmEntry> seasons=new List<FarmEntry>();

        void Accumulate(FarmEntry entry)
        {
            long start=SeasonIndex(entry.day)*DaysPerSeason;
            var summary=seasons.Find(e=>e.day==start);
            if(summary==null)
            {
                summary=new FarmEntry {day=start};
                seasons.Add(summary);
                if(seasons.Count>8) seasons.RemoveAt(0);
            }
            summary.gross+=entry.gross;
            summary.freight+=entry.freight;
            summary.cost+=entry.cost;
        }

        public void RestoreSeasons()
        {
            // Older saves retain only the last 80 entries.
            if(seasons.Count==0) foreach(var entry in history) Accumulate(entry);
        }

        public void Entry(long day,string label,double cost,double gross=0,double fee=0)
        {
            RestoreSeasons();
            history.Add(new FarmEntry {day=day,label=label,cost=cost,gross=gross,freight=fee});
            Accumulate(history[history.Count-1]);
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
                case "planter_corn": case "planter_soy": MoveCost(key.Substring(8)+"Seed","crop"); Add("crop"); break;
                case "sow_corn": case "sow_soy": MoveCost(key.Substring(4)+"Seed","crop"); break;
                case "lease": Add("tractor"); break;
                case "till": if(tractorUses>0) MoveCost("tractor","crop",1,tractorUses); Add("crop"); break;
                case "pump": case "repair": case "water": case "cashcover": case "insurance": case "compost": case "protect": case "assist": Add("crop"); break;
                case "harvest": MoveCost("crop",forwardPrice*Yield>0?null:crop); break;
                case "feed_hens": if(corn>=2) MoveCost("corn","hens",2,corn); else Add("hens"); break;
                case "collect_eggs": MoveCost("hens","eggs"); break;
                case "graze": Add("fleece"); break;
                case "shear": MoveCost("fleece","wool"); break;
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
            if(firstDelivery) return "";
            if(transit.Count>0) return "4/4 · Aguarde o pagamento em "+FarmLogistics.Eta(transit[0].due);
            if(Stored()+corn+soy+Milk+Cheese+mango+flour+juice+wool+eggs.Count>0 || feeds==4) return "3/4 · Compare destinos em Mercado e fretes e despache sua produção.";
            if(crop=="") return cornSeed>0?"1/4 · Abra Lavoura e semeie o milho do kit inicial.":"1/4 · Abra Lavoura e escolha uma semente.";
            if(harvest<=today) return "2/4 · Colha a safra em Lavoura.";
            return "2/4 · Colheita em "+FormatDay(harvest)+(forwardPrice>0?" com envio automático.":" · irrigue nos dias secos.");
        }

        public UiPage FieldMap(Simulation sim)
        {
            var page=new UiPage {title="Mapa dos talhões",subtitle=sim.content.PlaceName(placeId)};
            page.Header("Norte · toque em um terreno");
            var map=new UiItem {kind=UiKind.FieldMap,parcels=new UiItem[2]};
            for(int i=0;i<2;i++)
            {
                int index=i;
                var field=fields.Find(f=>f.index==index);
                string side=i==0?"Oeste":"Leste";
                var spec=field==null || field.crop==""?null:CropSpec.Get(field.crop);
                bool ready=spec!=null && field.ready<=sim.Today;
                var parcel=new UiItem {title=side,value=spec?.name??(field==null?"Disponível":"Em pousio"),
                    detail=spec==null?"560 m²":ready?"Colher":(field.ready-sim.Today)+" d",
                    bar=spec==null?-1:ready?1:0};
                parcel.onTap=()=>{
                    var details=new UiPage {title="Talhão "+side.ToLowerInvariant(),subtitle="560 m² · "+sim.content.PlaceName(placeId)};
                    if(field==null)
                    {
                        details.Row("Compra",Money(sim.economy.Price(475)));
                        details.Row("14 dias",Money(sim.economy.Price(95)));
                    }
                    else
                    {
                        details.Row("Posse",field.Owned?"Próprio":"Arrendado",field.Owned?"":"Vence em "+FormatDay(field.leaseEnd));
                        if(spec!=null)
                        {
                            int kg=(2-field.parts)*field.Portion(spec);
                            details.Row(spec.name,kg+" kg estimados",ready?"Pronto para colher":FormatDay(field.ready));
                            details.Stat("Qualidade",field.quality/100f,field.quality+"%");
                            details.Row("Água",field.watered==sim.Today?"Regado":FarmLogistics.Rain(sim.Today)?"Chuva":ready?"Encerrado":"Regar hoje");
                            details.Row("Armazém",(Capacity-Used)+" kg livres","Primeira carga de "+field.Portion(spec)+" kg");
                        }
                        else details.Text(field.prepared?"Terra preparada para plantar.":"Sem cultura. O preparo é opcional.");
                    }
                    details.Text("Para agir, vá ao celeiro e abra Talhão "+side.ToLowerInvariant()+".");
                    return details;
                };
                map.parcels[i]=parcel;
            }
            page.items.Add(map);
            page.Header("Sul · celeiro e criação");
            page.Row("Canteiro",crop==""?"Livre":FarmMarket.Products[crop],crop==""?SoilDetail:Yield+" kg · "+FormatDay(harvest));
            page.Row("Baia",pigs+" porcos",litterDue>=0?"Maternidade ocupada":"");
            return page;
        }

        public UiPage Planner(Simulation sim)
        {
            var page=new UiPage {title="Agenda rural",subtitle=sim.content.PlaceName(placeId)+" · "+FormatDay(sim.Today)};
            var dates=new SortedDictionary<long,List<string>>();
            void Mark(long day,string task)
            {
                if(day<sim.Today) day=sim.Today;
                if(!dates.TryGetValue(day,out var tasks)) dates[day]=tasks=new List<string>();
                if(!tasks.Contains(task)) tasks.Add(task);
            }
            long saturday=sim.Today+(12-Weekday(sim.Today))%7;
            if(saturday==sim.Today && (fairDay==sim.Today || MinuteOfDay(sim.Now)>660)) saturday+=7;
            Mark(saturday,"Feira · chegar entre 6h e 11h com ovos, queijo, suco ou fubá");
            if(crop!="") Mark(harvest,"Colher "+FarmMarket.Products[crop]);
            if(fruit>=0) Mark(fruit,"Colher mangas");
            if(pigs>0 && fed<sim.Today && (feeds<4 || herd.Exists(a=>a.hunger>0))) Mark(sim.Today,"Tratar os porcos");
            if(hygiene<40) Mark(sim.Today,"Limpar a baia");
            if(litterDue>=0)
            {
                if(litterDue>=sim.Today) Mark(litterDue,"Parto na cooperativa");
                Mark(litterDue+2,pigs>0?"Liberar a baia para o desmame":"Receber os leitões");
            }
            if(dairy && milked<sim.Today) Mark(sim.Today,cowFed<sim.Today?"Alimentar a vaca e ordenhar":"Ordenhar");
            if(well && !PumpReady) Mark(sim.Today,"Fazer manutenção da bomba");
            foreach(var load in transit) Mark(DayIndex(load.awaitingCarrier?load.due+MinutesPerDay:load.due),"Receber "+Money(load.gross-load.freight)+" · "+load.label);
            foreach(var lot in processed) Mark(lot.expires-1,"Último dia · "+lot.Label+" · "+lot.Quantity);
            if(coop && (layingDays==2 || hensFed<sim.Today)) Mark(sim.Today,layingDays==2?"Recolher ovos":"Tratar galinhas");
            if(fold && (fleece==3 || sheepFed<sim.Today)) Mark(sim.Today,fleece==3?"Tosquiar ovelhas":"Levar ovelhas ao pasto");
            foreach(var d in eggs) Mark(d-1,"Último dia dos ovos");
            foreach(var d in milkExpiry) Mark(d-1,"Último dia do leite");
            foreach(var d in cheeseExpiry) Mark(d-1,"Último dia do queijo");
            foreach(var d in mangoExpiry) Mark(d-1,"Último dia das mangas");
            foreach(var batch in batches)
                if(batch.expires>=0) Mark(batch.expires-1,"Último dia de "+CropSpec.Get(batch.item).name);
            page.Header("Terrenos atrás do celeiro");
            for(int i=0;i<2;i++)
            {
                var field=fields.Find(f=>f.index==i);
                string side=i==0?"Oeste":"Leste";
                if(field==null) {page.Row(side,"Disponível","Comprar ou arrendar 560 m²");continue;}
                string plant=field.crop==""?"Terra livre":CropSpec.Get(field.crop).name;
                page.Row(side,plant,field.Owned?"Terra própria":"Arrendamento até "+FormatDay(field.leaseEnd));
                if(field.crop!="") Mark(field.ready,"Colher "+plant+" · "+side);
                if(!field.Owned) Mark(field.leaseEnd-1,"Último dia para renovar · "+side);
            }
            var loan=sim.state.credit.loans.Find(l=>l.kind=="rural" && l.placeId==placeId);
            if(loan!=null)
            {
                page.Row("Próxima parcela",Money(loan.installment),"Fechamento da estação");
                if(sim.PlayerMoney<loan.installment) page.Text("Faltam "+Money(loan.installment-sim.PlayerMoney)+" para cobrir a parcela.");
            }
            double reserve=loan?.installment??0;
            if(helper && (delegateFeed || delegateHarvest))
            {
                reserve+=ShiftCost(sim);
                page.Row("Próxima diária",Money(ShiftCost(sim)),"Somente se houver trabalho");
            }
            foreach(var field in fields)
                if(!field.Owned && field.leaseEnd<=sim.Today+DaysPerSeason)
                    reserve+=sim.economy.Price(95);
            if(!FarmLogistics.Rain(sim.Today))
            {
                double irrigation=crop!="" && harvest>sim.Today && watered!=sim.Today?WaterFee(sim):0;
                foreach(var field in fields)
                    if(field.crop!="" && field.ready>sim.Today && field.watered!=sim.Today)
                        irrigation+=sim.economy.Price(7);
                if(irrigation>0)
                {
                    page.Row("Regas de hoje",Money(irrigation),"Estimativa para os cultivos em crescimento");
                    reserve+=irrigation;
                }
            }
            if(reserve>0)
            {
                page.Row("Reserva sugerida",Money(reserve),"Regas, parcela, uma diária autorizada e renovações nos próximos "+DaysPerSeason+" dias");
                if(reserve>sim.PlayerMoney) page.Text("Para manter tudo, faltam "+Money(reserve-sim.PlayerMoney)+". A renovação é opcional.");
            }
            if(dates.Count==0) page.Text("Sem tarefas previstas.");
            foreach(var pair in dates)
            {
                page.Header(pair.Key==sim.Today?"Hoje":FormatDay(pair.Key));
                foreach(string task in pair.Value) page.Text(task);
            }
            return page;
        }

        public UiPage Statement()
        {
            var page=new UiPage {title="Extrato do lote",subtitle="Últimos 80 lançamentos · valores de caixa"};
            RestoreSeasons();
            if(seasons.Count>0)
            {
                page.Header("Caixa por safra · até 8 estações");
                page.Text("Pelo dia de pagamento. Estoques e entregas a receber ficam de fora. Em jogos antigos, o início pode ser parcial.");
                for(int i=seasons.Count-1;i>=0;i--)
                {
                    var line=seasons[i];
                    page.Row(SeasonName(SeasonOf(line.day))+" "+YearOf(line.day),Money(line.gross-line.freight-line.cost),
                        "Entradas "+Money(line.gross)+" · fretes "+Money(line.freight)+" · despesas "+Money(line.cost));
                }
                page.Header("Lançamentos recentes");
            }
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
