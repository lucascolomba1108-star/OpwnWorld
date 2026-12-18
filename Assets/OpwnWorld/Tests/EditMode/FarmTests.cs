using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class FarmTests
    {
        Simulation sim;

        [Test] public void RouteUsesTheBarnLocationAndDivertsAroundTheClosedWesternRoad()
        {
            long clear=0,hail=0;
            while(FarmLogistics.Hazard(clear)=="Granizo") clear++;
            while(hail<365 && FarmLogistics.Hazard(hail)!="Granizo") hail++;
            Assert.Less(hail,365);
            int local=FarmLogistics.RoadKm(sim,"fazenda_1",false,clear);
            Assert.AreEqual(12,local);
            Assert.Greater(FarmLogistics.RoadKm(sim,"fazenda_3",false,clear),local);
            int detour=FarmLogistics.RoadKm(sim,"fazenda_1",false,hail);
            Assert.Greater(detour,local);
            var load=FarmLogistics.Quote(new FarmPlot(),hail*1440,501,false,hail,detour);
            Assert.True(load.detour);
            Assert.AreEqual(2,load.trucks);
            Assert.Greater(load.due-load.departure,30+45);
        }


        [Test] public void RivalHarvestAndLocalDemandReachTheHouseholdBasketWithoutChangingTheLedger()
        {
            Assert.AreEqual(1,FarmMarket.BasketFactor(sim));
            Do("join");
            for(int i=0;i<10 && FarmMarket.RegionalHarvest(sim,"corn")==0;i++) Days(1);
            Assert.Greater(FarmMarket.RegionalHarvest(sim,"corn"),0);
            var store=sim.BusinessAt("supermarket");
            store.lastRevenue=0;
            double price=FarmMarket.Price(sim,"corn");
            double basket=FarmMarket.BasketFactor(sim);
            double total=sim.economy.TotalMoney();
            store.lastRevenue=50000;
            Assert.Greater(FarmMarket.Price(sim,"corn"),price);
            Assert.Greater(FarmMarket.BasketFactor(sim),basket);
            var p=sim.state.farms[0];
            p.corn=450;
            double peak=FarmMarket.BasketFactor(sim);
            Do("sell_corn");
            Assert.Less(FarmMarket.BasketFactor(sim),peak);
            Assert.AreEqual(total,sim.economy.TotalMoney(),.01);
            double saved=FarmMarket.Price(sim,"corn");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(saved,FarmMarket.Price(sim,"corn"));
        }


        [Test] public void ConsolidatedFreightRespectsProductGroupsAndPreservesQualityPremiums()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.milkExpiry.Add(sim.Today+2);
            p.cheeseExpiry.Add(sim.Today+5);
            p.Produce("juice",24,sim.Today);
            p.batches.Add(new FieldBatch{item="orange",kg=50,humidity=20,quality=95});
            p.batches.Add(new FieldBatch{item="grape",kg=10,quality=80});
            p.wool=6;
            p.corn=120;
            p.Produce("flour",38,sim.Today);
            var stale=Find("sell_juice");
            Do("sell_mix_cold");
            Assert.IsFalse(stale.execute().success);
            Assert.Zero(p.Milk+p.Cheese+p.juice);
            Assert.AreEqual(46,p.transit[0].kg);
            Assert.AreEqual(FarmMarket.Freight(sim,46,false),p.transit[0].freight,.01);
            double fruit=55*FarmMarket.Price(sim,"orange")+10*FarmMarket.Price(sim,"grape");
            Do("sell_mix_fresh_city");
            Assert.Zero(p.Stored());
            Assert.AreEqual(fruit*1.34,p.transit.Find(q=>q.capital).gross,.01);
            Do("sell_mix_dry");
            Assert.Zero(p.corn+p.flour);
            Assert.AreEqual(6,p.wool);
            Assert.IsNull(Find("sell_mix_cold"));
        }

        [Test] public void FollowingTheFirstShipmentStopsAtItsReceiptAndNeverPaysTwice()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.corn=240;
            Do("sell_corn_part_city");Do("sell_corn");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            p=sim.state.farms[0];
            var first=FarmShipment.Next(p,sim.Now);
            Assert.False(first.capital);
            double wallet=sim.PlayerMoney;
            var follow=Find("route");
            Assert.IsTrue(follow.execute().success);
            Assert.AreEqual(first.due,sim.Now);
            Assert.AreEqual(wallet+first.gross-first.freight,sim.PlayerMoney,.01);
            Assert.AreEqual(1,p.transit.Count);
            Assert.IsTrue(p.transit[0].capital);
            Assert.IsFalse(follow.execute().success);
            Do("route");
            Assert.IsEmpty(p.transit);
            Assert.IsNull(Find("route"));
        }

        [Test] public void FieldMapDistinguishesUnoccupiedAndLeasedLandWithoutSpending()
        {
            Do("join");Do("field0_lease");Do("field0_sow_wheat");
            double cash=sim.PlayerMoney;
            var page=FarmLogistics.Page(sim).items.Find(i=>i.title=="Mapa dos talhões").onTap();
            var map=page.items.Find(i=>i.kind==UiKind.FieldMap);
            Assert.AreEqual("Trigo",map.parcels[0].value);
            Assert.IsTrue(map.parcels[0].onTap().items.Exists(i=>i.value=="Arrendado"));
            Assert.IsTrue(map.parcels[1].onTap().items.Exists(i=>i.title=="Compra"));
            Assert.AreEqual(cash,sim.PlayerMoney);
        }

        // Isolated comparative model. One harvest per season, units ship together.
        // Stress is imposed, so a future change in random weather cannot mask a regression.
        [TestCase(1)]
        [TestCase(4)]
        public void FarmStressRecoversAfterDroughtGlutAndExpensiveCredit(int units)
        {
            var economy=sim.state.economy;
            economy.priceIndex=1;
            economy.growth=0;
            economy.unemployment=.05f;
            economy.phase=1;
            double cash=500*units, debt=0, payment=0, prior=0, low=0;
            float rate=0;
            long start=sim.Today;
            for(int quarter=0;quarter<16;quarter++)
            {
                sim.state.clock=(start+quarter*GameCalendar.DaysPerSeason)*1440+480;
                bool crisis=quarter>=4 && quarter<8;
                bool failure=quarter==5 || quarter==6;
                var field=new FarmPlot {placeId="fazenda_1",crop="corn",tilled=true,care=crisis?0:3,
                    heatLoss=crisis?30:0,damage=failure?60:0};
                if(quarter==4)
                {
                    economy.interestRate=.36f;
                    var loan=sim.bank.RuralQuote(field);
                    debt=loan.balance*units;
                    cash+=debt;
                    rate=loan.rate;
                    payment=loan.installment*units;
                }
                double before=cash-debt;
                if(crisis)
                {
                    sim.state.farmSupply["corn"]=new CommoditySupply {day=sim.Today,pressure=.28};
                    double due=debt*(1+rate);
                    double paid=quarter==7?due:System.Math.Min(due,payment);
                    cash-=paid;
                    debt=due-paid;
                }
                int kg=field.Yield*units;
                double price=FarmMarket.Price(sim,"corn");
                double freight=FarmMarket.Freight(sim,kg,false);
                // Seeds, leased preparation, compost and three irrigation attempts.
                cash+=price*kg-freight-units*sim.economy.Price(35+24+24+3*7);
                double wealth=cash-debt;
                if(quarter==3) prior=wealth;
                if(failure) Assert.Less(wealth,before);
                if(quarter==7)
                {
                    low=wealth;
                    Assert.Less(low,prior);
                    Assert.Zero(debt);
                }
                Assert.Greater(cash,0);
                System.Console.WriteLine(System.FormattableString.Invariant($"STRESS;{units};{quarter+1};{kg};{price:F2};{freight:F2};{cash:F2};{debt:F2};{wealth:F2};{wealth-before:F2}"));
            }
            Assert.Greater(cash,prior);
        }


        [Test] public void CashCoverPaysLostKilogramsOnceToThePlotOwnerAfterCompanySale()
        {
            for(int i=0;i<365 && FarmLogistics.Hazard(sim.Today)=="";i++) Days(1);
            var company=sim.BusinessAt("fazenda_1");
            company.ownerId=sim.Player.id;
            Do("join");Do("sow_corn");
            double till=sim.GetAccount(company.accountId).balance;
            Do("cashcover");
            Assert.IsNull(Find("insurance"));
            Assert.IsTrue(sim.business.Sell(company).success);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var p=sim.state.farms[0];
            double cash=sim.PlayerMoney;
            double claim=(p.Yield-p.Potential*80/100)*p.claimPrice;
            Days(1);
            FarmLogistics.Morning(sim);FarmLogistics.Morning(sim);
            Assert.AreEqual(20,p.damage);
            Assert.Greater(claim,0);
            Assert.AreEqual(claim,p.revenue,.01);
            Assert.IsNotEmpty(p.Guide(sim.Today));
            Assert.AreEqual(cash+claim,sim.PlayerMoney,.01);
            Assert.AreEqual(till,sim.GetAccount(company.accountId).balance,.01);
            p.FinishGrain(false);
            Assert.Zero(p.claimPrice);
        }

        [Test] public void SaturdayFairPaysOnceAndKeepsTheRestAfterReload()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.Produce("flour",38,sim.Today);
            while(GameCalendar.Weekday(sim.Today)!=5) Days(1);
            double wallet=sim.PlayerMoney;
            double total=sim.economy.TotalMoney();
            var sale=Find("fair_flour");
            Assert.IsTrue(sale.execute().success);
            Assert.IsFalse(sale.execute().success);
            Assert.Greater(sim.PlayerMoney,wallet);
            Assert.AreEqual(total,sim.economy.TotalMoney(),.01);
            Assert.AreEqual(28,p.flour);
            Assert.IsEmpty(p.transit);
            Assert.IsNotEmpty(p.Guide(sim.Today));
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            Assert.IsNull(Find("fair_flour"));
            Days(7);
            Assert.NotNull(Find("fair_flour"),sim.Today+" "+sim.state.farms[0].fairDay+" "+sim.state.farms[0].flour+" "+sim.PlayerAge);
            sim.state.clock+=240;
            Assert.IsNull(Find("fair_flour"));
        }

        [Test] public void SellingBarnWhileCargoIsInTransitPreservesPersonalPlotAndPayment()
        {
            var company=sim.BusinessAt("fazenda_1");
            company.ownerId=sim.Player.id;
            Do("join");Do("hire");
            var p=sim.state.farms[0];
            p.corn=200;
            Do("sell_corn_part");
            var delivery=p.transit[0];
            Assert.IsTrue(sim.business.Sell(company).success);
            double till=sim.GetAccount(company.accountId).balance;
            double balance=sim.PlayerMoney;
            sim.state.clock=delivery.due;
            FarmLogistics.Tick(sim);FarmLogistics.Tick(sim);
            Assert.AreEqual(balance+delivery.gross-delivery.freight,sim.PlayerMoney,.01);
            Assert.AreEqual(till,sim.GetAccount(company.accountId).balance,.01);
            Assert.AreEqual(100,p.corn);
            Assert.IsTrue(p.helper);
            Assert.AreEqual(sim.Player.id,p.ownerId);
        }

        [Test] public void SeasonTotalsSurviveRotationAndReloadWithoutDuplicatingLegacyCash()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.history.Clear();p.seasons.Clear();
            p.history.Add(new FarmEntry{day=0,cost=12});
            for(int i=0;i<85;i++) p.Entry(0,"Venda",0,20,3);
            p.Entry(GameCalendar.DaysPerSeason,"Adubo",9);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            p=sim.state.farms[0];
            p.Statement();p.Statement();
            Assert.AreEqual(80,p.history.Count);
            Assert.AreEqual(2,p.seasons.Count);
            Assert.AreEqual(12,p.seasons[0].cost);
            Assert.AreEqual(1700,p.seasons[0].gross);
            Assert.AreEqual(255,p.seasons[0].freight);
            Assert.AreEqual(9,p.seasons[1].cost);
        }
        [Test] public void MilkRunRequiresExplicitResumeAndCannotRecoverDiscardedMilk()
        {
            var run=new MilkingRun();
            run.Toggle();
            for(int i=0;i<20;i++) run.Step(.1f);
            run.Pause();
            float progress=run.Fraction;
            run.Step(60);
            Assert.AreEqual(progress,run.Fraction);
            run.Cancel();run.Toggle();run.Step(60);
            Assert.False(run.Complete || run.Running);
            Assert.Zero(run.Fraction);
            run=new MilkingRun();run.Toggle();run.Step(120);
            Assert.Less(run.Fraction,.03f);
            for(int i=0;i<60;i++) run.Step(.1f);
            Assert.True(run.Complete);
            Assert.False(run.Running);
        }
        [Test] public void UnavailableCarrierIsReplacedAfterOneDayExactlyOnce()
        {
            Do("join");sim.state.farms[0].corn=180;Do("sell_corn");
            var p=sim.state.farms[0];
            var carrier=sim.BusinessAt("transportadora");
            string original=carrier.accountId;
            carrier.accountId="missing";
            sim.state.clock=p.transit[0].due;
            FarmLogistics.Tick(sim);
            Assert.IsTrue(p.transit[0].awaitingCarrier);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            p=sim.state.farms[0];
            var load=p.transit[0];
            Assert.True(load.awaitingCarrier);
            double cash=sim.PlayerMoney,treasury=sim.economy.Treasury.balance;
            sim.state.clock=load.due+GameCalendar.MinutesPerDay-1;
            FarmLogistics.Tick(sim);
            Assert.Zero(p.revenue);
            sim.state.clock++;
            FarmLogistics.Tick(sim);
            sim.BusinessAt("transportadora").accountId=original;
            FarmLogistics.Tick(sim);
            Assert.Zero(p.transit.Count);
            Assert.AreEqual(cash+load.gross-load.freight,sim.PlayerMoney,.001);
            Assert.AreEqual(treasury+load.freight,sim.economy.Treasury.balance,.001);
            Assert.AreEqual(load.gross,p.revenue);
        }

        [TestCase(0,.045f,.06f)]
        [TestCase(1,.02f,.09f)]
        [TestCase(2,-.03f,.14f)]
        public void FarmSeasonBenchmark(int phase,float growth,float unemployment)
        {
            for(int season=1;season<=4;season++)
            {
                if(season>1) Start();
                var e=sim.state.economy;
                e.phase=phase;e.growth=growth;e.unemployment=unemployment;
                e.priceIndex=e.wageIndex=1;
                long start=(sim.Today/GameCalendar.DaysPerYear+1)*GameCalendar.DaysPerYear+(season-1)*GameCalendar.DaysPerSeason;
                sim.state.clock=start*1440+480;
                long minutes=0;
                double seasonCash=0;
                double cash=sim.PlayerMoney;
                void Work(string id)
                {
                    long before=sim.Now;
                    Do(id);
                    minutes+=sim.Now-before;
                }
                Work("join");
                var p=sim.state.farms[0];
                Work("sow_corn");
                for(int day=0;day<=7;day++)
                {
                    if(day>0) {Days(1);FarmLogistics.Morning(sim);}
                    if(day==3 || day==7)
                    {
                        Work("harvest");
                        Work(day==3?"sell_corn":"sell_soy");
                        if(day==3){Work("buy_soy");Work("sow_soy");}
                    }
                    if(day<7 && Find("water")!=null) Work("water");
                    sim.time.Advance(110);
                    // The second crop matures the morning after the season closes.
                    if(day==6) seasonCash=sim.PlayerMoney-cash;
                }
                Assert.Zero(p.transit.Count);
                double result=p.revenue-p.costs-p.freight;
                Assert.AreEqual(result,sim.PlayerMoney-cash,.01);
                var job=sim.content.professions["agricultor"];
                double wage=job.levels[0].salary;
                int days=0;
                for(int d=0;d<7;d++) if(sim.career.IsWorkday(start+d))days++;
                Assert.Greater(days,0);
                Assert.Greater(minutes,0);
                Assert.Greater(result,seasonCash);
                System.Console.WriteLine(System.FormattableString.Invariant($"RURAL;{phase};{season};{minutes};{p.revenue:F2};{p.costs:F2};{p.freight:F2};{result:F2};{result*60/minutes:F2};{wage:F2};{wage/(days*(job.workEnd-job.workStart)):F2};{seasonCash:F2}"));
            }
        }
        [Test] public void PhonePlannerOrdersHarvestBeforeLeaseExpiryAndShowsFeed()
        {
            Do("join");Do("field0_lease");Do("field0_sow_wheat");Do("piglets");
            var agenda=FarmLogistics.Page(sim).items.Find(i=>i.title=="Agenda rural").onTap();
            int feed=agenda.items.FindIndex(i=>i.title=="Tratar os porcos");
            int grain=agenda.items.FindIndex(i=>i.title=="Colher Trigo · Oeste");
            int lease=agenda.items.FindIndex(i=>i.title=="Último dia para renovar · Oeste");
            Assert.GreaterOrEqual(feed,0);
            Assert.Greater(grain,feed);
            Assert.Greater(lease,grain);
            Do("ration");
            Assert.False(sim.state.farms[0].Planner(sim).items.Exists(i=>i.title=="Tratar os porcos"));
        }
        [Test] public void PartialTruckAndConsolidatedGrainShipmentConserveStockAndBasis()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.silo=true;p.corn=501;p.soy=125;
            p.basis["corn"]=250.5;p.basis["soy"]=52;
            var stale=Find("sell_grains");
            Do("sell_corn_part");
            Assert.AreEqual(1,p.corn);
            Assert.AreEqual(.5,p.Cost("corn"),.00001);
            Assert.False(stale.execute().success);
            Assert.IsNull(Find("sell_corn_part"));
            double fee=FarmMarket.Freight(sim,126,true);
            Do("sell_grains_city");
            Assert.Zero(p.corn+p.soy);
            Assert.Zero(p.Cost("corn")+p.Cost("soy"));
            var last=p.transit[p.transit.Count-1];
            Assert.AreEqual(fee,last.freight,.001);
            sim.time.Advance(300);
            Assert.Zero(p.transit.Count);
            Assert.Greater(p.revenue,last.gross);
        }
        [Test] public void FeedReserveAndNurseryPersistThroughSale()
        {
            Do("join");Do("piglets");
            var p=sim.state.farms[0];
            p.corn=64;p.soy=16;
            for(int i=0;i<4;i++)
            {
                Do("mill_meal");Do("use_meal");
                Assert.IsNull(Find("use_meal"));
                Days(1); FarmLogistics.Morning(sim);
            }
            Assert.AreEqual(220,p.LiveWeight);
            Assert.Zero(p.meals+p.corn+p.soy);
            Do("clean_pen");Do("recycle");
            Assert.AreEqual(1,p.compostBags);
            p.fertility=79;Do("compost");Assert.Zero(p.compostBags);
            Do("breed");Do("sell_pig");
            Assert.IsNull(Find("piglets"));
            Days(4);Assert.IsNull(Find("wean"));
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            Days(2);Do("wean");
            p=sim.state.farms[0];
            Assert.AreEqual(60,p.LiveWeight);
            Assert.AreEqual(2,p.herd.Count);
            Assert.Greater(p.Cost("pig"),0);
            Assert.IsNull(Find("wean"));
        }

        [Test] public void LegacyPigsRecoverAfterNeglect()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.pigs=2;p.feeds=2;
            for(int i=0;i<7;i++){Days(1);FarmLogistics.Morning(sim);}
            Assert.AreEqual(140,p.LiveWeight);
            Assert.Less(p.herd[1].health,p.herd[0].health);
            Do("trough");Do("vet");Do("clean_pen");Do("ration");
            Assert.AreEqual(100,p.herd[1].Welfare(p.hygiene));
            Assert.IsNull(Find("vet"));
        }
        [Test] public void NorthParcelsGrowIndependentlyAndKeepPartialHarvest()
        {
            Do("join");Do("field0_buy");Do("field1_lease");
            Do("field0_till");Do("field0_sow_wheat");Do("field1_sow_greens");
            Do("field0_fertilize");
            Days(2); Do("field1_harvest");
            Assert.IsNull(Find("field0_harvest"));
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            var p=sim.state.farms[0];
            int amount=p.Stored("greens");
            Assert.Greater(amount,0);
            Do("field1_harvest"); Assert.AreEqual(2*amount,p.Stored("greens"));
            Days(2);FarmLogistics.Morning(sim);
            Assert.AreEqual(2*amount,p.spoiledKg);
            Do("field0_harvest");Do("field0_harvest");
            Do("keep_wheat");Do("field0_sow_wheat");
            Assert.Zero(p.seedBags["wheat"]);
            Do("sell_wheat");
            Assert.Zero(p.Stored());
            Assert.IsNull(Find("field0_sell"));
            Days(11);FarmLogistics.Morning(sim);
            Assert.AreEqual(1,p.fields.Count);
            Assert.NotNull(Find("field1_buy"));
        }

        [Test] public void RecurringCropAndSaleAfterClearing()
        {
            Do("join");Do("field1_buy");Do("field1_sow_orange");Do("field1_prune");
            Days(6);Do("field1_harvest");Do("field1_harvest");
            var p=sim.state.farms[0];
            Assert.AreEqual(sim.Today+4,p.fields[0].ready);
            Do("cold");
            Assert.AreEqual(sim.Today+8,p.batches[0].expires);
            Do("field1_clear");
            var sell=Find("field1_sell");
            double cash=sim.PlayerMoney;
            Assert.True(sell.execute().success);
            Assert.False(sell.execute().success);
            Assert.Greater(sim.PlayerMoney,cash);
            Assert.IsEmpty(p.fields);
            Assert.Greater(p.Stored("orange"),0);
        }
        [Test] public void RuralCreditReusesBankAndOneMillOnlySecuresOneLoan()
        {
            Do("join");Do("mill");
            var balance=sim.PlayerMoney;
            var offer=Find("credit");
            Assert.True(offer.execute().success);
            Assert.False(offer.execute().success);
            Assert.IsNull(Find("credit"));
            var loan=sim.state.credit.loans[0];
            Assert.AreEqual(balance+loan.balance,sim.PlayerMoney,.01);
            Assert.Greater(loan.installment*4,loan.balance);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            for(int i=0;i<4;i++) sim.bank.SeasonTick(sim.Today+7*(i+1));
            Assert.IsEmpty(sim.state.credit.loans);
            Assert.True(sim.state.farms[0].mill);
        }
        [Test] public void MissedPaymentsRepossessMillAndKeepResidualDebt()
        {
            Do("join");Do("mill");Do("credit");
            for(int i=0;i<3;i++)
            {
                sim.AccountOf(sim.Player).balance=0;
                sim.bank.SeasonTick(sim.Today+7*(i+1));
            }
            Assert.False(sim.state.farms[0].mill);
            Assert.AreEqual("pessoal",sim.state.credit.loans[0].kind);
            Assert.True(sim.state.credit.defaulted);
        }
        [Test] public void VolumeIsBookedAtDispatchWithoutChangingOpeningQuote()
        {
            Do("join");Do("cow");Do("cow_meal");Do("milk");
            double price=FarmMarket.Price(sim,"milk");
            Do("sell_milk");
            var state=SaveSerializer.FromJson(SaveSerializer.ToJson(sim));
            var quote=state.farmQuotes[0];
            Assert.AreEqual(20,quote.volume["milk"]);
            Assert.AreEqual(price,quote.Price("milk"));
            Assert.Less(FarmMarket.Price(sim,"milk"),price);
        }
        [Test] public void PumpServiceAndTankSurviveReload()
        {
            Do("join");Do("well");Do("sprinkler");Do("pivot");Do("pump");
            var p=sim.state.farms[0];
            Assert.AreEqual(12,p.reserve);
            Assert.IsFalse(p.PumpReady);
            Do("repair");Do("sow_corn");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            p=sim.state.farms[0];
            Assert.True(p.PumpReady);
            double before=p.costs;
            int dry=0;
            for(int i=0;i<3;i++)
            {
                if(!FarmLogistics.Rain(sim.Today)) dry++;
                sim.time.Advance(1440);
            }
            Assert.AreEqual(3,p.care);
            Assert.AreEqual(before+dry,p.costs,.01);
            Assert.LessOrEqual(p.reserve,p.TankSize);
        }

        [Test] public void InfestationRequiresInspectionAndTreatmentPreservesExistingLoss()
        {
            Do("join");Do("sow_corn");
            var p=sim.state.farms[0];
            p.pests=1;
            Days(1);FarmLogistics.Morning(sim);
            Assert.AreEqual(4,p.pestLoss);
            Assert.IsNull(Find("assist"));
            Do("inspect"); Do("assist");
            Assert.Zero(p.pests);
            Days(1);FarmLogistics.Morning(sim);
            Assert.AreEqual(4,p.pestLoss);
            Days(1);Do("harvest");
            Assert.Zero(p.pestLoss);
            Assert.False(p.protectedCrop);
            Do("buy_corn");Do("sow_corn");Do("protect");
            Assert.True(p.protectedCrop);
            Assert.IsNull(Find("protect"));
        }

        [Test] public void FallowAndWeatherAcrossTenYears()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.lastCrop="soy";p.fertility=50;p.erosion=12;p.compaction=65;
            int drought=0,heat=0;
            for(int i=0;i<10*GameCalendar.DaysPerYear;i++)
            {
                if(FarmLogistics.Drought(sim.Today))
                {
                    drought++;
                    Assert.Greater(FarmLogistics.Delay(sim.Today),0);
                }
                if(FarmLogistics.Heat(sim.Today)) heat++;
                Days(1);FarmLogistics.Morning(sim);
            }
            Assert.Greater(heat,0);
            Assert.Greater(drought,0);
            Assert.AreEqual(100,p.fertility);
            Assert.Zero(p.SoilLoss);
            Assert.AreEqual(GameCalendar.DaysPerYear,sim.state.farmQuotes.Count);
        }
        [TestCase("fazenda_1")]
        [TestCase("fazenda_2")]
        [TestCase("fazenda_3")]
        public void BarnAndPenAreAccessibleAfterTravel(string id)
        {
            foreach(string key in new[]{"join","tree","silo","cold"})
                Assert.True(Find(key,id).execute().success,key);
            sim.world.SetDistrict("cidade");
            sim.world.SetDistrict("campo");
            var map=sim.world;
            var b=map.Building(id);
            var door=map.Entry(id);
            int x=b.x+11,z=b.z+b.d;
            Assert.False(map.grid.Walkable(x+4,z+3));
            Assert.False(map.grid.Walkable(x-4,z+3));
            Assert.False(map.grid.Walkable(x-6,z+2));
            Assert.True(map.grid.Walkable(x,z+5));
            Assert.NotNull(map.FindPath(door.x,door.z,x,z+5.8f));
            Assert.NotNull(map.FindPath(map.layout.spawnX,map.layout.spawnZ,x,z+5.8f));
            Assert.True(sim.interactions.GetOptions(InteractionTarget.Object(id,"farm_plot")).Exists(o=>o.id=="farm"));
        }

        [Test] public void DirectCostsAreAllocatedOnceEvenAfterRepeatedTap()
        {
            Do("join");Do("buy_soy");Do("sow_soy");Do("insurance");
            var p=sim.state.farms[0];
            double expense=p.Cost("crop");
            Assert.Greater(expense,0);
            Days(4);Do("harvest");
            Assert.AreEqual(expense,p.Cost("soy"));
            Do("seed_soy");
            Assert.AreEqual(expense*90/110,p.Cost("soy"),.001);
            Do("sow_soy");
            Assert.AreEqual(expense*20/110,p.Cost("crop"),.001);
            Do("sell_soy");
            Assert.Zero(p.Cost("soy"));
            sim.time.Advance(30);
            Assert.True(p.firstDelivery);
            Assert.AreEqual("",p.Guide(sim.Today));
            Assert.AreEqual(p.revenue,p.history[p.history.Count-1].gross);
            Do("mill");
            p.corn=120;
            var grind=Find("grind");
            Assert.True(grind.execute().success);
            Assert.False(grind.execute().success);
            Assert.AreEqual(70,p.corn);
            Assert.NotNull(Find("grind"));
        }

        [Test] public void CarrierOutageAndTruckLimits()
        {
            foreach(bool city in new[]{false,true})
            {
                Assert.Zero(FarmMarket.Freight(sim,0,city));
                Assert.LessOrEqual(FarmMarket.Freight(sim,499,city),FarmMarket.Freight(sim,500,city));
                Assert.Greater(FarmMarket.Freight(sim,501,city),FarmMarket.Freight(sim,500,city));
            }
            Do("join");
            var p=sim.state.farms[0];
            p.corn=210;
            var carrier=sim.BusinessAt("transportadora");
            string id=carrier.accountId;
            Do("sell_corn");
            carrier.accountId="missing";
            sim.time.Advance(30);
            Assert.Zero(p.revenue);
            Assert.AreEqual(1,p.transit.Count);
            carrier.accountId=id;
            FarmLogistics.Tick(sim);
            double paid=p.revenue;
            FarmLogistics.Tick(sim);
            Assert.Greater(paid,0);
            Assert.AreEqual(paid,p.revenue);
            sim.state.economy.priceIndex=-1;
            Assert.Zero(FarmMarket.Price(sim,"corn"));
            Assert.Zero(FarmMarket.Freight(sim,100,true));
        }

        [Test] public void IrrigationDoesNotPreventFrost()
        {
            Do("join");
            for(int i=0;i<365 && (FarmLogistics.Hazard(sim.Today)!="Geada" || FarmLogistics.Rain(sim.Today));i++) Days(1);
            Assert.AreEqual("Geada",FarmLogistics.Hazard(sim.Today));
            Do("sow_corn");Do("water");Days(1);
            FarmLogistics.Morning(sim);
            Assert.AreEqual(20,sim.state.farms[0].damage);
            Assert.AreEqual(1,sim.state.farms[0].care);
        }

        [Test] public void HeirReceivesPlotStockContractAndPendingPayment()
        {
            Do("join");Do("piglets");Do("sow_corn");Do("forward");
            var p=sim.state.farms[0];
            p.soy=100; p.corn=60;
            Do("sell_soy_city");
            double locked=p.forwardPrice;
            var heir=sim.state.characters.Find(c=>c!=sim.Player && c.alive && c.AgeYears(sim.Today)>=18 && sim.kin.CanContinueAs(c,out _));
            Assert.NotNull(heir);
            sim.EndGame("Teste");
            sim=sim.kin.ContinueAs(heir.id);
            Assert.NotNull(sim);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            p=sim.state.farms[0];
            Assert.AreEqual(heir.id,p.ownerId);
            Assert.AreEqual(locked,p.forwardPrice);
            Assert.AreEqual(2,p.pigs);
            Assert.AreEqual(60,p.corn);
            Assert.AreEqual(1,p.transit.Count);
            double gross=p.transit[0].gross;
            sim.time.Advance(181);
            Assert.AreEqual(gross,p.revenue);
            Days(3);Do("harvest");
            Assert.AreEqual(60,p.corn);
            Assert.AreEqual(locked*140,p.transit[0].gross,.01);
        }
        [Test] public void TractorRequiresDistinctStripsAndOnePaidPreparation()
        {
            var run=new FieldRun();
            for(int i=0;i<40;i++) run.Step(.25f);
            Assert.AreEqual(FieldRun.Rows,run.Count);
            for(int lane=1;lane<FieldRun.Lanes;lane++)
            {
                run.Steer(1);
                for(int i=0;i<40;i++) run.Step(.25f);
            }
            Assert.IsTrue(run.Complete);
            Do("join"); Do("lease");
            var till=Find("till");
            Assert.True(till.execute().success);
            Assert.False(till.execute().success);
            Do("sow_corn");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            Days(3); Do("harvest");
            var plot=sim.state.farms[0];
            Assert.AreEqual(185,plot.corn);
            Assert.AreEqual(7,plot.tractorUses);
            Assert.False(plot.tilled);
        }

        [Test] public void FarmProcessingAndStorageAreConservative()
        {
            Do("join"); Do("sow_corn");
            var p=sim.state.farms[0];
            p.corn=490;
            Days(3);
            Assert.IsNull(Find("harvest"));
            Do("silo"); Do("harvest"); Do("mill"); Do("grind");
            Assert.AreEqual(580,p.corn);
            Assert.AreEqual(38,p.flour);
            Do("tree"); Days(6); Do("pick"); Do("press"); Do("juice");
            Assert.AreEqual(24,p.juice);
            Assert.Zero(p.mango);
            Assert.IsEmpty(p.mangoExpiry);
            Do("sell_juice_city"); Do("sell_flour");
            sim.time.Advance(240);
            Assert.IsEmpty(p.transit);
            Assert.Greater(p.revenue,p.freight);
        }

        [Test] public void ContractLocksUnitPriceAndResetsOnHarvest()
        {
            Do("join"); Do("sow_corn"); Do("forward"); Do("insurance");
            var p=sim.state.farms[0];
            double price=p.forwardPrice;
            Assert.Greater(price,0);
            sim.state.economy.priceIndex*=1.2;
            Days(3); Do("harvest");
            Assert.Zero(p.corn);
            Assert.AreEqual(140*price,p.transit[0].gross,.01);
            Assert.Zero(p.forwardPrice);
            Assert.False(p.insured);
            sim.time.Advance(61);
            Assert.IsEmpty(p.transit);
        }

        [Test] public void ForecastAndInsuranceMatchTheActualStorm()
        {
            Do("join");
            for(int i=0;i<365 && FarmLogistics.Hazard(sim.Today)=="";i++) Days(1);
            Assert.AreNotEqual("",FarmLogistics.Hazard(sim.Today));
            Do("sow_corn");
            var p=sim.state.farms[0];
            var other=new FarmPlot {placeId="fazenda_2",ownerId=p.ownerId,crop=p.crop,harvest=p.harvest,insured=true};
            sim.state.farms.Add(other);
            Days(1); FarmLogistics.Morning(sim); FarmLogistics.Morning(sim);
            Assert.AreEqual(20,p.damage);
            Assert.Zero(other.damage);
            Assert.Less(p.Yield,other.Yield);
        }

        [Test] public void ProcessedStockExpiresByLotAfterPartialSaleAndReload()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.Produce("juice",24,sim.Today);
            Days(1);
            p.Produce("juice",24,sim.Today);
            p.Produce("juice",24,sim.Today);
            p.basis["juice"]=72;
            Do("sell_juice_part");
            Assert.AreEqual(36,p.juice);
            Assert.AreEqual(1,p.processed.Count);
            Assert.AreEqual(36,p.processed[0].units);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            p=sim.state.farms[0];
            Days(2); FarmLogistics.Morning(sim);
            Assert.AreEqual(36,p.juice);
            Assert.AreEqual(36,p.Cost("juice"),.001);
            Days(1); FarmLogistics.Morning(sim);
            Assert.AreEqual(0,p.Cost("juice"),.001);
            Assert.Zero(p.juice);
            Assert.IsEmpty(p.processed);
        }

        [Test] public void LegacyStockIsDatedOnceAndExpiredFeedCannotBeServed()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.meals=2;p.flour=38;
            FarmLogistics.Morning(sim);
            Assert.AreEqual(2,p.processed.Count);
            Days(10); FarmLogistics.Morning(sim);
            Assert.Zero(p.meals);
            Assert.AreEqual(38,p.flour);
            Days(4); FarmLogistics.Morning(sim);
            Assert.Zero(p.flour);
            Assert.Zero(p.Used);
        }

        [Test] public void TruckQueueSurvivesReloadAndReservesOneSlotPerVehicle()
        {
            Do("join");
            var p=sim.state.farms[0];
            p.silo=true;p.corn=1001;p.soy=120;
            Do("sell_corn");
            Do("sell_soy");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            p=sim.state.farms[0];
            var first=p.transit[0];
            var last=p.transit[1];
            Assert.AreEqual(3,first.trucks);
            Assert.AreEqual(first.loading+90,first.departure);
            Assert.AreEqual(first.departure,last.loading);
            Assert.AreEqual("Na fila da doca",last.Status(sim.Now));
            sim.state.clock=first.due; FarmLogistics.Tick(sim);
            Assert.AreEqual(1,p.transit.Count);
            sim.state.clock=last.due; FarmLogistics.Tick(sim);
            Assert.AreEqual(first.gross+last.gross,p.revenue,.001);
        }

        [TestCase(.017f)]
        [TestCase(.12f)]
        public void PilotFinishesFromInterruptedStrip(float dt)
        {
            var run=new FieldRun();
            for(int i=0;i<8;i++) run.Step(.1f);
            run.Steer(1);
            run.AutoLane=true;
            for(int i=0;i<90/dt && !run.Complete;i++) run.Step(dt);
            Assert.True(run.Complete);
            for(int i=0;i<FieldRun.Lanes;i++)
                for(int j=0;j<FieldRun.Rows;j++) Assert.True(run.Worked(i,j));
        }

        [Test] public void TractorWearAndSeederPersistAndResaleIsOnce()
        {
            Do("join");Do("buytractor");
            var p=sim.state.farms[0];
            Assert.IsNull(Find("lease"));
            p.wear=100;
            Assert.IsNull(Find("till"));
            Assert.IsNull(Find("planter_corn"));
            Do("service");Do("till");Do("planter_corn");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            p=sim.state.farms[0];
            Assert.True(p.tractorOwned);
            Assert.AreEqual(17,p.wear);
            Assert.Zero(p.cornSeed);
            Assert.AreEqual("corn",p.crop);
            var sell=Find("selltractor");
            Assert.True(sell.execute().success);
            double balance=sim.PlayerMoney;
            Assert.False(sell.execute().success);
            Assert.AreEqual(balance,sim.PlayerMoney);
            Assert.False(p.tractorOwned);
        }

        [Test] public void PigletNurseryChangesStageAndReservesOnlyItsOwnCells()
        {
            Do("join");var p=sim.state.farms[0];
            var barn=sim.world.Building(p.placeId);
            int x=barn.x+19,z=barn.z+barn.d;
            p.StockPen(sim.Today);
            p.feeds=4;
            Do("breed");
            Assert.AreEqual(1,p.Nursery(sim.Today));
            Assert.False(sim.world.grid.Walkable(x,z+3));
            Assert.True(sim.world.grid.Walkable(x,z+5));
            Days(4);FarmLogistics.Morning(sim);
            Assert.AreEqual(2,p.Nursery(sim.Today));
            Do("sell_pig");Days(3);
            Assert.AreEqual(4,p.Nursery(sim.Today));
            Do("wean");
            Assert.AreEqual(0,p.Nursery(sim.Today));
            Assert.True(sim.world.grid.Walkable(x,z+3));
            Assert.AreEqual(3,sim.Today-p.herd[0].born);
        }

        [Test] public void CrewWorksOnceAwayFromHomeWithoutTouchingTheBarnCompany()
        {
            Do("join");Do("piglets");Do("sow_corn");
            var p=sim.state.farms[0];
            p.Produce("meals",2,sim.Today);
            double company=sim.GetAccount(sim.BusinessAt(p.placeId).accountId).balance;
            Do("hire");Do("delegate_feed");Do("delegate_harvest");Do("train");
            Days(3);
            sim.world.SetDistrict("cidade");
            double balance=sim.PlayerMoney,total=sim.economy.TotalMoney();
            FarmLogistics.Morning(sim);
            Assert.AreEqual(sim.Today,p.shiftDay);
            Assert.AreEqual(1,p.meals);
            Assert.AreEqual(1,p.feeds);
            Assert.AreEqual("",p.crop);
            Assert.Greater(p.corn,0);
            Assert.AreEqual(balance-p.ShiftCost(sim),sim.PlayerMoney,.01);
            Assert.AreEqual(company,sim.GetAccount(sim.BusinessAt(p.placeId).accountId).balance,.01);
            Assert.AreEqual(total,sim.economy.TotalMoney(),.1);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            p=sim.state.farms[0];
            p.WorkShift(sim);
            Assert.AreEqual(1,p.meals);
            Assert.AreEqual(balance-p.ShiftCost(sim),sim.PlayerMoney,.01);
        }

        [Test] public void CrewNeverSellsAContractOrDebitsWithoutFunds()
        {
            Do("join"); Do("hire"); Do("delegate_harvest");
            Do("sow_corn"); Do("forward");
            var p=sim.state.farms[0];
            Days(3);
            double cash=sim.PlayerMoney;
            FarmLogistics.Morning(sim);
            Assert.AreEqual(cash,sim.PlayerMoney);
            Assert.IsEmpty(p.transit);
            p.forwardPrice=0;
            sim.AccountOf(sim.Player).balance=0;
            p.WorkShift(sim);
            Assert.AreEqual("corn",p.crop);
            Assert.AreEqual(-1,p.shiftDay);
        }

        [Test] public void FlockSurvivesReloadAndEachShelterKeepsAnApproach()
        {
            Do("join"); Do("coop");Do("fold");
            var p=sim.state.farms[0];
            p.corn=6;
            for(int i=0;i<2;i++)
            {
                Do("feed_hens");Do("graze");
                Assert.IsNull(Find("feed_hens"));
                Days(1);FarmLogistics.Morning(sim);
            }
            Do("collect_eggs");Do("graze");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            p=sim.state.farms[0];
            Do("shear");
            Assert.AreEqual(9,p.Used);
            Assert.IsNull(Find("shear"));
            var barn=sim.world.Building(p.placeId);
            var entry=sim.world.Entry(p.placeId);
            foreach(int offset in new[]{13,18})
            {
                int x=barn.x+11+offset,z=barn.z+barn.d;
                Assert.False(sim.world.grid.Walkable(x,z+3));
                Assert.NotNull(sim.world.FindPath(entry.x,entry.z,x+.5f,z+5.5f));
            }
            Do("sell_wool");
            Assert.Zero(p.wool);
            Days(5);FarmLogistics.Morning(sim);
            Assert.Zero(p.eggs.Count);
            Assert.AreEqual(2,p.Used);
        }

        [SetUp] public void Start()
        {
            sim=TestSupport.NewGame();
            sim.world.SetDistrict("campo");
            sim.Player.birthDay=sim.Today-22*GameCalendar.DaysPerYear;
            sim.state.clock=sim.Today*1440+480;
            sim.economy.Transfer(sim.state.economy.worldAccountId,sim.Player.accountId,2000,"Teste");
        }
        InteractionOption Find(string id,string site="fazenda_1") =>
            sim.interactions.GetOptions(InteractionTarget.Place(site)).Find(o=>o.id=="farm")
                .children().Find(o=>o.id=="farm_"+id);
        void Do(string id)
        {
            var action=Find(id);
            Assert.NotNull(action,id);
            Assert.IsTrue(action.execute().success,id);
        }
        void Days(int n) => sim.state.clock=(sim.Today+n)*1440+480;

        [Test] public void DairyNeedsOneFeedAndOneMilkingPerDay()
        {
            Do("join");Do("cow");
            var p=sim.state.farms[0];
            Assert.IsNull(Find("milk"));
            p.corn=5;
            var meal=Find("cow_meal");
            Do("cow_corn");
            Assert.Zero(p.corn);
            Assert.False(meal.execute().success);
            var milk=Find("milk");
            Do("milk");
            Assert.False(milk.execute().success);
            Assert.AreEqual(20,p.Milk);
            sim.time.Advance(1440);
            Assert.Zero(p.Milk);
            Assert.AreEqual(20,p.milkLost);
            Assert.IsNull(Find("milk"));
            Assert.IsNull(Find("cheese"));
        }

        [Test] public void CheeseUsesOldestMilkAndExpiresAfterTenDays()
        {
            Do("join");Do("cow");Do("cow_meal");Do("milk");Do("cold");
            Days(1); Do("cow_meal");Do("milk");Do("cheese");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var p=sim.state.farms[0];
            Days(2); FarmLogistics.Morning(sim);
            Assert.AreEqual(20,p.Milk);
            Assert.AreEqual(2,p.Cheese);
            Days(1); FarmLogistics.Morning(sim);
            Assert.Zero(p.Milk);
            Assert.AreEqual(20,p.milkLost);
            Days(7); FarmLogistics.Morning(sim);
            Assert.Zero(p.Cheese);
            Assert.AreEqual(2,p.cheeseLost);
        }

        [TestCase("milk",20)]
        [TestCase("cheese",2)]
        public void DairyPaysOnlyOnceAtDelivery(string item,int quantity)
        {
            Do("join");Do("cow");Do("cow_meal");Do("milk");
            if(item=="cheese") Do("cheese");
            var plot=sim.state.farms[0];
            var before=sim.PlayerMoney;
            var price=FarmMarket.Price(sim,item);
            var sale=Find("sell_"+item);
            Do("sell_"+item);
            Assert.False(sale.execute().success);
            Assert.Zero(plot.Milk+plot.Cheese);
            Assert.AreEqual(before,sim.PlayerMoney,.001);
            sim.time.Advance(31);
            FarmLogistics.Tick(sim);
            Assert.AreEqual(before+quantity*price-FarmMarket.Freight(sim,quantity,false),sim.PlayerMoney,.01);
            Assert.IsEmpty(plot.transit);
        }

        [Test] public void MixedFarmSurvivesSaveAndBalancesBooks()
        {
            var start=sim.PlayerMoney;
            Do("join");Do("sow_corn");Do("water");Do("tree");Do("piglets");Do("ration");
            Assert.IsNull(Find("water"));
            Assert.IsNull(Find("ration"));
            Assert.IsNull(Find("harvest"));
            Assert.IsNotNull(Find("join","fazenda_2"));
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("campo");
            Days(3);Do("harvest");
            var plot=sim.state.farms[0];
            Assert.AreEqual(170,plot.corn);
            for(int i=0;i<3;i++){ Do("feed"); Days(1); }
            Assert.AreEqual(110,plot.corn);
            Do("pick"); Do("sell_mango"); Do("sell_pig_city");
            double before=FarmMarket.Price(sim,"corn");
            var sell=Find("sell_corn");
            Assert.True(sell.execute().success);
            Assert.False(sell.execute().success);
            Assert.Less(FarmMarket.Price(sim,"corn"),before);
            Assert.AreEqual(0,plot.corn+plot.pigs+plot.mango);
            sim.time.Advance(210);
            Assert.IsEmpty(plot.transit);
            Assert.AreEqual(start+plot.revenue-plot.freight-plot.costs,sim.PlayerMoney,.01);
            Assert.Greater(plot.freight,0);
        }
        [Test] public void SoyAndMarketRespondToPrices()
        {
            Do("join"); Do("buy_soy"); Do("sow_soy"); Days(4); Do("harvest");
            var price=FarmMarket.Price(sim,"soy");
            var quote=Find("sell_soy");
            sim.state.economy.priceIndex*=2;
            Assert.Greater(FarmMarket.Price(sim,"soy"),price);
            Assert.False(quote.execute().success);
            Assert.Greater(FarmMarket.Freight(sim,501,true),FarmMarket.Freight(sim,500,true));
            Do("seed_soy");
            Assert.AreEqual(90,sim.state.farms[0].soy);
            Do("sow_soy");
            var carrier=sim.BusinessAt("transportadora");
            double sales=carrier.weekRevenue;
            Do("sell_soy_city");
            Assert.AreEqual(sales,carrier.weekRevenue);
            Assert.AreEqual(1,sim.state.farms[0].transit.Count);
            sim.time.Advance(180);
            Assert.IsEmpty(sim.state.farms[0].transit);
            Assert.Greater(sim.state.farms[0].freight,0);
            Assert.AreEqual(sales+sim.state.farms[0].freight,carrier.weekRevenue,.01);
            var loaded=SaveSerializer.FromJson(SaveSerializer.ToJson(sim));
            Assert.AreEqual("soy",loaded.farms[0].crop);
            Assert.Greater(loaded.farmSupply["soy"].pressure,0);
        }
        [Test] public void PlotCannotBeActivatedRemotelyOrAsAChild()
        {
            var option=Find("join");
            sim.world.SetDistrict("cidade");
            Assert.False(option.execute().success);
            sim.world.SetDistrict("campo");
            sim.Player.birthDay=sim.Today-12*GameCalendar.DaysPerYear;
            Assert.IsNull(Find("join"));
            Assert.IsEmpty(sim.state.farms);
        }

        [Test] public void DeliverySurvivesTravelSaveAndPaysExactlyOnce()
        {
            Do("join"); Do("sow_corn"); Days(3); Do("harvest");
            var cash=sim.PlayerMoney;
            Do("sell_corn_city");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            sim.world.SetDistrict("cidade");
            var plot=sim.state.farms[0];
            var shipment=plot.transit[0];
            sim.time.Advance(179);
            Assert.AreEqual(cash,sim.PlayerMoney);
            sim.time.Advance(1);
            Assert.IsEmpty(plot.transit);
            FarmLogistics.Tick(sim);
            Assert.AreEqual(cash+shipment.gross-shipment.freight,sim.PlayerMoney,.01);
            Assert.AreEqual(shipment.gross,plot.revenue);
        }

        [Test] public void CropsRotateAndSprinklerOnlyBillsOnDryDays()
        {
            Do("join"); Do("sprinkler"); Do("sow_corn");
            var plot=sim.state.farms[0];
            double expenses=plot.costs;
            int dry=0;
            for(int i=0;i<3;i++)
            {
                if(!FarmLogistics.Rain(sim.Today)) dry++;
                sim.time.Advance(1440);
            }
            Assert.AreEqual(3,plot.care);
            Assert.AreEqual(expenses+7*dry,plot.costs,.01);
            Do("harvest");
            Assert.AreEqual(230,plot.corn);
            Assert.AreEqual(82,plot.fertility);
            Do("buy_soy"); Do("sow_soy");
            Assert.AreEqual(98,plot.fertility);
            Assert.Greater(sim.state.farmQuotes.Count,1);
        }

        [Test] public void RefrigerationExtendsShelfLife()
        {
            Do("join"); Do("tree"); Days(6); Do("pick"); Do("cold");
            var plot=sim.state.farms[0];
            Days(6); FarmLogistics.Morning(sim);
            Assert.AreEqual(36,plot.mango);
            Days(1); FarmLogistics.Morning(sim);
            Assert.AreEqual(36,plot.lost);
            Assert.Zero(plot.mango);
        }

        [Test] public void NewHarvestDoesNotResetOlderFruitAfterReload()
        {
            Do("join"); Do("tree"); Days(6); Do("pick"); Do("cold");
            Days(5); Do("pick");
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var plot=sim.state.farms[0];
            Assert.AreEqual(72,plot.mango);
            Days(2); FarmLogistics.Morning(sim);
            Assert.AreEqual(36,plot.lost);
            Assert.AreEqual(36,plot.mango);
            Assert.AreEqual(sim.Today+5,plot.spoils);
        }

        [Test] public void RejectClosedOrUnfundedPlot()
        {
            var option=Find("join");
            sim.state.clock=sim.Today*1440+1200;
            Assert.False(option.execute().success);
            Days(1);
            sim.AccountOf(sim.Player).balance=0;
            Assert.False(Find("join").execute().success);
            Assert.IsEmpty(sim.state.farms);
        }
    }
}
