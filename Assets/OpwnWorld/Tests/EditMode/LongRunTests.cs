using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>What only shows with time: a save from an older version, a century of play, what a save accumulates.</summary>
    [TestFixture]
    public class LongRunTests
    {
        /// <summary>A save written by version 0.7 (before credit, youth, family and work life existed), kept beside the test project.</summary>
        internal static string OldSave()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                string file = Path.Combine(dir.FullName, "tools", "SimTests", "Fixtures", "save_v07.json.gz");
                if (File.Exists(file))
                {
                    using (var gz = new GZipStream(File.OpenRead(file), CompressionMode.Decompress))
                    using (var reader = new StreamReader(gz)) return reader.ReadToEnd();
                }
                dir = dir.Parent;
            }
            return null;
        }

        [Test]
        public void ASaveFromVersion07OpensAndGoesOn()
        {
            string json = OldSave();
            Assume.That(json != null, "the 0.7 save fixture is beside the test project");
            var content = TestSupport.FreshContent();
            var sim = Simulation.FromState(content, SaveSerializer.FromJson(json));
            var p = sim.Player;
            Assert.IsNotNull(p);
            Assert.AreEqual(27, sim.PlayerAge);
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.IsNotNull(p.job, "the job it had");
            Assert.IsTrue(content.professions.ContainsKey(p.job.professionId));

            // Everything that came later starts from a sensible blank.
            Assert.IsNotNull(sim.state.credit);
            Assert.IsNotNull(sim.state.youth);
            Assert.IsNotNull(sim.state.kin);
            Assert.IsNotNull(sim.state.work);
            Assert.AreEqual(1, sim.state.kin.generation);
            Assert.AreEqual(0, sim.kin.Pets.Count);
            Assert.That(sim.bank.Score, Is.InRange(BankSystem.MinScore, BankSystem.MaxScore));
            Assert.IsFalse(p.job.intern);
            foreach (var b in sim.state.businesses) Assert.AreEqual(0, b.warSeasons);

            // Nobody and nothing in it points at something that no longer exists.
            foreach (var c in sim.state.characters)
            {
                if (c.job != null) Assert.IsTrue(content.professions.ContainsKey(c.job.professionId), c.job.professionId);
                if (c.alive) Assert.IsNotNull(sim.GetAccount(c.accountId), c.id + ": account");
            }
            foreach (var b in sim.state.businesses) Assert.IsTrue(content.places.ContainsKey(b.placeId), b.placeId);
            foreach (var h in sim.state.households) if (h.memberIds.Count > 0) Assert.IsTrue(content.places.ContainsKey(h.homePlaceId), h.homePlaceId);

            // The new pages open on it.
            foreach (var app in sim.phone.GetApps()) if (app.unlocked) Assert.IsNotNull(sim.phone.Open(app.def.id), app.def.id);
            Assert.IsNotNull(sim.family.Page());
            Assert.IsNotNull(sim.kin.Tree());

            // And the life goes on, with the money of the city intact.
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 3);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            Assert.IsTrue(sim.state.meta.gameOver || sim.PlayerAge == 30);

            // Saved again, it is a save of today.
            var again = Simulation.FromState(content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(SaveSerializer.Version, again.state.version);
            TestSupport.LiveDays(sim, 30);
            TestSupport.LiveDays(again, 30);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(again));
        }

        [Test]
        public void AMarriageFromAnOlderSaveIsTakenAsItStands()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 24);
            var p = sim.Player;
            CharacterState npc = null;
            foreach (var h in sim.state.households)
            {
                if (h.id == p.householdId || h.memberIds.Count == 0) continue;
                npc = sim.npcs.CreateChild(null, null, h, sim.Today, 24);
                break;
            }
            // Married the way version 0.7 did it: a relationship, and nothing else.
            p.partnerId = npc.id; npc.partnerId = p.id;
            p.partnerSince = npc.partnerSince = sim.Today - 100;
            sim.relationships.Link(p, npc, RelationKind.Spouse, RelationKind.Spouse, 80);
            sim.state.kin = new KinState();
            Assert.AreEqual(npc, sim.kin.Spouse);
            sim.kin.DayStart(sim.Today + 1);
            Assert.AreEqual(npc.id, sim.state.kin.spouseId);
            Assert.AreEqual(1, sim.state.kin.marriages);
            Assert.AreEqual(0, sim.kin.SplitDue(npc), 1.0, "what each had until today stays theirs");
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 4000, "Teste");
            Assert.Greater(sim.kin.SplitDue(npc), 1500, "what comes after is shared");
        }

        [Test]
        public void TheLongDeadLeaveTheRecordButNotThePlayersOwn()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 20);
            var p = sim.Player;
            double total = sim.economy.TotalMoney();
            long old = sim.Today - (long)(NpcSystem.KeepDeadYears + 1) * GameCalendar.DaysPerYear;
            // A whole home of strangers that died long ago, a friend who died then too, and somebody who died last year.
            CharacterState stranger = null, friend = null, recent = null;
            HouseholdState home = null;
            var family = new List<CharacterState>();
            foreach (var h in sim.state.households)
            {
                if (h.id == p.householdId || h.accountId == p.accountId || h.memberIds.Count == 0) continue;
                bool strangers = true;
                foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m == null || !m.alive || p.GetRelationship(id) != null) strangers = false; }
                if (!strangers) continue;
                if (home == null) { home = h; foreach (var id in h.memberIds) family.Add(sim.GetCharacter(id)); stranger = family[0]; }
                else if (friend == null) friend = sim.GetCharacter(h.memberIds[0]);
                else if (recent == null) recent = sim.GetCharacter(h.memberIds[0]);
            }
            Assert.IsTrue(stranger != null && friend != null && recent != null, "homes of strangers in the city");
            CharacterState parent = null;
            foreach (var r in p.relationships) if (r.kind == RelationKind.Mother || r.kind == RelationKind.Father) parent = sim.GetCharacter(r.otherId);
            sim.relationships.Link(p, friend, RelationKind.Friend, RelationKind.Friend, 70);
            var longDead = new List<CharacterState>(family) { friend, parent };
            foreach (var c in longDead) { if (c.job != null) sim.career.Quit(c); c.alive = false; c.deathDay = old; }
            if (recent.job != null) sim.career.Quit(recent);
            recent.alive = false; recent.deathDay = sim.Today - GameCalendar.DaysPerYear;
            string account = home.accountId;
            sim.GetAccount(account).balance += 0;
            int people = sim.state.characters.Count;
            CharacterState knew = null;
            foreach (var c in sim.state.characters) if (c.alive && c != p && c.GetRelationship(stranger.id) != null) knew = c;

            int left = sim.npcs.Archive(sim.Today);
            Assert.GreaterOrEqual(left, family.Count);
            Assert.AreEqual(people - left, sim.state.characters.Count);
            Assert.IsNull(sim.GetCharacter(stranger.id), "a stranger who died long ago");
            Assert.IsNull(sim.GetHousehold(home.id), "and the home nobody lives in");
            Assert.IsNull(sim.GetAccount(account), "and its account");
            Assert.IsNotNull(sim.GetCharacter(friend.id), "a friend of the player stays");
            Assert.IsNotNull(sim.GetCharacter(parent.id), "family stays");
            Assert.IsNotNull(sim.GetCharacter(recent.id), "the recently dead stay");
            if (knew != null) Assert.IsNull(knew.GetRelationship(stranger.id), "nobody keeps a tie to somebody off the record");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "what was left goes to the public purse");
            Assert.IsTrue(sim.kin.Tree().Exists(l => l.name == parent.FullName));

            // The city goes on without them.
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 2);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            TestSupport.LiveDays(sim, 30);
            TestSupport.LiveDays(loaded, 30);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded));
        }

        class Sizes
        {
            public int json, characters, alive, accounts, statements, log, memories, relationships, history;
            public override string ToString() => "json " + json / 1024 + " KB, people " + characters + " (" + alive + " alive), accounts " + accounts + ", statement lines " + statements
                + ", log " + log + ", memories " + memories + ", relationships " + relationships + ", relationship history " + history;
        }

        static Sizes Measure(Simulation sim)
        {
            var s = new Sizes { json = SaveSerializer.ToJson(sim).Length, characters = sim.state.characters.Count, accounts = sim.state.accounts.Count, log = sim.state.log.Count };
            foreach (var a in sim.state.accounts) s.statements += a.statement.Count;
            foreach (var c in sim.state.characters)
            {
                if (c.alive) s.alive++;
                if (c.mind != null) s.memories += c.mind.memories.Count;
                s.relationships += c.relationships.Count;
                foreach (var r in c.relationships) s.history += r.history.Count;
            }
            return s;
        }

        /// <summary>
        /// A hundred years in the same city, through as many generations as it takes. Nothing may throw, money may not
        /// appear or vanish, and what a save holds may not grow without end.
        /// </summary>
        [Test]
        public void AHundredYearsThroughTheGenerations()
        {
            int seed=int.TryParse(Environment.GetEnvironmentVariable("ECONOMY_SEED"),out int value)?value:3;
            var sim = TestSupport.NewGame(seed);
            double total = sim.economy.TotalMoney();
            long start = sim.Today, end = start + 100L * GameCalendar.DaysPerYear;
            int generations = 1, heirsMade = 0;
            string report=Environment.GetEnvironmentVariable("ECONOMY_AUDIT");
            if(!string.IsNullOrEmpty(report))
                File.WriteAllText(report,"Ano;Geração;Bairro;Famílias;Caixa familiar médio líquido de atrasos;Aluguel médio;Empresas privadas;Lucro médio;Renda pessoal semanal;IR semanal sobre salário;Saldo pessoal mais poupança menos empréstimos;Tesouro;Índice de preços;Atrasos totais;Empresas sem funcionários;Funcionários por empresa;Semente;Aluguel atrasado;Condomínio atrasado;Famílias em atraso;Mapa;Dia\n");
            // Travelling and succession change the active map. Keep a fixed lookup
            // for every town without switching the live player's navigation grid.
            var sectors=new Dictionary<string,string>();
            if(!string.IsNullOrEmpty(report))
                foreach(var district in sim.world.Districts)
                {
                    var map=new WorldMap(sim.world.world,district.id);
                    foreach(var building in district.buildings)
                        sectors[building.placeId]=district.id+"/"+map.SectorOf(building.placeId);
                    foreach(var area in district.areas)
                        sectors[area.placeId]=district.id+"/"+map.SectorOf(area.placeId);
                }
            bool In(string id,string sector)=>id!=null && sectors.TryGetValue(id,out string value) && value==sector;
            void Snapshot(long year)
            {
                if(string.IsNullOrEmpty(report)) return;
                double index=sim.state.economy.priceIndex;
                double pay=sim.Player.job==null?0:sim.career.WeeklyGross(sim.Player);
                var wallet=sim.AccountOf(sim.Player);
                foreach(var district in sim.world.Districts)
                foreach(var section in district.sectors)
                {
                    string sector=district.id+"/"+section.id;
                    int homes=0,shops=0,empty=0,employees=0;
                    double funds=0,rents=0,profits=0,arrears=0,lateRent=0,lateCondo=0;
                    int lateFamilies=0;
                    foreach(var family in sim.state.households)
                    {
                        if(!In(family.homePlaceId,sector) || family.memberIds.Count==0) continue;
                        homes++;
                        funds+=(sim.GetAccount(family.accountId)?.balance??0)-family.debt;
                        rents+=sim.economy.RentOf(family);arrears+=family.debt;
                        lateRent+=family.rentArrears;lateCondo+=family.condoArrears;
                        if(family.debt>0) lateFamilies++;
                    }
                    foreach(var company in sim.state.businesses)
                        if(company.ownerId!="gov" && In(company.placeId,sector))
                        { shops++; profits+=company.lastProfit;employees+=company.employeeIds.Count;if(company.employeeIds.Count==0)empty++; }
                    string Mean(double amount,int n)=>n>0?(amount/n/index).ToString("F2",System.Globalization.CultureInfo.InvariantCulture):"";
                    File.AppendAllText(report,FormattableString.Invariant($"{year};{generations};{section.name};{homes};{Mean(funds,homes)};{Mean(rents,homes)};{shops};{Mean(profits,shops)};{sim.bank.WeeklyIncome()/index:F2};{sim.economy.IncomeTax(pay)/index:F2};{(wallet.balance+wallet.savings-sim.bank.DebtTotal())/index:F2};{sim.GetAccount(sim.state.economy.treasuryAccountId).balance/index:F2};{index:F4};{arrears/index:F2};{empty};{(double)employees/Math.Max(1,shops):F2};{seed};{lateRent/index:F2};{lateCondo/index:F2};{lateFamilies};{district.id};{sim.Today}\n"));
                }
            }
            Snapshot(0);
            Sizes early = null;
            var marks = new List<string>();

            void Morning(Simulation s)
            {
                var p = s.Player;
                // A life with the usual steps, so that there is somebody to carry on.
                if (p.job == null && s.PlayerAge >= 16 && s.PlayerAge < 60)
                    foreach (var o in s.career.GetOpenings(p))
                        if (o.eligible) { s.career.Apply(o); TestSupport.ResolvePending(s); if (p.job != null) break; }
            }

            while (sim.Today < end)
            {
                long before = sim.Today;
                TestSupport.LiveDays(sim, GameCalendar.DaysPerYear, Morning);
                long year = (sim.Today - start) / GameCalendar.DaysPerYear;
                Snapshot(year);
                if (early == null && year >= 10) { early = Measure(sim); marks.Add("year 10: " + early); }
                if (year == 50 && marks.Count == 1) marks.Add("year 50: " + Measure(sim));
                Assert.AreEqual(total, sim.economy.TotalMoney(), 5.0, "money of the city, year " + year);

                if (sim.state.meta.gameOver)
                {
                    var heirs = sim.kin.Successors();
                    Successor pick = null;
                    foreach (var h in heirs) if (h.possible) { pick = h; break; }
                    if (pick == null)
                    {
                        // The line ended: somebody of the city who is starting out takes the story on (what a new game would do).
                        CharacterState young = null;
                        foreach (var c in sim.state.characters)
                            if (c.alive && c.id != sim.Player.id && c.AgeYears(sim.Today) >= 18 && c.AgeYears(sim.Today) <= 25 && sim.GetHousehold(c.householdId) != null) { young = c; break; }
                        Assert.IsNotNull(young, "the city still has young people after " + year + " years");
                        var dead = sim.Player;
                        sim.relationships.Link(dead, young, RelationKind.Child, dead.gender == Gender.Male ? RelationKind.Father : RelationKind.Mother, 60);
                        heirsMade++;
                        foreach (var h in sim.kin.Successors()) if (h.possible && h.who == young) pick = h;
                        Assert.IsNotNull(pick, "an adult of the city can carry on");
                    }
                    var next = sim.kin.ContinueAs(pick.who.id);
                    Assert.IsNotNull(next, "continuing as " + pick.who.FullName);
                    sim = next;
                    generations++;
                    Assert.AreEqual(total, sim.economy.TotalMoney(), 5.0, "money of the city after generation " + generations);
                }
                else Assert.Greater(sim.Today, before, "time moves");
            }

            var late = Measure(sim);
            marks.Add("year 100: " + late);
            TestContext.WriteLine("generations " + generations + " (" + heirsMade + " taken from the city)");
            foreach (var m in marks) TestContext.WriteLine(m);

            Assert.GreaterOrEqual(generations, 2, "a century is more than one life");
            Assert.AreEqual(generations, sim.state.kin.generation);
            Assert.AreEqual(generations - 1, sim.state.kin.ancestors.Count);
            // The city renews itself instead of emptying or exploding.
            Assert.That(late.alive, Is.InRange(early.alive / 2, early.alive * 2), "people alive");
            // What is kept has a ceiling: logs, statements and memories are trimmed, the dead do not pile up for ever.
            Assert.LessOrEqual(late.log, 2000, "log");
            Assert.Less(late.statements, early.statements * 3 + 5000, "statement lines");
            Assert.Less(late.json, early.json * 1.6, "size of the save");
            Assert.Less(late.characters, early.characters * 1.5, "people on record");
            Assert.Less(late.accounts, early.accounts * 1.5, "accounts");

            // And after a century it still saves, loads and goes on the same way.
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            TestSupport.LiveDays(sim, 14);
            TestSupport.LiveDays(loaded, 14);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded));
        }
    }
}
