using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public class FarmShipment
    {
        public string label;
        public double gross, freight;
        public long due, loading, departure;
        public int kg, trucks, km;
        public bool detour;
        public string Status(long now) => trucks==0 ? "Em trânsito" :
            now<loading ? "Na fila da doca" : now<departure ? "Carregando" : "Em trânsito";
        public bool awaitingCarrier, capital, livestock;

        public static FarmShipment Next(FarmPlot plot,long now)
        {
            FarmShipment first=null;
            if(plot!=null) foreach(var item in plot.transit)
                if(item.trucks>0 && !item.livestock && item.due>now && (first==null || item.due<first.due))
                    first=item;
            return first;
        }
    }

    public class FarmQuote
    {
        public long day;
        public double corn, soy, mango, pig;
        public Dictionary<string,double> opening=new Dictionary<string,double>();
        public Dictionary<string,int> volume=new Dictionary<string,int>();
        public double Price(string item)
        {
            if(opening.TryGetValue(item,out double price)) return price;
            return item=="corn"?corn:item=="soy"?soy:item=="mango"?mango:item=="pig"?pig:0;
        }
    }

    public static class FarmLogistics
    {
        public static int WeatherRoll(long slot) => (int)((slot*37 + slot/5*19 + 17)%100);

        public static bool Rain(long day)
        {
            for(int slot=2;slot<=4;slot++)
                if(WeatherRoll(day*6+slot)<22) return true;
            return false;
        }

        public static bool Heat(long day)=>SeasonOf(day)==2 && WeatherRoll(day*6+3)>=58;
        public static bool Drought(long day)=>day>=2 && !Rain(day) && !Rain(day-1) && !Rain(day-2);
        public static int Delay(long day)=>Hazard(day)=="Granizo"?45:Drought(day)?15:0;
        public static string Forecast(long day)=>(Rain(day)?"Chuva":Drought(day)?"Seca prolongada":"Sem chuva")+
            (Heat(day)?" · calor":"")+(Delay(day)>0?" · estrada +"+Delay(day)+" min":"");

        public static string Hazard(long day)
        {
            if(SeasonOf(day)==4 && WeatherRoll(day*6+1)<16) return "Geada";
            if(Rain(day) && WeatherRoll(day*6+5)<10) return "Granizo";
            return "";
        }

        // Willow Creek has two horizontal roads linked by three north-south
        // roads. Compare each connected crossing, including both last-mile legs.
        // The compact map represents 22 cells per km plus the intercity leg.
        public static int RoadKm(Simulation sim,string site,bool capital,long day)
        {
            var map=sim.content.world.districts.Find(d=>d.id=="campo");
            var barn=map?.buildings.Find(b=>b.placeId==site);
            var market=map?.areas.Find(a=>a.placeId=="feira_wc");
            var terminal=map?.buildings.Find(b=>b.placeId=="rodoviaria_wc");
            int fallback=capital?138:12;
            if(barn==null || market==null || terminal==null) return fallback;
            int start=barn.x+barn.w/2;
            int end=capital?terminal.x+terminal.w/2:market.x+market.w/2;
            int z=capital?terminal.z:market.z;
            ZoneDef north=null,south=null;
            foreach(var road in map.zones)
            {
                if(road.kind!="road" || road.w<=road.d) continue;
                if(north==null || road.z>north.z) north=road;
                if(south==null || road.z<south.z) south=road;
            }
            if(north==null || south==null || north==south) return fallback;
            int best=int.MaxValue;
            bool closed=Hazard(day)=="Granizo";
            foreach(var link in map.zones)
            {
                if(link.kind!="road" || link.w>=link.d || link.z>south.z+south.d/2 ||
                    link.z+link.d<=north.z+north.d/2) continue;
                int x=link.x+link.w/2;
                if(closed && x<map.width/3) continue;
                int distance=System.Math.Abs(start-x)+System.Math.Abs(x-end)+barn.z-z;
                // Both destinations sit north of the village road.
                distance+=2*(z-south.z-south.d/2);
                best=System.Math.Min(best,distance);
            }
            return best==int.MaxValue?fallback:(best+11)/22+(capital?130:0);
        }

        public static int Duration(bool capital) => capital ? 210 : 60;
        public static string Eta(long due) => FormatDay(DayIndex(due))+" · "+(MinuteOfDay(due)/60).ToString("00")+"h"+(MinuteOfDay(due)%60).ToString("00");

        // One loading bay per barn. The first 30 minutes are included in
        // normal route duration. Further trucks need their own loading slot.
        public static FarmShipment Quote(FarmPlot plot,long start,int kg,bool capital,long day,int km)
        {
            long loading=start;
            foreach(var load in plot.transit) loading=System.Math.Max(loading,load.departure);
            int trucks=1+(kg-1)/500;
            long departure=loading+30L*trucks;
            return new FarmShipment {km=km,detour=Hazard(day)=="Granizo",capital=capital,loading=loading,departure=departure,kg=kg,trucks=trucks,
                due=departure+Duration(capital)-30+Delay(day)+System.Math.Max(0,km-(capital?138:12))*2};
        }

        public static void Tick(Simulation sim)
        {
            foreach(var plot in sim.state.farms)
            {
                if(plot.ownerId!=sim.Player.id) continue;
                for(int i=0;i<plot.transit.Count;)
                {
                    var load=plot.transit[i];
                    if(load.due>sim.Now){i++; continue;}
                    var carrier=sim.BusinessAt("transportadora");
                    string world=sim.state.economy.worldAccountId;
                    // Keep short outages retryable. After one day the public service
                    // takes over the same shipment at the original contracted rate.
                    bool fallback=carrier==null || sim.GetAccount(carrier.accountId)==null;
                    if(fallback && sim.Now-load.due<MinutesPerDay)
                    {
                        if(!load.awaitingCarrier)
                            sim.Notify("Frete atrasado · transporte público assume em "+Eta(load.due+MinutesPerDay));
                        load.awaitingCarrier=true;
                        i++; continue;
                    }
                    string payee=fallback?sim.state.economy.treasuryAccountId:carrier.accountId;
                    if(sim.GetAccount(payee)==null || payee==world ||
                       !sim.economy.Transfer(world,sim.Player.accountId,load.gross-load.freight,"Entrega · "+load.label))
                    { i++; continue; }
                    sim.economy.Transfer(world,payee,load.freight,"Frete · "+plot.placeId);
                    if(!fallback) carrier.weekRevenue+=load.freight;
                    string receipt=load.trucks>0 ? (load.km>0?" · "+load.km+" km":"")+" · "+load.kg+" kg · "+load.trucks+" veículo(s) · "+Eta(sim.Now) : "";
                    plot.Entry(sim.Today,load.label+receipt+(fallback?" · transporte público":""),0,load.gross,load.freight);
                    if(!plot.firstDelivery) sim.Notify("Primeira entrega concluída · veja o extrato na Cooperativa.");
                    plot.firstDelivery=true;
                    plot.revenue+=load.gross;
                    plot.freight+=load.freight;
                    plot.transit.RemoveAt(i);
                    sim.Notify("Entrega recebida · "+load.label+" · "+Money(load.gross-load.freight));
                }
            }
        }

        public static void Record(Simulation sim)
        {
            if(sim.state.farms.Count==0) return;
            var list=sim.state.farmQuotes;
            if(list.Count>0 && list[list.Count-1].day==sim.Today) return;
            var quote=new FarmQuote {day=sim.Today};
            foreach(string item in FarmMarket.Products.Keys) quote.opening[item]=FarmMarket.Price(sim,item);
            list.Add(quote);
            if(list.Count>DaysPerYear) list.RemoveAt(0);
        }

        public static void Morning(Simulation sim)
        {
            Record(sim);
            foreach(var p in sim.state.farms)
            {
                if(p.ownerId!=sim.Player.id) continue;
                if(p.lastMorning>=sim.Today) continue;
                p.lastMorning=sim.Today;
                p.PenMorning(sim.Today);
                if(p.litterDue==sim.Today) sim.Notify("Nasceram dois leitões em "+sim.content.PlaceName(p.placeId)+". Desmame em dois dias.");
                if(p.litterDue>=0 && p.litterDue+2==sim.Today)
                    sim.Notify(sim.content.PlaceName(p.placeId)+" · leitões desmamados. "+(p.pigs==0?"Transfira o par para a baia.":"Libere a baia antes de transferir o par."));
                p.ExpireStock(sim);
                int dozens=p.eggs.Count;
                int spoiled=p.eggs.RemoveAll(d=>d<=sim.Today);
                if(spoiled>0)
                {
                    p.MoveCost("eggs",null,spoiled,dozens);
                    sim.Notify(sim.content.PlaceName(p.placeId)+" · "+spoiled+" dúzia(s) de ovos vencidas.");
                }
                // Older saves tracked only the combined weight.
                if(p.mango>0 && p.mangoExpiry.Count==0)
                    for(int kg=0;kg<p.mango;kg+=36) p.mangoExpiry.Add(sim.Today+(p.coldStore?7:3));
                var name=sim.content.PlaceName(p.placeId);
                // Settle the previous day just once, even after a long time skip.
                long yesterday=sim.Today-1;
                if(p.crop!="" && p.harvest>=sim.Today)
                {
                    string eventName=Hazard(yesterday);
                    if(eventName!="" && p.damage<60)
                    {
                        int before=p.Yield;
                        if(!p.insured) p.damage+=20;
                        double claim=MathUtil.Round2((before-p.Yield)*p.claimPrice);
                        if(claim>0 && sim.economy.Transfer(sim.state.economy.worldAccountId,sim.Player.accountId,claim,"Seguro rural"))
                        {
                            p.Entry(sim.Today,"Indenização · "+eventName,0,claim);
                            p.revenue+=claim;
                            sim.Notify(name+" · indenização recebida de "+Money(claim)+".");
                        }
                        sim.Notify(name+" · "+eventName+(p.insured?" · perda coberta pelo seguro.":" · perda de 20% da produtividade."));
                    }
                    if(p.watered!=yesterday && Rain(yesterday)) p.care++;
                    else if(p.watered!=yesterday && p.sprinkler)
                    {
                        double water=p.WaterFee(sim);
                        if(sim.economy.PlayerPay(water,p.placeId,"Irrigação automática"))
                        { p.costs+=water; p.Allocate("water",water); p.Entry(sim.Today,"Irrigação automática",water); p.UseWater(yesterday); }
                        else sim.Notify(name+" · saldo insuficiente para irrigar.");
                    }
                }
                p.SettleField(sim,yesterday);
                p.SettleNorth(sim,yesterday);
                p.WorkShift(sim);
                if(p.crop!="" && p.harvest==sim.Today) sim.Notify(name+" · lavoura pronta para colher.");
                if(p.fruit==sim.Today) sim.Notify(name+" · mangas maduras.");
                while(p.mango>0 && p.spoils>=0 && p.spoils<=sim.Today)
                {
                    int expired=System.Math.Min(36,p.mango);
                    sim.Notify(name+" · perda de "+expired+" kg de mangas por validade.");
                    p.lost+=expired;
                    p.MoveCost("mango",null,expired,p.mango);
                    p.mango-=expired;
                    p.mangoExpiry.RemoveAt(0);
                }
                if(p.dairy)
                {
                    int milk=20*p.milkExpiry.RemoveAll(d=>d<=sim.Today);
                    int cheese=2*p.cheeseExpiry.RemoveAll(d=>d<=sim.Today);
                    p.MoveCost("milk",null,milk,p.Milk+milk);
                    p.MoveCost("cheese",null,cheese,p.Cheese+cheese);
                    if(p.cowFed<sim.Today) p.MoveCost("feed",null);
                    p.milkLost+=milk;
                    p.cheeseLost+=cheese;
                    if(milk>0) sim.Notify(name+" · "+milk+" L de leite vencido.");
                    if(cheese>0) sim.Notify(name+" · "+cheese+" kg de queijo vencido.");
                }
                if(p.pigs>0 && p.feeds<4 && p.fed<sim.Today-1)
                    sim.Notify(name+" · os porcos precisam de ração.");
            }
        }

        public static UiPage Page(Simulation sim)
        {
            var page=new UiPage {title="Cooperativa",subtitle="Willow Creek · "+FormatDay(sim.Today)};
            page.Header("Previsão rural · 8h às 20h");
            for(int i=0;i<3;i++)
                page.Row(FormatDay(sim.Today+i),Forecast(sim.Today+i),Hazard(sim.Today+i));
            page.Header("Mercado local");
            string Change(double ratio)=>((ratio-1)*100).ToString("+0.0;-0.0;0")+"%";
            page.Row("Demanda regional",Change(FarmMarket.RegionalDemand(sim)),"Vendas do supermercado e movimento do fim de semana");
            page.Row("Cesta doméstica",Change(FarmMarket.BasketFactor(sim)),"Efeito da cooperativa nas compras semanais");
            foreach(var pair in FarmMarket.Products)
            {
                string key=pair.Key;
                var rows=sim.state.farmQuotes;
                double price=FarmMarket.Price(sim,key);
                var previous=rows.FindLast(q=>q.day<sim.Today);
                double old=previous?.Price(key)??0;
                string trend=old>0?" · "+((price/old-1)*100).ToString("+0.0;-0.0;0")+"% desde ontem":"";
                page.Button(pair.Value+" · "+Money(price)+FarmMarket.Unit(key),"Histórico e volume"+trend,()=>{
                    var prices=new UiPage {title=pair.Value,subtitle="Abertura e volume vendido pela família"};
                    prices.Row("Outros produtores",FarmMarket.RegionalHarvest(sim,key)+" "+FarmMarket.Unit(key).Substring(1),"Oferta estimada das últimas três colheitas diárias");
                    for(int i=rows.Count-1;i>=0;i--)
                    {
                        var q=rows[i];
                        if(q.Price(key)<=0) continue;
                        q.volume.TryGetValue(key,out int amount);
                        prices.Row(FormatDay(q.day),Money(q.Price(key))+FarmMarket.Unit(key),amount+" "+FarmMarket.Unit(key).Substring(1)+" despachados");
                    }
                    if(prices.items.Count==1) prices.Text("Ative um lote para acompanhar as cotações.");
                    return prices;
                });
            }
            page.Text("A distância varia por fazenda. Granizo fecha o acesso oeste. Cada veículo leva até 500 kg. O pagamento cai na entrega.");
            if(sim.state.farms.Count==0) page.Text("A partir de 18 anos, visite um celeiro de Willow Farms entre 6h e 18h para ativar seu lote.");
            foreach(var p in sim.state.farms)
            {
                if(p.ownerId!=sim.Player.id) continue;
                page.Header(sim.content.PlaceName(p.placeId));
                page.Row("Estradas",Hazard(sim.Today)=="Granizo"?"Oeste fechado":"Abertas",
                    "Willow Creek · "+RoadKm(sim,p.placeId,false,sim.Today)+" km · Northvale · "+RoadKm(sim,p.placeId,true,sim.Today)+" km");
                if(p.Guide(sim.Today)!="") page.Row("Primeira entrega",p.Guide(sim.Today));
                page.Button("Mapa dos talhões","Oeste e leste · área, água e produção",()=>p.FieldMap(sim));
                page.Button("Agenda rural","Talhões, prazos, entregas e parcelas",()=>p.Planner(sim));
                page.Button("Extrato do lote","Recebimentos, fretes e pagamentos",p.Statement);
                page.Row("Fertilidade",p.fertility+"%",p.sprinkler?"Irrigação automática":"Irrigação manual");
                page.Text(p.SoilDetail);
                if(p.well) page.Row("Água",p.reserve+" / "+p.TankSize+" regas",p.PumpReady?"Bomba · "+(12-p.pumpUses)+" usos até manutenção":"Bomba precisa de manutenção");
                if(p.crop!="") page.Text(p.LossDetail);
                page.Row("Resultado recebido",Money(p.revenue-p.costs-p.freight));
                page.Row("Insumos e adesão",Money(p.costs));
                page.Row("Entradas / fretes",Money(p.revenue)+" / "+Money(p.freight));
                page.Row("Armazém",p.Used+" / "+p.Capacity+" kg");
                if(p.spoiledKg>0) page.Row("Perdas nos talhões",p.spoiledKg+" kg");
                foreach(var field in p.fields)
                    page.Row(field.Name,field.crop==""?"Livre":CropSpec.Get(field.crop).name+" · "+FormatDay(field.ready),
                        field.Owned?"Terra própria":"Renovar antes de "+FormatDay(field.leaseEnd));
                foreach(var lot in p.batches) page.Row(CropSpec.Get(lot.item).name,lot.kg+" kg · "+lot.quality+"%",
                    lot.expires<0?"Colhido em "+FormatDay(lot.harvested):"Vence em "+FormatDay(lot.expires));
                foreach(var lot in p.processed)
                    page.Row(lot.Label+" · "+lot.Quantity, "Vence em "+FormatDay(lot.expires),
                        lot.origin+" · "+FormatDay(lot.made));
                if(p.coop) page.Row("Galinheiro",p.eggs.Count+" dúzia(s)",p.layingDays+"/2 tratos");
                if(p.fold) page.Row("Aprisco",p.wool+" kg de lã",p.fleece+"/3 tratos");
                if(p.helper) page.Row("Equipe",Money(p.ShiftCost(sim))+" por diária",
                    p.shiftDay<0?"Aguardando serviço":p.shift+" · "+FormatDay(p.shiftDay));
                if(p.mill) page.Row("Fubá",p.flour+" kg",Money(FarmMarket.Price(sim,"flour"))+"/kg");
                if(p.press) page.Row("Suco de manga",p.juice+" L",Money(FarmMarket.Price(sim,"juice"))+"/L");
                if(p.tilled) page.Row("Preparo","Trator · +45 kg");
                if(p.crop!="") page.Row("Estimativa",p.Yield+" kg",p.forwardPrice>0?"Contrato local "+Money(p.forwardPrice)+"/kg":"Mercado à vista");
                page.Row("Milho / soja",p.corn+" / "+p.soy+" kg");
                page.Row("Sementes de milho / soja",p.cornSeed+" / "+p.soySeed+" sacos");
                if(p.crop!="") page.Row(p.crop=="corn"?"Milho":"Soja",p.harvest<=sim.Today?"Colher":FormatDay(p.harvest));
                if(p.fruit>=0) page.Row("Pomar",p.fruit<=sim.Today?"Colher":FormatDay(p.fruit));
                page.Row("Mangas",p.mango+" kg",p.mango>0 && p.spoils>=0?"Primeiro vencimento em "+FormatDay(p.spoils):"");
                if(p.lost>0) page.Row("Perdas no pomar",p.lost+" kg");
                if(p.pigs>0)
                {
                    page.Row("Porcos · "+p.feeds+"/4 tratos",p.feeds==4?"Vender":p.fed==sim.Today?"Alimentados":"Alimentar");
                    page.Row("Baia · "+p.LiveWeight+" kg","Higiene "+p.hygiene+"%",p.meals+" porções de ração em reserva");
                    for(int i=0;i<p.herd.Count;i++)
                    {
                        var pig=p.herd[i];
                        page.Row("Animal "+(i+1)+" · "+pig.kg+" kg","Saúde "+pig.health+"%","Fome "+pig.hunger+"% · sede "+pig.thirst+"%");
                    }
                }
                if(p.litterDue>=0) page.Row("Maternidade",p.litterDue>sim.Today?"Parto em "+FormatDay(p.litterDue):
                    sim.Today<p.litterDue+2?"Desmame em "+FormatDay(p.litterDue+2):p.pigs>0?"Liberar baia":"Receber leitões");
                if(p.dairy)
                {
                    page.Row("Vaca leiteira",p.milked==sim.Today?"Ordenhada":p.cowFed==sim.Today?"Ordenhar":"Alimentar");
                    page.Row("Leite",p.Milk+" L",p.Milk>0?"Primeiro vencimento em "+FormatDay(p.milkExpiry[0]):"");
                    page.Row("Queijo",p.Cheese+" kg",p.Cheese>0?"Primeiro vencimento em "+FormatDay(p.cheeseExpiry[0]):"");
                    if(p.milkLost+p.cheeseLost>0) page.Row("Perdas na leiteria",p.milkLost+" L · "+p.cheeseLost+" kg");
                }
                if(p.transit.Count>0) page.Header("Em trânsito");
                foreach(var load in p.transit) page.Row(load.label,Money(load.gross-load.freight),load.awaitingCarrier?"Atraso · substituição em "+Eta(load.due+MinutesPerDay):load.Status(sim.Now)+" · "+Eta(load.due));
            }
            return page;
        }
    }
}
