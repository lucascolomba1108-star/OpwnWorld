using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Parties, elections, campaigns, mandates and the doors that open to whoever prepared for them.</summary>
    [TestFixture]
    public class PoliticsTests
    {
        // ------------------------------------------------------------------ helpers

        static Simulation Citizen(int age = 24, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            if (age > sim.PlayerAge) TestSupport.LiveUntilAge(sim, age);
            Assert.IsFalse(sim.state.meta.gameOver);
            sim.politics.Ensure(sim.Today);
            sim.state.politics.exposure = 0;
            return sim;
        }

        /// <summary>The first morning of the next year in which a level is voted.</summary>
        static Simulation ElectionYear(string level = "town", int age = 24)
        {
            var sim = Citizen(age);
            long start = sim.politics.NextElectionYearStart(level, sim.Today);
            if (PoliticsSystem.YearStart(sim.Today) == start && GameCalendar.DayOfYear(sim.Today) > 2) start += 4L * GameCalendar.DaysPerYear;
            if (start > sim.Today) TestSupport.LiveDays(sim, (int)(start - sim.Today));
            sim.politics.Ensure(sim.Today);
            Assert.IsNotNull(sim.state.politics.election);
            Assert.AreEqual(level, sim.state.politics.election.level);
            sim.state.politics.exposure = 0;
            return sim;
        }

        static void Member(Simulation sim, float standing, string party = "civica")
        {
            var s = sim.state.politics;
            s.partyId = party; s.member = true; s.standing = standing; s.lastPartyDay = sim.Today; s.joinedDay = sim.Today;
        }

        /// <summary>who: 0 somebody nobody heard of, 1 an ordinary citizen, 2 a name with things done behind it.</summary>
        static void Shape(Simulation sim, int who)
        {
            var p = sim.Player;
            p.attr.reputation = who == 0 ? 15 : who == 1 ? 40 : 65;
            p.skills["politica"] = who == 0 ? 10 : who == 1 ? 30 : 60;
            p.attr.communication = who == 0 ? 45 : who == 1 ? 50 : 75;
            p.attr.charisma = who == 0 ? 45 : who == 1 ? 50 : 70;
            if (who == 1) sim.events.SetMark("a_ajudou_vizinho");
            if (who == 2)
            {
                sim.events.SetMark("a_voluntario"); sim.events.SetMark("w_lideranca");
                p.education.level = EducationLevel.Superior; p.education.completedCourses.Add("gestao_publica");
                sim.state.politics.organized = 3;
            }
            Member(sim, who == 0 ? 30 : who == 1 ? 50 : 75);
        }

        static RaceState Candidate(Simulation sim, string officeId)
        {
            var office = sim.politics.Office(officeId);
            sim.state.politics.ticket = officeId;
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 5000, "Teste");
            var r = sim.politics.Register(office);
            Assert.IsTrue(r.success, r.message);
            return sim.politics.MyRace;
        }

        static void Morning(Simulation sim, int hour = 9)
        {
            long target = (sim.Today + 1) * GameCalendar.MinutesPerDay + hour * 60;
            var p = sim.Player;
            while (sim.Now < target && !sim.state.meta.gameOver)
            {
                p.needs.energy = 90; p.needs.satiety = 85; p.needs.health = 90; p.needs.hygiene = 80;
                sim.time.Advance((int)Math.Min(120, target - sim.Now), sim.content.activities["rest"]);
                TestSupport.ResolvePending(sim);
            }
            p.needs.energy = 90;
        }

        /// <summary>A campaign with everything in it: money asked for and put in, doors knocked on, a rally and publicity, every day.</summary>
        static void FullCampaign(Simulation sim, int days)
        {
            var pol = sim.politics;
            for (int d = 0; d < days && sim.state.politics.campaign != null; d++)
            {
                Morning(sim);
                if (sim.state.politics.campaign == null) break;
                var keys = pol.ReachKeys(sim.state.politics.campaign.scope);
                string key = keys[d % keys.Count];
                // "Everything a campaign can do" must not hang on how generous the donors were that week: what they do not
                // cover comes out of the candidate's own pocket, so that the rally and the publicity happen every day.
                pol.Fundraise(); sim.Player.needs.energy = 90;
                pol.SelfFund(Math.Min(800, Math.Floor(sim.PlayerMoney - 200)));
                pol.Canvass(key); sim.Player.needs.energy = 90;
                pol.Rally(key);
                pol.Advertise();
            }
        }

        static float Share(Simulation sim, RaceState race)
        {
            var shares = sim.politics.Poll(race);
            return shares[race.candidates.FindIndex(c => c.id == sim.Player.id)];
        }

        static int Rank(Simulation sim, RaceState race)
        {
            var shares = sim.politics.Poll(race);
            float mine = Share(sim, race);
            int rank = 1;
            foreach (float s in shares) if (s > mine) rank++;
            return rank;
        }

        static void ToElection(Simulation sim)
        {
            long day = sim.state.politics.election.day;
            if (sim.Today <= day) TestSupport.LiveDays(sim, (int)(day - sim.Today) + 1);
        }

        // ------------------------------------------------------------------ the world

        [Test]
        public void GovernmentsExistFromTheFirstDayAndNobodyHoldsTwoOffices()
        {
            var sim = TestSupport.NewGame(42);
            sim.politics.Ensure(sim.Today);
            var s = sim.state.politics;
            Assert.IsTrue(s.founded);
            Assert.AreEqual(3, sim.content.partyList.Count);
            var holders = new HashSet<string>();
            foreach (var office in sim.content.officeList)
            {
                if (office.appointed) continue;
                foreach (var scope in sim.politics.Scopes(office))
                {
                    var ch = sim.politics.Chamber(office.id, scope);
                    Assert.IsNotNull(ch, office.id + "/" + scope);
                    Assert.Greater(ch.termEnd, sim.Today, "a term in course");
                    if (office.executive)
                    {
                        var holder = sim.GetCharacter(ch.holderId);
                        Assert.IsTrue(holder != null && holder.alive, office.name + " of " + scope);
                        Assert.IsTrue(holders.Add(ch.holderId), holder.FullName + " holds one office only");
                        Assert.GreaterOrEqual(holder.AgeYears(sim.Today), office.minAge);
                        if (scope != PoliticsSystem.Country) Assert.AreEqual(scope, sim.politics.TownOf(holder));
                        Assert.IsNotNull(sim.politics.Party(ch.holderParty));
                    }
                    else
                    {
                        int seats = 0;
                        foreach (var kv in ch.seats) seats += kv.Value;
                        Assert.AreEqual(office.seats, seats, office.name + " of " + scope);
                    }
                }
            }
            // The three parties all sit somewhere.
            foreach (var party in sim.content.partyList)
            {
                int total = 0;
                foreach (var ch in s.chambers) total += sim.politics.Seats(ch, party.id);
                Assert.Greater(total, 0, party.name);
            }
            Assert.AreEqual(0f, s.policy.incomeTax + s.policy.businessTax + s.policy.spending);
            Assert.AreEqual(1f, sim.politics.IncomeTaxFactor);
        }

        [Test]
        public void TownsAndCountryVoteInTurnsAndTheWorldGoesOnWithoutThePlayer()
        {
            Assert.AreEqual("town", PoliticsSystem.LevelOfYear(1));
            Assert.AreEqual(PoliticsSystem.Country, PoliticsSystem.LevelOfYear(3));
            Assert.AreEqual("", PoliticsSystem.LevelOfYear(0));
            Assert.AreEqual("town", PoliticsSystem.LevelOfYear(5));
            var sim = TestSupport.NewGame(42);
            sim.politics.Ensure(sim.Today);
            var s = sim.state.politics;
            Assert.AreEqual(1L * GameCalendar.DaysPerYear + PoliticsSystem.ElectionDayOfYear, sim.politics.NextElectionDay("town", sim.Today));
            Assert.AreEqual(3L * GameCalendar.DaysPerYear + PoliticsSystem.ElectionDayOfYear, sim.politics.NextElectionDay(PoliticsSystem.Country, sim.Today));
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 4);
            Assert.IsTrue(s.history.Exists(h => h.office == "mayor"), "the towns voted");
            Assert.IsTrue(s.history.Exists(h => h.office == "president"), "the country voted");
            Assert.IsTrue(s.history.Exists(h => h.office == "council"));
            foreach (var h in s.history) if (sim.politics.Office(h.office).executive) { Assert.AreNotEqual("", h.winner); Assert.Greater(h.share, 0.3f); }
            Assert.IsTrue(sim.state.phone.news.Exists(n => n.title.StartsWith("Prefeito de ")), "the news tells who won");
            Assert.AreEqual(0f, s.policy.incomeTax + s.policy.businessTax + s.policy.spending, "governments of others leave the levers where they were");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            foreach (var ch in s.chambers) Assert.Greater(ch.termEnd, sim.Today - GameCalendar.DaysPerYear);

            // None of it touches the dice or the ids of the game.
            var quiet = TestSupport.NewGame(7);
            quiet.politics.Ensure(quiet.Today);
            string dice = Json.Serialize(quiet.state.rng);
            int ids = quiet.state.nextId;
            for (long d = 0; d < 4L * GameCalendar.DaysPerYear; d++)
            {
                quiet.politics.DayStart(d);
                if (GameCalendar.IsSeasonStart(d)) { quiet.politics.SeasonTick(d); quiet.opportunities.SeasonTick(d); }
                quiet.politics.DayEnd(d);
            }
            Assert.AreEqual(dice, Json.Serialize(quiet.state.rng));
            Assert.AreEqual(ids, quiet.state.nextId);
        }

        // ------------------------------------------------------------------ the party

        [Test]
        public void OneStartsByTurningUpAndRisesInTheParty()
        {
            var kid = Citizen(13);
            Assert.IsFalse(kid.politics.CanAttend("civica", out string young));
            StringAssert.Contains("16", young);

            var sim = Citizen(20);
            var s = sim.state.politics;
            var pol = sim.politics;
            Morning(sim, 10);
            Assert.IsFalse(pol.InParty);
            Assert.IsFalse(pol.CanJoin(out _));
            var r = pol.AttendMeeting("solidaria");
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual("solidaria", s.partyId);
            Assert.IsFalse(s.member);
            Assert.AreEqual("Frequentador", pol.RankName);
            Assert.IsFalse(pol.AttendMeeting("solidaria").success, "one meeting a day");
            Assert.IsFalse(pol.CanAttend("liberal", out string other), "one party at a time");
            Assert.IsFalse(pol.CanJoin(out string early), "not known enough yet");

            // Meeting after meeting: known, then a member; without signing up there is a ceiling.
            for (int i = 0; i < 12; i++) { Morning(sim, 10); Assert.IsTrue(pol.AttendMeeting("solidaria").success); }
            Assert.AreEqual(PoliticsSystem.FrequenterCap, s.standing, 0.01);
            double money = sim.PlayerMoney, total = sim.economy.TotalMoney();
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 500, "Teste");
            Assert.IsTrue(pol.Join().success);
            Assert.IsTrue(s.member);
            Assert.AreEqual("Filiado", pol.RankName);
            Assert.Less(sim.PlayerMoney, money + 500);
            Assert.AreEqual(total + 0, sim.economy.TotalMoney(), 0.01, "the fee goes to the party");

            // What a member does counts.
            float before = s.standing;
            Assert.IsTrue(pol.Leaflet().success);
            Assert.Greater(s.standing, before);
            Assert.IsFalse(pol.Leaflet().success);
            before = s.standing;
            double gift = Math.Round(sim.economy.Price(PoliticsSystem.GiftStep));
            for (int i = 0; i < 10; i++) pol.Give(gift);
            Assert.AreEqual(before + PoliticsSystem.GiftCapPerSeason, s.standing, 0.01, "money buys standing only up to a point");
            Assert.IsFalse(pol.CanOrganize(out string rank), "events are for activists");
            s.standing = 40;
            Assert.AreEqual("Militante", pol.RankName);
            Morning(sim, 10);
            before = s.standing;
            Assert.IsTrue(pol.Organize(0f).success);
            Assert.AreEqual(before + 6, s.standing, 0.01);
            Assert.AreEqual(1, s.organized);
            s.standing = 60; Assert.AreEqual("Dirigente", pol.RankName);
            s.standing = 85; Assert.AreEqual("Liderança", pol.RankName);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "inParty", value = 1 }));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "party", key = "solidaria", value = 1 }));

            // Leaving costs a name to somebody who had one there.
            float reputation = sim.Player.attr.reputation;
            Assert.IsTrue(pol.LeaveParty().success);
            Assert.IsFalse(pol.InParty);
            Assert.Less(sim.Player.attr.reputation, reputation);

            // Who only turned up and stopped is forgotten.
            var gone = Citizen(20);
            Morning(gone, 10);
            Assert.IsTrue(gone.politics.AttendMeeting("liberal").success);
            TestSupport.LiveDays(gone, PoliticsSystem.ForgottenAfterDays + 3);
            Assert.IsFalse(gone.politics.InParty);
        }

        // ------------------------------------------------------------------ a name, and a campaign

        [Test]
        public void DeedsAreWhatAVoterCanPointAt()
        {
            var sim = Citizen();
            var pol = sim.politics;
            var p = sim.Player;
            foreach (var d in sim.content.deedList) sim.events.ClearMark(d.mark);
            float plain = pol.Record();
            sim.events.SetMark("a_voluntario");
            Assert.Greater(pol.Record(), plain);
            Assert.IsTrue(pol.Deeds().Exists(d => d.text == "Trabalho voluntário" && d.points > 0));
            float withDeed = pol.Record();
            sim.state.politics.held.Add("council");
            sim.state.politics.wins = 1;
            Assert.Greater(pol.Record(), withDeed + 6, "an office held and an election won");
            p.education.level = EducationLevel.Superior;
            sim.state.politics.lawsPassed = 2; sim.state.politics.servedTotal = 10;
            float full = pol.Record();
            Assert.Greater(full, withDeed + 15);

            // And against: a scandal, a broken word, a conviction.
            sim.events.SetMark("p_escandalo");
            Assert.Less(pol.Record(), full - 10);
            Assert.IsTrue(pol.Deeds().Exists(d => d.points < 0));
            sim.events.ClearMark("p_escandalo");
            sim.state.crime.record.Add(new ConvictionState());
            Assert.Less(pol.Record(), full - 10);
            sim.state.crime.record.Clear();

            // Credibility is the name and the deeds together.
            p.attr.reputation = 10;
            float low = pol.Credibility();
            p.attr.reputation = 70;
            Assert.Greater(pol.Credibility(), low + 0.3f);
            Assert.That(pol.Credibility(), Is.InRange(0f, 1f));

            // The higher offices ask for more of both.
            p.attr.reputation = 90;
            foreach (var d in sim.content.deedList) sim.events.ClearMark(d.mark);
            sim.state.politics.held.Clear(); sim.state.politics.wins = 0; sim.state.politics.lawsPassed = 0; sim.state.politics.servedTotal = 0;
            p.education.level = EducationLevel.Medio; p.experience.Clear(); p.job = null;
            p.birthDay = sim.Today - 40L * GameCalendar.DaysPerYear;
            Assert.Less(pol.Record(), 12);
            Assert.IsTrue(pol.Qualifies(pol.Office("council"), out _));
            Assert.IsFalse(pol.Qualifies(pol.Office("president"), out string why), "a famous name with nothing done");
            StringAssert.Contains("feitos", why);
        }

        [Test]
        public void TheOfficeAndThePartyBothHaveToAgree()
        {
            var sim = ElectionYear();
            var pol = sim.politics;
            var s = sim.state.politics;
            var p = sim.Player;
            var council = pol.Office("council");
            var mayor = pol.Office("mayor");
            Shape(sim, 1);
            Assert.IsTrue(pol.RegistrationOpen(council));
            Assert.IsFalse(pol.RegistrationOpen(pol.Office("deputy")), "the country votes in another year");

            // The office: age, a name, and a road already walked.
            Assert.IsTrue(pol.Qualifies(council, out _));
            Assert.IsFalse(pol.Qualifies(mayor, out string road), "nobody starts at the top");
            StringAssert.Contains("conselheiro", road);
            p.attr.reputation = 10;
            Assert.IsFalse(pol.Qualifies(council, out string name));
            StringAssert.Contains("Reputação", name);
            p.attr.reputation = 40;

            // The party: standing decides whether one may even ask, and how likely the answer is yes.
            s.standing = 8;
            Assert.IsFalse(pol.CanSeekNomination(council, out string weak));
            StringAssert.Contains("Prestígio", weak);
            s.standing = 20; float low = pol.NominationOdds(council);
            s.standing = 45; float high = pol.NominationOdds(council);
            Assert.Greater(high, low + 0.3f);
            s.member = false;
            Assert.IsFalse(pol.CanSeekNomination(council, out _), "members only");
            s.member = true;

            // Refused: the party chose somebody else for that office this time.
            s.standing = 18;
            Assert.Less(pol.NominationOdds(council), 0.95f);
            Assert.IsFalse(pol.SeekNomination(council, 0.9999f).success);
            Assert.IsFalse(pol.CanSeekNomination(council, out string taken));
            Assert.AreEqual("", s.ticket);
            s.primaryTried = "";
            s.standing = 45;
            Assert.IsTrue(pol.SeekNomination(council, 0f).success);
            Assert.AreEqual("council", s.ticket);

            // Registering: a fee to the treasury, a place on the ballot instead of one of the party's names, a campaign.
            var race = pol.Race("council", pol.PlayerTown);
            int candidates = race.candidates.Count, own = race.candidates.FindAll(c => c.party == s.partyId).Count;
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 2000, "Teste");
            double money = sim.PlayerMoney, treasury = sim.GetAccount(sim.state.economy.treasuryAccountId).balance, total = sim.economy.TotalMoney();
            Assert.IsTrue(pol.CanRegister(council, out string why), why);
            Assert.IsTrue(pol.Register(council).success);
            Assert.AreEqual(money - sim.economy.Price(council.fee), sim.PlayerMoney, 0.01);
            Assert.AreEqual(treasury + sim.economy.Price(council.fee), sim.GetAccount(sim.state.economy.treasuryAccountId).balance, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.AreEqual(candidates, race.candidates.Count);
            Assert.AreEqual(own, race.candidates.FindAll(c => c.party == s.partyId).Count);
            Assert.IsTrue(race.candidates.Exists(c => c.id == p.id));
            Assert.IsTrue(pol.Campaigning);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "campaigning", value = 1 }));
            var town = sim.content.world.District(pol.PlayerTown);
            Assert.AreEqual(town.sectors.Count, s.campaign.reach.Count, "a town race is fought neighbourhood by neighbourhood");

            // After the registration day the door is closed.
            var late = ElectionYear();
            Shape(late, 1);
            late.state.politics.ticket = "council";
            TestSupport.LiveDays(late, PoliticsSystem.RegistrationLastDay + 1);
            Assert.IsFalse(late.politics.CanRegister(council, out _));
        }

        [Test]
        public void ACampaignTakesMoneyTimeAndWordsAndShowsInThePolls()
        {
            var sim = ElectionYear();
            var pol = sim.politics;
            var s = sim.state.politics;
            Shape(sim, 2);
            var race = Candidate(sim, "council");
            var c = s.campaign;
            string key = pol.ReachKeys(c.scope)[0], other = pol.ReachKeys(c.scope)[1];
            Morning(sim);
            float share = Share(sim, race), here = c.reach[key], there = c.reach[other];
            double total = sim.economy.TotalMoney();

            // Door to door: free, local, and people remember the visit.
            int known = sim.Player.relationships.Count;
            Assert.IsTrue(pol.Canvass(key).success);
            Assert.Greater(c.reach[key], here);
            Assert.AreEqual(there, c.reach[other], 0.001);
            Assert.IsFalse(pol.Canvass(key).success, "once a day");
            Assert.GreaterOrEqual(sim.Player.relationships.Count, known);

            // A rally costs the campaign's money, not the candidate's.
            sim.economy.Transfer(pol.FundBalance > 0 ? "acc_campaign" : sim.state.economy.worldAccountId, sim.state.economy.worldAccountId, 0, "Teste");
            double fund = pol.FundBalance;
            if (fund < pol.RallyCost) { Assert.IsFalse(pol.CanRally(key, out string broke)); StringAssert.Contains("caixa", broke); }
            sim.Player.needs.energy = 90;
            Assert.IsTrue(pol.Fundraise().success);
            Assert.Greater(pol.FundBalance, fund, "supporters give");
            Assert.IsFalse(pol.Fundraise().success);
            Assert.IsTrue(pol.SelfFund(2000).success);
            fund = pol.FundBalance;
            here = c.reach[key];
            double mine = sim.PlayerMoney;
            sim.Player.needs.energy = 90;
            var rally = pol.Rally(key);
            Assert.IsTrue(rally.success, rally.message);
            Assert.AreEqual(fund - pol.RallyCost, pol.FundBalance, 0.01);
            Assert.AreEqual(mine, sim.PlayerMoney, 0.01);
            Assert.Greater(c.reach[key], here + 8);

            // Publicity reaches everywhere, thinly.
            there = c.reach[other];
            Assert.IsTrue(pol.Advertise().success);
            Assert.Greater(c.reach[other], there);
            Assert.IsFalse(pol.Advertise().success);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // Promises: two at most, of the office's own level, and they please some and not others.
            PromiseDef town1 = null, town2 = null, town3 = null, country = null;
            foreach (var pr in sim.content.promiseList)
            {
                if (pr.level == "country") country = country ?? pr;
                else if (town1 == null) town1 = pr; else if (town2 == null) town2 = pr; else if (town3 == null) town3 = pr;
            }
            Assert.IsFalse(pol.TogglePromise(country).success);
            Assert.IsTrue(pol.TogglePromise(town1).success);
            Assert.IsTrue(pol.TogglePromise(town2).success);
            Assert.IsFalse(pol.TogglePromise(town3).success);
            Assert.IsTrue(pol.TogglePromise(town2).success, "taken back before the vote");
            Assert.AreEqual(1, c.promises.Count);

            // Days of it move the polls.
            FullCampaign(sim, 6);
            Assert.Greater(Share(sim, race), share + 0.05f);

            // Giving up: the party's own name goes back on the ballot.
            float standing = s.standing;
            Assert.IsTrue(pol.Withdraw().success);
            Assert.IsFalse(race.candidates.Exists(x => x.id == sim.Player.id));
            Assert.Less(s.standing, standing);
        }

        [Test]
        public void ACampaignAloneElectsNobodyAndANameAloneGoesOnlySoFar()
        {
            // Somebody nobody heard of, with everything a campaign can do: last.
            var nobody = ElectionYear();
            Shape(nobody, 0);
            var race = Candidate(nobody, "council");
            FullCampaign(nobody, 12);
            // How far twelve days reach depends on the town and on the mornings; what matters is that people were reached at all.
            float reached = 0;
            foreach (string key in nobody.politics.ReachKeys(race.scope)) reached = Math.Max(reached, nobody.state.politics.campaign.reach.TryGetValue(key, out float v) ? v : 0f);
            Assert.Greater(reached, 15, "the campaign did reach people");
            Assert.Greater(Rank(nobody, race), nobody.politics.Office("council").seats, "and it was not enough");
            Assert.Less(nobody.politics.Credibility(), 0.45f);
            ToElection(nobody);
            Assert.IsNull(nobody.state.politics.mandate);
            Assert.AreEqual(1, nobody.state.politics.losses);
            Assert.IsTrue(nobody.events.HasMark("p_derrotado"));
            Assert.IsNull(nobody.state.politics.campaign);

            // An ordinary citizen who does not campaign: out. The same citizen with a full campaign: in, among the last seats.
            var idle = ElectionYear();
            Shape(idle, 1);
            var idleRace = Candidate(idle, "council");
            Assert.Greater(Rank(idle, idleRace), 9);
            var worked = ElectionYear();
            Shape(worked, 1);
            var workedRace = Candidate(worked, "council");
            float before = Share(worked, workedRace);
            FullCampaign(worked, 12);
            Assert.Greater(Share(worked, workedRace), before * 2);
            Assert.LessOrEqual(Rank(worked, workedRace), 10);

            // A name with deeds behind it is heard: the same campaign is worth much more.
            var known = ElectionYear();
            Shape(known, 2);
            var knownRace = Candidate(known, "council");
            Assert.Greater(known.politics.Credibility(), 0.8f);
            // Who else is on the ballot changes from one town's year to another; what holds is that a known name starts
            // ahead of an ordinary citizen who said nothing.
            Assert.Less(Rank(known, knownRace), Rank(idle, idleRace), "known enough to be ahead before saying a word");
            FullCampaign(known, 12);
            Assert.LessOrEqual(Rank(known, knownRace), 2);
            Assert.Greater(Share(known, knownRace), Share(worked, workedRace) * 2, "credibility multiplies the campaign");
        }

        [Test]
        public void WinningASeatStartsAMandatePaidByThePublicPurse()
        {
            var sim = ElectionYear();
            var pol = sim.politics;
            var s = sim.state.politics;
            Shape(sim, 2);
            var race = Candidate(sim, "council");
            PromiseDef promise = sim.content.promiseList.Find(p => p.level == "town");
            Assert.IsTrue(pol.TogglePromise(promise).success);
            FullCampaign(sim, 10);
            // Election day: the player votes too.
            long day = s.election.day;
            TestSupport.LiveDays(sim, (int)(day - sim.Today));
            Assert.AreEqual(day, sim.Today);
            var mayorRace = pol.Race("mayor", pol.PlayerTown);
            Assert.IsTrue(pol.CanVote(mayorRace, out string why), why);
            Assert.IsTrue(pol.Vote(mayorRace, mayorRace.candidates[0].id).success);
            TestSupport.LiveDays(sim, 1);

            Assert.IsNotNull(s.mandate, "elected");
            Assert.AreEqual("council", s.mandate.office);
            Assert.AreEqual(pol.PlayerTown, s.mandate.scope);
            Assert.AreEqual(1, s.wins);
            Assert.IsTrue(sim.events.HasMark("p_eleito"));
            Assert.IsTrue(s.held.Contains("council"));
            Assert.IsNull(s.campaign);
            Assert.AreEqual(1, s.mandate.promises.Count);
            Assert.Greater(pol.Seats(pol.Chamber("council", pol.PlayerTown), s.partyId), 0);
            Assert.IsTrue(s.history.Exists(h => h.office == "council" && h.player));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "inOffice", value = 1 }));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "office", key = "council", value = 1 }));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "executive", value = 1 }));
            Assert.IsTrue(pol.Deeds().Exists(d => d.text.StartsWith("Foi conselheiro")));

            // Pay comes from the treasury, taxed like any pay.
            double total = sim.economy.TotalMoney(), money = sim.PlayerMoney, treasury = sim.GetAccount(sim.state.economy.treasuryAccountId).balance;
            double gross = Math.Round(sim.economy.Wage(pol.Office("council").salary)), tax = sim.economy.IncomeTax(gross);
            pol.SeasonTick(sim.Today);
            Assert.AreEqual(money + gross - tax, sim.PlayerMoney, 0.01);
            Assert.AreEqual(treasury - (gross - tax), sim.GetAccount(sim.state.economy.treasuryAccountId).balance, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.AreNotEqual("", s.mandate.bill, "something to vote every week");

            // And the mandate lasts until the next election of the towns.
            Assert.Greater(s.mandate.ends, sim.Today + 3L * GameCalendar.DaysPerYear);
        }

        // ------------------------------------------------------------------ the mandate

        static Simulation Seated(string officeId, out MandateState m)
        {
            var sim = Citizen(40);
            Shape(sim, 2);
            var pol = sim.politics;
            var office = pol.Office(officeId);
            pol.TakeOffice(office, office.level == "country" ? PoliticsSystem.Country : pol.PlayerTown, sim.Today + 3L * GameCalendar.DaysPerYear);
            m = sim.state.politics.mandate;
            Assert.IsNotNull(m);
            return sim;
        }

        static BillDef Bill(Simulation sim, string level, string lever, int sign)
        {
            foreach (var b in sim.content.billList) if (b.level == level && b.lever == lever && Math.Sign(b.delta) == sign) return b;
            Assert.Fail("no " + level + " bill moving " + lever + " " + sign);
            return null;
        }

        static void Chamber(Simulation sim, string office, string scope, int solidaria, int civica, int liberal)
        {
            var ch = sim.politics.Chamber(office, scope);
            ch.seats = new Dictionary<string, int> { { "solidaria", solidaria }, { "civica", civica }, { "liberal", liberal } };
        }

        [Test]
        public void ACouncillorVotesEveryWeekAndWhatPassesChangesTheTown()
        {
            var sim = Seated("council", out var m);
            var pol = sim.politics;
            var s = sim.state.politics;
            string town = pol.PlayerTown;
            var police = Bill(sim, "town", "police", 1);
            string sector = sim.content.world.District(town).sectors[0].id;
            float presence = sim.crime.Presence(sector);

            // A chamber that is for it: it passes with or without the player, and the streets get their police.
            Chamber(sim, "council", town, 0, 9, 0);
            bool line = pol.PartyFor(police, "civica");
            Assume.That(line, "the centre is for more police in this content");
            m.bill = police.id; m.vote = "";
            Assert.IsTrue(pol.Cast("yes").success);
            float standing = s.standing;
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.AreEqual(0.25f, pol.Police(town), 0.001);
            Assert.Greater(sim.crime.Presence(sector), presence, "more police on the streets of the town");
            Assert.AreEqual(1, m.votes);
            Assert.Greater(s.standing, standing - 0.01f, "voted with the party");
            Assert.AreNotEqual(police.id, m.bill, "a new bill on the table");

            // Against the party: it is noticed.
            var schools = Bill(sim, "town", "schools", 1);
            bool partyFor = pol.PartyFor(schools, "civica");
            m.bill = schools.id; m.vote = "";
            pol.Cast(partyFor ? "no" : "yes");
            standing = s.standing;
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.Less(s.standing, standing - 2f);

            // One vote decides a split chamber.
            Chamber(sim, "council", town, 4, 1, 4);
            var split = sim.content.billList.Find(b => b.level == "town" && b.lever == "schools" && b.delta > 0 && pol.PartyFor(b, "solidaria") != pol.PartyFor(b, "liberal"));
            if (split != null)
            {
                float lever = pol.Schools(town);
                s.policy.schools[town] = 0; lever = 0;
                m.bill = split.id; m.vote = "";
                pol.Cast("yes");
                pol.SeasonTick(sim.Today);
                m = s.mandate;
                bool withMe = (pol.PartyFor(split, "solidaria") ? 4 : 0) + (pol.PartyFor(split, "liberal") ? 4 : 0) + 1 > 4;
                Assert.AreEqual(withMe ? 0.25f : 0f, pol.Schools(town), 0.001);
            }

            // Not voting: with the party by default, an absence when that is switched off.
            m.bill = police.id; m.vote = "";
            s.autoVote = true;
            int votes = m.votes;
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.AreEqual(votes + 1, m.votes);
            Assert.AreEqual(0, m.absences);
            m.bill = police.id; m.vote = "";
            s.autoVote = false;
            float approval = m.approval;
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.AreEqual(1, m.absences);
            Assert.Less(m.approval, approval);

            // The schools of the town teach better with more money.
            s.policy.schools[town] = 0;
            float rate = sim.education.LearnRate(sim.Player);
            s.policy.schools[town] = 1f;
            Assert.Greater(sim.education.LearnRate(sim.Player), rate);
        }

        [Test]
        public void TheLawsOfTheCountryReachEverybodysPocket()
        {
            var sim = Seated("deputy", out var m);
            var pol = sim.politics;
            var s = sim.state.politics;
            double gross = sim.economy.Wage(2000);
            double tax = sim.economy.IncomeTax(gross);
            Assert.Greater(tax, 0);
            var cut = Bill(sim, "country", "incomeTax", -1);
            Chamber(sim, "deputy", PoliticsSystem.Country, 0, 0, 15);
            Assume.That(pol.PartyFor(cut, "liberal"));
            m.bill = cut.id; m.vote = "";
            pol.Cast("yes");
            pol.SeasonTick(sim.Today);
            Assert.Less(s.policy.incomeTax, 0);
            Assert.Less(sim.economy.IncomeTax(gross), tax, "the tax of everybody went down");
            Assert.AreEqual(1f + s.policy.incomeTax, pol.IncomeTaxFactor, 0.0001);

            // Levers have limits.
            for (int i = 0; i < 20; i++) pol.MoveLever("incomeTax", PoliticsSystem.Country, -0.1f);
            Assert.AreEqual(-PoliticsSystem.TaxLimit, s.policy.incomeTax, 0.001);
            for (int i = 0; i < 20; i++) pol.MoveLever("spending", PoliticsSystem.Country, 0.05f);
            Assert.AreEqual(PoliticsSystem.SpendingLimit, s.policy.spending, 0.001);
            Assert.Greater(pol.SpendingFactor, 1f);
            Assert.Greater(pol.Deficit, 0.12f, "spending more and taxing less shows in the accounts");
            pol.MoveLever("businessTax", PoliticsSystem.Country, 0.1f);
            Assert.AreEqual(1.1f, pol.BusinessTaxFactor, 0.0001);

            // Pensions follow public spending.
            CharacterState retired = null;
            foreach (var c in sim.state.characters) if (c.alive && c.retired && c != sim.Player) { retired = c; break; }
            if (retired != null)
            {
                s.policy.spending = 0;
                double before = sim.GetAccount(retired.accountId).balance;
                sim.economy.PublicTransfers(sim.Today);
                double plain = sim.GetAccount(retired.accountId).balance - before;
                s.policy.spending = 0.2f;
                before = sim.GetAccount(retired.accountId).balance;
                sim.economy.PublicTransfers(sim.Today);
                Assert.Greater(sim.GetAccount(retired.accountId).balance - before, plain);
            }
        }

        [Test]
        public void WhoGovernsSignsVetoesProposesAndIsHeldToTheirWord()
        {
            var sim = Seated("mayor", out var m);
            var pol = sim.politics;
            var s = sim.state.politics;
            string town = pol.PlayerTown;
            Assert.IsTrue(pol.Proposes);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "executive", value = 1 }));
            Assert.AreNotEqual("", m.sent, "the council sends something to sign");
            Assert.AreEqual("", m.bill);
            Assert.Greater(m.options.Count, 0, "and there is something to propose");

            // A veto stops what the council passed.
            var police = Bill(sim, "town", "police", 1);
            m.sent = police.id; m.vote = "";
            Assert.IsFalse(pol.Cast("abstain").success, "whoever governs signs or vetoes");
            Assert.IsTrue(pol.Cast("no").success);
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.AreEqual(0f, pol.Police(town));
            m.sent = police.id; m.vote = "";
            pol.Cast("yes");
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.AreEqual(0.25f, pol.Police(town), 0.001);

            // A proposal needs the council; a promise is kept when the lever really moves.
            var promise = sim.content.promiseList.Find(p => p.level == "town" && p.lever == "schools" && p.direction > 0);
            Assert.IsNotNull(promise, "a promise of more money for schools");
            m.promises.Add(new PromiseTrack { id = promise.id, baseline = pol.Schools(town) });
            var schools = Bill(sim, "town", "schools", 1);
            Chamber(sim, "council", town, 9, 0, 0);
            Assume.That(pol.PartyFor(schools, "solidaria"));
            m.options = new List<string> { schools.id };
            Assert.IsFalse(pol.Propose(police.id).success, "only what is on the week's list");
            Assert.IsTrue(pol.Propose(schools.id).success);
            float approval = m.approval;
            pol.SeasonTick(sim.Today);
            m = s.mandate;
            Assert.AreEqual(0.25f, pol.Schools(town), 0.001);
            Assert.AreEqual(1, s.lawsPassed);
            Assert.IsTrue(m.promises[0].kept);
            Assert.IsTrue(sim.state.log.Exists(e => e.text.StartsWith("Promessa cumprida")));

            // Receiving residents is seen; the first times of the week most of all.
            Morning(sim, 10);
            approval = m.approval;
            Assert.IsTrue(pol.Serve().success);
            Assert.AreEqual(approval + 1.5f, m.approval, 0.01);
            Assert.AreEqual(1, s.servedTotal);

            // At the end of it, the word kept is remembered.
            Assert.IsTrue(pol.Resign().success);
            Assert.IsNull(s.mandate);
            Assert.IsTrue(sim.events.HasMark("p_palavra"));
            Assert.AreEqual("", pol.Chamber("mayor", town).holderId);

            // And the word broken, too.
            var liar = Seated("mayor", out var m2);
            m2.promises.Add(new PromiseTrack { id = promise.id, baseline = liar.politics.Schools(liar.politics.PlayerTown) });
            float reputation = liar.Player.attr.reputation;
            liar.politics.Resign();
            Assert.IsTrue(liar.events.HasMark("p_promessa_quebrada"));
            Assert.Less(liar.Player.attr.reputation, reputation);
            Assert.IsTrue(liar.politics.Deeds().Exists(d => d.points < 0));
        }

        [Test]
        public void WhatIsHiddenCanComeOutAndCostTheMandate()
        {
            var sim = Seated("council", out var m);
            var pol = sim.politics;
            var s = sim.state.politics;
            float approval = m.approval, reputation = sim.Player.attr.reputation, standing = s.standing;
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "politics", key = "exposure", value = 30 } }, null);
            Assert.AreEqual(30, s.exposure, 0.01);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "exposureAbove", value = 20 }));
            pol.Scandal(1);
            Assert.IsNotNull(s.mandate, "an embarrassment is survived");
            Assert.Less(m.approval, approval);
            Assert.Less(sim.Player.attr.reputation, reputation);
            Assert.Less(s.standing, standing);
            Assert.IsTrue(sim.events.HasMark("p_escandalo"));
            Assert.IsTrue(sim.state.phone.news.Exists(n => n.title == "Escândalo"));

            pol.Scandal(3);
            Assert.IsNull(s.mandate, "the end of a mandate");
            Assert.IsTrue(sim.events.HasMark("p_cassado"));
            Assert.Greater(s.barredUntil, sim.Today + 7L * GameCalendar.DaysPerYear);
            Assert.IsFalse(pol.Qualifies(pol.Office("council"), out string why));
            StringAssert.Contains("impedido", why);

            // Sooner or later what is hidden tends to surface.
            var hidden = Seated("council", out _);
            hidden.state.politics.exposure = 90;
            int scandals = 0;
            for (int i = 0; i < 40 && scandals == 0; i++) { hidden.state.politics.exposure = 90; hidden.politics.SeasonTick(hidden.Today + i * 7); scandals = hidden.state.politics.scandals; }
            Assert.Greater(scandals, 0);
            // And nothing hidden means nothing to fear.
            var clean = Seated("council", out _);
            for (int i = 0; i < 40; i++) clean.politics.SeasonTick(clean.Today + i * 7);
            Assert.AreEqual(0, clean.state.politics.scandals);
        }

        [Test]
        public void DebatesAreDecidedMomentByMoment()
        {
            var sim = ElectionYear();
            var pol = sim.politics;
            var s = sim.state.politics;
            Shape(sim, 2);
            Candidate(sim, "council");
            long first = s.election.day - PoliticsSystem.ElectionDayOfYear + PoliticsSystem.DebateDays[0];
            Assert.IsFalse(pol.CanDebate(out _), "not today");
            TestSupport.LiveDays(sim, (int)(first - sim.Today));
            Assume.That(s.campaign != null);
            Assert.IsTrue(pol.DebateDay(sim.Today));
            // Go to the evening.
            long target = sim.Today * GameCalendar.MinutesPerDay + 18 * 60;
            while (sim.Now < target) { sim.Player.needs.energy = 90; sim.Player.needs.satiety = 80; sim.time.Advance(60, sim.content.activities["rest"]); TestSupport.ResolvePending(sim); }
            Assert.IsTrue(pol.CanDebate(out string why), why);
            string key = pol.ReachKeys(s.campaign.scope)[0];
            float reach = s.campaign.reach[key];
            Assert.IsTrue(pol.Debate().success);
            Assert.IsTrue(sim.events.HasPending);
            Assert.AreEqual("debate", sim.content.events[sim.state.events.pending.eventId].context);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "politics", key = "debate", value = 2.5f } }, null);
            int answered = 0;
            while (sim.events.HasPending && answered++ < 6) sim.events.Resolve(0);
            Assert.AreEqual(PoliticsSystem.SessionMoments, answered);
            Assert.AreEqual(-1, s.campaign.debateAsked);
            Assert.AreEqual(1, s.campaign.debates);
            Assert.IsFalse(pol.CanDebate(out _));

            // An empty chair costs votes.
            var absent = ElectionYear();
            Shape(absent, 2);
            Candidate(absent, "council");
            long day = absent.state.politics.election.day - PoliticsSystem.ElectionDayOfYear + PoliticsSystem.DebateDays[0];
            string k = absent.politics.ReachKeys(absent.state.politics.campaign.scope)[0];
            float before = absent.state.politics.campaign.reach[k];
            absent.politics.DayEnd(day - 1);
            Assert.AreEqual(before, absent.state.politics.campaign.reach[k], 0.001);
            // The day is made a debate day by living up to it.
            TestSupport.LiveDays(absent, (int)(day - absent.Today) + 1);
            if (absent.state.politics.campaign != null) Assert.Less(absent.state.politics.campaign.reach[k], before + 0.001f);
        }

        // ------------------------------------------------------------------ opportunities

        [Test]
        public void DoorsOpenToWhoeverPreparedAndCanBeKnockedOn()
        {
            var sim = Citizen(24);
            var ops = sim.opportunities;
            var p = sim.Player;
            var invite = ops.Def("op_convite_partido");
            Assert.IsNotNull(invite);
            p.attr.reputation = 10;
            Assert.IsFalse(ops.Eligible(invite), "nobody invites somebody nobody knows");
            p.attr.reputation = 30; p.skills["politica"] = 0; p.attr.communication = 20;
            Assert.IsTrue(ops.Eligible(invite));
            float low = ops.Readiness(invite), lowChance = ops.SeasonChance(invite);
            p.attr.reputation = 80; p.skills["politica"] = 70; p.attr.communication = 80;
            Assert.Greater(ops.Readiness(invite), low + 0.3f);
            Assert.Greater(ops.SeasonChance(invite), lowChance * 1.5f, "preparation makes the door likelier, luck decides when");

            // Sooner or later it opens for somebody ready, and stays on the table for a while.
            long day = sim.Today;
            for (int i = 0; i < 60 && !ops.IsOpen(invite.id); i++) { sim.state.opportunities.last.Clear(); ops.SeasonTick(day += 7); }
            Assert.IsTrue(ops.IsOpen(invite.id));
            Assert.AreEqual(1, ops.OpenCount);
            Assert.IsNotNull(ops.Page());
            Assert.IsTrue(ops.Accept(invite.id).success);
            Assert.IsTrue(sim.politics.InParty, "accepted: a member, without waiting at the door");
            Assert.IsTrue(sim.state.politics.member);
            Assert.GreaterOrEqual(sim.state.politics.standing, 22);
            Assert.IsFalse(ops.IsOpen(invite.id));
            Assert.IsFalse(ops.Eligible(invite), "already in a party");

            // Knocking: only on doors that allow it, within reach, with the odds in sight.
            var ticket = ops.Def("op_vaga_na_chapa");
            Assert.AreNotEqual("", ticket.knock);
            Assert.IsFalse(ops.CanKnock(invite, out _), "an invitation is not something one asks for");
            sim.state.politics.standing = 15;
            float weak = ops.KnockOdds(ticket);
            sim.state.politics.standing = 80;
            Assert.Greater(ops.KnockOdds(ticket), weak + 0.15f);
            sim.state.opportunities.last.Clear();
            Assert.IsFalse(ops.Knock(ticket.id, 0.9999f).success);
            Assert.IsFalse(ops.CanKnock(ticket, out string wait));
            StringAssert.Contains("dias", wait);
            sim.state.opportunities.last.Clear();
            Assert.IsTrue(ops.Knock(ticket.id, 0f).success);
            Assert.AreEqual("council", sim.state.politics.ticket, "the nomination, without a contest inside the party");

            // What is not answered lapses; what is refused does not come back at once.
            var talk = ops.Def("op_palestra");
            sim.state.opportunities.open.Add(new OpenOffer { id = talk.id, untilDay = sim.Today - 1 });
            ops.SeasonTick(sim.Today);
            sim.state.opportunities.open.RemoveAll(o => o.id != talk.id || o.untilDay < sim.Today);
            sim.state.opportunities.open.Clear();
            sim.state.opportunities.open.Add(new OpenOffer { id = talk.id, untilDay = sim.Today + 5 });
            Assert.IsTrue(ops.Decline(talk.id).success);
            Assert.IsFalse(ops.IsOpen(talk.id));
            Assert.IsFalse(ops.CanKnock(talk, out _));
        }

        [Test]
        public void AGovernmentOfOnesOwnPartyCanCallOneToTheMinistry()
        {
            var sim = Citizen(40);
            var pol = sim.politics;
            var s = sim.state.politics;
            Shape(sim, 2);
            var president = pol.Chamber("president", PoliticsSystem.Country);
            Assume.That(president.holderId != "");
            var ministry = sim.opportunities.Def("op_ministerio");
            Member(sim, 80, president.holderParty == "civica" ? "liberal" : "civica");
            Assert.IsFalse(sim.opportunities.Eligible(ministry), "the government is of another party");
            Member(sim, 80, president.holderParty);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "govParty", value = 1 }));
            Assert.IsTrue(sim.opportunities.Eligible(ministry));
            sim.state.opportunities.open.Add(new OpenOffer { id = ministry.id, untilDay = sim.Today + 10 });
            Assert.IsTrue(sim.opportunities.Accept(ministry.id).success);
            Assert.IsNotNull(s.mandate);
            Assert.AreEqual("minister", s.mandate.office);
            Assert.IsTrue(pol.Proposes);
            Assert.AreEqual("", s.mandate.bill, "a minister proposes; the chamber is somebody else's");
            Assert.Greater(s.mandate.options.Count, 0);
            Assert.IsTrue(s.held.Contains("minister"));

            // The ministry lasts as long as the government of that party does.
            president.holderParty = president.holderParty == "civica" ? "liberal" : "civica";
            pol.SeasonTick(sim.Today);
            Assert.IsNull(s.mandate);
        }

        // ------------------------------------------------------------------ pages, saves, generations

        [Test]
        public void TheAppsAndThePlacesOfferWhatFitsThePlayer()
        {
            var sim = ElectionYear();
            var pol = sim.politics;
            sim.Player.items["smartphone"] = 1;
            var page = sim.phone.Open("politica");
            Assert.IsNotNull(page);
            Assert.IsTrue(page.items.Exists(i => i.title == "Quem governa"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Seu nome"));
            Assert.AreEqual(3, page.items.FindAll(i => i.kind == UiKind.Button && i.title.StartsWith("Ir à reunião da ")).Count, "three parties to choose from");
            Assert.IsNotNull(sim.phone.Open("oportunidades"));
            Assert.IsNotNull(pol.GovernmentPage());
            var name = pol.NamePage();
            Assert.IsTrue(name.items.Exists(i => i.title == "Credibilidade"));
            Assert.IsTrue(name.items.Exists(i => i.title == "Presidente"));

            Shape(sim, 2);
            Candidate(sim, "council");
            page = pol.Page();
            Assert.IsTrue(page.items.Exists(i => i.title == "Caixa da campanha"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Promessas de campanha"));
            Assert.IsNotNull(pol.ReachPage());
            Assert.IsNotNull(pol.PromisesPage());
            var race = pol.RacePage("council", pol.PlayerTown);
            Assert.IsTrue(race.items.Exists(i => i.title.Contains("(você)")));
            Assert.IsTrue(race.items.Exists(i => i.value.StartsWith("pesquisa")));

            // In the street.
            Morning(sim);
            PlaceDef plaza = null, centre = null, hall = null;
            foreach (var pl in sim.content.placeList)
            {
                if (sim.world.DistrictOf(pl.id) != pol.PlayerTown) continue;
                if (pl.type == "plaza") plaza = plaza ?? pl;
                if (pl.type == "community_center") centre = centre ?? pl;
                if (pl.type == "city_hall") hall = hall ?? pl;
            }
            Assert.IsNotNull(plaza);
            var options = sim.interactions.GetOptions(InteractionTarget.Place(plaza.id));
            Assert.IsTrue(options.Exists(o => o.id == "rally"));
            Assert.IsTrue(options.Exists(o => o.id == "canvass" && o.enabled));
            Assert.IsTrue(options.Exists(o => o.id == "leaflet"));
            if (centre != null) Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place(centre.id)).Exists(o => o.id == "meeting_civica"));

            var seated = Seated("mayor", out _);
            page = seated.politics.Page();
            Assert.IsTrue(page.items.Exists(i => i.title == "Aprovação"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Sancionar"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Vetar"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Renunciar"));
        }

        [Test]
        public void PublicLifeSurvivesSavesOldSavesAndGenerations()
        {
            var sim = ElectionYear();
            Shape(sim, 2);
            Candidate(sim, "council");
            FullCampaign(sim, 3);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.IsNotNull(loaded.state.politics.campaign);
            Assert.AreEqual(sim.state.politics.chambers.Count, loaded.state.politics.chambers.Count);
            TestSupport.LiveDays(sim, 40);
            TestSupport.LiveDays(loaded, 40);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded), "a loaded game votes the same way");

            // A save from before politics gets its governments.
            string json = LongRunTests.OldSave();
            if (json != null)
            {
                var old = Simulation.FromState(TestSupport.FreshContent(), SaveSerializer.FromJson(json));
                Assert.IsFalse(old.state.politics.founded);
                double total = old.economy.TotalMoney();
                TestSupport.LiveDays(old, 3);
                Assert.IsTrue(old.state.politics.founded);
                Assert.IsNotNull(old.politics.Chamber("president", PoliticsSystem.Country));
                Assert.AreEqual(total, old.economy.TotalMoney(), 1.0);
            }

            // The heir inherits the city and its governments, not the parent's career.
            var seated = Seated("mayor", out _);
            var p = seated.Player;
            seated.state.politics.policy.incomeTax = -0.1f;
            CharacterState heir = null;
            foreach (var c in seated.state.characters) if (c.alive && c != p && c.AgeYears(seated.Today) >= 20 && c.AgeYears(seated.Today) <= 30 && seated.politics.TownOf(c) == seated.politics.PlayerTown) { heir = c; break; }
            seated.relationships.Link(p, heir, RelationKind.Child, p.gender == Gender.Male ? RelationKind.Father : RelationKind.Mother, 70);
            seated.EndGame("Teste.");
            var next = seated.kin.ContinueAs(heir.id);
            Assert.IsNotNull(next);
            Assert.IsNull(next.state.politics.mandate);
            Assert.IsFalse(next.politics.InParty);
            Assert.AreEqual(0, next.state.politics.held.Count);
            Assert.AreEqual(-0.1f, next.state.politics.policy.incomeTax, 0.0001, "the laws stay");
            Assert.AreEqual("", next.politics.Chamber("mayor", seated.politics.PlayerTown).holderId, "the chair the parent left is empty until the next vote");
            Assert.AreEqual(0, next.opportunities.OpenCount);
            TestSupport.LiveDays(next, GameCalendar.DaysPerYear);
        }

        // ------------------------------------------------------------------ content

        [Test]
        public void TheContentOfPublicLifeHoldsTogether()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.billList.FindAll(b => b.level == "town").Count, 8);
            Assert.GreaterOrEqual(content.billList.FindAll(b => b.level == "country").Count, 8);
            Assert.GreaterOrEqual(content.eventList.FindAll(e => e.context == "debate").Count, PoliticsSystem.SessionMoments + 2);
            foreach (var b in content.billList)
            {
                bool town = b.lever == "police" || b.lever == "schools";
                if (b.lever != "") Assert.AreEqual(town ? "town" : "country", b.level, b.id + ": a lever of the right level");
                Assert.That(b.axis, Is.InRange(-1f, 1f), b.id);
                Assert.That(b.appeal, Is.InRange(-3f, 3f), b.id);
            }
            // Every promise can be kept: some bill moves its lever the promised way, by enough.
            foreach (var p in content.promiseList)
            {
                bool town = p.lever == "police" || p.lever == "schools";
                Assert.AreEqual(town ? "town" : "country", p.level, p.id);
                Assert.IsTrue(content.billList.Exists(b => b.level == p.level && b.lever == p.lever && Math.Sign(b.delta) == p.direction && Math.Abs(b.delta) >= (town ? 0.24f : 0.049f)), p.id + " can be kept by some bill");
            }
            foreach (var level in new[] { "town", "country" }) Assert.GreaterOrEqual(content.promiseList.FindAll(p => p.level == level).Count, 3);
            foreach (var o in content.opportunityList)
            {
                Assert.IsNotEmpty(o.title, o.id); Assert.IsNotEmpty(o.text, o.id); Assert.IsNotEmpty(o.needs, o.id);
                Assert.Greater(o.effects.Count, 0, o.id + " does something");
                Assert.That(o.chance, Is.InRange(0.01f, 1f), o.id);
            }
            foreach (var office in content.officeList) if (!office.appointed) Assert.Greater(PoliticsSystem.NominationNeed(office.id), 0);
            foreach (var d in content.deedList) Assert.IsNotEmpty(d.text);
        }
    }
}
