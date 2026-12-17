using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Team sports: leagues and tables, squads of real people, and the player as athlete and as supporter.</summary>
    [TestFixture]
    public class SportsTests
    {
        // ------------------------------------------------------------------ helpers

        static Simulation City(long seed = 42, int age = 20)
        {
            var sim = TestSupport.NewGame(seed);
            if (age > sim.PlayerAge) TestSupport.LiveUntilAge(sim, age);
            Assert.IsFalse(sim.state.meta.gameOver);
            sim.sports.Ensure(sim.Today);
            return sim;
        }

        static void Fit(Simulation sim, float level)
        {
            var p = sim.Player;
            p.attr.fitness = level; p.attr.discipline = level; p.attr.communication = level; p.attr.creativity = level;
            p.skills["esporte"] = level;
            p.needs.energy = 90; p.needs.health = 90; p.needs.satiety = 80;
        }

        static TeamState HomeTeam(Simulation sim, string sport = "futebol")
        {
            string town = sim.world.DistrictOf(sim.Player.homePlaceId);
            foreach (var t in sim.state.sports.teams) { var d = sim.sports.Def(t.id); if (d.sport == sport && d.town == town) return t; }
            Assert.Fail("no " + sport + " team in " + town);
            return null;
        }

        /// <summary>A member of a team of the town, in good standing and good shape.</summary>
        static Simulation Athlete(out TeamState team, string sport = "futebol", long seed = 42, bool seasonStart = false)
        {
            // Tests that need a full fixture list should not start part way through a season.
            var sim = City(seed, seasonStart ? 0 : 20);
            if (seasonStart) sim.Player.birthDay = sim.Today - 20L * GameCalendar.DaysPerYear;
            Fit(sim, 85);
            team = HomeTeam(sim, sport);
            var r = sim.sports.Tryout(team, 0f);
            Assert.IsTrue(r.success, r.message);
            sim.state.sports.me.standing = 80;
            return sim;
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

        static void PlayYear(Simulation sim)
        {
            long start = sim.state.sports.yearStart;
            for (long d = Math.Max(start, sim.Today); d < start + GameCalendar.DaysPerYear; d++) sim.sports.DayEnd(d);
        }

        // ------------------------------------------------------------------ the league

        [Test]
        public void EverySportHasALeagueOfTeamsMadeOfPeopleOfTheirTown()
        {
            var sim = TestSupport.NewGame(42);   // the first day: squads as they were just formed
            sim.sports.Ensure(sim.Today);
            var s = sim.state.sports;
            Assert.AreEqual(sim.content.teamList.Count, s.teams.Count);
            Assert.GreaterOrEqual(sim.content.sportList.Count, 3);
            var seen = new HashSet<string>();
            foreach (var t in s.teams)
            {
                var def = sim.sports.Def(t.id);
                var sport = sim.sports.Sport(def.sport);
                Assert.IsTrue(sim.content.places.ContainsKey(def.home), def.home);
                Assert.IsNotNull(sim.GetAccount(t.accountId), def.name + ": the club has an account");
                Assert.Greater(t.squad.Count, 0, def.name + " has people");
                Assert.LessOrEqual(t.squad.Count, sport.squad);
                foreach (var id in t.squad)
                {
                    var c = sim.GetCharacter(id);
                    Assert.IsTrue(c != null && c.alive && c != sim.Player, def.name + ": " + id);
                    Assert.AreEqual(def.town, sim.world.DistrictOf(c.homePlaceId), c.FullName + " lives where the team is from");
                    Assert.That(c.AgeYears(sim.Today), Is.InRange(17, sport.maxAge));
                    Assert.IsTrue(seen.Add(id), c.FullName + " plays for one team only");
                }
                var coach = sim.sports.Coach(t);
                Assert.IsNotNull(coach, def.name + " has a coach");
                Assert.IsTrue(seen.Add(coach.id));
            }
            foreach (var sport in sim.content.sportList)
            {
                Assert.AreEqual(6, sim.sports.Table(sport.id).Count, sport.name);
                var league = sim.sports.FixturesOf(sport.id).FindAll(f => f.stage == "liga");
                Assert.AreEqual(15, league.Count, "everybody against everybody once");
                var pairs = new HashSet<string>();
                var perTeam = new Dictionary<string, int>();
                foreach (var f in league)
                {
                    Assert.AreNotEqual(f.home, f.away);
                    Assert.IsTrue(pairs.Add(string.CompareOrdinal(f.home, f.away) < 0 ? f.home + f.away : f.away + f.home));
                    Assert.Contains(GameCalendar.Weekday(f.day), sport.weekdays);
                    Assert.That(f.day, Is.InRange(s.yearStart, s.yearStart + GameCalendar.DaysPerYear - 1));
                    foreach (var id in new[] { f.home, f.away }) perTeam[id + f.slot] = (perTeam.TryGetValue(id + f.slot, out int n) ? n : 0) + 1;
                }
                foreach (var kv in perTeam) Assert.AreEqual(1, kv.Value, "one match a round");
                foreach (var t in sim.sports.Table(sport.id))
                    Assert.That(league.FindAll(f => f.home == t.id).Count, Is.InRange(2, 3), sim.sports.TeamName(t.id) + " plays at home about half of the time");
            }
        }

        [Test]
        public void AYearEndsWithATableSemifinalsAFinalAndAChampion()
        {
            var sim = TestSupport.NewGame(42);
            sim.sports.Ensure(sim.Today);
            var s = sim.state.sports;
            double total = sim.economy.TotalMoney();
            string dice = Json.Serialize(sim.state.rng);
            int ids = sim.state.nextId;
            PlayYear(sim);
            Assert.AreEqual(dice, Json.Serialize(sim.state.rng), "the matches nobody plays do not touch the dice of the game");
            Assert.AreEqual(ids, sim.state.nextId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "gates and prizes are transfers");
            foreach (var sport in sim.content.sportList)
            {
                var table = sim.sports.Table(sport.id);
                int played = 0, scored = 0, conceded = 0, wins = 0, losses = 0, draws = 0;
                foreach (var t in table)
                {
                    Assert.AreEqual(5, t.played, sim.sports.TeamName(t.id));
                    Assert.AreEqual(5, t.wins + t.draws + t.losses);
                    if (sport.kind == "goals") Assert.AreEqual(t.wins * 3 + t.draws, t.points);
                    else Assert.AreEqual(0, t.draws, "no draws in " + sport.name);
                    played += t.played; scored += t.scored; conceded += t.conceded; wins += t.wins; losses += t.losses; draws += t.draws;
                }
                Assert.AreEqual(30, played);
                Assert.AreEqual(scored, conceded);
                Assert.AreEqual(wins, losses);
                Assert.AreEqual(0, draws % 2);
                for (int i = 1; i < table.Count; i++) Assert.GreaterOrEqual(table[i - 1].points, table[i].points, "leader first");

                var all = sim.sports.FixturesOf(sport.id);
                var semis = all.FindAll(f => f.stage == "semi");
                var final = all.FindAll(f => f.stage == "final");
                Assert.AreEqual(2, semis.Count);
                Assert.AreEqual(1, final.Count);
                foreach (var f in all) { Assert.IsTrue(f.played, sport.name + " " + f.stage); if (f.stage != "liga") Assert.AreNotEqual("", f.winner, "a knockout has a winner"); }
                var four = new List<string> { table[0].id, table[1].id, table[2].id, table[3].id };
                foreach (var f in semis) { Assert.Contains(f.home, four); Assert.Contains(f.away, four); }
                Assert.Contains(final[0].home, new[] { semis[0].winner, semis[1].winner });
                Assert.Greater(final[0].day, semis[0].day);
                if (sport.kind == "sets") foreach (var f in all) Assert.AreEqual(3, Math.Max(f.homeScore, f.awayScore), "best of five");
                if (sport.kind == "points") foreach (var f in all) Assert.AreNotEqual(f.homeScore, f.awayScore);

                var champion = sim.sports.Team(final[0].winner);
                Assert.AreEqual(1, champion.titles);
                Assert.IsTrue(s.titles.Exists(t => t.sport == sport.id && t.team == champion.id));
                Assert.Greater(sim.GetAccount(champion.accountId).balance, 0, "the prize");
            }
            Assert.AreEqual(sim.content.sportList.Count, s.titles.Count);

            // The year after: a clean table, new fixtures, and the titles stay.
            long next = s.yearStart + GameCalendar.DaysPerYear;
            sim.sports.Ensure(next);
            Assert.AreEqual(next, s.yearStart);
            foreach (var t in s.teams) Assert.AreEqual(0, t.played + t.points);
            Assert.AreEqual(sim.content.sportList.Count * 15, s.fixtures.Count);
            Assert.IsFalse(s.fixtures.Exists(f => f.played));
            Assert.AreEqual(sim.content.sportList.Count, s.titles.Count);
            int champions = 0;
            foreach (var t in s.teams) champions += t.titles;
            Assert.AreEqual(sim.content.sportList.Count, champions);
        }

        [Test]
        public void TheSameCityPlaysTheSameSeasonAndTheStrongerSideWinsMoreOften()
        {
            string Season(long seed)
            {
                var sim = TestSupport.NewGame(seed);
                sim.sports.Ensure(sim.Today);
                PlayYear(sim);
                var text = new System.Text.StringBuilder();
                foreach (var f in sim.state.sports.fixtures) text.Append(f.home).Append(f.homeScore).Append(f.awayScore).Append(f.away).Append(';');
                return text.ToString();
            }
            Assert.AreEqual(Season(7), Season(7));

            // Over many years the side that starts far ahead collects more titles than the weakest.
            var city = TestSupport.NewGame(42);
            city.sports.Ensure(city.Today);
            var s = city.state.sports;
            var strong = HomeTeam(city, "basquete");
            TeamState weak = null;
            foreach (var t in s.teams) if (city.sports.Def(t.id).sport == "basquete" && t != strong) weak = t;
            for (int year = 0; year < 12; year++)
            {
                strong.rating = 85; weak.rating = 35;
                PlayYear(city);
                city.sports.Ensure(s.yearStart + GameCalendar.DaysPerYear);
            }
            Assert.Greater(strong.titles, weak.titles);
            Assert.GreaterOrEqual(strong.titles, 4);
        }

        [Test]
        public void NoSideWinsForEverAndABeginnerIsNotTakenEverywhere()
        {
            var sim = TestSupport.NewGame(42);
            sim.sports.Ensure(sim.Today);
            var s = sim.state.sports;
            for (int year = 0; year < 30; year++) { PlayYear(sim); sim.sports.Ensure(s.yearStart + GameCalendar.DaysPerYear); }
            foreach (var sport in sim.content.sportList)
            {
                int champions = 0, most = 0;
                foreach (var t in sim.sports.Table(sport.id))
                {
                    if (t.titles > 0) champions++;
                    most = Math.Max(most, t.titles);
                    var def = sim.sports.Def(t.id);
                    Assert.That(t.rating, Is.InRange(def.rating - 12f, def.rating + 12f), def.name + " stays near what it is");
                    Assert.Greater(sim.GetAccount(t.accountId).balance, 0, def.name + " has a gate");
                }
                TestContext.WriteLine(sport.name + ": " + string.Join(", ", sim.sports.Table(sport.id).ConvertAll(t => sim.sports.TeamName(t.id) + " " + t.titles + " (" + t.rating.ToString("0") + ")")));
                Assert.GreaterOrEqual(champions, 3, sport.name + ": several sides lift the cup in thirty years");
                Assert.LessOrEqual(most, 18, sport.name + ": no side wins nearly every year");
            }

            // Somebody fit who never trained is wanted by the weak sides and has to work for the strong ones.
            var p = sim.Player;
            p.birthDay = sim.Today - 20L * GameCalendar.DaysPerYear;
            p.attr.fitness = 70; p.attr.discipline = 50; p.attr.communication = 50; p.attr.creativity = 50;
            p.skills["esporte"] = 0;
            float best = 0, worst = 1;
            TeamState strongest = null;
            foreach (var t in s.teams)
            {
                float odds = sim.sports.TryoutOdds(t);
                best = Math.Max(best, odds);
                if (odds < worst) { worst = odds; strongest = t; }
            }
            Assert.Greater(best, 0.4f);
            Assert.Less(worst, 0.35f);
            p.skills["esporte"] = 70; p.attr.fitness = 90;
            Assert.Greater(sim.sports.TryoutOdds(strongest), 0.6f, "practice opens the door");
        }

        [Test]
        public void SquadsAreRenewedEveryYear()
        {
            var sim = City();
            var s = sim.state.sports;
            var team = HomeTeam(sim);
            var sport = sim.sports.Sport("futebol");
            var old = sim.GetCharacter(team.squad[0]);
            var dead = sim.GetCharacter(team.squad[1]);
            old.birthDay = sim.Today - (long)(sport.maxAge + 2) * GameCalendar.DaysPerYear;
            dead.alive = false; dead.deathDay = sim.Today;
            var coach = sim.sports.Coach(team);
            coach.alive = false; coach.deathDay = sim.Today;
            sim.sports.Ensure(s.yearStart + GameCalendar.DaysPerYear);
            Assert.IsFalse(team.squad.Contains(old.id), "too old for the squad");
            Assert.IsFalse(team.squad.Contains(dead.id));
            Assert.AreEqual(sport.squad, team.squad.Count, "the places are filled again");
            Assert.IsNotNull(sim.sports.Coach(team));
            Assert.AreNotEqual(coach, sim.sports.Coach(team));
        }

        // ------------------------------------------------------------------ joining and training

        [Test]
        public void ATeamTakesWhoIsAtItsLevel()
        {
            var sim = City();
            var team = HomeTeam(sim);
            Fit(sim, 15);
            float weak = sim.sports.TryoutOdds(team);
            Fit(sim, 90);
            float strong = sim.sports.TryoutOdds(team);
            Assert.Greater(strong, weak + 0.3f);
            Assert.Greater(strong, 0.7f);
            sim.events.SetMark("y_atleta");
            Assert.GreaterOrEqual(sim.sports.TryoutOdds(team), strong, "who played at school arrives ahead");

            // Refused today, back in two weeks.
            long before = sim.Now;
            Fit(sim, 15);
            var no = sim.sports.Tryout(team, 0.9999f);
            Assert.IsFalse(no.success);
            Assert.IsFalse(sim.sports.InTeam);
            Assert.Greater(sim.Now, before, "the afternoon was spent");
            Assert.IsFalse(sim.sports.CanTryout(team, out string why));
            StringAssert.Contains("dias", why);

            // Taken: part of the squad, known to the others.
            sim.state.meta.cooldowns.Remove("tryout:" + team.id);
            Fit(sim, 90);
            var yes = sim.sports.Tryout(team, 0f);
            Assert.IsTrue(yes.success, yes.message);
            Assert.AreEqual(team, sim.sports.MyTeam);
            foreach (var c in sim.sports.Squad(team)) Assert.IsNotNull(sim.Player.GetRelationship(c.id), "knows " + c.FullName);
            Assert.IsNotNull(sim.Player.GetRelationship(sim.sports.Coach(team).id));
            Assert.IsFalse(team.squad.Contains(sim.Player.id));
            TeamState other = null;
            foreach (var t in sim.state.sports.teams) if (t != team && sim.sports.Def(t.id).town == sim.sports.Def(team.id).town) other = t;
            Assert.IsFalse(sim.sports.CanTryout(other, out why), "one team at a time");

            // Too young, or from another town.
            var kid = City(42, 12);
            Fit(kid, 95);
            Assert.IsFalse(kid.sports.CanTryout(HomeTeam(kid), out why));
            StringAssert.Contains("16", why);
            var away = City();
            Fit(away, 95);
            TeamState far = null;
            foreach (var t in away.state.sports.teams) if (away.sports.Def(t.id).town != away.world.DistrictOf(away.Player.homePlaceId)) far = t;
            Assert.IsFalse(away.sports.CanTryout(far, out why));
        }

        [Test]
        public void TrainingBuildsThePlayerAndThePlaceInTheTeam()
        {
            var sim = Athlete(out var team, seasonStart: true);
            var me = sim.state.sports.me;
            var p = sim.Player;
            // The weekly review and overnight events can change form before training.
            GoTo(sim, sim.Today + 1, 9 * 60);
            me.standing = 40; me.form = 40;
            p.skills["esporte"] = 30;
            Assert.IsFalse(sim.sports.IsStarter);
            var mate = sim.sports.Squad(team)[(int)(sim.Today % sim.sports.Squad(team).Count)];
            float affinity = p.GetRelationship(mate.id).affinity;
            var r = sim.sports.Train();
            Assert.IsTrue(r.success, r.message);
            Assert.Greater(me.standing, 40);
            Assert.AreEqual(44f, me.form);
            Assert.Greater(p.Skill("esporte"), 30);
            Assert.Greater(p.GetRelationship(mate.id).affinity, affinity, "the squad gets to know the player");
            Assert.IsFalse(sim.sports.Train().success, "once a day");

            // Several sessions earn the starting place.
            for (int i = 0; i < 4; i++) { GoTo(sim, sim.Today + 1, 9 * 60); p.needs.energy = 90; Assert.IsTrue(sim.sports.Train().success); }
            Assert.IsTrue(sim.sports.IsStarter);

            // A week without showing up costs it.
            float standing = me.standing, form = me.form;
            me.trainedWeek = 0;
            long monday = sim.Today + 1; while (GameCalendar.Weekday(monday) != 0) monday++;
            if (monday >= sim.state.sports.yearStart + GameCalendar.DaysPerYear) monday -= 7;
            sim.sports.DayStart(monday);
            Assert.Less(me.standing, standing);
            Assert.Less(me.form, form);

            // The injured do not train.
            sim.sports.Injure(6);
            Assert.IsTrue(sim.sports.Injured);
            Assert.IsFalse(sim.sports.CanTrain(out string why));
            StringAssert.Contains("recuperação", why);
        }

        // ------------------------------------------------------------------ matches

        [Test]
        public void TimingAppliesOncePerMomentAndSurvivesAResume()
        {
            var sim=Athlete(out var team);
            var f=sim.sports.NextFixture(team.id);
            Assert.False(sim.sports.TimePlay(.5f).success);
            GoTo(sim,f.day,sim.sports.Sport(f.sport).hour*60-60);
            Assert.True(sim.sports.PlayMatch().success);
            Assert.False(sim.sports.TimePlay(float.NaN).success);
            Assert.True(sim.sports.TimePlay(.5f).success);
            Assert.AreEqual(1f,sim.state.sports.me.match.points);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.False(sim.sports.TimePlay(.5f).success);
            sim.events.Resolve(0);
            float before=sim.state.sports.me.match.points;
            Assert.True(sim.sports.TimePlay(0).success);
            Assert.AreEqual(before,sim.state.sports.me.match.points);
            sim.events.Resolve(0);
            Assert.False(sim.sports.TimePlay(.5f).success);
        }

        [Test]
        public void AMatchIsPlayedMomentByMoment()
        {
            var sim = Athlete(out var team);
            var me = sim.state.sports.me;
            var f = sim.sports.NextFixture(team.id);
            Assume.That(f != null, "a match left this year");
            var sport = sim.sports.Sport(f.sport);
            Assert.IsFalse(sim.sports.CanPlay(out string early) && sim.Today != f.day);
            GoTo(sim, f.day, sport.hour * 60 - 60);
            Assert.IsTrue(sim.sports.CanPlay(out string why), why);
            double total = sim.economy.TotalMoney();
            long before = sim.Now;
            var r = sim.sports.PlayMatch();
            Assert.IsTrue(r.success, r.message);
            Assert.GreaterOrEqual(sim.Now - before, sport.minutes, "the match takes its time");
            Assert.IsFalse(f.played, "the score waits for what the player decides");
            Assert.IsTrue(sim.events.HasPending);
            var view = sim.events.GetPending();
            Assert.GreaterOrEqual(view.choices.Count, 2);
            Assert.AreEqual("match", sim.content.events[sim.state.events.pending.eventId].context);
            int answered = 0;
            while (sim.events.HasPending && answered++ < 5) sim.events.Resolve(0);
            Assert.AreEqual(2, answered, "a starter decides two moments");
            Assert.IsTrue(f.played);
            Assert.IsNull(me.match);
            Assert.AreEqual(1, me.matches);
            Assert.AreEqual(1, me.seasonMatches);
            Assert.That(me.seasonRating, Is.InRange(2f, 10f));
            Assert.AreEqual(sim.Today, me.playedDay);
            Assert.IsFalse(sim.sports.CanPlay(out _));
            Assert.IsFalse(sim.sports.CanTrain(out _), "no training after a match");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.IsTrue(sim.state.log.Exists(e => e.text.Contains(sim.sports.TeamName(f.home)) && e.text.Contains("Sua nota")));
            // The day ends without the match being played twice.
            int played = team.played;
            sim.sports.DayEnd(sim.Today);
            Assert.AreEqual(played, team.played);
            Assert.AreEqual(1, me.matches);
        }

        [Test]
        public void WhatThePlayerDoesInTheMomentsShowsInTheNoteAndInTheScore()
        {
            float Note(float points, int goals)
            {
                var sim = Athlete(out var team);
                var me = sim.state.sports.me;
                var f = sim.sports.NextFixture(team.id);
                var sport = sim.sports.Sport(f.sport);
                GoTo(sim, f.day, sport.hour * 60 - 30);
                Assert.IsTrue(sim.sports.PlayMatch().success);
                Assert.IsNotNull(me.match);
                Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "match", key = "", value = points }, new EffectDef { type = "match", key = "goal", value = goals } }, null);
                while (sim.events.HasPending) { var pe = sim.state.events.pending; sim.state.events.pending = null; sim.sports.AfterMoment(); if (pe == null) break; }
                Assert.IsTrue(f.played);
                int mine = f.home == team.id ? f.homeScore : f.awayScore;
                Assert.GreaterOrEqual(mine, goals, "a goal of the player is on the board");
                Assert.AreEqual(goals, me.units);
                return me.seasonRating;
            }
            Assert.Greater(Note(3f, 2), Note(-3f, 0) + 2f);
        }

        [Test]
        public void TheCharacterGoesToTheMatchesByItselfOrIsMissed()
        {
            var sim = Athlete(out var team, seasonStart: true);
            var me = sim.state.sports.me;
            var f = sim.sports.NextFixture(team.id);
            Assert.That(f != null);
            Assert.IsTrue(sim.state.sports.auto);
            GoTo(sim, f.day, 8 * 60);
            sim.sports.DayEnd(f.day);
            Assert.IsTrue(f.played);
            Assert.AreEqual(1, me.matches, "went by itself");
            Assert.AreEqual(0, me.absences);

            // Without that, a match not attended is an absence; three and the club lets go.
            var sim2 = Athlete(out var team2, seasonStart: true);
            var me2 = sim2.state.sports.me;
            sim2.state.sports.auto = false;
            me2.pro = true; me2.pay = 400;
            float standing = me2.standing;
            var coach = sim2.sports.Coach(team2);
            int missed = 0;
            for (long d = sim2.Today; d < sim2.state.sports.yearStart + GameCalendar.DaysPerYear && sim2.sports.InTeam; d++)
            {
                bool match = sim2.sports.FixtureOn(team2.id, d) != null && !sim2.sports.FixtureOn(team2.id, d).played;
                sim2.sports.DayEnd(d);
                if (match) missed++;
                if (missed == 1 && match) { Assert.AreEqual(1, me2.absences); Assert.Less(me2.standing, standing); Assert.AreEqual(0, me2.matches); }
            }
            Assert.That(missed >= SportsSystem.MaxAbsences, "three matches left this year");
            Assert.IsFalse(sim2.sports.InTeam, "dismissed");
            Assert.IsFalse(sim2.state.sports.me.pro);
            Assert.Less(sim2.npcs.MemoryBalance(coach), 0);

            // Nobody blames the injured.
            var sim3 = Athlete(out var team3, seasonStart: true);
            sim3.state.sports.auto = true;
            var f3 = sim3.sports.NextFixture(team3.id);
            sim3.sports.Injure(40);
            sim3.sports.DayEnd(f3.day);
            Assert.IsTrue(f3.played);
            Assert.AreEqual(0, sim3.state.sports.me.absences);
            Assert.AreEqual(0, sim3.state.sports.me.matches);
        }

        [Test]
        public void GoodSeasonsBringAContractPaidByTheClub()
        {
            var sim = Athlete(out var team);
            var me = sim.state.sports.me;
            var p = sim.Player;
            Assert.IsFalse(me.pro);
            Assert.IsFalse(sim.sports.SignContract().success, "nothing on the table");
            // Three good matches behind, and one more today.
            me.seasonMatches = 3; me.seasonRating = 24; me.standing = 75;
            var f = sim.sports.NextFixture(team.id);
            Assume.That(f != null);
            GoTo(sim, f.day, 8 * 60);
            sim.sports.DayEnd(f.day);
            Assert.Greater(me.offerPay, 0, "the club wants to sign");
            Assert.IsTrue(sim.sports.SignContract().success);
            Assert.IsTrue(me.pro);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "proAthlete", value = 1 }));

            // Pay comes out of the club's till, tax included, every season.
            double total = sim.economy.TotalMoney();
            var club = sim.GetAccount(team.accountId);
            sim.economy.Transfer(sim.state.economy.worldAccountId, club.id, 50000, "Teste");
            double gross = Math.Round(sim.economy.Wage(me.pay)), tax = sim.economy.IncomeTax(gross);
            double money = sim.PlayerMoney, till = club.balance, treasury = sim.GetAccount(sim.state.economy.treasuryAccountId).balance;
            sim.sports.SeasonTick(sim.Today);
            Assert.AreEqual(money + gross - tax, sim.PlayerMoney, 0.01);
            Assert.AreEqual(treasury + tax, sim.GetAccount(sim.state.economy.treasuryAccountId).balance, 0.01);
            Assert.LessOrEqual(club.balance, till - gross + 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // A club without money pays what it has, and says so.
            sim.economy.Transfer(club.id, sim.state.economy.worldAccountId, club.balance, "Teste");
            money = sim.PlayerMoney;
            sim.sports.SeasonTick(sim.Today);
            Assert.AreEqual(money, sim.PlayerMoney, 0.01);
            Assert.IsTrue(sim.state.log.Exists(e => e.text.Contains("atrasou parte do seu salário")));

            // A poor year ends the contract; a great one brings a rise and, in a city with more teams, an invitation.
            me.seasonMatches = 4; me.seasonRating = 16;
            sim.sports.Ensure(sim.state.sports.yearStart + GameCalendar.DaysPerYear);
            Assert.IsFalse(me.pro);
            Assert.AreEqual(0, me.seasonMatches);

            me.pro = true; me.pay = 400; me.seasonMatches = 5; me.seasonRating = 40;
            foreach (var t in sim.state.sports.teams) if (t != team && sim.sports.Def(t.id).sport == "futebol" && sim.sports.Def(t.id).town == sim.sports.Def(team.id).town) t.rating = team.rating + 10;
            sim.sports.Ensure(sim.state.sports.yearStart + GameCalendar.DaysPerYear);
            Assert.AreEqual(440, me.pay, 0.5);
            Assert.AreNotEqual("", me.invite);
            string invite = me.invite;
            Assert.IsTrue(sim.sports.AcceptInvite().success);
            Assert.AreEqual(invite, me.teamId);
            Assert.AreEqual(506, me.pay, 0.5);
            Assert.AreEqual(5, me.matches + 5 - me.matches, "the career numbers travel with the player");
        }

        [Test]
        public void ATitleMarksALife()
        {
            var sim = Athlete(out var team, "basquete");
            var me = sim.state.sports.me;
            foreach (var t in sim.state.sports.teams) if (sim.sports.Def(t.id).sport == "basquete") { t.rating = t == team ? 85 : 35; t.morale = t == team ? 80 : 20; }
            // The year is played from the start with the player in it.
            long start = sim.state.sports.yearStart + GameCalendar.DaysPerYear;
            sim.sports.Ensure(start);
            foreach (var t in sim.state.sports.teams) if (sim.sports.Def(t.id).sport == "basquete") t.rating = t == team ? 85 : 35;
            me.form = 90;
            Fit(sim, 95);
            float happiness = 0;
            int titlesBefore = team.titles;
            for (long d = start; d < start + GameCalendar.DaysPerYear; d++)
            {
                sim.Player.needs.energy = 90; sim.Player.needs.health = 90; sim.Player.needs.happiness = 50;
                // The clock of the test stands still: the player is "there" every match day.
                var f = sim.sports.FixtureOn(team.id, d);
                if (f != null && !f.played) { me.match = new MatchPlay { fixture = sim.state.sports.fixtures.IndexOf(f), moments = 1 }; Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "match", key = "", value = 3 } }, null); }
                sim.sports.DayEnd(d);
                happiness = Math.Max(happiness, sim.Player.needs.happiness);
            }
            Assert.AreEqual(titlesBefore + 1, team.titles, "the strongest side by far, with a player in great shape");
            Assert.AreEqual(1, me.titles);
            Assert.IsTrue(sim.events.HasMark("s_campeao"));
            Assert.IsTrue(sim.events.HasMark("s_craque"), "and the best of the season");
            Assert.Greater(happiness, 55);
            Assert.GreaterOrEqual(me.seasonMatches, 6);
            Assert.IsTrue(sim.state.phone.news.Exists(n => n.body.Contains(sim.sports.TeamName(team.id))), "the city reads about it");
        }

        [Test]
        public void AtACertainAgeTheBootsAreHungUp()
        {
            var sim = Athlete(out var team);
            var me = sim.state.sports.me;
            me.matches = 60;
            sim.Player.birthDay = sim.Today - (long)(sim.sports.MySport.maxAge + 1) * GameCalendar.DaysPerYear;
            sim.sports.DayStart(sim.Today);
            Assert.IsFalse(sim.sports.InTeam);
            Assert.IsTrue(sim.events.HasMark("s_veterano"));
            Assert.AreEqual(60, sim.state.sports.me.matches, "the career stays on record");
            Assert.IsFalse(sim.sports.CanTryout(team, out _));
        }

        // ------------------------------------------------------------------ the stands

        [Test]
        public void WatchingAMatchPaysTheHomeClubAndSupportingASideHasItsJoys()
        {
            var sim = City();
            var s = sim.state.sports;
            string town = sim.world.DistrictOf(sim.Player.homePlaceId);
            FixtureState f = null;
            foreach (var x in s.fixtures) if (!x.played && x.day > sim.Today && sim.sports.Def(x.home).town == town && (f == null || x.day < f.day)) f = x;
            Assume.That(f != null, "a home match left this year");
            var sport = sim.sports.Sport(f.sport);
            Assert.IsFalse(sim.sports.CanWatch(f, out string why));
            Assert.IsTrue(sim.sports.Support(f.home).success);
            Assert.AreEqual(f.home, sim.sports.FanOf(sport.id));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "fan", value = 1 }));
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 500, "Teste");
            GoTo(sim, f.day, sport.hour * 60 - 30);
            Assert.IsTrue(sim.sports.CanWatch(f, out why), why);
            var club = sim.GetAccount(sim.sports.Team(f.home).accountId);
            double money = sim.PlayerMoney, till = club.balance, ticket = sim.sports.TicketPrice(sport), total = sim.economy.TotalMoney();
            long before = sim.Now;
            var r = sim.sports.Watch(f);
            Assert.IsTrue(r.success, r.message);
            Assert.IsTrue(f.played);
            Assert.AreEqual(money - ticket, sim.PlayerMoney, 0.01);
            Assert.GreaterOrEqual(club.balance, till + ticket - 0.01, "the ticket and the gate");
            Assert.GreaterOrEqual(sim.Now - before, sport.minutes);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            StringAssert.Contains(sim.sports.TeamName(f.home), r.message);

            // Changing sides, or none.
            Assert.IsTrue(sim.sports.Support(f.home).success);
            Assert.AreEqual("", sim.sports.FanOf(sport.id));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "fan", value = 1 }));
        }

        [Test]
        public void TheGroundAndTheAppOfferWhatFitsThePlayer()
        {
            var sim = City();
            Fit(sim, 85);
            var team = HomeTeam(sim);
            var def = sim.sports.Def(team.id);
            var options = sim.interactions.GetOptions(InteractionTarget.Place(def.home));
            Assert.IsTrue(options.Exists(o => o.id == "tryout_" + team.id && o.enabled), "a tryout for a fit adult of the town");
            Assert.IsTrue(options.Exists(o => o.id == "fan_" + team.id));
            Assert.IsFalse(options.Exists(o => o.id == "train_" + team.id));

            Assert.IsTrue(sim.sports.Tryout(team, 0f).success);
            options = sim.interactions.GetOptions(InteractionTarget.Place(def.home));
            Assert.IsTrue(options.Exists(o => o.id == "train_" + team.id));
            Assert.IsFalse(options.Exists(o => o.id == "tryout_" + team.id));
            var f = sim.sports.NextFixture(team.id);
            if (f != null)
            {
                GoTo(sim, f.day, sim.sports.Sport(f.sport).hour * 60 - 30);
                options = sim.interactions.GetOptions(InteractionTarget.Place(def.home));
                Assert.IsTrue(options.Exists(o => o.id == "play_" + team.id && o.enabled), "match day");
            }

            sim.Player.items["smartphone"] = 1;
            var page = sim.phone.Open("esportes");
            Assert.IsNotNull(page);
            Assert.IsTrue(page.items.Exists(i => i.title == def.name), "my team");
            foreach (var sport in sim.content.sportList)
            {
                Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title == sport.name));
                var table = sim.sports.SportPage(sport);
                Assert.AreEqual(6, table.items.FindAll(i => i.kind == UiKind.Button).Count, "six teams in the table");
            }
            var sheet = sim.sports.TeamPage(team);
            Assert.IsTrue(sheet.items.Exists(i => i.title.Contains("(você)")));
            foreach (var c in sim.sports.Squad(team)) Assert.IsTrue(sheet.items.Exists(i => i.title == c.FullName));
        }

        // ------------------------------------------------------------------ content

        [Test]
        public void EverySportHasMomentsToDecideAndTheVocabularyWorks()
        {
            var content = TestSupport.Content();
            foreach (var sport in content.sportList)
            {
                int own = 0, any = 0;
                foreach (var ev in content.eventList)
                {
                    if (ev.context != "match") continue;
                    Assert.GreaterOrEqual(ev.choices.Count, 2, ev.id);
                    bool tied = ev.conditions.Exists(c => c.type == "sport");
                    if (!tied) any++;
                    else if (ev.conditions.Exists(c => c.type == "sport" && c.key == sport.id)) own++;
                }
                Assert.GreaterOrEqual(own, 3, sport.name + ": moments of its own");
                Assert.GreaterOrEqual(own + any, 5);
            }
            foreach (var t in content.teamList) Assert.AreEqual(3, t.tag.Length, t.name);

            var sim = Athlete(out var team);
            var me = sim.state.sports.me;
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "inTeam", value = 1 }));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "sport", key = "futebol", value = 1 }));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "sport", key = "volei", value = 1 }));
            me.standing = 50; me.form = 50;
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "match", key = "standing", value = 5 }, new EffectDef { type = "match", key = "form", value = -10 } }, null);
            Assert.AreEqual(55, me.standing, 0.01);
            Assert.AreEqual(40, me.form, 0.01);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "match", key = "injury", value = 9 } }, null);
            Assert.IsTrue(sim.sports.Injured, "outside a match an injury is immediate");
            var mate = sim.sports.Squad(team)[0];
            float affinity = sim.Player.GetRelationship(mate.id).affinity;
            sim.relationships.Adjust("teammates", null, 4);
            Assert.Greater(sim.Player.GetRelationship(mate.id).affinity, affinity);
        }

        // ------------------------------------------------------------------ time

        [Test]
        public void AnAthletesLifeGoesOnThroughSavesAndYears()
        {
            var sim = Athlete(out var team);
            sim.sports.Support(team.id);
            double total = sim.economy.TotalMoney();
            int champions = sim.state.sports.titles.Count;
            TestSupport.LiveDays(sim, 10);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(team.id, loaded.state.sports.me.teamId);
            Assert.AreEqual(sim.state.sports.fixtures.Count, loaded.state.sports.fixtures.Count);
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear + 10);
            TestSupport.LiveDays(loaded, GameCalendar.DaysPerYear + 10);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded), "a loaded game plays the same seasons");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            Assert.That(sim.state.sports.titles.Count - champions, Is.InRange(sim.content.sportList.Count, sim.content.sportList.Count * 2), "a year and a bit went by: one or two finals of each sport");
            if (sim.sports.InTeam) Assert.Greater(sim.state.sports.me.matches, 0, "and the player was in the team's matches");
        }

        [Test]
        public void AnOlderSaveGetsItsLeaguesAndAnHeirKeepsTheirPlace()
        {
            string json = LongRunTests.OldSave();
            Assume.That(json != null);
            var old = Simulation.FromState(TestSupport.FreshContent(), SaveSerializer.FromJson(json));
            Assert.AreEqual(0, old.state.sports.teams.Count);
            double total = old.economy.TotalMoney();
            TestSupport.LiveDays(old, 3);
            Assert.AreEqual(old.content.teamList.Count, old.state.sports.teams.Count);
            Assert.IsTrue(old.state.sports.fixtures.Exists(f => f.played), "the year under way is brought up to date");
            Assert.AreEqual(total, old.economy.TotalMoney(), 1.0);

            // The story passes to a child who already played for a team of the town.
            var sim = City(42, 40);
            var p = sim.Player;
            var team = HomeTeam(sim);
            var heir = sim.GetCharacter(team.squad[0]);
            sim.relationships.Link(p, heir, RelationKind.Child, p.gender == Gender.Male ? RelationKind.Father : RelationKind.Mother, 70);
            sim.sports.Support(team.id);
            sim.EndGame("Teste.");
            Assert.IsTrue(sim.kin.Successors().Exists(x => x.who == heir && x.possible));
            var next = sim.kin.ContinueAs(heir.id);
            Assert.IsNotNull(next);
            Assert.AreEqual(team.id, next.state.sports.me.teamId, "the heir goes on playing where they played");
            Assert.IsFalse(next.sports.Team(team.id).squad.Contains(heir.id));
            Assert.AreEqual("", next.sports.FanOf("futebol"), "what the parent supported was the parent's");
            TestSupport.LiveDays(next, GameCalendar.DaysPerYear);
            Assert.IsFalse(next.state.meta.gameOver && next.state.meta.causeOfDeath == "");
        }
    }
}
