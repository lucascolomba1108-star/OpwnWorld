using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class FarmTests
    {
        Simulation sim;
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
