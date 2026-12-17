using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The musical career: instruments and voice, songs, shows from the street to the festival, fans, the label, records, the band and the doors that open.</summary>
    [TestFixture]
    public class MusicTests
    {
        // ------------------------------------------------------------------ helpers

        static Simulation City(long seed = 42, int age = 20)
        {
            var sim = TestSupport.NewGame(seed);
            if (age > sim.PlayerAge) TestSupport.LiveUntilAge(sim, age);
            Assert.IsFalse(sim.state.meta.gameOver);
            sim.music.Ensure();
            return sim;
        }

        static void Rested(Simulation sim)
        {
            var p = sim.Player;
            p.needs.energy = 90; p.needs.satiety = 85; p.needs.health = 90; p.needs.hygiene = 80; p.needs.happiness = 70; p.needs.stress = 20;
        }

        static void Funds(Simulation sim, double amount) => sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, amount, "Teste");

        /// <summary>An adult who plays the guitar and sings, at a given level, with the craft that goes with it.</summary>
        static Simulation Artist(long seed = 42, float level = 50)
        {
            var sim = City(seed);
            var p = sim.Player;
            p.items["violao"] = 1; p.items["microfone"] = 1; p.items["smartphone"] = 1;
            var m = sim.state.music;
            m.levels["violao"] = level; m.levels["canto"] = level * 0.8f;
            p.skills["musica"] = level;
            p.attr.creativity = 60; p.attr.charisma = 55; p.attr.discipline = 60; p.attr.reputation = 20;
            Rested(sim);
            Funds(sim, 3000);
            return sim;
        }

        static void Songs(Simulation sim, int n, float quality)
        {
            for (int i = 0; i < n; i++)
                sim.state.music.songs.Add(new SongState { id = "song_t" + (++sim.state.music.seq), title = "Canção de teste " + sim.state.music.seq, style = "pop", instrument = "violao", quality = quality, day = sim.Today });
        }

        static string Town(Simulation sim) => string.IsNullOrEmpty(sim.state.meta.districtId) ? sim.content.world.startDistrict : sim.state.meta.districtId;

        static string PlaceOf(Simulation sim, string type)
        {
            foreach (var p in sim.content.placeList)
                if (p.type == type && sim.world.DistrictOf(p.id) == Town(sim)) return p.id;
            return null;
        }

        /// <summary>Lets time pass until a given hour (today if it is still to come, tomorrow if not), resting on the way.</summary>
        static void At(Simulation sim, int hour, int addDays = 0)
        {
            long day = sim.Today + addDays;
            long target = day * GameCalendar.MinutesPerDay + hour * 60;
            if (target <= sim.Now) target += GameCalendar.MinutesPerDay;
            int guard = 0;
            while (sim.Now < target && guard++ < 20000 && !sim.state.meta.gameOver)
            {
                Rested(sim);
                sim.time.Advance((int)Math.Min(60, target - sim.Now), sim.content.activities["rest"]);
                TestSupport.ResolvePending(sim);
            }
            Rested(sim);
            Assert.AreEqual(target, sim.Now, "reached the hour");
        }

        static void Finish(Simulation sim)
        {
            TestSupport.ResolvePending(sim);
            Assert.IsNull(sim.state.music.show, "the show is over");
        }

        static void Week(Simulation sim, int weeks = 1)
        {
            for (int i = 0; i < weeks; i++)
            {
                long next = (sim.Today / GameCalendar.DaysPerSeason + 1) * GameCalendar.DaysPerSeason;
                TestSupport.LiveDays(sim, (int)(next - sim.Today) + 1);
            }
        }

        static CharacterState Teacher(Simulation sim, float skill = 70)
        {
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == sim.Player || c.AgeYears(sim.Today) < 20 || c.AgeYears(sim.Today) > 60) continue;
                if (sim.world.DistrictOf(c.homePlaceId) != Town(sim)) continue;
                c.skills["musica"] = skill;
                return c;
            }
            Assert.Fail("nobody lives in town");
            return null;
        }

        // ------------------------------------------------------------------ learning

        [Test]
        public void InstrumentsAndVoiceHaveLevelsOfTheirOwnAndLessonsBeatPractice()
        {
            var sim = City();
            var p = sim.Player;
            Rested(sim);
            Funds(sim, 500);
            Assert.IsFalse(sim.music.Practice("violao").success, "no instrument, no practice");
            Assert.IsTrue(sim.music.Practice("canto").success, "the voice needs nothing");
            Assert.Greater(sim.music.Level("canto"), 0);
            Assert.AreEqual(0, sim.music.Level("violao"));

            p.items["violao"] = 1;
            var teacher = Teacher(sim, 70);
            Rested(sim);
            float before = sim.music.Level("violao");
            Assert.IsTrue(sim.music.Practice("violao").success);
            float alone = sim.music.Level("violao") - before;
            Rested(sim);
            before = sim.music.Level("bateria");
            p.items["bateria"] = 1;
            double total = sim.economy.TotalMoney();
            double mine = sim.PlayerMoney, theirs = sim.GetAccount(teacher.accountId).balance;
            var r = sim.music.Lesson("bateria", teacher);
            Assert.IsTrue(r.success, r.message);
            float lesson = sim.music.Level("bateria") - before;
            Assert.Greater(lesson, alone * 2f, "an hour with a teacher is worth much more than an hour alone");
            Assert.Less(sim.PlayerMoney, mine, "the lesson is paid");
            Assert.Greater(sim.GetAccount(teacher.accountId).balance, theirs, "to the musician who gave it");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "a lesson is a transfer");

            // A teacher takes a student only as far as they go themselves.
            teacher.skills["musica"] = 5;
            sim.state.music.levels["bateria"] = 30;
            Rested(sim);
            Assert.IsFalse(sim.music.Lesson("bateria", teacher).success);
            sim.state.music.levels["violao"] = MusicSystem.SoloCap;
            Rested(sim);
            Assert.IsFalse(sim.music.Practice("violao").success, "past the solo cap only a teacher helps");
        }

        [Test]
        public void InstrumentsAreItemsSoldInShopsAndTheLevelsGoToTheSave()
        {
            var sim = TestSupport.NewGame();
            foreach (var inst in sim.content.music.instruments)
                if (!inst.voice) Assert.IsTrue(sim.content.items.ContainsKey(inst.item), inst.id);
            Assert.AreEqual("instrumentos", sim.content.items["violao"].category);
            Assert.AreEqual("instrumentos", sim.content.items["microfone"].category);
            foreach (var type in new[] { "shop", "mall", "electronics_store", "pawn_shop" })
                CollectionAssert.Contains(sim.content.placeTypes[type].sells, "instrumentos", type);
            var artist = Artist();
            var loaded = Simulation.FromState(artist.content, SaveSerializer.FromJson(SaveSerializer.ToJson(artist)));
            Assert.AreEqual(50f, loaded.music.Level("violao"), 0.01);
        }

        // ------------------------------------------------------------------ songs

        [Test]
        public void ComposingMakesASongWhoseQualityDependsOnPreparation()
        {
            var green = City();
            Rested(green);
            green.Player.items["violao"] = 1;
            green.state.music.levels["violao"] = 5;
            float low = green.music.ComposeQuality(green.music.Instrument("violao"), "folk", 0.5f);

            var trained = Artist();
            float high = trained.music.ComposeQuality(trained.music.Instrument("violao"), "folk", 0.5f);
            Assert.Greater(high, low + 25f, "craft, level, creativity and mood make the afternoon worth more");
            // The mood counts too.
            trained.Player.needs.happiness = 10; trained.Player.needs.stress = 90;
            Assert.Less(trained.music.ComposeQuality(trained.music.Instrument("violao"), "folk", 0.5f), high);
            Rested(trained);
            // The instrument fits some styles better than others.
            Assert.Greater(trained.music.ComposeQuality(trained.music.Instrument("violao"), "folk", 0.5f), trained.music.ComposeQuality(trained.music.Instrument("violao"), "eletronica", 0.5f));
            // Inspiration helps.
            trained.state.music.inspiration = 12;
            Assert.Greater(trained.music.ComposeQuality(trained.music.Instrument("violao"), "folk", 0.5f), high);
            trained.state.music.inspiration = 0;

            double total = trained.economy.TotalMoney();
            var r = trained.music.Compose("folk", "violao");
            Assert.IsTrue(r.success, r.message);
            var song = trained.state.music.songs[0];
            Assert.AreEqual("folk", song.style);
            Assert.IsNotNull(PhoneMedia.StyleOf(song.style));
            Assert.IsNotEmpty(song.title);
            Assert.AreEqual(total, trained.economy.TotalMoney(), 0.01);
            Assert.IsFalse(green.music.Compose("folk", "bateria").success, "the instrument is needed");
            green.state.music.levels["violao"] = 2;
            Assert.IsFalse(green.music.Compose("folk", "violao").success, "and level 3");
        }

        [Test]
        public void TitlesAreMadeFromWordListsAndTheNotebookHasALimit()
        {
            var sim = Artist();
            var titles = new HashSet<string>();
            for (int i = 0; i < 60; i++) titles.Add(sim.music.MakeTitle(PhoneMedia.Styles[i % 6].id, 1000 + i * 7919L));
            Assert.Greater(titles.Count, 40, "titles vary");
            for (int i = 0; i < sim.content.music.balance.songLimit; i++)
            {
                Rested(sim);
                var r = sim.music.Compose("pop", "violao");
                Assert.IsTrue(r.success, i + ": " + r.message);
            }
            var unique = new HashSet<string>();
            foreach (var s in sim.state.music.songs) Assert.IsTrue(unique.Add(s.title), "titles are not repeated: " + s.title);
            Rested(sim);
            Assert.IsFalse(sim.music.Compose("pop", "violao").success, "the notebook is full");
            Assert.IsTrue(sim.music.Discard(sim.state.music.songs[0].id).success);
            Assert.IsTrue(sim.music.Compose("pop", "violao").success);
        }

        // ------------------------------------------------------------------ shows

        [Test]
        public void ShowsGoFromTheStreetToTheStageAndMoneyIsOnlyMoved()
        {
            var sim = Artist(42, 55);
            Songs(sim, 8, 60);
            sim.state.music.fans = 60;
            string plaza = PlaceOf(sim, "plaza"), bar = PlaceOf(sim, "bar"), club = PlaceOf(sim, "nightclub") ?? PlaceOf(sim, "venue") ?? PlaceOf(sim, "theater");
            Assert.IsNotNull(plaza); Assert.IsNotNull(bar); Assert.IsNotNull(club);
            double total = sim.economy.TotalMoney();
            string dice = Json.Serialize(sim.state.rng);

            // The street corner: tips.
            At(sim, 10);
            double money = sim.PlayerMoney;
            var r = sim.music.Play("rua", plaza);
            Assert.IsTrue(r.success, r.message);
            Finish(sim);
            Assert.Greater(sim.PlayerMoney, money, "tips");
            Assert.AreEqual(1, sim.state.music.shows);
            Assert.IsTrue(sim.events.HasMark("m_primeiro_show"));
            Assert.Greater(sim.music.Fans, 60, "a show brings fans");
            Assert.IsFalse(sim.music.Play("rua", plaza).message.Contains("nível"), "level was enough");
            Finish(sim);
            Rested(sim);
            Assert.IsFalse(sim.music.Play("rua", plaza).success, "two street sessions a day");

            // Open mic at a bar, in the evening only.
            Assert.IsFalse(sim.music.CanPlay(sim.music.Tier("microfone"), bar, out _), "too early");
            At(sim, 19, 0);
            money = sim.PlayerMoney;
            r = sim.music.Play("microfone", bar);
            Assert.IsTrue(r.success, r.message);
            Finish(sim);
            Assert.Greater(sim.PlayerMoney, money);
            var barBusiness = sim.BusinessAt(bar);
            if (barBusiness != null) Assert.Greater(barBusiness.weekRevenue, 0, "the crowd drinks");

            // A paid show: first the date, then the night.
            sim.state.music.fans = 400; sim.state.music.songs.Clear(); Songs(sim, 8, 62);
            sim.state.music.until.Clear();
            Rested(sim);
            Assert.IsFalse(sim.music.Play("palco", club).success, "no date, no show");
            var ask = sim.music.AskForDate(club, 0f);
            Assert.IsTrue(ask.success, ask.message);
            var gig = sim.state.music.gigs[0];
            Assert.Greater(gig.fee, 0);
            Assert.Greater(gig.day, sim.Today);
            At(sim, gig.hour - 1, (int)(gig.day - sim.Today));
            money = sim.PlayerMoney;
            var fansBefore = sim.music.Fans;
            r = sim.music.Play("palco", club);
            Assert.IsTrue(r.success, r.message);
            Finish(sim);
            Assert.Greater(sim.PlayerMoney, money + gig.fee * 0.4, "the house pays the fee (less tax)");
            Assert.Greater(sim.music.Fans, fansBefore);
            Assert.AreEqual(0, sim.state.music.gigs.Count, "the date was played");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "tips, door and fee are all transfers");
        }

        [Test]
        public void ADebutantAndAKnownArtistEarnVeryDifferentlyAndTheFeeFollowsTheName()
        {
            var sim = Artist(42, 25);
            string club = PlaceOf(sim, "nightclub") ?? PlaceOf(sim, "venue") ?? PlaceOf(sim, "theater");
            var tier = sim.music.Tier("palco");
            Songs(sim, 4, 40);
            sim.state.music.fans = 30;
            double small = sim.music.FeeFor(tier, club);
            sim.state.music.fans = 12000; sim.Player.attr.reputation = 60; sim.state.music.songs.Clear(); Songs(sim, 10, 75);
            double big = sim.music.FeeFor(tier, club);
            TestContext.WriteLine("fee of a debutant: " + small + ", of a known artist: " + big + ", fame " + sim.music.Fame);
            Assert.Greater(big, small * 3, "the name raises the fee");
            var venue = sim.content.places.TryGetValue(PlaceOf(sim, "venue") ?? club, out var v) ? v.id : club;
            Assert.GreaterOrEqual(sim.music.FeeFor(tier, venue), sim.music.FeeFor(tier, PlaceOf(sim, "nightclub") ?? venue) * 0.99);
        }

        [Test]
        public void TheHousesAskForAPublicBeforeTheyBookAndAMissedDateCostsTheName()
        {
            var sim = Artist(42, 30);
            string club = PlaceOf(sim, "nightclub") ?? PlaceOf(sim, "venue") ?? PlaceOf(sim, "theater");
            Assert.IsFalse(sim.music.CanAsk(club, out string why), "an unknown has no date to ask for");
            StringAssert.Contains("público", why);
            Songs(sim, 8, 65);
            sim.state.music.fans = 300;
            sim.Player.attr.reputation = 35;
            Assert.IsTrue(sim.music.CanAsk(club, out why), why);
            Assert.IsFalse(sim.music.AskForDate(club, 0.999f).success, "luck can say no");
            Assert.IsFalse(sim.music.CanAsk(club, out why), "and the house is not asked twice in a week");
            sim.state.music.until.Clear();
            Assert.IsTrue(sim.music.AskForDate(club, 0f).success);
            var gig = sim.state.music.gigs[0];
            float rep = sim.Player.attr.reputation;
            TestSupport.LiveDays(sim, (int)(gig.day - sim.Today) + 2);
            Assert.AreEqual(0, sim.state.music.gigs.Count, "the date lapsed");
            Assert.Less(sim.Player.attr.reputation, rep, "a date missed is not forgotten");
        }

        [Test]
        public void EveryMomentOfAShowDecidesSomething()
        {
            var sim = Artist(42, 55);
            Songs(sim, 8, 60);
            sim.state.music.fans = 200;
            string plaza = PlaceOf(sim, "plaza");
            At(sim, 10);
            Assert.IsTrue(sim.music.Play("rua", plaza).success);
            Assert.IsTrue(sim.events.HasPending, "a decision on stage");
            Assert.AreEqual("show", sim.content.events[sim.state.events.pending.eventId].context);
            Assert.IsNotNull(sim.state.music.show);
            sim = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.IsTrue(sim.events.HasPending);
            Assert.IsNotNull(sim.state.music.show);
            sim.events.Resolve(0);
            Assert.IsNull(sim.state.music.show, "one moment on the street, and the night is settled");
            Assert.AreEqual(1, sim.state.music.shows);
        }

        // ------------------------------------------------------------------ fans and fame

        [Test]
        public void FansBuildAFameLadderWithNames()
        {
            var sim = Artist(42, 40);
            Songs(sim, 5, 50);
            var names = new List<string>();
            foreach (var st in sim.content.music.fame) names.Add(st.name);
            CollectionAssert.AreEqual(new[] { "Desconhecido", "Artista local", "Nome da cidade", "Nome nacional", "Ídolo" }, names);
            sim.state.music.fans = 0; sim.Player.attr.reputation = 5; sim.state.music.songs.Clear();
            Assert.AreEqual("Desconhecido", sim.music.Stage.name);
            float last = sim.music.Fame;
            foreach (float fans in new[] { 50f, 400f, 3000f, 20000f, 80000f })
            {
                sim.state.music.fans = fans;
                Assert.Greater(sim.music.Fame, last, fans + " fans");
                last = sim.music.Fame;
            }
            sim.state.music.fans = 3000; sim.Player.attr.reputation = 45; Songs(sim, 6, 70);
            Assert.GreaterOrEqual(sim.music.StageIndex(sim.music.Fame), 2, "a following, a name and songs make a name of the city");
            // Followers of Pixy count; fans follow the posts.
            float fans0 = sim.music.Fans;
            sim.music.OnPublish(20);
            Assert.Greater(sim.music.Fans, fans0);
            float followers = sim.state.meta.Stat("followers");
            sim.state.music.fans = 10;
            sim.music.State.lastShowDay = sim.Today - 100;
            sim.music.SeasonTick(sim.Today);
            Assert.Less(sim.music.Fans, 10, "who is not heard from is forgotten");
            Assert.AreEqual(followers, sim.state.meta.Stat("followers"), 0.01);
        }

        [Test]
        public void AShowGrowsFansAndFollowersAndStageChangesAreNoticed()
        {
            var sim = Artist(42, 60);
            Songs(sim, 8, 70);
            sim.Player.attr.reputation = 40;
            string plaza = PlaceOf(sim, "plaza");
            float fans = sim.music.Fans, followers = sim.state.meta.Stat("followers");
            At(sim, 11);
            sim.music.Play("rua", plaza);
            Finish(sim);
            Assert.Greater(sim.music.Fans, fans);
            Assert.Greater(sim.state.meta.Stat("followers"), followers, "and the social network follows");
        }

        // ------------------------------------------------------------------ the numbers

        static double NetOfAShow(Simulation sim, string tier, string placeId, int hourOfDay, int daysAhead = 0)
        {
            At(sim, hourOfDay, daysAhead);
            double before = sim.PlayerMoney;
            var r = sim.music.Play(tier, placeId);
            Assert.IsTrue(r.success, tier + ": " + r.message);
            Finish(sim);
            return sim.PlayerMoney - before;
        }

        [Test]
        public void WhatABeginnerAndAKnownArtistEarnAShowAndASeason()
        {
            string plaza, bar, club;
            // A beginner: the street, then the open mic.
            var b = Artist(42, 12);
            TestContext.WriteLine("wage index " + b.state.economy.wageIndex + ", price index " + b.state.economy.priceIndex);
            Songs(b, 2, 30);
            b.state.music.fans = 0; b.Player.attr.reputation = 10;
            plaza = PlaceOf(b, "plaza"); bar = PlaceOf(b, "bar");
            double street = NetOfAShow(b, "rua", plaza, 10);
            double mic = NetOfAShow(b, "microfone", bar, 19);
            TestContext.WriteLine("beginner (level 12, no fans): street " + Math.Round(street, 2) + ", open mic " + Math.Round(mic, 2) + ", fans after " + Math.Round(b.music.Fans, 1));

            // Somebody with a following and a repertoire: the first paid nights.
            var l = Artist(42, 45);
            Songs(l, 6, 50);
            l.state.music.fans = 120; l.Player.attr.reputation = 25;
            club = PlaceOf(l, "nightclub") ?? PlaceOf(l, "venue");
            Assert.IsTrue(l.music.AskForDate(club, 0f).success, "fame " + l.music.Fame);
            var gig = l.state.music.gigs[0];
            double local = NetOfAShow(l, "palco", club, gig.hour - 1, (int)(gig.day - l.Today));
            TestContext.WriteLine("local artist (fame " + Math.Round(l.music.Fame) + ", fee " + gig.fee + "): paid show nets " + Math.Round(local, 2));

            // A known name at the biggest house.
            var k = Artist(42, 80);
            Songs(k, 12, 78);
            k.state.music.fans = 15000; k.Player.attr.reputation = 65;
            club = PlaceOf(k, "venue") ?? PlaceOf(k, "theater") ?? PlaceOf(k, "nightclub");
            Assert.IsTrue(k.music.AskForDate(club, 0f).success, "fame " + k.music.Fame);
            gig = k.state.music.gigs[0];
            double star = NetOfAShow(k, "palco", club, gig.hour - 1, (int)(gig.day - k.Today));
            TestContext.WriteLine("known artist (fame " + Math.Round(k.music.Fame) + ", fee " + gig.fee + "): a show nets " + Math.Round(star, 2));
            Assert.Greater(star, local * 3);
            Assert.Greater(local, mic);

            // A season of sales: independent against label, single against album.
            foreach (bool label in new[] { false, true })
                foreach (string kind in new[] { "single", "album" })
                {
                    var s = Artist(42, 80);
                    MakeKnown(s);
                    s.state.music.fans = label ? 8000 : 8000; s.Player.attr.reputation = 60;
                    if (label) { s.music.ApplyEffect(new EffectDef { type = "music", key = "offer:scout", value = 1 }, 1, null); Assert.IsTrue(s.music.AcceptOffer().success); }
                    var ids = new List<string>();
                    int n = kind == "single" ? 1 : 6;
                    for (int i = 0; i < n; i++) ids.Add(s.state.music.songs[i].id);
                    Assert.IsTrue(s.music.Release(kind, ids).success);
                    double before = s.PlayerMoney;
                    s.state.clock += 7 * GameCalendar.MinutesPerDay;
                    s.music.SeasonTick(s.Today);
                    var rel = s.state.music.releases[0];
                    TestContext.WriteLine((label ? "label" : "independent") + " " + kind + " (8000 fans): " + rel.units + " sold, gross " + Math.Round(rel.revenue) + ", the artist got " + Math.Round(s.PlayerMoney - before) + (label ? " (advance still to recover: " + Math.Round(s.state.music.contract.unrecouped) + ")" : ""));
                }
        }

        // ------------------------------------------------------------------ the label

        static void MakeKnown(Simulation sim)
        {
            Songs(sim, 10, 68);
            var m = sim.state.music;
            m.fans = 1500;
            m.levels["violao"] = 70; m.levels["canto"] = 60;
            sim.Player.attr.reputation = 50;
            sim.Player.skills["musica"] = 70;
            m.shows = 12;
        }

        [Test]
        public void AnUnknownCannotGetAContractAndSomeoneWhoPreparedCan()
        {
            var unknown = Artist(42, 10);
            Assert.IsFalse(unknown.music.Prepared(unknown.content.music.labels[0], out _));
            Assert.IsNull(unknown.music.BestLabel());
            var op = unknown.content.opportunities["op_olheiro_gravadora"];
            Assert.IsFalse(unknown.opportunities.Eligible(op), "the scout does not come for an unknown");
            Assert.IsFalse(unknown.opportunities.CanKnock(unknown.content.opportunities["op_enviar_demo"], out string why), "no demo without songs: " + why);
            // Even if the door were opened, the answer is only a word on what is missing.
            unknown.music.ApplyEffect(new EffectDef { type = "music", key = "offer:demo", value = 1 }, 1, null);
            Assert.IsNull(unknown.state.music.offer);
            Assert.IsFalse(unknown.music.AcceptOffer().success);
            Assert.IsNull(unknown.state.music.contract);

            var star = Artist(42, 30);
            MakeKnown(star);
            Assert.IsTrue(star.opportunities.Eligible(op), "the scout comes for who has a public and songs");
            Assert.IsTrue(star.opportunities.Readiness(op) > unknown.opportunities.Readiness(op));
            Assert.IsTrue(star.opportunities.CanKnock(star.content.opportunities["op_enviar_demo"], out why), why);
            var l = star.music.BestLabel();
            Assert.IsNotNull(l);
            Assert.AreEqual("harbor_moon", l.id, "the best door that is open");
            double total = star.economy.TotalMoney();
            var r = star.opportunities.Knock("op_enviar_demo", 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.IsNotNull(star.state.music.offer);
            double money = star.PlayerMoney;
            r = star.music.AcceptOffer();
            Assert.IsTrue(r.success, r.message);
            Assert.IsNotNull(star.state.music.contract);
            Assert.Greater(star.PlayerMoney, money + 1000, "the advance");
            Assert.AreEqual(total, star.economy.TotalMoney(), 0.5, "the advance comes from the world, taxed, never from nothing");
            Assert.Greater(star.state.music.contract.unrecouped, 0);
            Assert.IsFalse(star.music.CanSign(out _));
        }

        [Test]
        public void ARecordSellsEachSeasonWithTaxAndTheAdvanceIsRecouped()
        {
            var sim = Artist(42, 30);
            MakeKnown(sim);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:scout", value = 1 }, 1, null);
            Assert.IsTrue(sim.music.AcceptOffer().success);
            var contract = sim.state.music.contract;
            double unrecouped = contract.unrecouped;
            double total = sim.economy.TotalMoney();
            double treasury = sim.economy.Treasury.balance;
            string dice = Json.Serialize(sim.state.rng);
            int ids = sim.state.nextId;

            var best = sim.state.music.songs.FindAll(s => true);
            var r = sim.music.Release("single", new List<string> { best[0].id });
            Assert.IsTrue(r.success, r.message);
            Assert.IsTrue(sim.events.HasMark("m_disco_lancado"));
            Assert.IsFalse(sim.music.Release("single", new List<string> { best[0].id }).success, "a song goes out once");
            var ids2 = new List<string>();
            for (int i = 1; i <= 6; i++) ids2.Add(best[i].id);
            Assert.IsTrue(sim.music.Release("album", ids2).success);
            Assert.IsFalse(sim.music.Release("album", new List<string> { best[7].id, best[8].id }).success, "an album needs enough songs");
            Assert.AreEqual(2, sim.state.music.releases.Count);

            double money = sim.PlayerMoney;
            for (int i = 0; i < 3; i++) { sim.music.SeasonTick(sim.Today + 7 * (i + 1)); sim.state.clock += 7 * GameCalendar.MinutesPerDay; }
            var single = sim.state.music.releases[0];
            Assert.Greater(single.units, 0, "it sold");
            Assert.Greater(single.revenue, 0);
            Assert.Less(contract.unrecouped, unrecouped, "the sales pay the label back first");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "sales are transfers");
            Assert.AreEqual(dice, Json.Serialize(sim.state.rng), "the clock leaves the dice alone");
            Assert.AreEqual(ids, sim.state.nextId);

            // Independent: no label, a bigger share of less reach.
            var indie = Artist(7, 30);
            MakeKnown(indie);
            double cost = indie.music.ReleaseCost("single");
            double before = indie.PlayerMoney;
            var songs = indie.state.music.songs;
            Assert.IsTrue(indie.music.Release("single", new List<string> { songs[0].id }).success);
            Assert.AreEqual(before - cost, indie.PlayerMoney, 0.01, "the studio is paid by the artist");
            Assert.AreEqual("", indie.state.music.releases[0].label);
            Assert.AreEqual(0.9f, indie.state.music.releases[0].share, 0.001f);
            double indieTotal = indie.economy.TotalMoney(), taxes = indie.economy.Treasury.balance;
            indie.state.clock += 7 * GameCalendar.MinutesPerDay;
            double cash = indie.PlayerMoney;
            indie.music.SeasonTick(indie.Today);
            Assert.Greater(indie.PlayerMoney, cash, "the artist is paid");
            Assert.Greater(indie.state.music.releases[0].units, 0);
            Assert.AreEqual(indieTotal, indie.economy.TotalMoney(), 0.5);
            Assert.GreaterOrEqual(indie.economy.Treasury.balance, taxes, "income tax is withheld");
        }

        [Test]
        public void ChartsHaveInventedActsAndTheArtistCanReachThem()
        {
            var sim = Artist(42, 30);
            MakeKnown(sim);
            sim.state.music.fans = 40000;
            sim.Player.attr.reputation = 70;
            var chart = sim.music.BuildChart(20);
            Assert.AreEqual(sim.content.music.balance.chartSize, chart.Count);
            var acts = new HashSet<string>();
            foreach (var e in chart) { Assert.IsNotEmpty(e.act); Assert.IsNotEmpty(e.title); acts.Add(e.act); }
            Assert.Greater(acts.Count, 5);
            CollectionAssert.AreEqual(chart.ConvertAll(e => e.title), sim.music.BuildChart(20).ConvertAll(e => e.title), "the same week has the same chart");
            Assert.AreNotEqual(chart[0].title, sim.music.BuildChart(40)[0].title);
            Assert.IsTrue(sim.music.Release("single", new List<string> { sim.state.music.songs[0].id }).success);
            sim.music.SeasonTick(sim.Today);
            var release = sim.state.music.releases[0];
            Assert.Greater(release.peak, 0, "it charted");
            Assert.LessOrEqual(release.peak, 10);
            sim.state.clock += 8 * GameCalendar.MinutesPerDay;
            var page = sim.music.ChartPage();
            Assert.GreaterOrEqual(page.items.FindAll(i => i.kind == UiKind.Row).Count, 5);
        }

        [Test]
        public void ASuccessGivesAMarkAndTheFirstRecordToo()
        {
            var sim = Artist(42, 30);
            MakeKnown(sim);
            sim.state.music.fans = 60000; sim.Player.attr.reputation = 80;
            Assert.IsTrue(sim.music.Release("single", new List<string> { sim.state.music.songs[0].id }).success);
            for (int i = 0; i < 3; i++) { sim.music.SeasonTick(sim.Today); sim.state.clock += 7 * GameCalendar.MinutesPerDay; }
            Assert.IsTrue(sim.events.HasMark("m_disco_lancado"));
            Assert.Greater(sim.state.music.hits, 0, "a record of a big name tops the chart");
            Assert.IsTrue(sim.events.HasMark("m_primeiro_sucesso"));
            Assert.IsTrue(sim.events.HasMark("m_idolo"), "tens of thousands of fans make an idol");
            foreach (string mark in MusicSystem.CodeMarks)
            {
                Assert.IsTrue(sim.content.marks.ContainsKey(mark), mark);
                Assert.IsTrue(sim.content.deedList.Exists(d => d.mark == mark), mark + " counts for a name in politics");
            }
        }

        [Test]
        public void AContractCanBeBrokenByGivingTheAdvanceBack()
        {
            var sim = Artist(42, 30);
            MakeKnown(sim);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:scout", value = 1 }, 1, null);
            Assert.IsTrue(sim.music.AcceptOffer().success);
            double owed = sim.state.music.contract.unrecouped;
            sim.economy.Transfer(sim.Player.accountId, sim.state.economy.worldAccountId, sim.PlayerMoney, "Gasto");
            Assert.IsFalse(sim.music.Terminate().success, "with no money the advance cannot be given back");
            Funds(sim, owed + 10);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.music.Terminate().success);
            Assert.IsNull(sim.state.music.contract);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            // A term that runs out ends it too.
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:scout", value = 1 }, 1, null);
            Assert.IsTrue(sim.music.AcceptOffer().success);
            sim.state.music.contract.seasonsLeft = 1;
            sim.music.SeasonTick(sim.Today);
            Assert.IsNull(sim.state.music.contract);
        }

        // ------------------------------------------------------------------ selling a song

        [Test]
        public void ASongCanBeSoldToAnotherArtistForCashAndRights()
        {
            var sim = Artist(42, 40);
            Songs(sim, 5, 62);
            var song = sim.state.music.songs[0];
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney;
            double price = sim.music.SongPrice(song);
            var r = sim.music.SellSong(song.id);
            Assert.IsTrue(r.success, r.message);
            Assert.IsTrue(song.sold);
            Assert.IsNotEmpty(song.buyer);
            Assert.Greater(sim.PlayerMoney, money + price * 0.5, "paid at once (less tax)");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsFalse(sim.music.SellSong(song.id).success);
            Assert.IsFalse(sim.music.Release("single", new List<string> { song.id }).success, "it is not the player's to record any more");
            Assert.AreEqual(4, sim.music.SongCount);
            money = sim.PlayerMoney;
            sim.music.SeasonTick(sim.Today);
            Assert.Greater(sim.PlayerMoney, money, "the rights pay each week");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            for (int i = 0; i < sim.content.music.balance.rightsSeasons + 1; i++) sim.music.SeasonTick(sim.Today);
            Assert.IsFalse(sim.state.music.songs.Contains(song), "after the last payment the entry leaves the notebook");
            Songs(sim, 1, 10);
            Assert.IsFalse(sim.music.SellSong(sim.state.music.songs[sim.state.music.songs.Count - 1].id).success, "a raw song is not bought");
        }

        // ------------------------------------------------------------------ the band

        [Test]
        public void ABandSplitsThePayAndPeopleLeaveIt()
        {
            var sim = Artist(42, 55);
            Songs(sim, 8, 60);
            sim.state.music.fans = 300;
            var mate = Teacher(sim, 55);
            sim.relationships.Ensure(mate);
            sim.Player.GetRelationship(mate.id).affinity = 60;
            Assert.IsTrue(sim.music.BandCandidates().Contains(mate));
            var r = sim.music.Invite(mate, 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.IsNotNull(sim.state.music.band);
            Assert.IsNotEmpty(sim.state.music.band.name);
            Assert.IsFalse(sim.music.Invite(mate, 0f).success, "already in");
            Rested(sim);
            Assert.IsTrue(sim.music.Rehearse().success);
            Assert.IsFalse(sim.music.Rehearse().success, "one rehearsal a day");
            Assert.Greater(sim.music.Chemistry(), 40);

            string club = PlaceOf(sim, "nightclub") ?? PlaceOf(sim, "venue") ?? PlaceOf(sim, "theater");
            sim.state.music.fans = 900; sim.Player.attr.reputation = 40;
            Assert.IsTrue(sim.music.AskForDate(club, 0f).success);
            var gig = sim.state.music.gigs[0];
            At(sim, gig.hour - 1, (int)(gig.day - sim.Today));
            double total = sim.economy.TotalMoney();
            double mine = sim.PlayerMoney, theirs = sim.GetAccount(mate.accountId).balance;
            Assert.IsTrue(sim.music.Play("palco", club).success);
            Finish(sim);
            Assert.Greater(sim.GetAccount(mate.accountId).balance, theirs, "the band is paid too");
            Assert.Greater(sim.PlayerMoney, mine);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.AreEqual(1, sim.state.music.band.shows);

            // A band that does not get along falls apart.
            sim.Player.GetRelationship(mate.id).affinity = 0;
            sim.state.music.band.rehearsals = 0;
            for (int i = 0; i < 60 && sim.state.music.band != null; i++) sim.music.SeasonTick(sim.Today + 7 * (i + 1));
            Assert.IsNull(sim.state.music.band, "everybody left sooner or later");
        }

        // ------------------------------------------------------------------ doors that open

        [Test]
        public void MusicalDoorsOpenForThePreparedAndTheirEffectsWork()
        {
            var sim = Artist(42, 55);
            MakeKnown(sim);
            sim.state.music.songs.Clear(); Songs(sim, 8, 62);
            foreach (var id in new[] { "op_olheiro_gravadora", "op_enviar_demo", "op_abrir_show", "op_festival", "op_dar_aulas", "op_banda_chama" })
            {
                var def = sim.content.opportunities[id];
                Assert.AreEqual("musica", def.domain, id);
                Assert.IsTrue(sim.opportunities.Eligible(def), id);
                Assert.Greater(sim.opportunities.KnockOdds(def), 0.1f, id);
            }
            sim.state.music.fans = 700; sim.Player.attr.reputation = 50;
            Assert.IsTrue(sim.opportunities.Eligible(sim.content.opportunities["op_festival"]), "fame " + sim.music.Fame);

            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:opening", value = 1 }, 1, null);
            Assert.AreEqual(1, sim.state.music.gigs.Count);
            Assert.AreEqual("abertura", sim.state.music.gigs[0].tier);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:festival", value = 1 }, 1, null);
            Assert.AreEqual(2, sim.state.music.gigs.Count);
            Assert.AreEqual("festival", sim.state.music.gigs[1].tier);
            Assert.AreEqual(5, GameCalendar.Weekday(sim.state.music.gigs[1].day), "on a Saturday");
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:teaching", value = 1 }, 1, null);
            Assert.IsTrue(sim.state.music.teaching);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:band", value = 1 }, 1, null);
            Assert.IsTrue(sim.state.music.band == null || sim.state.music.band.members.Count > 0);

            // Teaching pays, from the town, and is taxed like work.
            At(sim, 10);
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney;
            var r = sim.music.Teach();
            Assert.IsTrue(r.success, r.message);
            Assert.Greater(sim.PlayerMoney, money);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // Playing a festival: a big crowd.
            var fest = sim.state.music.gigs.Find(g => g.tier == "festival");
            At(sim, fest.hour - 1, (int)(fest.day - sim.Today));
            Assert.IsTrue(sim.music.Play("festival", fest.placeId).success);
            Finish(sim);
            Assert.GreaterOrEqual(sim.state.music.bestCrowd, 100);
        }

        [Test]
        public void ADoorOpensOnItsOwnForAMusicianOverTheSeasons()
        {
            var sim = Artist(42, 55);
            MakeKnown(sim);
            sim.state.music.fans = 3000;
            bool opened = false;
            for (int i = 0; i < 40 && !opened; i++)
            {
                Week(sim);
                foreach (var o in sim.state.opportunities.open) if (sim.content.opportunities[o.id].domain == "musica") opened = true;
            }
            Assert.IsTrue(opened, "within forty weeks something knocks");
            string id = null;
            foreach (var o in sim.state.opportunities.open) if (sim.content.opportunities[o.id].domain == "musica") id = o.id;
            Assert.IsTrue(sim.opportunities.Accept(id).success);
        }

        // ------------------------------------------------------------------ life events and content

        [Test]
        public void TheContentHasMomentsLifeEventsAndNewVocabulary()
        {
            var content = TestSupport.Content();
            int moments = 0, life = 0;
            foreach (var ev in content.eventList)
            {
                if (ev.context == "show") { moments++; Assert.GreaterOrEqual(ev.choices.Count, 2, ev.id); }
                if (ev.id.StartsWith("mu_") && ev.context == "life") { life++; Assert.IsTrue(ev.conditions.Exists(c => c.type == "musician"), ev.id + " is for musicians"); }
            }
            Assert.GreaterOrEqual(moments, 10);
            Assert.GreaterOrEqual(life, 10);
            foreach (var kind in new[] { "rua", "microfone", "palco" })
            {
                int own = 0;
                foreach (var ev in content.eventList) if (ev.context == "show" && ev.conditions.Exists(c => c.type == "show" && new List<string>(c.key.Split('|')).Contains(kind))) own++;
                Assert.GreaterOrEqual(own, 3, kind + ": moments of its own");
            }
            foreach (string t in new[] { "musician", "fansAbove", "fameAbove", "signed", "songsAbove", "songQualityAbove", "inBand", "released", "instrumentAbove", "show" })
                CollectionAssert.Contains(Conditions.Known, t);
            CollectionAssert.Contains(Effects.Known, "music");
            Assert.GreaterOrEqual(content.music.labels.Count, 1);
            Assert.GreaterOrEqual(content.music.instruments.Count, 4);
            foreach (var l in content.music.labels) Assert.AreEqual(3, l.tag.Length, l.name);
            foreach (var kv in content.music.instruments) Assert.IsNotEmpty(kv.name);
            var broken = TestSupport.FreshContent();
            broken.music.tiers.RemoveAll(t => t.id == "festival");
            Assert.Throws<FormatException>(() => broken.music.Validate(broken), "a missing kind of show is caught at load time");
        }

        [Test]
        public void ConditionsAndEffectsOfMusicWork()
        {
            var sim = Artist(42, 40);
            Songs(sim, 4, 55);
            sim.state.music.fans = 50;
            bool Is(string type, string key, float value) => Conditions.Check(sim, new ConditionDef { type = type, key = key, value = value });
            Assert.IsTrue(Is("musician", "", 1));
            Assert.IsFalse(Is("musician", "", 0));
            Assert.IsTrue(Is("fansAbove", "", 40));
            Assert.IsFalse(Is("fansAbove", "", 500));
            Assert.IsTrue(Is("songsAbove", "", 4));
            Assert.IsFalse(Is("songsAbove", "", 5));
            Assert.IsTrue(Is("instrumentAbove", "violao", 30));
            Assert.IsFalse(Is("instrumentAbove", "bateria", 1));
            Assert.IsTrue(Is("signed", "", 0));
            Assert.IsFalse(Is("inBand", "", 1));
            Assert.IsFalse(Is("released", "", 1));
            Assert.IsFalse(Is("show", "rua", 1));
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "music", key = "level:violao", value = 3 }, new EffectDef { type = "music", key = "muse", value = 9 }, new EffectDef { type = "music", key = "fans", value = 7 } }, null);
            Assert.AreEqual(43, sim.music.Level("violao"), 0.01);
            Assert.AreEqual(9, sim.state.music.inspiration, 0.01);
            Assert.AreEqual(57, sim.music.Fans, 0.01);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "music", key = "level:bateria", value = 3 } }, null);
            Assert.AreEqual(0, sim.music.Level("bateria"), "no instrument, no level");
        }

        // ------------------------------------------------------------------ pages and options

        [Test]
        public void TheAppAndTheOptionsOfPlacesShowTheCareer()
        {
            var sim = Artist(42, 55);
            Songs(sim, 8, 60);
            sim.state.music.fans = 400; sim.Player.attr.reputation = 35;
            sim.Player.items["smartphone"] = 1;
            var phone = sim.phone.GetApps().Find(a => a.def.id == "carreira_musical");
            Assert.IsNotNull(phone, "the app is on the phone");
            Assert.IsTrue(phone.unlocked);
            var page = sim.phone.Open("carreira_musical");
            Assert.IsNotNull(page);
            Assert.IsTrue(page.items.Exists(i => i.title == "Fama"));
            foreach (var title in new[] { "Instrumentos e voz", "Agenda de shows", "Banda", "Gravadora e discos", "Parada de sucessos" })
                Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title == title), title);
            Assert.IsNotNull(sim.music.InstrumentsPage());
            Assert.IsNotNull(sim.music.SongsPage());
            Assert.IsNotNull(sim.music.GigsPage());
            Assert.IsNotNull(sim.music.BandPage());
            Assert.IsNotNull(sim.music.LabelPage());
            Assert.IsNotNull(sim.music.ChartPage());
            foreach (var b in sim.music.SongsPage().items) if (b.kind == UiKind.Button && b.onTap != null && b.title.StartsWith("Canção")) Assert.IsNotNull(b.onTap());
            // Tapping every harmless button of the app moves no money out of thin air.
            double total = sim.economy.TotalMoney();
            foreach (var p in new[] { sim.music.SongsPage(), sim.music.InstrumentsPage(), sim.music.GigsPage(), sim.music.BandPage(), sim.music.LabelPage() })
                foreach (var item in p.items)
                {
                    if (item.kind != UiKind.Button || item.onTap == null || !item.enabled) continue;
                    Rested(sim);
                    item.onTap();
                    TestSupport.ResolvePending(sim);
                }
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            string plaza = PlaceOf(sim, "plaza"), bar = PlaceOf(sim, "bar"), club = PlaceOf(sim, "nightclub") ?? PlaceOf(sim, "venue") ?? PlaceOf(sim, "theater");
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place(plaza)).Exists(o => o.id == "music_rua"), "play in the square");
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place(bar)).Exists(o => o.id == "music_microfone"), "open mic");
            var atClub = sim.interactions.GetOptions(InteractionTarget.Place(club));
            Assert.IsTrue(atClub.Exists(o => o.id == "music_ask"), "ask for a date at the house");
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place(sim.Player.homePlaceId)).Exists(o => o.id == "music_compose"), "compose at home");
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place(sim.Player.homePlaceId)).Exists(o => o.id == "music_practice"));

            sim.state.music.fans = 300; sim.state.music.until.Clear();
            Assert.IsTrue(sim.music.AskForDate(club, 0f).success);
            var gig = sim.state.music.gigs[0];
            At(sim, gig.hour - 1, (int)(gig.day - sim.Today));
            var option = sim.interactions.GetOptions(InteractionTarget.Place(gig.placeId)).Find(o => o.id == "music_gig");
            Assert.IsNotNull(option, "the booked night");
            Assert.IsTrue(option.enabled, option.detail);

            var teacher = Teacher(sim, 70);
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Npc(teacher.id)).Exists(o => o.id == "music_lessons"), "lessons from a musician");
        }

        // ------------------------------------------------------------------ the clock

        [Test]
        public void TheClockHooksNeverTouchTheDiceOrTheIds()
        {
            var sim = Artist(42, 55);
            MakeKnown(sim);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:scout", value = 1 }, 1, null);
            sim.music.AcceptOffer();
            sim.music.Release("single", new List<string> { sim.state.music.songs[0].id });
            sim.music.SellSong(sim.state.music.songs[1].id);
            var mate = Teacher(sim, 55);
            sim.relationships.Ensure(mate);
            sim.music.Invite(mate, 0f);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:opening", value = 1 }, 1, null);
            string dice = Json.Serialize(sim.state.rng);
            int ids = sim.state.nextId;
            double total = sim.economy.TotalMoney();
            for (int i = 0; i < 20; i++)
            {
                long day = sim.Today + i;
                sim.music.DayStart(day);
                sim.music.DayEnd(day);
                if (i % 7 == 0) sim.music.SeasonTick(day);
            }
            Assert.AreEqual(dice, Json.Serialize(sim.state.rng));
            Assert.AreEqual(ids, sim.state.nextId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
        }

        [Test]
        public void AMusicalLifeGoesOnThroughSavesAndYears()
        {
            var sim = Artist(42, 55);
            MakeKnown(sim);
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:scout", value = 1 }, 1, null);
            sim.music.AcceptOffer();
            sim.music.Release("single", new List<string> { sim.state.music.songs[0].id });
            sim.music.ApplyEffect(new EffectDef { type = "music", key = "offer:opening", value = 1 }, 1, null);
            var mate = Teacher(sim, 55);
            sim.relationships.Ensure(mate);
            sim.music.Invite(mate, 0f);
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, 10);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(sim.state.music.songs.Count, loaded.state.music.songs.Count);
            Assert.AreEqual(sim.state.music.contract.label, loaded.state.music.contract.label);
            TestSupport.LiveDays(sim, 40);
            TestSupport.LiveDays(loaded, 40);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded), "a loaded game lives the same weeks");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            Assert.Greater(sim.state.music.releases[0].units, 0, "and the record went on selling");
        }

        [Test]
        public void AnOlderSaveWithoutMusicLoadsAndAnHeirStartsClean()
        {
            string json = LongRunTests.OldSave();
            Assume.That(json != null);
            var old = Simulation.FromState(TestSupport.FreshContent(), SaveSerializer.FromJson(json));
            Assert.IsNotNull(old.state.music);
            Assert.AreEqual(0, old.state.music.songs.Count);
            double total = old.economy.TotalMoney();
            TestSupport.LiveDays(old, 14);
            Assert.AreEqual(total, old.economy.TotalMoney(), 1.0);

            var sim = Artist(42, 55);
            Songs(sim, 3, 50);
            var st = sim.state;
            MusicSystem.OnNewPlayer(st);
            Assert.AreEqual(0, st.music.songs.Count, "the career of the parent is the parent's");
        }

        [Test]
        public void TheMusicOfLifeDoesNotBreakTheExistingOnes()
        {
            var sim = Artist(42, 40);
            sim.Player.items["smartphone"] = 1;
            // The music player of the phone and the career app live side by side.
            Assert.IsNotNull(sim.phone.Open("musica"));
            Assert.IsNotNull(sim.phone.Open("carreira_musical"));
            float followers = sim.state.meta.Stat("followers");
            Rested(sim);
            Songs(sim, 2, 40);
            var r = sim.phone.pixy.Publish("joke");
            Assert.IsNotNull(r);
            Assert.GreaterOrEqual(sim.state.meta.Stat("followers"), 0);
        }
    }
}
