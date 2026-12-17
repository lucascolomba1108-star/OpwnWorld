using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The phone apps: conversations and groups, Pixy, delivery, rides, online shopping, notices, music, photos and the calendar.</summary>
    [TestFixture]
    public class PhoneAppsTests
    {
        // ------------------------------------------------------------------ helpers
        [Test]
        public void AllAppUnlocksAndRootActionsSurviveReload()
        {
            var sim=TestSupport.NewGame(31);
            var opened=new HashSet<string>();
            foreach(int age in new[]{6,8,10,12,13,14,16,17,18,72})
            {
                sim.Player.birthDay=sim.Today-age*GameCalendar.DaysPerYear;
                foreach(int owned in new[]{0,1})
                {
                    sim.Player.items["smartphone"]=owned;
                    if(age==18 && owned==1)
                        sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
                    var apps=sim.phone.GetApps();
                    Assert.AreEqual(26,apps.Count);
                    foreach(var app in apps)
                    {
                        var def=app.def;
                        bool expected=age>=def.minAge && (def.requiresItem=="" || owned==1);
                        Assert.AreEqual(expected,app.unlocked,def.id+" at "+age);
                        if(!app.unlocked)
                        {
                            Assert.IsNotEmpty(app.lockReason,def.id);
                            continue;
                        }
                        var page=sim.phone.Open(def.id);
                        Assert.NotNull(page,def.id);
                        Assert.IsNotEmpty(page.title,def.id);
                        Assert.NotNull(page.rebuild,def.id);
                        Assert.NotNull(page.rebuild(),def.id);
                        foreach(var item in page.items)
                            if(item.enabled && item.kind==UiKind.Button)
                                Assert.NotNull(item.onTap,def.id+" / "+item.title);
                        opened.Add(def.id);
                    }
                }
            }
            Assert.AreEqual(26,opened.Count);
        }

        static Simulation Adult(long seed = 31)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 19);
            Fund(sim, 500);
            return sim;
        }

        static Simulation Teen(long seed = 31, int age = 15)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, age);
            return sim;
        }

        [Test]
        public void DatesUseExistingContactsAndRecheckEligibility()
        {
            var sim=Teen();
            Assert.IsFalse(sim.phone.GetApps().Find(a=>a.def.id=="relacionamentos").unlocked);
            Assert.IsEmpty(Titles(sim.phone.Open("relacionamentos")));
            sim=Adult();
            sim.Player.partnerId="";
            var person=sim.state.characters.Find(c=>c.alive && c!=sim.Player &&
                c.householdId!=sim.Player.householdId && c.AgeYears(sim.Today)>=18 && c.AgeYears(sim.Today)<=28);
            Assert.IsNotNull(person);
            person.partnerId="";
            sim.relationships.Link(sim.Player,person,RelationKind.Friend,RelationKind.Friend,95);
            int count=sim.Player.relationships.Count;
            var app=sim.phone.Open("relacionamentos");
            Assert.AreEqual(count,sim.Player.relationships.Count);
            var link=app.items.Find(i=>i.title==person.FullName);
            Assert.IsNotNull(link);
            var profile=link.onTap();
            Assert.Contains("Conversar",Titles(profile));
            person.partnerId="other";
            Assert.IsFalse(Titles(sim.phone.Open("relacionamentos")).Contains(person.FullName));
            Assert.AreEqual("Encontros",profile.items[0].onTap().title);
        }

        static void Fund(Simulation sim, double amount)
        {
            Assert.IsTrue(sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, amount, "teste"));
        }

        /// <summary>Moves the clock to the next time the day shows this hour.</summary>
        static void GoTo(Simulation sim, int hour)
        {
            int minutes = (hour * 60 - GameCalendar.MinuteOfDay(sim.Now) + GameCalendar.MinutesPerDay) % GameCalendar.MinutesPerDay;
            if (minutes > 0) sim.time.Advance(minutes);
        }

        static CharacterState Friend(Simulation sim, float affinity = 60, int minAge = 8)
        {
            foreach (var r in sim.Player.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(sim.Today) < minAge || RelationshipSystem.IsFamily(r.kind)) continue;
                r.affinity = affinity;
                return npc;
            }
            Assert.Fail("no one to talk to");
            return null;
        }

        static List<string> Titles(UiPage page, UiKind kind = UiKind.Button)
        {
            var list = new List<string>();
            foreach (var i in page.items) if (i.kind == kind) list.Add(i.title);
            return list;
        }

        static UiItem Button(UiPage page, string startsWith)
        {
            foreach (var i in page.items) if (i.kind == UiKind.Button && i.title.StartsWith(startsWith)) return i;
            return null;
        }

        static float Aff(Simulation sim, CharacterState npc) => sim.Player.GetRelationship(npc.id).affinity;

        static Simulation Reload(Simulation sim) => Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));

        PhoneExtras X(Simulation sim) => sim.state.phone.extras;

        // ------------------------------------------------------------------ messages

        [Test]
        public void ConversationOffersThreeOrFourThingsToSayAndTheAnswerMovesTheBond()
        {
            var sim = Adult();
            var npc = Friend(sim, 60);
            var t = sim.phone.chat.DirectWith(npc);
            var page = sim.phone.Open("mensagens");
            Assert.IsNotNull(Button(page, npc.FullName), "the contact opens the conversation");
            var thread = Button(page, npc.FullName).onTap();
            var buttons = Titles(thread);
            Assert.That(buttons.Count, Is.InRange(3, 4), string.Join("|", buttons));
            float before = Aff(sim, npc);
            int minutes = (int)sim.Now;
            int lines = t.lines.Count;   // whatever this person already wrote in the years before
            var res = sim.phone.chat.Talk(t, npc, "greet");
            Assert.IsTrue(res.success);
            Assert.AreEqual(Math.Min(PhoneChat.MaxLines, lines + 2), t.lines.Count, "what was said and the answer are saved");
            Assert.AreNotEqual(before, Aff(sim, npc), "every answer has a consequence");
            Assert.Greater(sim.Now, minutes, "talking takes time");
        }

        [Test]
        public void WhatCanBeSaidFollowsTastesAndGrudges()
        {
            var sim = Adult();
            var npc = Friend(sim, 60);
            var liked = sim.bonds.Likes(npc);
            Assert.IsNotEmpty(liked);
            sim.bonds.Reveal(npc, liked[0]);
            var t = sim.phone.chat.DirectWith(npc);
            var titles = Titles(sim.phone.Open("mensagens").items.Find(i => i.title == npc.FullName).onTap());
            Assert.IsTrue(titles.Exists(x => x.Contains(liked[0].name)), "a known passion is a topic: " + string.Join("|", titles));

            sim.bonds.Hurt(npc, 40, "um mal-entendido");
            Assert.IsTrue(sim.bonds.Holds(npc));
            titles = Titles(sim.phone.Open("mensagens").items.Find(i => i.title == npc.FullName).onTap());
            Assert.IsTrue(titles.Exists(x => x.StartsWith("Pedir desculpas")), "a hurt person calls for an apology");
            Assert.IsFalse(titles.Exists(x => x.StartsWith("Contar uma piada")), "no jokes while they are hurt");
            Assert.IsFalse(titles.Exists(x => x.Contains(liked[0].name)));
        }

        [Test]
        public void RecentGoodMemoriesAndNewsOfThePersonOpenOptionsToo()
        {
            var sim = Adult();
            var npc = Friend(sim, 60);
            sim.npcs.Remember(npc, "você me ajudou na mudança", 6f);
            npc.history.Add(new HistoryEntry { day = sim.Today, text = "conseguiu um emprego novo" });
            var titles = Titles(sim.phone.chat.Page().items.Find(i => i.title == npc.FullName).onTap());
            Assert.IsTrue(titles.Exists(x => x.StartsWith("Comentar a novidade")) || titles.Exists(x => x.StartsWith("Agradecer")), string.Join("|", titles));
        }

        [Test]
        public void TalkingTooMuchInADayIsLimitedAndEachConversationIsCapped()
        {
            var sim = Adult();
            var npc = Friend(sim, 50);
            var t = sim.phone.chat.DirectWith(npc);
            for (int i = 0; i < PhoneChat.DailyTalks; i++) Assert.IsTrue(sim.phone.chat.Talk(t, npc, "greet").success);
            Assert.IsFalse(sim.phone.chat.Talk(t, npc, "greet").success, "enough for one day");
            var page = sim.phone.chat.Page().items.Find(i => i.title == npc.FullName).onTap();
            Assert.IsTrue(page.items.FindAll(i => i.kind == UiKind.Button).TrueForAll(b => !b.enabled));
            for (int d = 0; d < 12; d++) { sim.time.Advance(GameCalendar.MinutesPerDay); sim.phone.chat.Talk(t, npc, "greet"); }
            Assert.LessOrEqual(t.lines.Count, PhoneChat.MaxLines, "the history is short");
        }

        [Test]
        public void SameTasteAsTheMusicGivesTheConversationABonus()
        {
            var sim = Adult();
            var npc = Friend(sim, 60);
            var liked = sim.bonds.Likes(npc);
            MusicStyle style = null;
            foreach (var s in PhoneMedia.Styles) foreach (var l in liked) if (s.taste == l.id) style = s;
            if (style == null)
            {
                // Nobody here loves a musical taste: the person is given one so the shared taste can be tested.
                npc.mind.tastes = "a:musica,cinema,jogos";
                style = PhoneMedia.StyleOf("pop");
            }
            Assert.Greater(sim.bonds.Feeling(npc, style.taste), 0);
            sim.phone.media.Play(style, 2);
            Assert.AreEqual(style.taste, sim.phone.media.PlayingTaste());
            var t = sim.phone.chat.DirectWith(npc);
            var titles = sim.phone.chat.Page().items.Find(i => i.title == npc.FullName).onTap();
            Assert.IsTrue(titles.items.Exists(i => i.kind == UiKind.Button && i.detail.Contains("está ouvindo")), "the page says that the music helps");
            sim.phone.media.Stop();
            Assert.AreEqual("", sim.phone.media.PlayingTaste());
        }

        [Test]
        public void InvitingFromTheChatCreatesARealInvitation()
        {
            var sim = Adult();
            GoTo(sim, 10);
            var npc = Friend(sim, 70);
            var t = sim.phone.chat.DirectWith(npc);
            if (sim.initiative.InviteBlock(npc) != "") Assert.Ignore("this person has no time today: " + sim.initiative.InviteBlock(npc));
            int open = sim.initiative.Open().Count;
            bool done = false;
            for (int i = 0; i < 8 && !done; i++)
            {
                if (sim.initiative.InviteBlock(npc) != "") break;
                var r = sim.phone.chat.Talk(t, npc, "invite");
                done = sim.initiative.Open().Count > open;
                sim.time.Advance(GameCalendar.MinutesPerDay);
            }
            Assert.IsTrue(done || sim.initiative.InviteBlock(npc) != "", "an invitation arises (or the person is busy)");
        }

        [Test]
        public void GroupsAppearWithTheSituationAndGoWhenItEnds()
        {
            var sim = Teen(31, 14);
            sim.phone.chat.SyncGroups();
            var ids = new List<string>();
            foreach (var t in X(sim).threads) if (t.kind == "group") ids.Add(t.id);
            Assert.IsTrue(ids.Contains("g:familia") || ids.Contains("g:turma"), "family or class group: " + string.Join(",", ids));
            Assert.IsTrue(ids.Contains("g:turma"), "a teenager at school has a class group");
            TestSupport.LiveUntilAge(sim, 19);
            sim.phone.chat.SyncGroups();
            Assert.IsNull(sim.phone.chat.Find("g:turma"), "out of school the class group is gone");
        }

        [Test]
        public void WorkGroupLivesWhileEmployedAndFriendsGroupNeedsCloseFriends()
        {
            var sim = Adult(32);
            BusinessState biz = null;
            foreach (var b in sim.state.businesses) if (sim.business.Staff(b).Count >= 3 && (biz == null || sim.business.Staff(b).Count > sim.business.Staff(biz).Count)) biz = b;
            Assert.IsNotNull(biz, "a workplace with colleagues");
            var staff = sim.business.Staff(biz);
            sim.Player.job = new JobState { professionId = staff[0].job.professionId, businessId = biz.id, startDay = sim.Today };
            foreach (var c in staff.GetRange(0, 3))
                if (sim.Player.GetRelationship(c.id) == null) sim.relationships.Link(sim.Player, c, RelationKind.Coworker, RelationKind.Coworker, 40);
            sim.phone.chat.SyncGroups();
            var group = sim.phone.chat.Find("g:trabalho");
            Assert.IsNotNull(group);
            Assert.GreaterOrEqual(group.memberIds.Count, 2);
            sim.Player.job = null;
            sim.phone.chat.SyncGroups();
            Assert.IsNull(sim.phone.chat.Find("g:trabalho"), "no job, no work group");
            // Close friends form their own group.
            int made = 0;
            foreach (var r in sim.Player.relationships)
            {
                var n = sim.GetCharacter(r.otherId);
                if (n == null || !n.alive || RelationshipSystem.IsFamily(r.kind) || n.AgeYears(sim.Today) < 8) continue;
                r.affinity = 70; r.kind = RelationKind.Friend;
                if (++made >= 3) break;
            }
            sim.phone.chat.SyncGroups();
            Assert.IsNotNull(sim.phone.chat.Find("g:amigos"));
            foreach (var r in sim.Player.relationships) if (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) r.affinity = 20;
            sim.phone.chat.SyncGroups();
            Assert.IsNull(sim.phone.chat.Find("g:amigos"), "drifting apart dissolves it");
        }

        [Test]
        public void PeoplePostInGroupsOnTheirOwnAndTheAnswerAffectsSeveralBonds()
        {
            var sim = Teen(33, 14);
            int posts = 0;
            for (int d = 0; d < 80 && posts == 0; d++)
            {
                TestSupport.LiveDays(sim, 1);
                foreach (var t in X(sim).threads) if (t.kind == "group") foreach (var l in t.lines) if (!l.mine && l.who != "" ) posts++;
            }
            Assert.Greater(posts, 0, "somebody posted in a group");

            // A birthday in the class group, answered three ways.
            sim.phone.chat.SyncGroups();
            var group = sim.phone.chat.Find("g:turma") ?? sim.phone.chat.Find("g:amigos") ?? sim.phone.chat.Find("g:familia");
            Assert.IsNotNull(group);
            var members = sim.phone.chat.Members(group);
            var hero = members[0];
            float pop = sim.youth.Popularity;
            sim.Player.GetRelationship(hero.id).affinity = 50;
            group.prompt = new ChatPrompt { kind = "birthday", fromId = members[members.Count - 1].id, aboutId = hero.id, text = "Hoje é aniversário!", day = sim.Today };
            float other = members.Count > 1 ? Aff(sim, members[1]) : 0;
            float before = Aff(sim, hero);
            Assert.IsTrue(sim.phone.chat.AnswerPrompt(group, 0, false).success);
            Assert.Greater(Aff(sim, hero), before, "congratulating warms the bond");
            Assert.IsNull(group.prompt);
            if (members.Count > 1 && members[1] != hero) Assert.GreaterOrEqual(Aff(sim, members[1]), other, "the others see it");

            before = Aff(sim, hero);
            group.prompt = new ChatPrompt { kind = "birthday", fromId = hero.id, aboutId = hero.id, text = "Hoje é meu aniversário!", day = sim.Today };
            sim.phone.chat.AnswerPrompt(group, 2, false);
            Assert.Less(Aff(sim, hero), before, "a close person notices the silence");

            // Gossip: joining hurts the subject, defending helps.
            var subject = Friend(sim, 50, 6);
            group.prompt = new ChatPrompt { kind = "gossip", fromId = hero.id, aboutId = subject.id, text = "Viram o que aconteceu?", day = sim.Today };
            before = Aff(sim, subject);
            sim.phone.chat.AnswerPrompt(group, 0, false);
            Assert.Less(Aff(sim, subject), before);
            group.prompt = new ChatPrompt { kind = "gossip", fromId = hero.id, aboutId = subject.id, text = "Viram o que aconteceu?", day = sim.Today };
            before = Aff(sim, subject);
            sim.phone.chat.AnswerPrompt(group, 1, false);
            Assert.Greater(Aff(sim, subject), before);
        }

        [Test]
        public void ClassGroupAnswersMoveSchoolPopularity()
        {
            var sim = Teen(34, 14);
            sim.phone.chat.SyncGroups();
            var group = sim.phone.chat.Find("g:turma");
            Assert.IsNotNull(group);
            var members = sim.phone.chat.Members(group);
            float pop = sim.youth.Popularity;
            group.prompt = new ChatPrompt { kind = "party", fromId = members[0].id, aboutId = members[0].id, text = "Quem topa?", day = sim.Today };
            sim.phone.chat.AnswerPrompt(group, 0, false);
            Assert.Greater(sim.youth.Popularity, pop, "joining the plans of the class makes the player more visible");
        }

        [Test]
        public void UnansweredGroupPostsLapseAndUnreadCountsFeedTheBadge()
        {
            var sim = Adult();
            var npc = Friend(sim, 50);
            X(sim).threads.Clear();
            sim.phone.AddMessage(npc, "Oi, sumido!");
            sim.phone.AddMessage(npc, "Tudo bem?");
            Assert.AreEqual(2, sim.phone.chat.Unread);
            var app = sim.phone.GetApps().Find(a => a.def.id == "mensagens");
            Assert.GreaterOrEqual(app.badge, 2);
            sim.phone.chat.Page().items.Find(i => i.title == npc.FullName).onTap();
            Assert.AreEqual(0, sim.phone.chat.Unread, "opening the conversation reads it");

            sim.phone.chat.SyncGroups();
            var g = X(sim).threads.Find(t => t.kind == "group");
            if (g == null) return;
            var m = sim.phone.chat.Members(g);
            g.prompt = new ChatPrompt { kind = "news", fromId = m[0].id, aboutId = m[0].id, text = "Novidade!", day = sim.Today - 5 };
            g.unread = 1;
            sim.phone.chat.DayStart(sim.Today);
            Assert.IsTrue(g.prompt == null || g.prompt.day == sim.Today, "an old post lapses (a new one may come in its place)");
        }

        // ------------------------------------------------------------------ Pixy

        [Test]
        public void OwnPostsDependOnWhoThePlayerIsAndFeedFollowers()
        {
            long Run(float skill)
            {
                var sim = Teen(35, 15);
                sim.Player.attr.creativity = skill;
                sim.Player.attr.charisma = skill;
                sim.state.meta.stats["followers"] = 100;
                long sum = 0;
                for (int d = 0; d < 12; d++)
                {
                    sim.phone.pixy.Publish("photo");
                    sim.phone.pixy.Publish("joke");
                    sum += X(sim).mine[X(sim).mine.Count - 1].likes + X(sim).mine[X(sim).mine.Count - 2].likes;
                    sim.time.Advance(GameCalendar.MinutesPerDay);
                }
                return sum + (long)sim.state.meta.Stat("followers") * 100;
            }
            Assert.Greater(Run(95), Run(5), "a charming and creative player does better");
        }

        [Test]
        public void PostingHasLimitsAndAchievementsNeedSomethingReal()
        {
            var sim = Teen(36, 15);
            foreach (var e in sim.state.log) X(sim).postedLog.Add(e.minute);   // whatever happened before was already told
            Assert.IsTrue(sim.phone.pixy.Publish("photo").success);
            Assert.IsFalse(sim.phone.pixy.Publish("photo").success, "one photo of the day per day");
            var page = sim.phone.Open("social");
            Assert.IsFalse(Button(page, "Conquista").enabled, "no achievement, no button");
            Assert.IsFalse(sim.phone.pixy.Publish("achievement").success);
            sim.Log(LogKind.Career, "Você foi promovido a gerente.", true);
            Assert.IsTrue(sim.phone.pixy.Publish("achievement").success);
            Assert.IsTrue(X(sim).mine.Exists(p => p.kind == "achievement" && p.text.Contains("promovido")));
            sim.Log(LogKind.Career, "Você foi promovido a diretor.", true);
            Assert.IsTrue(sim.phone.pixy.Publish("opinion").success);
            Assert.IsFalse(sim.phone.pixy.Publish("joke").success, "at most three posts a day");
            Assert.AreEqual(PhonePixy.DailyPosts, X(sim).postsToday);
            Assert.GreaterOrEqual(sim.state.meta.Stat("followers"), 0);
            sim.time.Advance(GameCalendar.MinutesPerDay);
            Assert.IsTrue(sim.phone.pixy.Publish("joke").success, "a new day, a new post");
        }

        [Test]
        public void TheFeedComesFromWhatHappenedToPeopleAndStaysCapped()
        {
            var sim = Teen(37, 15);
            // The closest friend, and not on a birthday: the feed shows a few posts a day, the closest first, and a
            // birthday takes the place of any other news.
            var npc = Friend(sim, 100, 12);
            npc.birthDay = sim.Today - 20L * GameCalendar.DaysPerYear - 10;
            npc.history.Clear();   // one post a day for each person: nothing older may be waiting in the queue
            npc.history.Add(new HistoryEntry { day = sim.Today, text = "conseguiu emprego como caixa" });
            sim.time.Advance(GameCalendar.MinutesPerDay);
            Assert.IsTrue(X(sim).feed.Exists(p => p.authorId == npc.id && p.text.Contains("conseguiu emprego como caixa")), "a real fact becomes a post");
            TestSupport.LiveDays(sim, 200);
            Assert.LessOrEqual(X(sim).feed.Count, PhonePixy.FeedCap);
            foreach (var p in X(sim).feed) Assert.IsNotNull(sim.GetCharacter(p.authorId), "every post has a real author");
            Assert.LessOrEqual(X(sim).mine.Count, PhonePixy.MineCap);
        }

        [Test]
        public void LikesAndCommentsOnOthersPostsChangeTheBond()
        {
            var sim = Adult();
            var npc = Friend(sim, 50, 12);
            PixyPost Post() { var p = new PixyPost { id = "post_x" + X(sim).postSeq++, authorId = npc.id, authorName = npc.firstName, kind = "news", text = "Olá", likes = 3, day = sim.Today }; X(sim).feed.Add(p); return p; }
            var post = Post();
            float a = Aff(sim, npc);
            Assert.IsTrue(sim.phone.pixy.Like(post).success);
            Assert.IsFalse(sim.phone.pixy.Like(post).success, "one like each");
            Assert.Greater(Aff(sim, npc), a);
            Assert.AreEqual(4, post.likes);

            var kind = Post();
            a = Aff(sim, npc);
            sim.phone.pixy.CommentOn(kind, "kind");
            Assert.Greater(Aff(sim, npc), a);
            Assert.AreEqual(1, kind.comments.Count);

            var mean = Post();
            a = Aff(sim, npc);
            sim.phone.pixy.CommentOn(mean, "mean");
            Assert.Less(Aff(sim, npc), a - 2f, "a mean comment costs affinity");
            Assert.Greater(sim.bonds.Grudge(npc), 0f, "and leaves a grudge");
            Assert.IsFalse(sim.phone.pixy.CommentOn(mean, "kind").success, "one comment per post");
        }

        [Test]
        public void ContentVideoAppearsOnTheProfile()
        {
            var sim = Adult();
            sim.phone.pixy.RegisterVideo(5);
            Assert.IsTrue(X(sim).mine.Exists(p => p.kind == "video"));
            var page = sim.phone.Open("social");
            Assert.IsNotNull(Button(page, "Gravar vídeo"), "the old action is still in the app");
        }

        // ------------------------------------------------------------------ food delivery

        static BusinessState OpenRestaurant(Simulation sim, out ItemDef item)
        {
            GoTo(sim, 12);
            foreach (var b in sim.phone.orders.Restaurants())
            {
                if (!sim.interactions.IsOpen(b.placeId)) continue;
                var menu = sim.phone.orders.Menu(b);
                if (menu.Count == 0) continue;
                item = menu[0];
                return b;
            }
            item = null;
            return null;
        }

        [Test]
        public void FoodArrivesLateCostsMoreAndFeedsTheHunger()
        {
            var sim = Adult();
            var biz = OpenRestaurant(sim, out var item);
            Assert.IsNotNull(biz, "the city has an open restaurant at noon");
            Assert.Greater(sim.phone.orders.FoodPrice(item) + sim.phone.orders.FoodFee(biz), sim.economy.Price(item.price), "dearer than eating there");
            sim.Player.needs.satiety = 20;
            double total = sim.economy.TotalMoney(), mine = sim.PlayerMoney, theirs = sim.GetAccount(biz.accountId).balance;
            var r = sim.phone.orders.OrderFood(biz, item);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "nothing is created or destroyed");
            Assert.AreEqual(mine - sim.phone.orders.FoodPrice(item) - sim.phone.orders.FoodFee(biz), sim.PlayerMoney, 0.01);
            Assert.AreEqual(theirs + sim.phone.orders.FoodPrice(item), sim.GetAccount(biz.accountId).balance, 0.01, "the restaurant is paid");
            var order = X(sim).orders[X(sim).orders.Count - 1];
            Assert.AreEqual("onway", order.status);
            Assert.AreEqual(1, sim.phone.GetApps().Find(a => a.def.id == "entregas").badge);
            sim.time.Advance(5);
            Assert.AreEqual("onway", order.status, "it does not arrive at once");
            Assert.Less(sim.Player.needs.satiety, 30);
            sim.time.Advance(60);
            Assert.AreEqual("delivered", order.status);
            Assert.Greater(sim.Player.needs.satiety, 30, "hunger is satisfied where the player is");
            Assert.IsTrue(X(sim).notices.Exists(n => n.kind == "entrega"));
        }

        [Test]
        public void ClosedRestaurantsDoNotDeliverAndMoneyIsChecked()
        {
            var sim = Adult();
            var biz = OpenRestaurant(sim, out var item);
            GoTo(sim, 4);
            Assert.AreNotEqual("", sim.phone.orders.FoodBlock(biz, item), "closed at four in the morning");
            Assert.IsFalse(sim.phone.orders.OrderFood(biz, item).success);
            GoTo(sim, 12);
            var acc = sim.AccountOf(sim.Player);
            sim.economy.TransferUpTo(acc.id, sim.state.economy.worldAccountId, acc.balance, "teste");
            Assert.IsFalse(sim.phone.orders.OrderFood(biz, item).success, "no money, no food");
            Assert.AreEqual(0, X(sim).orders.Count);
            Assert.IsNotNull(sim.phone.Open("entregas"));
        }

        // ------------------------------------------------------------------ rides

        [Test]
        public void RideTakesThePlayerThereFasterAndCostsMoreAtNight()
        {
            var sim = Adult();
            string far = null; int best = 0;
            foreach (var p in sim.content.placeList)
            {
                if (p.offMap || sim.world.DistrictOf(p.id) != sim.travel.District || !sim.world.IsOnMap(p.id)) continue;
                int cells = sim.travel.CellsTo(p.id);
                if (cells > best) { best = cells; far = p.id; }
            }
            Assert.IsNotNull(far);
            Assert.Greater(best, TravelSystem.WalkCells, "the city has a far place");
            GoTo(sim, 12);
            var day = sim.phone.orders.Quote(far);
            Assert.IsTrue(day.ok);
            Assert.Less(day.minutes, TravelSystem.WalkTime(best), "faster than walking");
            Assert.LessOrEqual(day.minutes, TravelSystem.BusTime(best), "and than the bus");
            double total = sim.economy.TotalMoney();
            long t0 = sim.Now;
            var r = sim.phone.orders.Ride(far);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(far, sim.state.meta.locationPlaceId, "the player is at the door");
            Assert.AreEqual(day.minutes, (int)(sim.Now - t0));
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.AreEqual(1, X(sim).rides.Count);
            GoTo(sim, 23);
            string back = sim.housing.PlayerHome;
            var night = sim.phone.orders.Quote(back);
            GoTo(sim, 12);
            var noon = sim.phone.orders.Quote(back);
            Assert.Greater(night.price, noon.price, "night fare");
            Assert.AreEqual("tarifa noturna", night.note);
        }

        [Test]
        public void RideRefusesWhenThereIsNoMoneyOrNoNeed()
        {
            var sim = Adult();
            var acc = sim.AccountOf(sim.Player);
            sim.economy.TransferUpTo(acc.id, sim.state.economy.worldAccountId, acc.balance, "teste");
            string far = sim.housing.PlayerHome;
            sim.travel.Relocate(sim.state.meta.locationPlaceId == far ? sim.content.placeList.Find(p => !p.offMap && sim.world.IsOnMap(p.id) && sim.travel.CellsTo(p.id) > 200)?.id ?? far : far);
            Assert.IsFalse(sim.phone.orders.Ride(sim.state.meta.locationPlaceId).success, "already there");
            var page = sim.phone.Open("corridas");
            Assert.IsNotNull(page);
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Por bairro"));
        }

        // ------------------------------------------------------------------ online shopping

        static ItemDef OnlineItem(Simulation sim) => sim.content.items["livros"];

        [Test]
        public void OnlineOrderArrivesDaysLaterAndEntersTheInventory()
        {
            var sim = Adult();
            var item = OnlineItem(sim);
            Assert.Less(sim.phone.orders.OnlinePrice(item), sim.economy.Price(item.price) + 0.01, "a little cheaper than the shop");
            double total = sim.economy.TotalMoney(), mine = sim.PlayerMoney;
            int had = sim.Player.ItemCount(item.id);
            var r = sim.phone.orders.OrderOnline(item);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Less(sim.PlayerMoney, mine);
            var order = X(sim).orders[X(sim).orders.Count - 1];
            Assert.AreEqual(had, sim.Player.ItemCount(item.id), "not yet");
            Assert.IsFalse(sim.phone.orders.OrderOnline(item).success && sim.Player.HasItem(item.id), "one at a time");
            long due = order.arriveAt;
            while (sim.Now + 360 < due) { sim.time.Advance(360); Assert.AreEqual(had, sim.Player.ItemCount(item.id), "not before the day"); }
            sim.time.Advance(60 * 24 * 7);
            Assert.AreEqual("delivered", order.status);
            Assert.AreEqual(had + 1, sim.Player.ItemCount(item.id));
            Assert.IsTrue(X(sim).notices.Exists(n => n.kind == "entrega" && n.text.Contains(item.name)));
            Assert.GreaterOrEqual((order.arriveAt - order.placedAt) / GameCalendar.MinutesPerDay, 1, "days, not minutes");
        }

        [Test]
        public void CancellingBeforeItShipsGivesTheMoneyBack()
        {
            var sim = Adult();
            GoTo(sim, 12);
            var item = OnlineItem(sim);
            double total = sim.economy.TotalMoney(), mine = sim.PlayerMoney;
            Assert.IsTrue(sim.phone.orders.OrderOnline(item).success);
            var order = X(sim).orders[X(sim).orders.Count - 1];
            Assert.IsTrue(sim.phone.orders.CanCancel(order));
            Assert.IsTrue(sim.phone.orders.Cancel(order).success);
            Assert.AreEqual("cancelled", order.status);
            Assert.AreEqual(mine, sim.PlayerMoney, 0.01, "full refund");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsTrue(sim.phone.orders.OrderOnline(item).success);
            order = X(sim).orders[X(sim).orders.Count - 1];
            sim.time.Advance(GameCalendar.MinutesPerDay);
            Assert.AreEqual("shipped", order.status);
            Assert.IsFalse(sim.phone.orders.Cancel(order).success, "too late once it left");
        }

        [Test]
        public void OnlineOrdersSometimesRunLate()
        {
            var sim = Adult();
            Assert.IsTrue(sim.phone.orders.OrderOnline(OnlineItem(sim)).success);
            var order = X(sim).orders[X(sim).orders.Count - 1];
            int late = 0;
            for (int i = 0; i < 200; i++)
            {
                long day = sim.Today + i;
                order.delayed = false;
                order.arriveAt = day * GameCalendar.MinutesPerDay + 12 * 60;
                sim.phone.orders.DayStart(day);
                if (order.delayed) late++;
            }
            Assert.That(late, Is.InRange(5, 60), "a small chance of delay");
            Assert.IsTrue(X(sim).notices.Exists(n => n.title == "Encomenda atrasou"));
        }

        [Test]
        public void MarketplacePageListsEveryDepartmentWithPrices()
        {
            var sim = Adult();
            var page = sim.phone.Open("marketplace");
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title == "Papelaria"));
            Assert.IsFalse(page.items.Exists(i => i.kind == UiKind.Button && i.title == "refeicao"));
            var cat = Button(page, "Papelaria").onTap();
            Assert.IsTrue(cat.items.Exists(i => i.kind == UiKind.Button && i.title.StartsWith("Livros")));
        }

        // ------------------------------------------------------------------ notices

        [Test]
        public void NoticesComeFromRealFactsAndStayCapped()
        {
            var sim = Teen(38, 15);
            var notes = sim.phone.notices;
            X(sim).lastEcoPhase = (sim.state.economy.phase + 1) % 3;
            var friend = Friend(sim, 60);
            friend.birthDay = sim.Today + 1 - GameCalendar.DaysPerYear * 20;
            Assert.AreEqual(1, PhoneKit.DaysToBirthday(friend, sim.Today));
            X(sim).knownBusinesses.Add("negocio_que_nao_existe_mais");
            X(sim).knownBusinesses.RemoveAt(0);
            notes.DayStart(sim.Today);
            var kinds = new List<string>();
            foreach (var n in X(sim).notices) kinds.Add(n.kind);
            Assert.Contains("economia", kinds);
            Assert.Contains("aniversario", kinds);
            Assert.Contains("rua", kinds, "the streets have something going on every day");
            Assert.Contains("negocio", kinds);
            // The exam comes the next day: the notice is the day before.
            long start = sim.Today;
            while (!(sim.education.IsSchoolDay(sim.Today + 1) && EducationSystem.IsExamDay(sim.Today + 1)) && sim.Today < start + 60) sim.time.Advance(GameCalendar.MinutesPerDay);
            X(sim).notices.Clear();
            notes.DayStart(sim.Today);
            Assert.IsTrue(X(sim).notices.Exists(n => n.kind == "prova"), "exam day tomorrow");
            for (int i = 0; i < 100; i++) notes.Add("teste", "n" + i, "x");
            Assert.AreEqual(PhoneNotices.Cap, X(sim).notices.Count);
        }

        [Test]
        public void NoticeBadgeCountsUnreadAndOpeningReadsThem()
        {
            var sim = Adult();
            X(sim).notices.Clear();
            sim.phone.notices.Add("teste", "Um", "a");
            sim.phone.notices.Add("teste", "Dois", "b");
            Assert.AreEqual(2, sim.phone.GetApps().Find(a => a.def.id == "avisos").badge);
            var page = sim.phone.Open("avisos");
            Assert.IsTrue(page.items.Exists(i => i.title.Contains("(novo)")));
            Assert.AreEqual(0, sim.phone.notices.Unread);
            Assert.AreEqual(0, sim.phone.GetApps().Find(a => a.def.id == "avisos").badge);
        }

        [Test]
        public void RentDueIsAnnouncedTheDayBefore()
        {
            var sim = Adult(39);
            Fund(sim, 3000);
            PlaceDef home = null;
            foreach (var p in sim.housing.Rentables()) if (sim.housing.IsVacant(p) && sim.housing.CanRent(p, out _)) { home = p; break; }
            if (home == null) Assert.Ignore("no home to rent");
            Assert.IsTrue(sim.housing.Rent(home).success);
            Assert.IsFalse(sim.PlayerIsDependent);
            while (!GameCalendar.IsSeasonStart(sim.Today + 1)) sim.time.Advance(GameCalendar.MinutesPerDay);
            X(sim).notices.Clear();
            sim.phone.notices.DayStart(sim.Today);
            Assert.IsTrue(X(sim).notices.Exists(n => n.kind == "aluguel"));
        }

        // ------------------------------------------------------------------ calendar

        [Test]
        public void CalendarListsWhatHasADateAndRemindersWarnOnTheDay()
        {
            var sim = Adult();
            var npc = Friend(sim, 70);
            npc.birthDay = sim.Today + 3 - GameCalendar.DaysPerYear * 25;
            Assert.IsTrue(sim.phone.notices.AddReminder(sim.Today + 2, "Pagar as contas").success);
            Assert.IsFalse(sim.phone.notices.AddReminder(sim.Today, "Hoje").success, "the future only");
            var order = sim.phone.orders.OrderOnline(OnlineItem(sim));
            Assert.IsTrue(order.success);
            var entries = sim.phone.notices.Entries(PhoneNotices.CalendarDays);
            string[] kinds = entries.ConvertAll(e => e.kind).ToArray();
            CollectionAssert.Contains(kinds, "aniversario");
            CollectionAssert.Contains(kinds, "lembrete");
            CollectionAssert.Contains(kinds, "entrega");
            for (int i = 1; i < entries.Count; i++) Assert.GreaterOrEqual(entries[i].day, entries[i - 1].day, "in date order");
            Assert.IsTrue(entries.Exists(e => e.title.Contains(npc.FullName)));
            var agenda = sim.phone.Open("agenda");
            Assert.IsTrue(agenda.items.Exists(i => i.kind == UiKind.Row && i.title.Contains("Lembrete")));
            Assert.IsNotNull(Button(agenda, "Criar lembrete"));
            X(sim).notices.Clear();
            sim.time.Advance(GameCalendar.MinutesPerDay * 2);
            Assert.IsTrue(X(sim).notices.Exists(n => n.kind == "lembrete" && n.text == "Pagar as contas"), "the notice comes on the day");
            Assert.AreEqual(0, X(sim).reminders.Count, "and the reminder is used up");
        }

        [Test]
        public void CalendarShowsInvitationsAndRemindersAreCapped()
        {
            var sim = Adult();
            var npc = Friend(sim, 70);
            var inv = sim.initiative.Propose(npc, sim.Today, InviteKind.Outing);
            if (inv != null)
            {
                sim.initiative.Accept(inv);
                Assert.IsTrue(sim.phone.notices.Entries(14).Exists(e => e.kind == "convite"));
            }
            for (int i = 0; i < 20; i++) sim.phone.notices.AddReminder(sim.Today + 1 + i % 7, "Fazer as compras");
            Assert.AreEqual(PhoneNotices.MaxReminders, X(sim).reminders.Count);
        }

        // ------------------------------------------------------------------ music

        [Test]
        public void MusicEasesMoodForHoursAndTheSubscriptionIsBetterThanAds()
        {
            float Run(bool subscribed)
            {
                var sim = Adult(40);
                if (subscribed) Assert.IsTrue(sim.phone.media.Subscribe().success);
                sim.Player.needs.happiness = 40;
                sim.Player.needs.stress = 60;
                var style = PhoneMedia.StyleOf("calma");
                Assert.IsTrue(sim.phone.media.Play(style, 4).success);
                Assert.IsTrue(sim.phone.media.Playing);
                sim.Player.needs.happiness = 40;
                sim.Player.needs.stress = 60;
                float h0 = sim.Player.needs.happiness, s0 = sim.Player.needs.stress;
                sim.phone.media.Tick(sim.Now, sim.Now + 120);   // two hours of the four
                float h = sim.Player.needs.happiness - h0, s = s0 - sim.Player.needs.stress;
                Assert.Greater(h, 0);
                Assert.Greater(s, 0);
                Assert.AreEqual(2 * sim.phone.media.HappinessPerHour(style), h, 0.01);
                return s;
            }
            Assert.Greater(Run(true), Run(false), "with ads the effect is weaker");
        }

        [Test]
        public void MusicKeepsPlayingWhileTimePassesAndStopsOnItsOwn()
        {
            var sim = Adult();
            sim.phone.media.Play(PhoneMedia.StyleOf("pop"), 2);
            long until = X(sim).music.playingUntil;
            sim.Player.needs.happiness = 30;
            sim.time.Advance(60);
            Assert.IsTrue(sim.phone.media.Playing);
            sim.time.Advance(90);
            Assert.IsFalse(sim.phone.media.Playing, "it ended");
            Assert.AreEqual(until, X(sim).music.playingUntil);
            Assert.IsNotNull(sim.phone.Open("musica"));
        }

        [Test]
        public void SubscriptionIsChargedEachSeasonAndLapsesWithoutMoney()
        {
            var sim = Adult();
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.phone.media.Subscribe().success);
            double paid = sim.phone.media.Subscription;
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "the fee goes to the outside of the city");
            double money = sim.PlayerMoney;
            sim.phone.media.SeasonTick(sim.Today + GameCalendar.DaysPerSeason);
            Assert.AreEqual(money - paid, sim.PlayerMoney, 0.01, "charged again the next season");
            Assert.IsFalse(sim.phone.media.Subscribe().success, "already subscribed");
            Assert.IsTrue(sim.phone.media.Unsubscribe().success);
            Assert.IsFalse(X(sim).music.subscribed);
            Assert.IsTrue(sim.phone.media.Subscribe().success);
            var acc = sim.AccountOf(sim.Player);
            sim.economy.TransferUpTo(acc.id, sim.state.economy.worldAccountId, acc.balance, "teste");
            sim.phone.media.SeasonTick(sim.Today + 3 * GameCalendar.DaysPerSeason);
            Assert.IsFalse(X(sim).music.subscribed, "no money, no subscription");
            Assert.IsTrue(X(sim).notices.Exists(n => n.kind == "musica"));
        }

        // ------------------------------------------------------------------ photos

        [Test]
        public void MeaningfulMomentsAreKeptAndYearsGroupThem()
        {
            var sim = Teen(41, 10);
            TestSupport.LiveDays(sim, 40);
            Assert.IsTrue(X(sim).photos.Exists(p => p.kind == "aniversario"), "a birthday photo");
            var photo = X(sim).photos.Find(p => p.kind == "aniversario");
            Assert.AreNotEqual("", photo.caption);
            var page = sim.phone.Open("galeria");
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title.StartsWith("Ano ")));
            var year = Button(page, "Ano ").onTap();
            Assert.IsTrue(year.items.Exists(i => i.kind == UiKind.Button));
        }

        [Test]
        public void FirstJobAndTripsAreKeptToo()
        {
            var sim = Adult(42);
            if (sim.Player.job == null)
                foreach (var o in sim.career.GetOpenings(sim.Player))
                {
                    if (!o.eligible || o.freelance) continue;
                    sim.career.Hire(sim.Player, sim.GetBusiness(o.businessId), sim.content.professions[o.professionId], o.level, o.partTime, o.apprentice, o.shiftId);
                    break;
                }
            Assert.IsNotNull(sim.Player.job);
            sim.phone.media.DayStart(sim.Today);
            Assert.IsTrue(X(sim).photos.Exists(p => p.kind == "emprego"), "first job");
            int count = X(sim).photos.Count;
            sim.phone.media.DayStart(sim.Today);
            Assert.IsFalse(X(sim).photos.FindAll(p => p.kind == "emprego").Count > 1, "once");
            string other = null;
            foreach (var d in sim.world.Districts) if (d.id != sim.travel.District) { other = d.id; break; }
            if (other != null)
            {
                sim.travel.Relocate(sim.travel.PlaceOfType(other, "bus_terminal") ?? sim.world.District(other).busStop);
                sim.phone.media.DayStart(sim.Today);
                Assert.IsTrue(X(sim).photos.Exists(p => p.kind == "viagem"), "a trip");
            }
        }

        [Test]
        public void TakingPhotosIsCappedAndOldPhotosLiftTheMoodOnce()
        {
            var sim = Adult();
            for (int i = 0; i < PhoneMedia.PhotosPerDay; i++) Assert.IsTrue(sim.phone.media.TakePhoto().success);
            Assert.IsFalse(sim.phone.media.TakePhoto().success, "enough photos for a day");
            var ph = X(sim).photos[X(sim).photos.Count - 1];
            sim.Player.needs.happiness = 40;
            sim.phone.media.Review(ph);
            Assert.Greater(sim.Player.needs.happiness, 40);
            float h = sim.Player.needs.happiness;
            sim.phone.media.Review(ph);
            Assert.AreEqual(h, sim.Player.needs.happiness, 0.01, "no endless comfort from the same photo");
            for (int d = 0; d < 40; d++)
            {
                sim.time.Advance(GameCalendar.MinutesPerDay);
                for (int i = 0; i < 3; i++) sim.phone.media.TakePhoto();
            }
            Assert.LessOrEqual(X(sim).photos.Count, PhoneMedia.PhotoCap);
        }

        [Test]
        public void APhotoCanBePostedAndSentToThoseInIt()
        {
            var sim = Adult();
            var npc = Friend(sim, 60, 12);
            var ph = sim.phone.media.AddPhoto("passeio", "Passeio com " + npc.firstName, sim.state.meta.locationPlaceId, new List<string> { npc.id });
            float a = Aff(sim, npc);
            Assert.IsTrue(sim.phone.media.Send(ph, npc).success);
            Assert.Greater(Aff(sim, npc), a);
            Assert.IsFalse(sim.phone.media.Send(ph, npc).success, "once each");
            Assert.IsTrue(sim.phone.chat.DirectWith(npc).lines.Exists(l => l.text.Contains("(foto)")));
            int mine = X(sim).mine.Count;
            Assert.IsTrue(sim.phone.pixy.PostPhoto(ph).success);
            Assert.AreEqual(mine + 1, X(sim).mine.Count);
            Assert.IsTrue(ph.posted);
            Assert.IsFalse(sim.phone.pixy.PostPhoto(ph).success);
            var page = sim.phone.media.GalleryPage();
            Assert.IsNotNull(page);
        }

        // ------------------------------------------------------------------ saves, determinism, all apps

        [Test]
        public void EverythingSurvivesASaveAndTheGameContinuesTheSame()
        {
            var sim = Adult(43);
            var npc = Friend(sim, 60);
            sim.phone.chat.Talk(sim.phone.chat.DirectWith(npc), npc, "greet");
            sim.phone.pixy.Publish("photo");
            GoTo(sim, 12);
            var biz = OpenRestaurant(sim, out var item);
            if (biz != null) sim.phone.orders.OrderFood(biz, item);
            sim.phone.orders.OrderOnline(OnlineItem(sim));
            sim.phone.media.Subscribe();
            sim.phone.media.Play(PhoneMedia.StyleOf("folk"), 4);
            sim.phone.media.TakePhoto();
            sim.phone.notices.AddReminder(sim.Today + 3, "Estudar para a prova");
            sim.phone.notices.Add("teste", "Aviso", "texto");
            TestSupport.LiveDays(sim, 3);

            var b = Reload(sim);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(b), "lossless");
            Assert.AreEqual(X(sim).threads.Count, X(b).threads.Count);
            Assert.AreEqual(X(sim).music.playingUntil, X(b).music.playingUntil);
            Assert.AreEqual(X(sim).reminders.Count, X(b).reminders.Count);
            Assert.AreEqual(X(sim).orders.Count, X(b).orders.Count);
            Assert.AreEqual(X(sim).photos.Count, X(b).photos.Count);
            TestSupport.LiveDays(sim, 40);
            TestSupport.LiveDays(b, 40);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(b), "a loaded game goes on like the original");
        }

        [Test]
        public void OldSavesWithoutThePhoneExtrasStillLoad()
        {
            var sim = TestSupport.NewGame(44);
            string json = SaveSerializer.ToJson(sim);
            int at = json.IndexOf("\"extras\"");
            if (at >= 0)
            {
                // Cut the whole extras object out of the text: this is what an older save looks like.
                int start = at, depth = 0, end = at;
                for (int i = json.IndexOf('{', at); i < json.Length; i++)
                {
                    if (json[i] == '{') depth++;
                    else if (json[i] == '}' && --depth == 0) { end = i + 1; break; }
                }
                string cut = json.Substring(0, start).TrimEnd(',') + json.Substring(end);
                cut = cut.Replace(",,", ",").Replace("{,", "{").Replace(",}", "}");
                json = cut;
            }
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(json));
            Assert.IsNotNull(loaded.state.phone.extras);
            Assert.AreEqual(0, loaded.state.phone.extras.threads.Count);
            foreach (var app in loaded.content.apps) if (!app.soon) Assert.IsNotNull(loaded.phone.Open(app.id), app.id);
        }

        [Test]
        public void EveryAppOpensAndMoneyStaysClosedThroughALongLifeOfUsingThem()
        {
            var sim = Teen(45, 16);
            sim.Player.items["smartphone"] = 1;
            double total0 = sim.economy.TotalMoney();
            foreach (var app in sim.content.apps) if (!app.soon) Assert.IsNotNull(sim.phone.Open(app.id), app.id);
            for (int day = 0; day < 40; day++)
            {
                TestSupport.LiveDays(sim, 1);
                if (sim.state.meta.gameOver) break;
                var npc = Friend(sim, 40);
                double before = sim.economy.TotalMoney();
                var t = sim.phone.chat.DirectWith(npc);
                sim.phone.chat.Talk(t, npc, "greet");
                if (day % 3 == 0) sim.phone.pixy.Publish("photo");
                if (day % 5 == 0) sim.phone.orders.OrderOnline(OnlineItem(sim));
                if (day % 7 == 0) sim.phone.media.Play(PhoneMedia.Styles[day % PhoneMedia.Styles.Length], 2);
                sim.phone.media.TakePhoto();
                foreach (var app in sim.content.apps) if (!app.soon) Assert.IsNotNull(sim.phone.Open(app.id), app.id);
                Assert.AreEqual(before, sim.economy.TotalMoney(), 1.0, "using the apps moves money, it does not make it");
            }
            Assert.LessOrEqual(X(sim).notices.Count, PhoneNotices.Cap);
            Assert.LessOrEqual(X(sim).photos.Count, PhoneMedia.PhotoCap);
            Assert.LessOrEqual(X(sim).threads.Count, PhoneChat.MaxThreads + 4);
            foreach (var t in X(sim).threads) Assert.LessOrEqual(t.lines.Count, PhoneChat.MaxLines);
            Assert.IsNotNull(total0);
        }
    }
}
