using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class FarmTests
    {
        Simulation sim;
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
