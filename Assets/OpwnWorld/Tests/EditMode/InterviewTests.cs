using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The job interview answered question by question, and what an answer is worth.</summary>
    [TestFixture]
    public class InterviewTests
    {
        static Simulation Adult(long seed = 21)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 19);
            return sim;
        }

        /// <summary>A vacancy with an employer the player may sit an interview for.</summary>
        static JobOpening Vacancy(Simulation sim)
        {
            foreach (var o in sim.career.GetOpenings(sim.Player))
                if (o.eligible && !o.freelance) return o;
            Assert.Fail("no vacancy to apply for");
            return null;
        }

        /// <summary>The interview of today ended with the player taking the vacancy.</summary>
        static bool Hired(Simulation sim, JobOpening o) =>
            sim.Player.job != null && sim.Player.job.professionId == o.professionId && sim.Player.job.businessId == o.businessId
            && sim.Player.job.startDay == sim.Today && sim.state.events.interview == null;

        static float Margin(Simulation sim, JobOpening o)
        {
            var prof = sim.content.professions[o.professionId];
            return sim.career.InterviewScore(sim.Player, prof) + (o.apprentice ? 10 : 0) - (prof.difficulty + 15);
        }

        /// <summary>
        /// A vacancy for which the player stands right on the line, so that the answers decide (they can move the score
        /// by 24 points at most: nobody talks their way into a job far above them, or out of one far below).
        /// </summary>
        static JobOpening CloseCall(Simulation sim)
        {
            foreach (var o in sim.career.GetOpenings(sim.Player))
            {
                if (!o.eligible || o.freelance) continue;
                for (int i = 0; i < 6; i++)
                {
                    float m = Margin(sim, o);
                    if (System.Math.Abs(m) <= 4) return o;
                    sim.Player.attr.communication = MathUtil.Clamp100(sim.Player.attr.communication - m * 3f);
                    sim.Player.attr.charisma = MathUtil.Clamp100(sim.Player.attr.charisma - m * 1.5f);
                }
            }
            Assert.Fail("no vacancy within reach");
            return null;
        }

        /// <summary>Answers until the verdict, fixing the score before the last answer so that the result is certain.</summary>
        static string Finish(Simulation sim, float pointsBeforeLastAnswer)
        {
            string last = "";
            int guard = 0;
            while (sim.events.HasPending && guard++ < 10)
            {
                var st = sim.state.events.interview;
                if (st != null && st.asked == CareerSystem.InterviewQuestions - 1) st.points = pointsBeforeLastAnswer;
                last = sim.events.Resolve(0);
            }
            return last;
        }

        [Test]
        public void TheInterviewIsAConversationThatEndsInAVerdict()
        {
            var sim = Adult();
            var o = Vacancy(sim);
            long before = sim.Now;
            Assert.IsTrue(sim.career.Interview(o).success);
            Assert.AreEqual(60, sim.Now - before, "the interview takes its hour");
            Assert.IsNotNull(sim.state.events.interview);
            var asked = new HashSet<string>();
            int questions = 0;
            string verdict = "";
            while (sim.events.HasPending && questions < 10)
            {
                string id = sim.state.events.pending.eventId;
                Assert.AreEqual("interview", sim.content.events[id].context);
                Assert.IsTrue(asked.Add(id), "the same question is never asked twice");
                var view = sim.events.GetPending();
                StringAssert.DoesNotContain("{", view.text);
                foreach (var c in view.choices) StringAssert.DoesNotContain("{", c.label);
                questions++;
                verdict = sim.events.Resolve(0);
                StringAssert.DoesNotContain("{", verdict);
            }
            Assert.AreEqual(CareerSystem.InterviewQuestions, questions);
            Assert.IsNull(sim.state.events.interview, "the interview is over");
            if (Hired(sim, o)) StringAssert.Contains("Contratado", verdict);
            else
            {
                StringAssert.Contains("Não foi dessa vez", verdict);
                Assert.IsFalse(Vacancy2(sim, o).eligible, "a rejected candidate waits before trying the same vacancy again");
            }
        }

        static JobOpening Vacancy2(Simulation sim, JobOpening like)
        {
            foreach (var o in sim.career.GetOpenings(sim.Player))
                if (o.businessId == like.businessId && o.professionId == like.professionId && o.shiftId == like.shiftId) return o;
            return like;
        }

        [Test]
        public void GoodAnswersGetTheJobThatBadAnswersLose()
        {
            var a = Adult();
            var b = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(a)));
            var oa = CloseCall(a);
            var ob = CloseCall(b);
            Assert.AreEqual(oa.professionId, ob.professionId);
            float margin = Margin(a, oa);
            a.career.Interview(oa);
            b.career.Interview(ob);
            // One answer swings at most 9 points and chance 3: sixteen either way settles it.
            Finish(a, -margin + 16);
            Finish(b, -margin - 16);
            Assert.IsTrue(Hired(a, oa), "good answers get the job");
            Assert.IsFalse(Hired(b, ob), "bad answers lose a job that good answers get");
        }

        [Test]
        public void ANegotiatedOfferPaysMore()
        {
            var sim = Adult();
            var o = CloseCall(sim);
            float margin = Margin(sim, o);
            sim.career.Interview(o);
            sim.career.InterviewEffect("raise", 40);
            Assert.AreEqual(15f, sim.state.events.interview.raise, 0.001f, "there is a limit to what can be asked at the door");
            sim.state.events.interview.raise = 10;
            Finish(sim, -margin + 16);
            Assert.IsTrue(Hired(sim, o));
            Assert.AreEqual(1.1f, sim.Player.job.raise, 0.001f);
            Assert.Greater(sim.career.WeeklyGross(sim.Player), o.salary * 1.05);
        }

        [Test]
        public void AnInterviewInterruptedByASaveGoesOn()
        {
            var a = Adult();
            a.career.Interview(Vacancy(a));
            a.events.Resolve(0);
            Assert.IsTrue(a.events.HasPending);
            var b = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(a)));
            Assert.IsNotNull(b.state.events.interview);
            Assert.AreEqual(1, b.state.events.interview.asked);
            Assert.AreEqual(a.state.events.pending.eventId, b.state.events.pending.eventId);
            Finish(a, 0);
            Finish(b, 0);
            Assert.AreEqual(SaveSerializer.ToJson(a), SaveSerializer.ToJson(b));
        }

        [Test]
        public void AVacancyThatCannotBeTakenIsRefusedWithoutAnInterview()
        {
            var sim = Adult();
            JobOpening closed = null;
            foreach (var o in sim.career.GetOpenings(sim.Player)) if (!o.eligible) { closed = o; break; }
            if (closed == null) Assert.Ignore("every vacancy is open to this person");
            var r = sim.career.Interview(closed);
            Assert.IsFalse(r.success);
            Assert.IsNull(sim.state.events.interview);
            Assert.IsFalse(sim.events.HasPending);
        }

        [Test]
        public void ARaiseWonInAnEventReachesThePayAndHasACeiling()
        {
            var sim = Adult();
            var o = CloseCall(sim);
            float margin = Margin(sim, o);
            sim.career.Interview(o);
            Finish(sim, -margin + 16);
            Assert.IsTrue(Hired(sim, o));
            double before = sim.career.WeeklyGross(sim.Player);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "raise", value = 5 } }, "");
            Assert.AreEqual(1.05f, sim.Player.job.raise, 0.001f);
            Assert.Greater(sim.career.WeeklyGross(sim.Player), before);
            for (int i = 0; i < 40; i++) sim.career.GrantRaise(10);
            Assert.AreEqual(CareerSystem.RaiseCap, sim.Player.job.raise, 0.001f);
        }

        // ------------------------------------------------------------------ content

        [Test]
        public void EveryAnswerToAQuestionCounts()
        {
            var content = TestSupport.Content();
            int general = 0;
            foreach (var ev in content.eventList)
            {
                if (ev.context != "interview") continue;
                Assert.GreaterOrEqual(ev.choices.Count, 2, ev.id);
                if (ev.conditions.Count == 0) general++;
                foreach (var c in ev.choices)
                {
                    Assert.AreEqual(0, c.conditions.Count, ev.id + ": an answer is always possible");
                    bool counts = c.effects.Exists(e => e.type == "interview");
                    foreach (var o in c.outcomes) if (o.effects.Exists(e => e.type == "interview")) counts = true;
                    Assert.IsTrue(counts, ev.id + " / " + c.label + ": the answer changes nothing in the interview");
                }
            }
            Assert.GreaterOrEqual(general, CareerSystem.InterviewQuestions + 3, "enough questions that anybody may be asked");
        }

        [Test]
        public void EveryProfessionalFamilyWithAnEmployerHasItsOwnQuestion()
        {
            var content = TestSupport.Content();
            var withQuestion = new HashSet<string>();
            foreach (var ev in content.eventList)
            {
                if (ev.context != "interview") continue;
                foreach (var c in ev.conditions) if (c.type == "interviewArea") withQuestion.Add(c.key);
            }
            var areas = new HashSet<string>();
            foreach (var p in content.professionList) if (!p.selfEmployed) areas.Add(p.area);
            foreach (var area in areas) Assert.IsTrue(withQuestion.Contains(area), "no interview question for the area '" + area + "'");
            foreach (var area in withQuestion) Assert.IsTrue(areas.Contains(area), "a question for the unknown area '" + area + "'");
        }

    }
}
