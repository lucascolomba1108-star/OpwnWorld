using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class ActionVisibilityTests
    {
        [Test]
        public void HidesUnavailableLeavesAndEmptyGroupsWithoutExecutingAnything()
        {
            int calls=0;
            var action=new InteractionOption {enabled=false, execute=()=>{ calls++; return null; }};
            var list=new List<InteractionOption> {action,InteractionOption.Disabled("Indisponível",""),new InteractionOption()};
            var category=new InteractionOption {children=()=>list};
            var parent=new InteractionOption {children=()=>new List<InteractionOption>{category}};
            Assert.IsFalse(action.Available);
            Assert.IsFalse(parent.Available);
            action.enabled=true;
            Assert.IsTrue(parent.Available);
            category.enabled=false;
            Assert.IsFalse(parent.Available);
            Assert.AreEqual(0,calls);
        }

        [Test]
        public void APageIsAnActionAndDisabledMenusAreNotExpanded()
        {
            var screen=new InteractionOption {page=()=>null};
            Assert.IsTrue(screen.Available);
            var menu=new InteractionOption {enabled=false,children=()=>throw new System.Exception()};
            Assert.IsFalse(menu.Available);
        }

        [Test]
        public void OpeningSchoolDoesNotIntroduceEveryoneToPlayer()
        {
            var sim=TestSupport.NewGame(2026);
            sim.state.clock=480;
            var list=sim.interactions.GetOptions(InteractionTarget.Place("school_public"));
            var strangers=sim.npcs.PeopleAt("school_public",sim.Now).FindAll(n=>sim.Player.GetRelationship(n.id)==null);
            Assert.IsNotEmpty(strangers);
            var visible=list.FindAll(o=>o.Available);
            Assert.IsTrue(visible.Exists(o=>o.id=="people"));
            foreach(var person in strangers) Assert.IsNull(sim.Player.GetRelationship(person.id));
        }
    }
}
