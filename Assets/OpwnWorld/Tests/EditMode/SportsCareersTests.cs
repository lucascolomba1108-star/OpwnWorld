using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The coach's and the agent's careers: the ladder, the work, the board, the portfolio, the deals, and the way they live through saves and successions.</summary>
    [TestFixture]
    public class SportsCareersTests
    {
        // ------------------------------------------------------------------ helpers

        /// <summary>An adult, early in a year (so the Mondays of the year are all ahead).</summary>
        static Simulation City(long seed = 42, int age = 26)
        {
            var sim = TestSupport.NewGame(seed);
            if (age > sim.PlayerAge) TestSupport.LiveUntilAge(sim, age);
            Assert.IsFalse(sim.state.meta.gameOver);
            sim.sports.Ensure(sim.Today);
            int guard = 0;
            while (GameCalendar.DayOfYear(sim.Today) > 10 && guard++ < 40) TestSupport.LiveDays(sim, 1);
            sim.sports.Ensure(sim.Today);
            var p = sim.Player;
            p.needs.energy = 90; p.needs.health = 90; p.needs.satiety = 80;
            return sim;
        }

        static string Town(Simulation sim) => sim.world.DistrictOf(sim.Player.homePlaceId);

        static List<TeamState> TownTeams(Simulation sim, string sport)
        {
            var list = new List<TeamState>();
            foreach (var t in sim.state.sports.teams) { var d = sim.sports.Def(t.id); if (d.sport == sport && d.town == Town(sim)) list.Add(t); }
            list.Sort((a, b) => a.rating != b.rating ? a.rating.CompareTo(b.rating) : string.CompareOrdinal(a.id, b.id));
            return list;
        }

        static TeamState Weakest(Simulation sim, string sport = "futebol") => TownTeams(sim, sport)[0];
        static TeamState Strongest(Simulation sim, string sport = "futebol") { var l = TownTeams(sim, sport); return l[l.Count - 1]; }

        /// <summary>A mark of a long career as an athlete, the right studies and a name: what a club likes to read.</summary>
        static void Prepare(Simulation sim, bool course = true)
        {
            var p = sim.Player;
            sim.state.sports.me.matches = 40; sim.state.sports.me.titles = 1;
            sim.events.SetMark("s_veterano");
            p.skills["esporte"] = 70; p.skills["gestao"] = 30; p.skills["negociacao"] = 40;
            p.attr.Set("reputation", 50);
            if (course && !p.education.completedCourses.Contains("educacao_fisica")) p.education.completedCourses.Add("educacao_fisica");
        }

        static void Stranger(Simulation sim)
        {
            var p = sim.Player;
            sim.state.sports.me.matches = 0; sim.state.sports.me.titles = 0;
            sim.events.ClearMark("s_veterano");
            p.skills["esporte"] = 5; p.skills["gestao"] = 0; p.skills["negociacao"] = 0;
            p.attr.Set("reputation", 10);
            p.education.completedCourses.Remove("educacao_fisica");
        }

        static void Vacate(Simulation sim, TeamState t, int daysAgo = 8)
        {
            t.coachId = "";
            t.vacantSince = sim.Today - daysAgo;
        }

        /// <summary>Puts the player on the bench of a team without the formalities (the formalities have their own tests).</summary>
        static void MakeHead(Simulation sim, TeamState t)
        {
            var c = sim.state.sports.coaching;
            c.role = "treinador"; c.teamId = t.id; c.since = sim.Today; c.trust = 60; c.focus = "tatico";
            c.pay = sim.sports.HeadPay(t);
            t.coachId = ""; t.vacantSince = -1;
        }

        static long Monday(Simulation sim, int nth)
        {
            long start = sim.state.sports.yearStart;
            return start + 7L * nth;
        }

        static void GoTo(Simulation sim, long day, int minuteOfDay)
        {
            long target = day * GameCalendar.MinutesPerDay + minuteOfDay;
            int guard = 0;
            while (sim.Now < target && guard++ < 20000 && !sim.state.meta.gameOver)
            {
                var p = sim.Player;
                p.needs.energy = 90; p.needs.satiety = 85; p.needs.health = 90; p.needs.hygiene = 80;
                sim.time.Advance((int)Math.Min(60, target - sim.Now), sim.content.activities["rest"]);
                TestSupport.ResolvePending(sim);
            }
            Assert.AreEqual(target, sim.Now, "reached the hour");
        }

        static FixtureState NextMatch(Simulation sim, TeamState t)
        {
            var f = sim.sports.NextFixture(t.id);
            Assume.That(f != null, "a match left this year");
            return f;
        }

        static void GiveClubCash(Simulation sim, TeamState t, double amount)
        {
            sim.economy.Transfer(sim.state.economy.worldAccountId, t.accountId, amount, "Teste");
        }

        static double Treasury(Simulation sim) => sim.GetAccount(sim.state.economy.treasuryAccountId).balance;

        /// <summary>A member of a squad of the town who is nobody's client yet.</summary>
        static CharacterState SomeoneOf(Simulation sim, TeamState t, int index = 0) => sim.sports.Squad(t)[index];

        // ------------------------------------------------------------------ the ladder of the coach

        [Test]
        public void AStrangerDoesNotBecomeACoachAndSomebodyPreparedDoes()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            Vacate(sim, team);
            Stranger(sim);
            float strangerNota = (float)Math.Round(sim.sports.CoachNota(), 1);
            Assert.Less(sim.sports.CoachNota(), sim.sports.CoachBar(team), "an unknown has no résumé");
            Assert.IsFalse(sim.sports.CanApply(team, out string why));
            StringAssert.Contains("currículo", why);
            Assert.IsFalse(sim.sports.Apply(team).success);
            Assert.AreEqual("", s.coaching.applied);

            Prepare(sim);
            Assert.GreaterOrEqual(sim.sports.CoachNota(), sim.sports.CoachBar(team));
            Assert.IsTrue(sim.sports.CanApply(team, out why), why);
            float chance = sim.sports.WinChance(team, out float rival);
            Console.WriteLine("weakest club: bar " + Math.Round(sim.sports.CoachBar(team)) + ", stranger's mark " + strangerNota + ", prepared veteran's mark " + Math.Round(sim.sports.CoachNota()) + " against " + Math.Round(rival) + " of the best resident: chance " + Math.Round(chance * 100) + "%");
            Assert.Greater(chance, 0.5f, "a prepared candidate beats the best of a small town: " + chance + " against " + rival);

            // The club answers at the next Monday after the week it stood open, deciding by its own luck.
            Assert.IsTrue(sim.sports.Apply(team).success);
            Assert.AreEqual(team.id, s.coaching.applied);
            long monday = Monday(sim, 2);
            Assume.That(monday > sim.Today);
            for (long salt = 1; salt < 500 && sim.sports.VacancyLuck(team, monday) >= chance; salt++) s.salt = salt;
            Assert.Less(sim.sports.VacancyLuck(team, monday), chance);
            sim.sports.DayStart(monday);
            Assert.AreEqual("treinador", s.coaching.role);
            Assert.AreEqual(team.id, s.coaching.teamId);
            Assert.AreEqual("", team.coachId, "the player is the coach: no person of the town holds the post");
            Assert.IsTrue(sim.sports.IsPlayerCoached(team));
            Assert.IsFalse(sim.sports.VacancyOpen(team));
            Assert.IsTrue(sim.events.HasMark("s_treinador"));
            Assert.AreEqual(sim.sports.HeadPay(team), s.coaching.pay, 0.01);
            Assert.IsNull(sim.sports.Coach(team));
            Assert.Greater(sim.sports.Strength(team), 0);
        }

        [Test]
        public void TheClubMayPreferSomeoneFromTheTown()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Strongest(sim);
            Prepare(sim, false);
            // A good record, but not the best of a town that has people for the job.
            sim.state.sports.me.matches = 30; sim.state.sports.me.titles = 0; sim.events.ClearMark("s_veterano");
            sim.Player.skills["esporte"] = 60; sim.Player.skills["gestao"] = 5; sim.Player.attr.Set("reputation", 40);
            Vacate(sim, team);
            Assert.IsTrue(sim.sports.CanApply(team, out string why), why);
            float chance = sim.sports.WinChance(team, out float rival);
            Console.WriteLine("best club of the town: bar " + Math.Round(sim.sports.CoachBar(team)) + ", player's mark " + Math.Round(sim.sports.CoachNota()) + " against " + Math.Round(rival) + " of the best resident: chance " + Math.Round(chance * 100) + "%");
            Assert.That(chance, Is.InRange(0.05f, 0.9f));
            Assert.IsTrue(sim.sports.Apply(team).success);
            long monday = Monday(sim, 2);
            for (long salt = 1; salt < 500 && sim.sports.VacancyLuck(team, monday) < chance; salt++) s.salt = salt;
            Assume.That(sim.sports.VacancyLuck(team, monday) >= chance);
            sim.sports.DayStart(monday);
            Assert.AreEqual("", s.coaching.role, "the club chose another name");
            Assert.AreEqual("", s.coaching.applied);
            Assert.AreNotEqual("", team.coachId, "somebody of the town got the post");
            Assert.AreEqual(-1, team.vacantSince);
            Assert.IsFalse(sim.sports.IsPlayerCoached(team));
        }

        [Test]
        public void AbigClubAsksForMoreThanASmallOne()
        {
            var sim = City();
            Prepare(sim, false);   // no course: a record as an athlete and a name
            var weak = Weakest(sim);
            var strong = Strongest(sim);
            Assert.Greater(sim.sports.CoachBar(strong), sim.sports.CoachBar(weak));
            Vacate(sim, weak);
            Assert.IsTrue(sim.sports.CanApply(weak, out string why), why);
            // A career as an athlete that is only half of that does not open the door of the best club.
            sim.state.sports.me.matches = 20; sim.state.sports.me.titles = 0; sim.events.ClearMark("s_veterano");
            sim.Player.skills["esporte"] = 30; sim.Player.skills["gestao"] = 5; sim.Player.attr.Set("reputation", 20);
            Vacate(sim, strong);
            Assert.IsFalse(sim.sports.CanApply(strong, out why));
            Assert.IsTrue(why.Contains("currículo"), why);
        }

        [Test]
        public void ThePostOpensForSomebodyWithAResumeButIsFilledAtOnceOtherwise()
        {
            // Without a résumé the club replaces a coach who died the way it always did.
            var plain = City(42, 26);
            Stranger(plain);
            var team = Weakest(plain);
            var old = plain.sports.Coach(team);
            old.alive = false; old.deathDay = plain.Today;
            plain.sports.Ensure(plain.state.sports.yearStart + GameCalendar.DaysPerYear);
            Assert.IsNotNull(plain.sports.Coach(team));
            Assert.AreNotEqual(old, plain.sports.Coach(team));

            // With one, the post stands open for the week and the player may apply.
            var sim = City(42, 26);
            Prepare(sim);
            team = Weakest(sim);
            old = sim.sports.Coach(team);
            old.alive = false; old.deathDay = sim.Today;
            sim.sports.Ensure(sim.state.sports.yearStart + GameCalendar.DaysPerYear);
            Assert.AreEqual("", team.coachId);
            Assert.IsTrue(sim.sports.VacancyOpen(team));
            Assert.IsTrue(sim.sports.CanApply(team, out string why), why);
            Assert.IsTrue(sim.phone.notices.Page().items.Exists(i => i.title != null && i.title.Contains("Vaga de treinador")));
        }

        [Test]
        public void TheFirstRungIsAssistantAndItIsNotOpenToEveryone()
        {
            var sim = City();
            var s = sim.state.sports;
            var door = sim.content.opportunities["op_auxiliar_tecnico"];
            Assert.AreEqual("esporte", door.domain);
            Stranger(sim);
            float stranger = sim.opportunities.KnockOdds(door);
            Prepare(sim);
            float prepared = sim.opportunities.KnockOdds(door);
            Assert.Less(stranger, 0.25f, "an unknown can knock, rarely");
            Assert.Greater(prepared, 0.5f);
            Assert.Greater(prepared, stranger * 2f);
            Console.WriteLine("assistant door: stranger " + Math.Round(stranger * 100) + "%, veteran with the course " + Math.Round(prepared * 100) + "%");

            var r = sim.opportunities.Knock("op_auxiliar_tecnico", 0f);
            Assert.IsTrue(r.success, r.message);
            var c = s.coaching;
            Assert.AreEqual("auxiliar", c.role);
            var team = sim.sports.Team(c.teamId);
            Assert.AreEqual(Weakest(sim).id, team.id, "the first rung is the weakest club of the town");
            Assert.IsTrue(sim.events.HasMark("s_auxiliar"));
            Assert.AreEqual(Math.Round(sim.sports.HeadPay(team) * 0.4), c.pay, 0.5, "an assistant earns a part of the head coach's pay");
            Assert.IsNotNull(sim.sports.Coach(team), "the head coach is a person of the town");
            Assert.IsFalse(sim.sports.IsHeadCoach);
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "coach", key = "head", value = 1 }));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "coach", key = "assistant", value = 1 }));
            Assert.IsFalse(sim.opportunities.CanKnock(door, out _), "already on a staff");
        }

        [Test]
        public void AnAssistantLearnsTheCraftOrIsLetGoForNotShowingUp()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            Assert.IsTrue(sim.opportunities.Knock("op_auxiliar_tecnico", 0f).success);
            var team = sim.sports.CoachTeam;
            var c = s.coaching;

            // A session with the squad: skills, the head coach's opinion, the relationship.
            long day = sim.Today;
            while (sim.sports.FixtureOn(team.id, day) != null || GameCalendar.Weekday(day) == 0) day++;
            Assume.That(day < s.yearStart + 14, "a free day early in the year");
            GoTo(sim, day, 9 * 60);
            float merit = c.merit, gestao = sim.Player.Skill("gestao");
            var r = sim.sports.CoachSession();
            Assert.IsTrue(r.success, r.message);
            Assert.Greater(c.merit, merit);
            Assert.Greater(sim.Player.Skill("gestao"), gestao);
            Assert.AreEqual(1, c.sessions);
            Assert.IsFalse(sim.sports.CoachSession().success, "once a day");
            sim.sports.DayStart(Monday(sim, 1) + 7);   // the week is read on the Monday
            Assert.AreEqual(0, c.sessions);
            Assert.AreEqual(0, c.weeksWithout);
            Assert.AreEqual(1, c.assistantWeeks);

            // Three weeks without showing up and the staff lets the assistant go.
            sim.sports.DayStart(Monday(sim, 3));
            sim.sports.DayStart(Monday(sim, 3) + 7);
            Assert.AreEqual("auxiliar", c.role);
            sim.sports.DayStart(Monday(sim, 3) + 14);
            Assert.AreEqual("", s.coaching.role, "dismissed");
            Assert.AreEqual(1, s.coaching.fired);
            Assert.IsTrue(sim.events.HasMark("s_demitido"));
        }

        [Test]
        public void AnAssistantAtTheClubIsInTheRaceWithoutApplyingAndGetsAnAdvantage()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim, false);
            // A modest record: enough for the weakest club's door, not enough to be sure of the post.
            sim.state.sports.me.matches = 16; sim.state.sports.me.titles = 0; sim.events.ClearMark("s_veterano");
            sim.Player.skills["esporte"] = 45; sim.Player.skills["gestao"] = 5; sim.Player.attr.Set("reputation", 25);
            Assert.IsTrue(sim.opportunities.Knock("op_auxiliar_tecnico", 0f).success);
            var team = sim.sports.CoachTeam;
            float outsider = 0;
            {
                float with = sim.sports.WinChance(team);
                var c = s.coaching;
                string role = c.role; c.role = ""; c.teamId = "";
                outsider = sim.sports.WinChance(team);
                c.role = role; c.teamId = team.id;
                Assert.Greater(with, outsider, "being in the house counts");
            }
            Vacate(sim, team);
            Assert.IsTrue(sim.sports.CanApply(team, out string why), why);
            float chance = sim.sports.WinChance(team);
            long monday = Monday(sim, 2);
            for (long salt = 1; salt < 500 && sim.sports.VacancyLuck(team, monday) >= chance; salt++) s.salt = salt;
            sim.sports.DayStart(monday);
            Assert.AreEqual("treinador", s.coaching.role, "promoted from the staff without sending a résumé");
            Assert.AreEqual(team.id, s.coaching.teamId);
            Assert.GreaterOrEqual(s.coaching.trust, 65f, "a promotion starts with more trust");
        }

        [Test]
        public void ASeasonedAthleteIsInvitedToTheStaff()
        {
            var sim = City();
            var door = sim.content.opportunities["op_convite_comissao"];
            Stranger(sim);
            Assert.IsFalse(sim.opportunities.Eligible(door), "only a veteran gets the invitation");
            Prepare(sim);
            Assert.IsTrue(sim.opportunities.Eligible(door));
            Assert.AreEqual("", door.knock, "it only comes");
            Assert.Greater(sim.opportunities.SeasonChance(door), 0.2f);
            // The same design as the politics doors: it opens by the player's readiness and luck, and is accepted from the phone.
            sim.state.opportunities.open.Add(new OpenOffer { id = door.id, untilDay = sim.Today + 10 });
            Assert.IsTrue(sim.opportunities.Accept(door.id).success);
            Assert.AreEqual("auxiliar", sim.state.sports.coaching.role);
        }

        [Test]
        public void AnAthleteCannotCoachTheSameTeamOrTheSameSport()
        {
            var sim = City(42, 24);
            Prepare(sim);
            var p = sim.Player;
            p.attr.fitness = 85; p.attr.discipline = 85; p.attr.communication = 85; p.attr.creativity = 85;
            var mine = Weakest(sim);
            Assert.IsTrue(sim.sports.Tryout(mine, 0f).success);
            var other = TownTeams(sim, "futebol")[1];
            Vacate(sim, other);
            Assert.IsFalse(sim.sports.CanApply(other, out string why));
            StringAssert.Contains("mesmo esporte", why);
            var hoops = Weakest(sim, "basquete");
            Vacate(sim, hoops);
            Assert.IsTrue(sim.sports.CanApply(hoops, out why), why);
            MakeHead(sim, hoops);
            Assert.IsFalse(sim.sports.CanTryout(TownTeams(sim, "basquete")[1], out why));
            // From the staff of a team one does not try out for it either.
            sim.sports.Leave();
            Assert.IsFalse(sim.sports.CanTryout(hoops, out why));
            StringAssert.Contains("comissão técnica", why);
            Assert.IsTrue(sim.sports.IsTeammate(sim.sports.Squad(hoops)[0]), "the squad one coaches is one's team");
        }

        // ------------------------------------------------------------------ the work

        [Test]
        public void TheWeeksFocusMovesStrengthMoraleAndInjuries()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            MakeHead(sim, team);
            var c = s.coaching;
            c.hurt.Clear();
            float baseline = sim.sports.Strength(team);

            c.focus = "fisico";
            float morale = team.morale;
            sim.sports.DayStart(Monday(sim, 1));
            c.hurt.Clear();
            Assert.Greater(c.condition, 0f);
            Assert.Less(team.morale, morale, "hard work wears the squad");
            Assert.Greater(sim.sports.Strength(team), baseline, "the training shows in the strength used in matches");

            c.focus = "tatico";
            sim.sports.DayStart(Monday(sim, 2));
            c.hurt.Clear();
            Assert.Greater(c.tactics, 0f);

            c.focus = "descanso";
            morale = team.morale;
            sim.sports.DayStart(Monday(sim, 3));
            Assert.Greater(team.morale, morale, "rest lifts the mood");

            c.focus = "base";
            float rating = team.rating;
            sim.sports.DayStart(Monday(sim, 3));
            Assert.Greater(team.rating, rating, "the youth work builds the name of the club, slowly");
            Assert.Less(team.rating - rating, 1f);
            Assert.IsTrue(sim.sports.SetFocus("fisico").success);
            Assert.AreEqual("fisico", c.focus);
            Assert.IsFalse(sim.sports.SetFocus("churrasco").success);

            // The sessions the coach runs himself make the week count for more.
            var a = City(42, 26);
            var b = City(42, 26);
            foreach (var (sim2, sessions) in new[] { (a, 0), (b, 3) })
            {
                var t2 = Weakest(sim2);
                MakeHead(sim2, t2);
                sim2.state.sports.coaching.focus = "tatico";
                sim2.state.sports.coaching.sessions = sessions;
                sim2.sports.DayStart(Monday(sim2, 1));
            }
            Assert.Greater(b.state.sports.coaching.tactics, a.state.sports.coaching.tactics);
        }

        [Test]
        public void TheRiskOfInjuriesFollowsTheFocusAndInjuredPlayersLeaveTheSide()
        {
            // Over many weeks the physical focus hurts more people than rest does (luck is the town's own, not the game's).
            int hurtPhysical = 0, hurtRest = 0;
            foreach (var focus in new[] { "fisico", "descanso" })
            {
                var sim = City(42, 26);
                var team = Weakest(sim);
                MakeHead(sim, team);
                var c = sim.state.sports.coaching;
                c.focus = focus;
                int count = 0;
                for (int w = 1; w < 3; w++)
                {
                    for (int i = 0; i < 40; i++)
                    {
                        sim.state.sports.salt = 7 + i * 13;
                        c.hurt.Clear();
                        sim.sports.DayStart(Monday(sim, w));
                        count += c.hurt.Count;
                    }
                }
                if (focus == "fisico") hurtPhysical = count; else hurtRest = count;
            }
            Console.WriteLine("injuries over 80 weeks: physical " + hurtPhysical + ", rest " + hurtRest);
            Assert.Greater(hurtPhysical, hurtRest);

            var s2 = City();
            var team2 = Weakest(s2);
            MakeHead(s2, team2);
            var star = s2.sports.Squad(team2)[0];
            float before = s2.sports.SquadAbility(team2);
            var c2 = s2.state.sports.coaching;
            // Hurting the one the side needs most lowers the strength more than hurting the one it needs least.
            var sport = s2.sports.Sport("futebol");
            var squad = s2.sports.Squad(team2);
            squad.Sort((x, y) => s2.sports.MemberLevel(y, team2, sport).CompareTo(s2.sports.MemberLevel(x, team2, sport)));
            c2.hurt[squad[0].id] = s2.Today + 10;
            float withoutBest = s2.sports.Strength(team2);
            c2.hurt.Clear();
            c2.hurt[squad[squad.Count - 1].id] = s2.Today + 10;
            float withoutWorst = s2.sports.Strength(team2);
            Assert.Less(withoutBest, withoutWorst);
        }

        [Test]
        public void WhoStartsChangesTheStrengthOfTheTeamTheCoachLeads()
        {
            var sim = City();
            var team = Weakest(sim);
            var other = Strongest(sim);
            var sport = sim.sports.Sport("futebol");
            MakeHead(sim, team);
            var c = sim.state.sports.coaching;
            float all = sim.sports.SquadAbility(team);
            var squad = sim.sports.Squad(team);
            squad.Sort((x, y) => sim.sports.MemberLevel(x, team, sport).CompareTo(sim.sports.MemberLevel(y, team, sport)));
            float strengthAll = sim.sports.Strength(team);
            Assert.IsTrue(sim.sports.ToggleBench(squad[0].id).success, "the weakest sits out");
            float without = sim.sports.SquadAbility(team);
            Assert.Greater(without, all, "a side without its weakest is better on average");
            Assert.Greater(sim.sports.Strength(team), strengthAll);
            Assert.IsTrue(sim.sports.ToggleBench(squad[squad.Count - 1].id).success);
            Assert.IsFalse(sim.sports.ToggleBench(squad[2].id).success, "the bench holds " + sim.sports.MaxBench);
            Assert.Less(sim.sports.SquadAbility(team), without, "the best left out costs more");
            Assert.IsTrue(sim.sports.ToggleBench(squad[squad.Count - 1].id).success, "calling him back");
            Assert.AreEqual(1, c.bench.Count);
            // Other teams keep playing their whole squad.
            var otherSquad = sim.sports.Squad(other);
            float sum = 0;
            foreach (var m in otherSquad) sum += sim.sports.MemberLevel(m, other, sport);
            Assert.AreEqual(sum / otherSquad.Count, sim.sports.SquadAbility(other), 0.001f);
            // Only the head coach picks.
            c.role = "auxiliar";
            Assert.IsFalse(sim.sports.ToggleBench(squad[1].id).success);
        }

        [Test]
        public void MatchDayDecisionsComeAsEventsAndEnterTheResult()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            MakeHead(sim, team);
            var f = NextMatch(sim, team);
            var sport = sim.sports.Sport(f.sport);
            Assert.IsFalse(sim.sports.CanCoachMatch(out string early) && sim.Today != f.day);
            GoTo(sim, f.day, sport.hour * 60 - 60);
            Assert.IsTrue(sim.sports.CanCoachMatch(out string why), why);
            double total = sim.economy.TotalMoney();
            long before = sim.Now;
            var r = sim.sports.CoachMatch();
            Assert.IsTrue(r.success, r.message);
            Assert.GreaterOrEqual(sim.Now - before, sport.minutes);
            Assert.IsFalse(f.played, "the score waits for the decisions");
            Assert.IsTrue(sim.events.HasPending);
            Assert.AreEqual("coach", sim.content.events[sim.state.events.pending.eventId].context);
            Assert.GreaterOrEqual(sim.events.GetPending().choices.Count, 2);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.IsTrue(loaded.events.HasPending);
            Assert.IsNotNull(loaded.state.sports.coaching.match);
            var savedFixture = loaded.state.sports.fixtures[loaded.state.sports.coaching.match.fixture];
            for (int i = 0; i < 2 && loaded.events.HasPending; i++) loaded.events.Resolve(0);
            Assert.IsTrue(savedFixture.played);
            Assert.IsNull(loaded.state.sports.coaching.match);
            Assert.AreEqual(1, loaded.state.sports.coaching.matches);
            int answered = 0;
            while (sim.events.HasPending && answered++ < 5) sim.events.Resolve(0);
            Assert.That(answered, Is.InRange(1, 2), "one or two decisions");
            Assert.IsTrue(f.played);
            Assert.IsNull(s.coaching.match);
            Assert.AreEqual(1, s.coaching.matches);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.IsFalse(sim.sports.CanCoachMatch(out _));
            int played = team.played;
            sim.sports.DayEnd(sim.Today);
            Assert.AreEqual(played, team.played, "the game is not played twice");
            Assert.AreEqual(0, s.coaching.absences);
        }

        [Test]
        public void TheDecisionsOfTheBenchAreAnAdvantageInTheScoreLikeThePlayersOwnEdge()
        {
            // The same match of the same city, with the coach's decisions going well or badly: the goals move accordingly.
            int better = 0, worse = 0;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int[] goals = new int[2], conceded = new int[2];
                for (int variant = 0; variant < 2; variant++)
                {
                    var sim = City(42 + attempt, 26);
                    sim.state.sports.salt = 101 + attempt;
                    var team = Weakest(sim);
                    MakeHead(sim, team);
                    var f = NextMatch(sim, team);
                    GoTo(sim, f.day, sim.sports.Sport(f.sport).hour * 60 - 60);
                    Assert.IsTrue(sim.sports.CoachMatch().success);
                    sim.state.events.pending = null;
                    var match = sim.state.sports.coaching.match;
                    match.moments = 1; match.asked = 0;
                    match.edge = variant == 0 ? 5f : -5f;
                    sim.sports.AfterCoachMoment();
                    Assert.IsTrue(f.played);
                    bool home = f.home == team.id;
                    goals[variant] = home ? f.homeScore : f.awayScore;
                    conceded[variant] = home ? f.awayScore : f.homeScore;
                }
                Assert.GreaterOrEqual(goals[0], goals[1], "good decisions never cost goals scored");
                Assert.LessOrEqual(conceded[0], conceded[1], "good decisions never add goals conceded");
                better += (goals[0] - conceded[0]) > (goals[1] - conceded[1]) ? 1 : 0;
                worse += (goals[0] - conceded[0]) < (goals[1] - conceded[1]) ? 1 : 0;
            }
            Assert.AreEqual(0, worse);
            Assert.GreaterOrEqual(better, 1, "and over a few matches they show in the result");
        }

        // ------------------------------------------------------------------ the board

        [Test]
        public void TheBoardTrustFollowsTheResultAgainstWhatTheStrengthPromised()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            MakeHead(sim, team);
            var f = NextMatch(sim, team);
            GoTo(sim, f.day, 8 * 60);
            float start = s.coaching.trust;
            sim.sports.DayEnd(f.day);   // the character follows the game by itself: no decisions, no fault
            Assert.IsTrue(f.played);
            Assert.AreEqual(0, s.coaching.absences);
            Assert.AreEqual(1, s.coaching.matches);
            if (f.winner == team.id) Assert.Greater(s.coaching.trust, start);
            else if (f.winner != "") Assert.Less(s.coaching.trust, start);
            Assert.AreEqual(f.winner == team.id ? 1 : 0, s.coaching.wins);
            Assert.IsTrue(sim.state.log.Exists(e => e.text.Contains("Diretoria: confiança")));
        }

        [Test]
        public void MissingAMatchCostsTheBoardsTrustAndTheAssistantLeadsWithoutAdvantage()
        {
            var results = new float[2];
            var scores = new string[2];
            for (int variant = 0; variant < 2; variant++)
            {
                var sim = City();
                var team = Weakest(sim);
                MakeHead(sim, team);
                sim.state.sports.auto = variant == 0;
                var f = NextMatch(sim, team);
                GoTo(sim, f.day, 8 * 60);
                sim.sports.DayEnd(f.day);
                results[variant] = sim.state.sports.coaching.trust;
                scores[variant] = sim.sports.ScoreLine(f);
                if (variant == 1)
                {
                    Assert.AreEqual(1, sim.state.sports.coaching.absences);
                    Assert.AreEqual(1, sim.state.sports.coaching.seasonAbsences);
                    Assert.IsTrue(sim.state.log.Exists(e => e.text.Contains("auxiliar comandou")));
                }
            }
            Assert.AreEqual(scores[0], scores[1], "the assistant runs it without edge: the same match as the one followed from the stands");
            Assert.AreEqual(results[0] - 5f, results[1], 0.01f, "and the board notes the absence");
        }

        [Test]
        public void WhenTheTrustRunsOutTheBoardDismissesTheCoach()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            MakeHead(sim, team);
            s.coaching.trust = 3;
            s.coaching.titles = 1;
            float reputation = sim.Player.attr.Get("reputation");
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "coach", key = "trust", value = -5 } }, null);
            Assert.AreEqual("", s.coaching.role, "dismissed");
            Assert.AreEqual(1, s.coaching.fired);
            Assert.AreEqual(1, s.coaching.titles, "the career numbers stay");
            Assert.IsTrue(sim.events.HasMark("s_demitido"));
            Assert.Less(sim.Player.attr.Get("reputation"), reputation);
            Assert.IsTrue(sim.sports.VacancyOpen(team), "the club looks for another coach");
            Assert.IsFalse(sim.sports.IsPlayerCoached(team));
            Prepare(sim);
            Assert.IsFalse(sim.sports.CanApply(team, out string why), "clubs have memory");
            StringAssert.Contains("dias", why);
            // Another club may still take the player.
            var other = TownTeams(sim, "volei")[0];
            Vacate(sim, other);
            Assert.IsTrue(sim.sports.CanApply(other, out why), why);
        }

        [Test]
        public void TheCoachIsPaidByTheClubWithIncomeTaxAndNoMoneyIsCreated()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            MakeHead(sim, team);
            s.coaching.pay = 900;   // high enough to be taxed
            sim.economy.Transfer(team.accountId, sim.state.economy.worldAccountId, sim.sports.ClubCash(team), "Teste");
            GiveClubCash(sim, team, 3000);
            double total = sim.economy.TotalMoney();
            double gross = Math.Round(sim.economy.Wage(900)), tax = sim.economy.IncomeTax(gross);
            Assert.Greater(tax, 0, "the pay is in a taxed bracket");
            double money = sim.PlayerMoney, treasury = Treasury(sim), till = sim.sports.ClubCash(team);
            sim.sports.SeasonTick(sim.Today);
            Assert.AreEqual(money + gross - tax, sim.PlayerMoney, 0.01);
            Assert.AreEqual(treasury + tax, Treasury(sim), 0.01);
            double sponsor = Math.Round(gross * sim.content.careers.sponsorShare);
            Assert.AreEqual(till + sponsor - gross, sim.sports.ClubCash(team), 0.02, "the town's sponsors cover part of the payroll, the club the rest");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // A club without money pays what it has and says so.
            sim.economy.Transfer(team.accountId, sim.state.economy.worldAccountId, sim.sports.ClubCash(team), "Teste");
            money = sim.PlayerMoney;
            sim.sports.SeasonTick(sim.Today);
            Assert.AreEqual(money + sponsor, sim.PlayerMoney, 1.0, "the club had only what the sponsors gave it");
            Assert.IsTrue(sim.state.log.Exists(e => e.text.Contains("atrasou parte do seu salário")));
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
        }

        [Test]
        public void ATitleAsCoachIsAMarkRaisesTheBoardsTrustAndPay()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            var other = TownTeams(sim, "futebol")[1];
            MakeHead(sim, team);
            float payBefore = s.coaching.pay;
            s.coaching.trust = 50;
            s.fixtures.RemoveAll(x => x.home == team.id || x.away == team.id);
            team.rating = 85; team.morale = 80; other.rating = 35; other.morale = 20;
            s.fixtures.Add(new FixtureState { sport = "futebol", stage = "final", slot = SportsSystem.FinalSlot, day = sim.Today, home = team.id, away = other.id });
            GiveClubCash(sim, team, 3000);
            string json = SaveSerializer.ToJson(sim);
            Simulation won = null;
            for (long salt = 1; salt < 60 && won == null; salt++)
            {
                var copy = Simulation.FromState(sim.content, SaveSerializer.FromJson(json));
                copy.state.sports.salt = salt;
                double money = copy.PlayerMoney, total = copy.economy.TotalMoney();
                copy.sports.DayEnd(copy.Today);
                if (copy.state.sports.titles.Exists(t => t.team == team.id && t.year == GameCalendar.YearOf(copy.Today)))
                {
                    won = copy;
                    Assert.AreEqual(total, copy.economy.TotalMoney(), 0.5);
                    Assert.Greater(copy.PlayerMoney, money, "a bonus from the prize");
                }
            }
            Assume.That(won != null, "a title for the strongest side in some luck");
            var c = won.state.sports.coaching;
            Assert.AreEqual(1, c.titles);
            Assert.Greater(c.trust, 50f + 20f);
            Assert.AreEqual(Math.Round(payBefore * 1.08), c.pay, 1.0);
            Assert.IsTrue(won.events.HasMark("s_treinador_campeao"));
            Assert.IsTrue(won.state.log.Exists(e => e.text.Contains("Título como treinador")));
        }

        [Test]
        public void AGoodYearBringsAnInvitationFromABiggerClubAndAcceptingMovesThePostAndOpensTheOldOne()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            var big = Strongest(sim);
            Prepare(sim);
            MakeHead(sim, team);
            s.coaching.trust = 90;
            team.expectedPos = 6;
            string oldCoach = big.coachId;
            sim.sports.Ensure(s.yearStart + GameCalendar.DaysPerYear);
            if (s.coaching.role == "") Assert.Inconclusive("dismissed in the year's accounts");
            Assert.AreNotEqual("", s.coaching.offerTeam, "a club of the town noticed");
            Assert.Greater(sim.sports.Team(s.coaching.offerTeam).rating, team.rating);
            string offer = s.coaching.offerTeam;
            var r = sim.sports.AcceptCoachOffer();
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(offer, s.coaching.teamId);
            Assert.AreEqual("treinador", s.coaching.role);
            Assert.AreEqual("", sim.sports.Team(offer).coachId);
            Assert.IsTrue(sim.sports.VacancyOpen(team), "the old club needs a coach");
            Assert.AreEqual("", s.coaching.offerTeam);
            Assert.Greater(s.coaching.pay, 0f);
        }

        // ------------------------------------------------------------------ the agent

        [Test]
        public void AnAgentSignsAthletesAndTheCapGrowsWithReputation()
        {
            var sim = City();
            var s = sim.state.sports;
            var a = s.agency;
            var team = TownTeams(sim, "futebol")[1];
            Stranger(sim);
            Assert.AreEqual(2, sim.sports.ClientCap, "a neighbourhood scout carries two");
            var squad = sim.sports.Squad(team);
            float odds0 = sim.sports.SignOdds(squad[0]);
            Prepare(sim);
            a.reputation = 40;
            float odds1 = sim.sports.SignOdds(squad[0]);
            Assert.Greater(odds1, odds0, "who you are in the trade, and what you know of negotiation, move the answer");
            a.reputation = 0; Stranger(sim);
            Console.WriteLine("signing chance of a beginner: " + Math.Round(odds0 * 100) + "%, of a known agent (rep 40, negotiation 40): " + Math.Round(odds1 * 100) + "%");

            Assert.IsTrue(sim.sports.Sign(squad[0], 0f).success);
            Assert.IsTrue(sim.sports.Sign(squad[1], 0f).success);
            Assert.AreEqual(2, a.clients.Count);
            Assert.IsTrue(a.started);
            Assert.IsTrue(sim.events.HasMark("s_empresario"));
            Assert.IsFalse(sim.sports.CanSign(squad[2], out string why));
            StringAssert.Contains("reputação", why);
            a.reputation = 30;
            Assert.AreEqual(4, sim.sports.ClientCap);
            Assert.IsTrue(sim.sports.CanSign(squad[2], out why), why);
            Assert.IsFalse(sim.sports.CanSign(squad[0], out why), "already a client");

            // A no has a price: he is not asked again for two weeks.
            var r = sim.sports.Sign(squad[2], 0.999f);
            Assert.IsFalse(r.success);
            Assert.AreEqual(2, a.clients.Count);
            Assert.IsFalse(sim.sports.CanSign(squad[2], out why));
            StringAssert.Contains("dias", why);
            // A different town's team is out of reach for a talk.
            var far = sim.state.sports.teams.Find(t => sim.sports.Def(t.id).town != Town(sim));
            Assert.IsFalse(sim.sports.CanSign(sim.sports.Squad(far)[0], out why));
        }

        [Test]
        public void SomeoneWhoCoachesATeamCannotRepresentItsPlayers()
        {
            var sim = City();
            var team = Weakest(sim);
            MakeHead(sim, team);
            Assert.IsFalse(sim.sports.CanSign(sim.sports.Squad(team)[0], out string why));
            StringAssert.Contains("comissão técnica", why);
            Assert.IsFalse(sim.sports.Destinations(new ClientState { id = TownTeams(sim, "futebol")[1].squad[0] }).Contains(team), "and no transfer is closed into it");
        }

        [Test]
        public void ANegotiatedContractIsPaidByTheClubAndTheAgentTakesACommission()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            s.agency.reputation = 30;
            var team = TownTeams(sim, "futebol")[1];
            var athlete = SomeoneOf(sim, team);
            var mate = SomeoneOf(sim, team, 1);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            var cl = sim.sports.ClientOf(athlete.id);
            Assert.AreEqual(0f, cl.pay, "no pay for anybody until the player closes a deal");

            GiveClubCash(sim, team, 6000);
            double total = sim.economy.TotalMoney();
            double athleteMoney = sim.AccountOf(athlete).balance, mateMoney = sim.AccountOf(mate).balance, money = sim.PlayerMoney;
            sim.sports.SeasonTick(sim.Today);
            Assert.AreEqual(athleteMoney, sim.AccountOf(athlete).balance, 0.001, "nothing before the contract");
            Assert.AreEqual(money, sim.PlayerMoney, 0.001);

            float odds = sim.sports.ContractOdds(cl, false, out string note);
            float askOdds = sim.sports.ContractOdds(cl, true, out _);
            Assert.Greater(odds, 0f, note);
            Assert.Less(askOdds, odds, "asking for more is riskier");
            Assert.Greater(sim.sports.ContractPay(cl, true), sim.sports.ContractPay(cl, false));
            var r = sim.sports.NegotiateContract(athlete.id, false, 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.Greater(cl.pay, 0f);
            Assert.GreaterOrEqual(s.agency.reputation, 30f);
            Assert.AreEqual(1, s.agency.contracts);

            float rate = sim.sports.CommissionRate;
            Assert.That(rate, Is.InRange(0.08f, 0.14f));
            double gross = Math.Round(sim.economy.Wage(cl.pay));
            double commission = Math.Round(gross * rate);
            double athleteGross = gross - commission;
            double athleteTax = sim.economy.IncomeTax(athleteGross), commissionTax = sim.economy.IncomeTax(commission);
            money = sim.PlayerMoney; athleteMoney = sim.AccountOf(athlete).balance;
            double treasury = Treasury(sim);
            sim.sports.SeasonTick(sim.Today);
            Assert.AreEqual(athleteMoney + athleteGross - athleteTax, sim.AccountOf(athlete).balance, 0.02, "the club pays the athlete, tax included");
            Assert.AreEqual(money + commission - commissionTax, sim.PlayerMoney, 0.02, "and the agent the commission");
            Assert.AreEqual(treasury + athleteTax + commissionTax, Treasury(sim), 0.02);
            Assert.AreEqual(mateMoney, sim.AccountOf(mate).balance, 0.001, "the other members of the squad are not paid");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Console.WriteLine("contract: pay " + gross + " a season, commission " + commission + " (" + Math.Round(rate * 100) + "%) at wage index " + sim.state.economy.wageIndex);

            // A raise is a new negotiation with the same club.
            var raise = sim.sports.NegotiateContract(athlete.id, false, 0f);
            Assert.IsTrue(raise.success, raise.message);
            Assert.Greater(cl.pay, gross / sim.state.economy.wageIndex - 1, "the pay does not fall");
        }

        [Test]
        public void ABotchedNegotiationCostsTheClientsTrustAndAnUnhappyClientLeaves()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            s.agency.reputation = 30;
            var team = TownTeams(sim, "futebol")[1];
            var athlete = SomeoneOf(sim, team);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            var cl = sim.sports.ClientOf(athlete.id);
            GiveClubCash(sim, team, 6000);
            float trust = cl.trust, rep = s.agency.reputation;
            var r = sim.sports.NegotiateContract(athlete.id, false, 0.999f);
            Assert.IsFalse(r.success);
            Assert.AreEqual(trust - 8f, cl.trust, 0.01f, "he lost trust in you");
            Assert.AreEqual(rep - 1f, s.agency.reputation, 0.01f);
            Assert.AreEqual(0f, cl.pay);
            Assert.AreEqual(1, s.agency.failures);
            Assert.IsFalse(sim.sports.CanNegotiate(cl, out string why), "the club will not hear it again so soon");
            StringAssert.Contains("dias", why);

            // An unhappy client walks away at the weekly review.
            cl.trust = 17; cl.cool = -1;
            Assert.IsFalse(sim.sports.NegotiateContract(athlete.id, true, 0.999f).success);
            Assert.Less(cl.trust, 15f);
            rep = s.agency.reputation;
            sim.sports.DayStart(Monday(sim, 1));
            Assert.AreEqual(0, s.agency.clients.Count, "he left");
            Assert.Less(s.agency.reputation, rep);
            Assert.IsTrue(sim.state.log.Exists(e => e.text.Contains("deixou você")));

            // Neglect has the same end, slowly.
            Assert.IsTrue(sim.sports.Sign(SomeoneOf(sim, team, 2), 0f).success);
            foreach (var c in s.agency.clients) { c.lastContact = sim.Today - 60; c.trust = 16; }
            for (int w = 2; w < 6 && s.agency.clients.Count > 0; w++) sim.sports.DayStart(Monday(sim, w));
            Assert.AreEqual(0, s.agency.clients.Count);
        }

        [Test]
        public void ATransferMovesTheAthleteBetweenSquadsAndTheBuyerPaysTheSellerAndTheAgent()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            s.agency.reputation = 40;
            var teams = TownTeams(sim, "futebol");
            var from = teams[0];
            var to = teams[2];
            var athlete = SomeoneOf(sim, from);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            var cl = sim.sports.ClientOf(athlete.id);
            var sport = sim.sports.Sport("futebol");
            Assert.AreEqual(sport.squad, to.squad.Count);

            // The buyer must be able to pay.
            sim.economy.Transfer(to.accountId, sim.state.economy.worldAccountId, sim.sports.ClubCash(to), "Teste");
            float odds = sim.sports.TransferOdds(cl, to, out string note);
            Assert.AreEqual(0f, odds);
            StringAssert.Contains("caixa", note);
            Assert.IsFalse(sim.sports.NegotiateTransfer(athlete.id, to.id, 0f).success);
            Assert.IsTrue(from.squad.Contains(athlete.id), "nothing moved");

            GiveClubCash(sim, to, 9000);
            odds = sim.sports.TransferOdds(cl, to, out note);
            Assert.Greater(odds, 0f, note);
            double fee = sim.sports.TransferFee(cl);
            Assert.Greater(fee, 0);
            double total = sim.economy.TotalMoney();
            double seller = sim.sports.ClubCash(from), buyer = sim.sports.ClubCash(to), money = sim.PlayerMoney, treasury = Treasury(sim);
            var released = new List<string>(to.squad);
            var r = sim.sports.NegotiateTransfer(athlete.id, to.id, 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.IsTrue(to.squad.Contains(athlete.id), "the athlete changed squads");
            Assert.IsFalse(from.squad.Contains(athlete.id));
            Assert.AreEqual(sport.squad, to.squad.Count, "the buyer let one go to make room");
            Assert.AreEqual(sport.squad, from.squad.Count, "and the seller filled the place from the town");
            Assert.AreEqual(1, released.FindAll(id => !to.squad.Contains(id)).Count);
            Assert.AreEqual(to.id, sim.sports.TeamOfAthlete(athlete.id).id);
            double commission = Math.Round(fee * 0.1);
            double tax = sim.economy.IncomeTax(commission);
            Assert.AreEqual(seller + fee, sim.sports.ClubCash(from), 0.02, "the fee goes to the seller");
            Assert.AreEqual(buyer - fee - commission, sim.sports.ClubCash(to), 0.02, "the buyer pays the fee and the commission");
            Assert.AreEqual(money + commission - tax, sim.PlayerMoney, 0.02);
            Assert.AreEqual(treasury + tax, Treasury(sim), 0.02);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.AreEqual(1, s.agency.transfers);
            Assert.IsTrue(sim.events.HasMark("s_grande_negocio"));
            Assert.AreEqual(to.id, cl.teamId);
            Assert.IsFalse(sim.sports.CanTransfer(cl, out string why), "just moved");
            Console.WriteLine("transfer: fee " + fee + ", commission " + commission + " (10%), chance " + Math.Round(odds * 100) + "%");
        }

        [Test]
        public void AFailedTransferCostsTrustAndATransferToAnotherTownStaysAfterTheYearRenewal()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            s.agency.reputation = 40;
            var from = TownTeams(sim, "futebol")[0];
            var to = TownTeams(sim, "futebol")[1];
            var athlete = SomeoneOf(sim, from);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            var cl = sim.sports.ClientOf(athlete.id);
            GiveClubCash(sim, to, 9000);
            float trust = cl.trust;
            Assert.IsFalse(sim.sports.NegotiateTransfer(athlete.id, to.id, 0.9999f).success);
            Assert.AreEqual(trust - 10f, cl.trust, 0.01f);
            Assert.IsTrue(from.squad.Contains(athlete.id), "he stayed");
            Assert.AreEqual(1, s.agency.failures);

            // A buyer of another town: the athlete keeps playing there after the squads are renewed.
            var abroad = sim.state.sports.teams.Find(t => sim.sports.Def(t.id).sport == "futebol" && sim.sports.Def(t.id).town != Town(sim));
            GiveClubCash(sim, abroad, 9000);
            cl.cool = -1; cl.trust = 80;
            var r = sim.sports.NegotiateTransfer(athlete.id, abroad.id, 0f);
            if (!r.success) Assert.Inconclusive(r.message);
            Assert.IsTrue(abroad.squad.Contains(athlete.id));
            sim.sports.Ensure(s.yearStart + GameCalendar.DaysPerYear);
            Assert.IsTrue(abroad.squad.Contains(athlete.id), "sold athletes are not sent home by the yearly renewal");
        }

        [Test]
        public void TheDoorsOfTheAgentOpenForWhoStartedAndGiveWhatTheyPromise()
        {
            var sim = City();
            var s = sim.state.sports;
            var talent = sim.content.opportunities["op_talento_jovem"];
            var request = sim.content.opportunities["op_clube_procura_reforco"];
            Assert.AreEqual("esporte", talent.domain);
            Assert.AreEqual("esporte", request.domain);
            Assert.IsFalse(sim.opportunities.Eligible(talent), "first one has to start in the trade");
            var team = TownTeams(sim, "futebol")[1];
            GoTo(sim, sim.Today + 1, 9 * 60);
            Assert.IsTrue(sim.sports.Scout(team).success);
            Assert.IsTrue(s.agency.started);
            Assert.IsTrue(sim.opportunities.Eligible(talent));
            Assert.IsFalse(sim.opportunities.Eligible(request), "needs a client");
            Stranger(sim);
            float lowTalent = sim.opportunities.KnockOdds(talent);
            Prepare(sim);
            float highTalent = sim.opportunities.KnockOdds(talent);
            Assert.Greater(highTalent, lowTalent);

            var squad = sim.sports.Squad(team);
            var r = sim.opportunities.Knock("op_talento_jovem", 0f);
            Assert.IsTrue(r.success, r.message);
            var prospect = sim.GetCharacter(s.agency.prospect);
            Assert.IsNotNull(prospect, "a young talent appeared");
            Assert.LessOrEqual(prospect.AgeYears(sim.Today), 22);
            float withBonus = sim.sports.SignOdds(prospect);
            string name = s.agency.prospect;
            s.agency.prospect = "";
            Assert.Less(sim.sports.SignOdds(prospect), withBonus + 0.0001f);
            s.agency.prospect = name;

            Assert.IsTrue(sim.sports.Sign(squad[3], 0f).success);
            Assert.IsTrue(sim.opportunities.Eligible(request));
            r = sim.opportunities.Knock("op_clube_procura_reforco", 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.AreNotEqual("", s.agency.request);
            var cl = sim.sports.ClientOf(squad[3].id);
            var wanted = sim.sports.Team(s.agency.request);
            GiveClubCash(sim, wanted, 9000);
            float with = sim.sports.TransferOdds(cl, wanted, out string note);
            string req = s.agency.request;
            s.agency.request = "";
            Assert.Less(sim.sports.TransferOdds(cl, wanted, out note), with + 0.0001f, "a club that asks is easier to sell to");
            s.agency.request = req;
        }

        [Test]
        public void ReputationInTheTradeClimbsTheLadderOfNames()
        {
            var sim = City();
            var a = sim.state.sports.agency;
            string[] seen = new string[5];
            float[] floors = { 0, 15, 35, 55, 75 };
            for (int i = 0; i < floors.Length; i++)
            {
                a.reputation = floors[i];
                seen[i] = sim.sports.AgentStageName;
            }
            CollectionAssert.AllItemsAreUnique(seen);
            Assert.AreEqual("Olheiro de bairro", seen[0]);
            Assert.AreEqual("Empresário de nome", seen[4]);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "agent", key = "reputation", value = 80 } }, null);
            Assert.IsTrue(sim.events.HasMark("s_empresario_nome"));
            Assert.AreEqual(10, sim.sports.ClientCap);
        }

        // ------------------------------------------------------------------ the screens

        [Test]
        public void TheAppAndTheGroundsShowWhatTheCareersNeedToDecide()
        {
            var sim = City();
            var s = sim.state.sports;
            sim.Player.items["smartphone"] = 1;
            Prepare(sim);
            var page = sim.phone.Open("esportes");
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Comissão técnica"));
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Meus atletas"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Seu currículo"));
            Assert.IsNotNull(sim.sports.ResumePage());

            // A vacancy is offered with its odds, at the ground and in the app.
            var team = Weakest(sim);
            var def = sim.sports.Def(team.id);
            Vacate(sim, team);
            var options = sim.interactions.GetOptions(InteractionTarget.Place(def.home));
            var apply = options.Find(o => o.id == "apply_" + team.id);
            Assert.IsNotNull(apply);
            Assert.IsTrue(apply.enabled, apply.detail);
            StringAssert.Contains("chance", apply.detail);
            Assert.IsTrue(sim.sports.Page().items.Exists(i => i.kind == UiKind.Button && i.title.StartsWith("Candidatar-se")));

            // Scouting at the ground starts the trade; then the athletes can be approached.
            Assert.IsTrue(options.Exists(o => o.id == "scout_" + team.id));
            Assert.IsFalse(options.Exists(o => o.id.StartsWith("sign_")), "before the first observation");
            GoTo(sim, sim.Today + 1, 9 * 60);
            Assert.IsTrue(sim.sports.Scout(team).success);
            options = sim.interactions.GetOptions(InteractionTarget.Place(def.home));
            var signs = options.FindAll(o => o.id.StartsWith("sign_"));
            Assert.AreEqual(sim.sports.Squad(team).Count, signs.Count);
            StringAssert.Contains("chance", signs[0].detail);
            Assert.IsTrue(sim.sports.Sign(sim.sports.Squad(team)[0], 0f).success);
            options = sim.interactions.GetOptions(InteractionTarget.Place(def.home));
            Assert.IsTrue(options.Exists(o => o.id.StartsWith("visit_")));

            page = sim.sports.Page();
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title.Contains(sim.sports.Squad(team)[0].FullName)), "the client is listed");
            var clientPage = sim.sports.ClientPage(sim.sports.Squad(team)[0].id);
            Assert.IsTrue(clientPage.items.Exists(i => i.kind == UiKind.Button && i.title.StartsWith("Negociar contrato")));
            Assert.IsTrue(clientPage.items.Exists(i => i.kind == UiKind.Button && i.title.StartsWith("Negociar transferência")));
            Assert.IsNotNull(sim.sports.MarketTownPage());
            Assert.IsNotNull(sim.sports.MarketPage(team));
            Assert.IsNotNull(sim.sports.TransferPage(sim.sports.Squad(team)[0].id));
            Assert.IsTrue(sim.sports.TeamPage(team).items.Exists(i => i.title.StartsWith("Atletas do time")));

            // On the staff: the focus, the lineup, the session, the match.
            var other = TownTeams(sim, "volei")[0];
            s.coaching.role = "";
            MakeHead(sim, other);
            var coachPage = sim.sports.CoachPage();
            foreach (var label in new[] { "Preparo físico", "Tática", "Descanso", "Trabalho com a base" })
                Assert.IsTrue(coachPage.items.Exists(i => i.kind == UiKind.Button && i.title.Contains(label)), label);
            Assert.IsTrue(coachPage.items.Exists(i => i.kind == UiKind.Button && i.title == "Escalação"));
            Assert.IsTrue(coachPage.items.Exists(i => i.kind == UiKind.Stat && i.title == "Confiança da diretoria"));
            var lineup = sim.sports.LineupPage();
            Assert.AreEqual(sim.sports.Squad(other).Count, lineup.items.FindAll(i => i.kind == UiKind.Button).Count);
            var f = sim.sports.NextFixture(other.id);
            Assume.That(f != null);
            GoTo(sim, f.day, sim.sports.Sport(f.sport).hour * 60 - 60);
            options = sim.interactions.GetOptions(InteractionTarget.Place(sim.sports.Def(other.id).home));
            Assert.IsTrue(options.Exists(o => o.id == "coach_match_" + other.id && o.enabled), "match day");
            Assert.IsTrue(options.Exists(o => o.id == "coach_session_" + other.id));
            Assert.IsNotNull(sim.sports.ResumePage());
        }

        // ------------------------------------------------------------------ content

        [Test]
        public void TheCareersBringTheirOwnMomentsEventsMarksAndNumbers()
        {
            var content = TestSupport.Content();
            var moments = content.eventList.FindAll(e => e.context == "coach");
            Assert.GreaterOrEqual(moments.Count, 8);
            foreach (var e in moments)
            {
                Assert.GreaterOrEqual(e.choices.Count, 2, e.id);
                Assert.IsTrue(e.conditions.Exists(c => c.type == "coach"), e.id + " is for coaches");
                Assert.IsTrue(Json.Serialize(e).Contains("\"edge\""), e.id + " ends up in the match");
            }
            foreach (var sport in content.sportList)
                Assert.GreaterOrEqual(moments.FindAll(e => e.conditions.Exists(c => c.type == "sport" && c.key == sport.id)).Count, 1, sport.name + ": a moment of its own on the bench");
            Assert.GreaterOrEqual(content.eventList.FindAll(e => e.id.StartsWith("mc_") && e.context == "life" && e.conditions.Exists(c => c.type == "coach")).Count, 6);
            Assert.GreaterOrEqual(content.eventList.FindAll(e => e.id.StartsWith("ag_") && e.context == "life" && e.conditions.Exists(c => c.type == "agent")).Count, 6);
            foreach (var id in new[] { "s_auxiliar", "s_treinador", "s_treinador_campeao", "s_demitido", "s_empresario", "s_empresario_nome", "s_grande_negocio" })
            {
                Assert.IsTrue(content.marks.ContainsKey(id), id);
                CollectionAssert.Contains(SportsSystem.CodeMarks, id);
            }
            foreach (var id in new[] { "s_treinador_campeao", "s_empresario_nome", "s_grande_negocio", "s_treinador" })
                Assert.IsTrue(content.deedList.Exists(d => d.mark == id), id + " counts as a deed");
            Assert.AreEqual(4, content.opportunityList.FindAll(o => o.domain == "esporte").Count);
            Assert.Greater(content.careers.coach.headPayBase, 0);
            Assert.Greater(content.careers.agent.maxClients, 0);
        }

        [Test]
        public void TheLifeEventsOfTheStaffAndOfTheTradeHaveConsequencesAndWork()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = Weakest(sim);
            MakeHead(sim, team);
            s.agency.started = true;
            s.agency.reputation = 30;
            var athlete = SomeoneOf(sim, TownTeams(sim, "futebol")[1]);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            int fired = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (!(ev.id.StartsWith("mc_") || ev.id.StartsWith("ag_")) || ev.context != "life") continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                for (int i = 0; i < ev.choices.Count; i++)
                {
                    var copy = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
                    copy.events.Ask(copy.content.events[ev.id], null);
                    Assert.IsTrue(copy.events.HasPending, ev.id);
                    var result = copy.events.Resolve(i);
                    fired++;
                    Assert.IsFalse(copy.state.meta.gameOver);
                }
            }
            Assert.GreaterOrEqual(fired, 15);
        }

        // ------------------------------------------------------------------ time, saves, succession

        [Test]
        public void AYearOfCareersTouchesNeitherTheDiceNorTheIdsAndCreatesNoMoney()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            s.agency.reputation = 40;
            var from = TownTeams(sim, "futebol")[0];
            var to = TownTeams(sim, "futebol")[1];
            var athlete = SomeoneOf(sim, from);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            GiveClubCash(sim, from, 6000);
            Assert.IsTrue(sim.sports.NegotiateContract(athlete.id, false, 0f).success);
            var other = TownTeams(sim, "basquete")[0];
            MakeHead(sim, other);
            string dice = Json.Serialize(sim.state.rng);
            int ids = sim.state.nextId;
            double total = sim.economy.TotalMoney();
            long start = s.yearStart;
            for (long d = sim.Today; d < start + 2 * GameCalendar.DaysPerYear; d++)
            {
                sim.sports.DayStart(d);
                if (GameCalendar.IsSeasonStart(d)) sim.sports.SeasonTick(d);
                sim.sports.DayEnd(d);
            }
            Assert.AreEqual(dice, Json.Serialize(sim.state.rng), "the clock of sports does not touch the dice of the game");
            Assert.AreEqual(ids, sim.state.nextId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0, "no money is created");
        }

        [Test]
        public void ACareerOfCoachAndAgentLivesThroughSavesAndYears()
        {
            var sim = City();
            var s = sim.state.sports;
            Prepare(sim);
            s.agency.reputation = 40;
            var a = TownTeams(sim, "futebol")[1];
            var athlete = SomeoneOf(sim, a);
            Assert.IsTrue(sim.sports.Sign(athlete, 0f).success);
            GiveClubCash(sim, a, 6000);
            Assert.IsTrue(sim.sports.NegotiateContract(athlete.id, false, 0f).success);
            var team = TownTeams(sim, "basquete")[0];
            MakeHead(sim, team);
            s.coaching.focus = "fisico";
            sim.sports.ToggleBench(sim.sports.Squad(team)[0].id);
            TestSupport.LiveDays(sim, 10);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(team.id, loaded.state.sports.coaching.teamId);
            Assert.AreEqual(1, loaded.state.sports.agency.clients.Count);
            Assert.AreEqual(s.coaching.bench.Count, loaded.state.sports.coaching.bench.Count);
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear + 10);
            TestSupport.LiveDays(loaded, GameCalendar.DaysPerYear + 10);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded), "a loaded game lives the same years");
            Assert.AreEqual(sim.economy.TotalMoney(), loaded.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void AnHeirDoesNotInheritTheBenchOrThePortfolioAndTheClubFindsAnotherCoach()
        {
            var sim = City(42, 40);
            var s = sim.state.sports;
            var p = sim.Player;
            var team = Weakest(sim);
            var heir = sim.GetCharacter(team.squad[0]);
            sim.relationships.Link(p, heir, RelationKind.Child, p.gender == Gender.Male ? RelationKind.Father : RelationKind.Mother, 70);
            Prepare(sim);
            MakeHead(sim, TownTeams(sim, "basquete")[0]);
            string coached = s.coaching.teamId;
            var other = TownTeams(sim, "futebol")[1];
            s.agency.reputation = 40;
            Assert.IsTrue(sim.sports.Sign(sim.sports.Squad(other)[0], 0f).success);
            Assert.IsTrue(sim.sports.Sign(heir, 0f).success, "the heir is one of the clients");
            sim.EndGame("Teste.");
            var next = sim.kin.ContinueAs(heir.id);
            Assert.IsNotNull(next);
            var ns = next.state.sports;
            Assert.AreEqual("", ns.coaching.role, "the bench was the parent's");
            Assert.AreEqual(0, ns.agency.clients.Count, "the portfolio was the parent's");
            Assert.IsFalse(ns.agency.started);
            Assert.AreEqual(team.id, ns.me.teamId, "the heir goes on playing where they played");
            var bench = next.sports.Team(coached);
            Assert.AreEqual("", bench.coachId);
            Assert.IsTrue(next.sports.VacancyOpen(bench), "the club needs a coach");
            // The club fills it within the weeks that follow, and nothing breaks.
            double total = next.economy.TotalMoney();
            next.sports.DayStart(next.Today);
            for (int w = 1; w < 5 && next.sports.VacancyOpen(bench); w++) next.sports.DayStart(ns.yearStart + 7 * w + (next.Today > ns.yearStart + 7 * w ? 28 : 0));
            TestSupport.LiveDays(next, GameCalendar.DaysPerYear);
            Assert.IsFalse(next.state.meta.gameOver && next.state.meta.causeOfDeath == "");
            Assert.AreNotEqual("", bench.coachId, "somebody coaches the team again");
            Assert.AreEqual(total, next.economy.TotalMoney(), 5.0);
        }
    }
}
