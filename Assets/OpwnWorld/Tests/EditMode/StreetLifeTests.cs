using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class StreetLifeTests
    {
        [TestCase("lamp")]
        [TestCase("busstop")]
        [TestCase("car")]
        [TestCase("bench")]
        public void StreetFurnitureBlocksTheBodyEvenWhenDecorative(string type)
        {
            var g=new NavGrid(12,12);
            g.Fill(0,0,12,12,10);
            StreetFootprint.Mark(g,new PropDef {type=type,x=5.5f,z=5.5f,solid=false,rot=90});
            Assert.IsFalse(g.CanStand(5.5f,5.5f));
            Assert.IsFalse(g.CanStand(4.94f,5.5f));
            if(type=="car") Assert.IsFalse(g.CanStand(7.5f,5.5f));
            var path=g.FindPath(1.5f,5.5f,10.5f,5.5f);
            Assert.Greater(path.Count,2);
            for(int i=1;i<path.Count;i++)
            for(int k=0;k<=100;k++)
            {
                var a=path[i-1]; var b=path[i];
                Assert.IsTrue(g.CanStand(a.x+(b.x-a.x)*k/100f,a.z+(b.z-a.z)*k/100f));
            }
        }

        [Test]
        public void WeekHasJourneysAndWeekendService()
        {
            var sim=TestSupport.NewGame(2026);
            int weekend=0,trips=0;
            foreach(var c in sim.state.characters)
            {
                if(c==sim.Player || !c.alive) continue;
                for(long day=sim.Today;day<sim.Today+7;day++)
                {
                    var plan=sim.npcs.PlanFor(c,day);
                    int cursor=0;
                    for(int i=0;i<plan.count;i++)
                    {
                        var seg=plan.segments[i];
                        Assert.AreEqual(cursor,seg.start);
                        Assert.Greater(seg.end,seg.start);
                        cursor=seg.end;
                        if(seg.activity==NpcActivity.Travel)
                        {
                            Assert.AreNotEqual(seg.origin,seg.destination);
                            Assert.IsNull(seg.placeId);
                            trips++;
                        }
                        if(seg.activity==NpcActivity.Work && GameCalendar.Weekday(day)>=5) weekend++;
                    }
                    Assert.AreEqual(1440,cursor);
                }
            }
            Assert.Greater(weekend,0);
            Assert.Greater(trips,0);
        }
    }
}
