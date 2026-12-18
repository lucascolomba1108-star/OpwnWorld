using System.Linq;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class DevelopmentTests
    {
        [Test]
        public void ProjectSurvivesReloadPaysWorkersAndCollectsRentWithoutCreatingMoney()
        {
            var sim=TestSupport.NewGame(42);
            var d=sim.development;
            Assert.IsFalse(d.Buy(0).success);
            Assert.IsFalse(d.Register().success);
            sim.Player.birthDay=sim.Today-25*GameCalendar.DaysPerYear;
            double total=sim.economy.TotalMoney();
            sim.economy.Transfer(sim.economy.Treasury.id,sim.Player.accountId,15000,"Teste");
            Assert.IsTrue(d.Register().success);
            Assert.IsTrue(d.Buy(0).success);
            Assert.IsFalse(d.Buy(0).success);
            Assert.IsTrue(d.Edit(0,3,1,2,1).success);
            Assert.IsTrue(d.Start(0).success);
            Assert.IsFalse(d.Edit(0,4,1,2,1).success);
            Assert.IsFalse(d.Furnish(0,1).success);
            d.Day(1); d.Day(1);
            Assert.AreEqual(1,d.At(0).progress);
            Assert.IsFalse(sim.content.world.District("cidade").buildings.Exists(b=>b.placeId=="urban_0"));
            sim=Simulation.FromState(TestSupport.FreshContent(),SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            d=sim.development;
            for(int i=2;i<=5;i++) d.Day(i);
            var l=d.At(0);
            Assert.IsTrue(l.Ready);
            Assert.AreEqual(l.budget,l.paid,.001);
            Assert.IsTrue(d.Furnish(0,1).success);
            Assert.IsTrue(d.Furnish(0,0).success);
            sim.world.SetDistrict("cidade");
            Assert.IsFalse(sim.world.grid.Walkable(Development.X[0]+5,Development.Z[0]));
            Assert.IsTrue(d.ImproveAccess(0).success);
            Assert.IsTrue(sim.world.grid.Walkable(Development.X[0]+5,Development.Z[0]));
            Assert.IsTrue(d.Move(0,0).success);
            Assert.AreEqual("sofa",l.furniture[0]);
            d.Day(7);
            Assert.Greater(l.receipts,0);
            var employee=sim.GetCharacter(sim.GetBusiness(l.tenant).employeeIds[0]);
            Assert.AreEqual(l,d.Assignment(employee));
            Assert.AreEqual(l.Id,sim.npcs.PlaceAt(employee,8*GameCalendar.MinutesPerDay+10*60));
            Assert.AreEqual(1,d.State.publicWorks,sim.economy.Treasury.balance+" next "+d.State.nextExpansion+" last "+d.State.lastDay);
            Assert.AreEqual(total,sim.economy.TotalMoney(),.01);
            sim.world.SetDistrict("cidade");
            Assert.AreEqual(3,sim.world.Building(l.Id).floors);
            Assert.AreEqual(2,sim.world.ObjectsIn(l.Id).Count);
        }

        [Test]
        public void EveryLotHasAccessAndDoesNotDisplaceAnotherBuilding()
        {
            var sim=TestSupport.NewGame(42);
            var w=sim.world;
            w.SetDistrict("cidade");
            for(int i=0;i<Development.X.Length;i++)
            {
                int x=Development.X[i],z=Development.Z[i];
                Assert.IsFalse(w.layout.buildings.Any(b=>b.x<x+8 && b.x+b.w>x && b.z<z+7 && b.z+b.d>z));
                sim.state.development.lots.Add(new CityLot{site=i,progress=3,budget=100,owner="city",plan=1});
            }
            sim=Simulation.FromState(TestSupport.FreshContent(),SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            w=sim.world; w.SetDistrict("cidade");
            foreach(var l in sim.state.development.lots)
            {
                var e=w.Entry(l.Id);
                Assert.IsTrue(w.grid.Walkable((int)e.x,(int)e.z));
                var stop=w.BusStop();
                Assert.IsNotEmpty(w.FindPath(stop.x,stop.z,e.x,e.z),l.Id);
            }
        }

        [Test]
        public void NamedSuccessorInheritsBuildingAndWitnessHistory()
        {
            var sim=TestSupport.NewGame(42);
            var heir=sim.state.characters.First(c=>c!=sim.Player && c.AgeYears(sim.Today)>=18 && sim.kin.CanContinueAs(c,out _));
            sim.state.legacy.chosen=heir.id;
            sim.legacy.Record("Passeio",heir.id);
            sim.state.development.lots.Add(new CityLot{site=1,owner=sim.Player.id});
            sim.state.development.builder=sim.Player.id;
            Assert.IsTrue(sim.kin.Successors().Any(s=>s.who==heir));
            sim.state.meta.gameOver=true;
            sim.Player.alive=false;
            sim=sim.kin.ContinueAs(heir.id);
            Assert.AreEqual(heir.id,sim.state.development.builder);
            Assert.IsTrue(sim.development.Own(sim.development.At(1)));
            Assert.AreEqual("Passeio",sim.state.legacy.stories[0].text);
            Assert.IsEmpty(sim.state.legacy.chosen);
        }

        [Test]
        public void WeekendVisitPreservesAddressAndPlanningIsPrivate()
        {
            var sim=TestSupport.NewGame(42);
            var kid=sim.state.characters.First(c=>c!=sim.Player && c.alive && c.AgeYears(sim.Today)<18 && c.homePlaceId!=sim.Player.homePlaceId);
            var address=kid.homePlaceId;
            sim.state.kin.support.Add(new SupportState{kidId=kid.id,playerPays=true});
            Assert.IsNull(sim.legacy.VisitHome(kid,5));
            sim.state.legacy.sharedWeekends=true;
            Assert.IsNull(sim.legacy.VisitHome(kid,4));
            Assert.AreEqual(sim.Player.homePlaceId,sim.legacy.VisitHome(kid,5));
            Assert.AreEqual(address,kid.homePlaceId);
            sim.state.legacy.pausePlanning=true;
            Assert.IsFalse(sim.family.CanTryForBaby(out var why));
            Assert.IsTrue(why.Contains("Rede de apoio"));
            Assert.IsEmpty(sim.state.legacy.stories);
        }
    }
}
