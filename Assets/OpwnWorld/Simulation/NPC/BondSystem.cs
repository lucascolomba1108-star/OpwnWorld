using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Something a person may love or dislike: it decides where they like to go and which gift pleases them.</summary>
    public class TasteDef
    {
        public string id, name;                // name as it follows "adora" / "não gosta de": "cinema", "plantas e jardins"
        public List<string> places = new List<string>();   // place types where this taste is at home
        public string trait = "";              // personality trait that leans towards it ("" = anyone)
        public int minAge;                     // younger people do not have it yet
        public int maxAge = 200;
    }

    public class TasteFile { public List<TasteDef> tastes = new List<TasteDef>(); }

    /// <summary>What the player found out about the people around: tastes learnt by talking, giving and going out.</summary>
    public class SocialState
    {
        public Dictionary<string, List<string>> known = new Dictionary<string, List<string>>();   // npc -> taste ids
        public Dictionary<string, long> lastApology = new Dictionary<string, long>();
        public Dictionary<string, long> lastInvite = new Dictionary<string, long>();              // npc -> day the player last asked them out
        /// <summary>Businesses where somebody put in a word for the player: business -> last day the word still counts.</summary>
        public Dictionary<string, long> referrals = new Dictionary<string, long>();
        public Dictionary<string, string> referredBy = new Dictionary<string, string>();          // business -> npc who vouched
        public long lastReferral = -100000;
        /// <summary>Who vouched for the job the player holds, and since when ("" = nobody).</summary>
        public string vouchedBy = "";
        public long vouchedDay;
        public long lastBirthday = -100000;
    }

    /// <summary>
    /// The personal side of the neighbours: what each one likes and dislikes, the grudges they hold against the player
    /// and what it takes to be forgiven. Tastes are derived from who the person is (never saved); what the player
    /// knows about them is. A grudge lives in <see cref="NpcMind"/> next to the memories that caused it.
    /// </summary>
    public class BondSystem
    {
        readonly Simulation sim;
        public BondSystem(Simulation sim) { this.sim = sim; }

        /// <summary>From here on the person is hurt: cold to the player, slow to warm up again, and proposes nothing.</summary>
        public const float GrudgeHolds = 12f;
        /// <summary>From here on they talk about it to their friends.</summary>
        public const float GrudgeGossip = 20f;
        /// <summary>From here on they do not want to see the player at all.</summary>
        public const float GrudgeDeep = 30f;
        public const float GrudgeMax = 60f;
        public const int ApologyCooldownDays = 2;
        public const int LikesPerPerson = 2;

        SocialState S => sim.state.social;
        CharacterState P => sim.Player;

        // ------------------------------------------------------------------ tastes

        /// <summary>Parsed taste lists, by the text kept in the save. Only a shortcut: the save is the truth.</summary>
        readonly Dictionary<string, TasteDef[]> tasteCache = new Dictionary<string, TasteDef[]>();

        /// <summary>
        /// The tastes of a person: the first <see cref="LikesPerPerson"/> are loved, the last one is disliked.
        /// Drawn once per stage of life (child, teenager, adult) and kept in the save, because who the person
        /// is leans the draw and people change: a taste must not shift under the player's feet.
        /// </summary>
        TasteDef[] TastesOf(CharacterState npc)
        {
            if (npc == null) return Array.Empty<TasteDef>();
            int age = npc.AgeYears(sim.Today);
            string band = age < 13 ? "c:" : age < 18 ? "t:" : "a:";
            var mind = npc.mind;
            if (mind != null && mind.tastes.StartsWith(band, StringComparison.Ordinal))
            {
                if (tasteCache.TryGetValue(mind.tastes, out var cached)) return cached;
                var ids = mind.tastes.Substring(2).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                var parsed = new List<TasteDef>();
                foreach (var id in ids) if (sim.content.tastes.TryGetValue(id, out var def)) parsed.Add(def);
                // A taste removed from the catalogue since the save: draw again below.
                if (parsed.Count == ids.Length && (ids.Length == 0 || ids.Length == LikesPerPerson + 1))
                    return tasteCache[mind.tastes] = parsed.ToArray();
            }
            var all = sim.content.tasteList;
            var fit = new List<KeyValuePair<TasteDef, float>>();
            long seed = Rng.StableHash(npc.id);
            foreach (var t in all)
            {
                if (age < t.minAge || age > t.maxAge) continue;
                // Who the person is pulls the draw: an outgoing person is more likely to love parties, a diligent one books.
                float lean = t.trait == "" ? 0.5f : Conditions.Trait(npc, t.trait) / 100f;
                fit.Add(new KeyValuePair<TasteDef, float>(t, Rng.Hash01(seed, Rng.StableHash(t.id)) * 0.7f + lean * 0.3f));
            }
            fit.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key.id, b.Key.id));
            TasteDef[] result;
            if (fit.Count <= LikesPerPerson) result = Array.Empty<TasteDef>();
            else
            {
                result = new TasteDef[LikesPerPerson + 1];
                for (int i = 0; i < LikesPerPerson; i++) result[i] = fit[i].Key;
                result[LikesPerPerson] = fit[fit.Count - 1].Key;
            }
            if (mind != null)
            {
                var text = new System.Text.StringBuilder(band);
                for (int i = 0; i < result.Length; i++) { if (i > 0) text.Append(','); text.Append(result[i].id); }
                mind.tastes = text.ToString();
                tasteCache[mind.tastes] = result;
            }
            return result;
        }

        public List<TasteDef> Likes(CharacterState npc)
        {
            var t = TastesOf(npc);
            var list = new List<TasteDef>();
            for (int i = 0; i < t.Length - 1; i++) list.Add(t[i]);
            return list;
        }

        public TasteDef Dislike(CharacterState npc)
        {
            var t = TastesOf(npc);
            return t.Length > 0 ? t[t.Length - 1] : null;
        }

        /// <summary>+1 loves it, −1 dislikes it, 0 does not care.</summary>
        public int Feeling(CharacterState npc, string tasteId)
        {
            if (string.IsNullOrEmpty(tasteId)) return 0;
            var t = TastesOf(npc);
            for (int i = 0; i < t.Length; i++)
                if (t[i].id == tasteId) return i == t.Length - 1 ? -1 : 1;
            return 0;
        }

        /// <summary>How the person feels about a kind of place, and which taste says so.</summary>
        public int PlaceFeeling(CharacterState npc, string placeType, out TasteDef why)
        {
            why = null;
            if (string.IsNullOrEmpty(placeType)) return 0;
            var t = TastesOf(npc);
            int feeling = 0;
            for (int i = 0; i < t.Length; i++)
            {
                if (!t[i].places.Contains(placeType)) continue;
                bool dislike = i == t.Length - 1;
                // Something they love wins over something they dislike at the same place.
                if (!dislike) { why = t[i]; return 1; }
                why = t[i];
                feeling = -1;
            }
            return feeling;
        }

        public bool Knows(CharacterState npc, string tasteId) =>
            npc != null && S.known.TryGetValue(npc.id, out var list) && list.Contains(tasteId);

        /// <summary>The tastes of this person the player already found out.</summary>
        public List<TasteDef> KnownOf(CharacterState npc)
        {
            var list = new List<TasteDef>();
            foreach (var t in TastesOf(npc)) if (Knows(npc, t.id)) list.Add(t);
            return list;
        }

        /// <summary>The player finds out a taste. Returns the sentence that tells it, or null when it was already known.</summary>
        public string Reveal(CharacterState npc, TasteDef taste)
        {
            if (npc == null || taste == null || Knows(npc, taste.id)) return null;
            int feeling = Feeling(npc, taste.id);
            if (feeling == 0) return null;
            if (!S.known.TryGetValue(npc.id, out var list)) S.known[npc.id] = list = new List<string>();
            list.Add(taste.id);
            return feeling > 0 ? "Você descobriu que " + npc.firstName + " adora " + taste.name + "." : "Você descobriu que " + npc.firstName + " não gosta de " + taste.name + ".";
        }

        /// <summary>A good conversation sometimes brings out something personal (closer people open up more).</summary>
        public string MaybeReveal(CharacterState npc, float mood)
        {
            if (npc == null || !npc.alive || mood < 0 || Holds(npc)) return null;
            var tastes = TastesOf(npc);
            var hidden = new List<TasteDef>();
            foreach (var t in tastes) if (!Knows(npc, t.id)) hidden.Add(t);
            if (hidden.Count == 0) return null;
            float affinity = sim.relationships.Ensure(npc).affinity;
            float chance = 0.12f + affinity / 250f + npc.personality.extroversion * 0.15f;
            if (sim.Rng.Value() >= chance) return null;
            return Reveal(npc, hidden[sim.Rng.Range(0, hidden.Count)]);
        }

        // ------------------------------------------------------------------ gifts

        /// <summary>Things in the player's pockets that can be given to someone.</summary>
        public List<ItemDef> Gifts()
        {
            var list = new List<ItemDef>();
            foreach (var item in sim.content.itemList)
                if (item.category == "presentes" && P.HasItem(item.id)) list.Add(item);
            return list;
        }

        bool BirthdayNear(CharacterState npc)
        {
            long since = (sim.Today - npc.birthDay) % GameCalendar.DaysPerYear;
            if (since < 0) since += GameCalendar.DaysPerYear;
            return since <= 1 || since >= GameCalendar.DaysPerYear - 1;
        }

        /// <summary>What a gift is worth to this person, before it is given (affinity points).</summary>
        public float GiftValue(CharacterState npc, ItemDef item)
        {
            float value = 3.5f + (float)Math.Sqrt(Math.Max(1f, item.price));
            int feeling = Feeling(npc, item.gift);
            if (feeling > 0) value *= 1.6f;
            else if (feeling < 0) value *= 0.3f;
            if (BirthdayNear(npc)) value *= 1.4f;
            int age = npc.AgeYears(sim.Today);
            if (age < item.minAge) value *= 0.2f;     // wine for a child is no gift
            return Math.Min(22f, value);
        }

        public ActionResult Give(CharacterState npc, ItemDef item)
        {
            if (npc == null || !npc.alive || item == null || !P.HasItem(item.id)) return ActionResult.Fail("Você não tem esse presente.");
            var snap = Snapshot.Take(sim);
            P.items[item.id] = P.ItemCount(item.id) - 1;
            int feeling = Feeling(npc, item.gift);
            float value = GiftValue(npc, item);
            bool birthday = BirthdayNear(npc);
            TasteDef taste = sim.content.tastes.TryGetValue(item.gift ?? "", out var t) ? t : null;
            string memory = feeling > 0 ? "você lembrou do que eu gosto" : birthday ? "você lembrou do meu aniversário" : feeling < 0 ? "você me deu algo de que não gosto" : "você deu um presente";
            // A present softens a grudge a little, but does not replace an apology.
            if (Holds(npc)) Ease(npc, value * 0.5f);
            sim.relationships.Converse(npc, value, memory);
            P.needs.Add("happiness", feeling < 0 ? 0 : 3);
            string told = Reveal(npc, taste);
            string msg = feeling > 0 ? npc.firstName + " adorou: \"" + item.name + "! Você acertou em cheio.\""
                       : feeling < 0 ? npc.firstName + " agradeceu sem muito entusiasmo."
                       : npc.firstName + " gostou do presente.";
            if (birthday) msg += " E ficou feliz por você lembrar do aniversário.";
            if (told != null) msg += " " + told;
            sim.time.Advance(5, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
            var res = ActionResult.Ok(msg);
            res.deltas = snap.Diff(sim, 4);
            return res;
        }

        // ------------------------------------------------------------------ people look out for the player

        public const int ReferralDays = 14, ReferralCooldownDays = 21, VouchDays = GameCalendar.DaysPerYear;
        public const float ReferralAffinity = 45, ReferralPoints = 8, BirthdayAffinity = 50, PresentAffinity = 70;

        /// <summary>Start of a day: whoever likes the player remembers the birthday and passes on a vacancy where they work.</summary>
        public void DayStart(long day)
        {
            if (P == null || !P.alive) return;
            Birthday(day);
            Refer(day);
        }

        /// <summary>
        /// On the player's birthday the people who like them write, and the closest ones bring a present they paid for.
        /// Whoever holds a grudge "forgets", which is noticed.
        /// </summary>
        void Birthday(long day)
        {
            if (day <= P.birthDay || (day - P.birthDay) % GameCalendar.DaysPerYear != 0 || S.lastBirthday == day) return;
            S.lastBirthday = day;
            var close = new List<KeyValuePair<CharacterState, float>>();
            int forgot = 0;
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(day) < 6 || r.affinity < BirthdayAffinity) continue;
                if (Holds(npc)) { forgot++; continue; }
                close.Add(new KeyValuePair<CharacterState, float>(npc, r.affinity));
            }
            close.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key.id, b.Key.id));
            int wishes = 0, presents = 0;
            var names = new List<string>();
            foreach (var kv in close)
            {
                if (wishes >= 5) break;
                var npc = kv.Key;
                wishes++;
                ItemDef present = kv.Value >= PresentAffinity && presents < 2 && npc.AgeYears(day) >= 12 ? PresentFrom(npc, day) : null;
                if (present != null)
                {
                    presents++;
                    P.items[present.id] = P.ItemCount(present.id) + 1;
                    sim.phone.AddMessage(npc, "Feliz aniversário, " + P.firstName + "! Passei para deixar uma lembrança: " + present.name.ToLowerInvariant() + ".");
                    names.Add(npc.firstName);
                    P.needs.Add("happiness", 4);
                }
                else
                {
                    sim.phone.AddMessage(npc, "Feliz aniversário, " + P.firstName + "!");
                    P.needs.Add("happiness", 1.5f);
                }
            }
            if (wishes > 0)
                sim.Log(LogKind.Social, wishes + (wishes == 1 ? " pessoa lembrou" : " pessoas lembraram") + " do seu aniversário"
                    + (names.Count > 0 ? ", e " + string.Join(" e ", names) + (names.Count == 1 ? " trouxe" : " trouxeram") + " presente." : "."), true);
            else if (sim.PlayerAge >= 8) P.needs.Add("happiness", -3);
            if (forgot > 0 && sim.PlayerAge >= 8)
                sim.Log(LogKind.Social, forgot == 1 ? "Alguém que costumava lembrar do seu aniversário não disse nada este ano." : "Gente que costumava lembrar do seu aniversário não disse nada este ano.", false);
        }

        /// <summary>The present a friend can afford: they pay for it like anybody (the money goes to the shops).</summary>
        ItemDef PresentFrom(CharacterState npc, long day)
        {
            if (npc.accountId == P.accountId) return null;   // same purse: a present from oneself
            var purse = sim.GetAccount(npc.accountId);
            if (purse == null) return null;
            var fit = new List<ItemDef>();
            foreach (var item in sim.content.itemList)
                if (item.category == "presentes" && sim.PlayerAge >= item.minAge && purse.balance >= sim.economy.Price(item.price) * 4) fit.Add(item);
            if (fit.Count == 0) return null;
            var pick = fit[(int)(Rng.Hash01(Rng.StableHash(npc.id), day) * fit.Count) % fit.Count];
            double price = sim.economy.Price(pick.price);
            return sim.economy.Transfer(npc.accountId, sim.state.economy.worldAccountId, price, "Presente") ? pick : null;
        }

        /// <summary>
        /// While the player looks for work, a friend who works where there is a vacancy the player could take puts in a
        /// word: the interview there starts ahead. The friend's name is on the line for a year.
        /// </summary>
        void Refer(long day)
        {
            if (S.referrals.Count > 0)
            {
                var old = new List<string>();
                foreach (var kv in S.referrals) if (kv.Value < day) old.Add(kv.Key);
                foreach (var id in old) { MathUtil.Drop(ref S.referrals, id); MathUtil.Drop(ref S.referredBy, id); }
            }
            if (P.job != null || P.retired || sim.PlayerAge < 16 || day - S.lastReferral < ReferralCooldownDays) return;
            CharacterState friend = null;
            float best = ReferralAffinity;
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.job == null || string.IsNullOrEmpty(npc.job.businessId) || r.affinity < best) continue;
                if (Holds(npc) || S.referrals.ContainsKey(npc.job.businessId)) continue;
                friend = npc; best = r.affinity;
            }
            if (friend == null || !sim.Rng.Chance(0.3f)) return;
            JobOpening found = null;
            foreach (var o in sim.career.GetOpenings(P))
                if (o.eligible && !o.freelance && o.businessId == friend.job.businessId) { found = o; break; }
            if (found == null) return;
            S.lastReferral = day;
            S.referrals[found.businessId] = day + ReferralDays;
            S.referredBy[found.businessId] = friend.id;
            sim.phone.AddMessage(friend, "Abriu vaga de " + found.title + " aqui em " + found.placeName + ". Falei de você para quem contrata: aparece lá nestes dias!");
            sim.Log(LogKind.Social, friend.firstName + " avisou de uma vaga de " + found.title + " em " + found.placeName + " e falou bem de você por lá.", true);
        }

        /// <summary>Points the interview at this business starts with, because somebody vouched for the player.</summary>
        public float ReferralBonus(string businessId) =>
            !string.IsNullOrEmpty(businessId) && S.referrals.TryGetValue(businessId, out long until) && until >= sim.Today ? ReferralPoints : 0f;

        /// <summary>Who put in a word at this business (null when nobody did).</summary>
        public CharacterState Referrer(string businessId) =>
            ReferralBonus(businessId) > 0 && S.referredBy.TryGetValue(businessId, out var id) ? sim.GetCharacter(id) : null;

        /// <summary>The player was hired: the friend who vouched is thanked, and stays answerable for a while.</summary>
        public void OnHired(string businessId)
        {
            var friend = Referrer(businessId);
            S.vouchedBy = "";
            if (businessId != null) { MathUtil.Drop(ref S.referrals, businessId); MathUtil.Drop(ref S.referredBy, businessId); }
            if (friend == null || !friend.alive) return;
            S.vouchedBy = friend.id;
            S.vouchedDay = sim.Today;
            sim.npcs.Remember(friend, "você aceitou a vaga que eu indiquei", 3f);
            sim.relationships.Nudge(friend, 2f);
        }

        /// <summary>The player lost or left the job: within a year of being vouched for, the friend is the one left looking bad.</summary>
        public void OnJobEnded(bool fired)
        {
            var friend = sim.GetCharacter(S.vouchedBy);
            bool recent = sim.Today - S.vouchedDay < VouchDays;
            S.vouchedBy = "";
            if (friend == null || !friend.alive || !recent) return;
            if (fired)
            {
                sim.npcs.Remember(friend, "indiquei você e você foi demitido", -8f);
                sim.Log(LogKind.Social, friend.firstName + " tinha indicado você para a vaga e ficou em má situação com a sua demissão.", true);
            }
            else sim.npcs.Remember(friend, "indiquei você e você largou o emprego", -4f);
        }

        // ------------------------------------------------------------------ grudges

        public float Grudge(CharacterState npc) => npc?.mind != null ? npc.mind.grudge : 0f;
        public bool Holds(CharacterState npc) => Grudge(npc) >= GrudgeHolds;
        public bool HoldsDeep(CharacterState npc) => Grudge(npc) >= GrudgeDeep;

        /// <summary>Something the player did hurt this person. Kind people shrug off more; the others keep count.</summary>
        public void Hurt(CharacterState npc, float impact, string what)
        {
            if (npc == null || !npc.alive || npc.mind == null || impact <= 0) return;
            var mind = npc.mind;
            bool held = mind.grudge >= GrudgeHolds;
            mind.grudge = Math.Min(GrudgeMax, mind.grudge + impact * (1.7f - npc.personality.kindness));
            mind.grudgeDay = sim.Today;
            if (!string.IsNullOrEmpty(what)) mind.grudgeText = what;
            if (!held && mind.grudge >= GrudgeHolds)
                sim.Log(LogKind.Social, npc.firstName + " ficou com mágoa de você" + (mind.grudgeText != "" ? ": " + mind.grudgeText : "") + ".", true);
        }

        void Ease(CharacterState npc, float amount)
        {
            var mind = npc?.mind;
            if (mind == null || mind.grudge <= 0) return;
            mind.grudge = Math.Max(0f, mind.grudge - amount);
            if (mind.grudge < GrudgeHolds) mind.gossiped = false;
            if (mind.grudge <= 0) mind.grudgeText = "";
        }

        /// <summary>While a person is hurt, kindness from the player counts for half: they are not ready to be won back.</summary>
        public float Damp(CharacterState npc, float delta) => delta > 0 && Holds(npc) ? delta * 0.5f : delta;

        /// <summary>Every week grudges cool down by themselves (slowly for those who are not forgiving) and hurt people talk.</summary>
        public void WeekTick(long day)
        {
            if (P == null || !P.alive) return;
            foreach (var r in P.relationships.ToArray())
            {
                var npc = sim.GetCharacter(r.otherId);
                var mind = npc?.mind;
                if (npc == null || !npc.alive || mind == null) continue;
                if (mind.grudge > 0)
                {
                    if (mind.grudge >= GrudgeGossip && !mind.gossiped && npc.AgeYears(day) >= 8) Gossip(npc, false);
                    Ease(npc, 2f + npc.personality.kindness * 4f);
                }
                else if (r.affinity >= 70 && sim.npcs.MemoryBalance(npc) >= 12f && day - mind.praiseDay >= GameCalendar.DaysPerYear
                         && npc.personality.extroversion >= 0.45f && npc.AgeYears(day) >= 8)
                {
                    mind.praiseDay = day;
                    Gossip(npc, true);
                }
            }
        }

        /// <summary>
        /// The person talks about the player to their friends. Those who also know the player think a little less (or
        /// more) of them, and so does the neighbourhood: this is how a reputation is made by how people are treated.
        /// </summary>
        void Gossip(CharacterState npc, bool good)
        {
            var mind = npc.mind;
            if (!good) mind.gossiped = true;
            int reached = 0;
            foreach (var friend in sim.npcs.FriendsOf(npc))
            {
                var rel = P.GetRelationship(friend.id);
                if (rel == null || RelationshipSystem.IsFamily(rel.kind)) continue;
                sim.relationships.Nudge(friend, good ? 1.5f : -2.5f);
                reached++;
            }
            float weight = 0.4f + 0.2f * Math.Min(3, reached);
            P.attr.Add("reputation", good ? weight * 0.6f : -weight);
            if (good) sim.Log(LogKind.Social, npc.firstName + " anda falando bem de você por aí.", false);
            else sim.Log(LogKind.Social, npc.firstName + " anda contando para os outros o que aconteceu entre vocês" + (reached > 0 ? ". Alguns amigos em comum ficaram do lado dele(a)." : "."), true);
        }

        public bool CanApologize(CharacterState npc, out string reason)
        {
            reason = "";
            if (!Holds(npc)) { reason = "Não há mágoa entre vocês"; return false; }
            if (S.lastApology.TryGetValue(npc.id, out long last) && sim.Today - last < ApologyCooldownDays) { reason = "Dê um tempo antes de tentar de novo"; return false; }
            return true;
        }

        /// <summary>How likely the person is to accept an apology now (0..1).</summary>
        public float ApologyChance(CharacterState npc, ItemDef gift = null)
        {
            var mind = npc.mind;
            float weeks = Math.Max(0, sim.Today - mind.grudgeDay) / (float)GameCalendar.DaysPerWeek;
            float chance = 0.30f + npc.personality.kindness * 0.35f + (P.attr.communication + P.attr.charisma) / 400f
                         + Math.Min(0.2f, weeks * 0.05f) - mind.grudge / 150f;
            if (gift != null) chance += Feeling(npc, gift.gift) > 0 ? 0.25f : Feeling(npc, gift.gift) < 0 ? 0f : 0.12f;
            return MathUtil.Clamp(chance, 0.05f, 0.95f);
        }

        public ActionResult Apologize(CharacterState npc, ItemDef gift = null)
        {
            if (npc == null || !npc.alive) return ActionResult.Fail("Não foi possível.");
            if (!CanApologize(npc, out string reason)) return ActionResult.Fail(reason + ".");
            if (gift != null && !P.HasItem(gift.id)) gift = null;
            var snap = Snapshot.Take(sim);
            S.lastApology[npc.id] = sim.Today;
            float chance = ApologyChance(npc, gift);
            if (gift != null) P.items[gift.id] = P.ItemCount(gift.id) - 1;
            string msg;
            if (sim.Rng.Value() < chance)
            {
                Ease(npc, GrudgeMax);
                sim.relationships.Converse(npc, 4f + (gift != null ? GiftValue(npc, gift) * 0.4f : 0f), "você pediu desculpas de verdade");
                P.attr.Add("communication", 0.2f);
                P.needs.Add("stress", -6);
                msg = npc.firstName + " ouviu até o fim e aceitou suas desculpas. \"Vamos deixar isso para trás.\"";
                sim.Log(LogKind.Social, "Você e " + npc.firstName + " fizeram as pazes.", true);
            }
            else
            {
                Ease(npc, npc.mind.grudge * 0.15f);
                P.needs.Add("stress", 4);
                msg = npc.firstName + ": \"Ainda não estou pronto(a) para falar sobre isso.\"";
            }
            sim.time.Advance(15, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
            var res = ActionResult.Ok(msg);
            res.deltas = snap.Diff(sim, 4);
            return res;
        }

        // ------------------------------------------------------------------ what the player can do with a person

        public void CollectActions(CharacterState npc, List<InteractionOption> into)
        {
            if (npc == null || !npc.alive) return;
            var gifts = Gifts();
            if (Holds(npc))
            {
                bool can = CanApologize(npc, out string why);
                var say = new InteractionOption
                {
                    id = "apologize", label = "Pedir desculpas", progressVerb = "Conversando", enabled = can,
                    detail = can ? "15 min · " + ChanceWord(ApologyChance(npc)) : why,
                    execute = () => Apologize(npc)
                };
                into.Add(say);
                if (can)
                    foreach (var g in gifts)
                    {
                        var item = g;
                        into.Add(new InteractionOption
                        {
                            id = "apologize_" + item.id, label = "Pedir desculpas com " + item.name.ToLowerInvariant(), progressVerb = "Conversando",
                            detail = "15 min · " + ChanceWord(ApologyChance(npc, item)), execute = () => Apologize(npc, item)
                        });
                    }
                return;
            }
            foreach (var g in gifts)
            {
                var item = g;
                int known = Knows(npc, item.gift) ? Feeling(npc, item.gift) : 0;
                into.Add(new InteractionOption
                {
                    id = "gift_" + item.id, label = "Dar " + item.name.ToLowerInvariant(), progressVerb = "Entregando",
                    detail = known > 0 ? "5 min · " + npc.firstName + " adora" : known < 0 ? "5 min · " + npc.firstName + " não gosta" : "5 min",
                    execute = () => Give(npc, item)
                });
            }
        }

        static string ChanceWord(float chance) => chance >= 0.7f ? "boa chance" : chance >= 0.4f ? "chance razoável" : "chance pequena";

        /// <summary>Rows for the page of a person: what the player knows about their tastes and whether they are hurt.</summary>
        public void AddTo(UiPage page, CharacterState npc)
        {
            if (npc == null || !npc.alive) return;
            var tastes = TastesOf(npc);
            if (tastes.Length > 0)
            {
                page.Header("Gostos");
                int shown = 0;
                foreach (var t in tastes)
                {
                    if (!Knows(npc, t.id)) continue;
                    page.Row(Feeling(npc, t.id) > 0 ? "Adora" : "Não gosta de", t.name);
                    shown++;
                }
                if (shown < tastes.Length) page.Text(shown == 0 ? "Você ainda não sabe do que " + npc.firstName + " gosta. Conversando, saindo junto e dando presentes você descobre." : "Ainda há o que descobrir sobre " + npc.firstName + ".");
            }
            if (Holds(npc))
            {
                page.Header("Mágoa");
                page.Row(HoldsDeep(npc) ? "Não quer ver você" : "Está magoado(a) com você", "", npc.mind.grudgeText);
                page.Text("Um pedido de desculpas sincero resolve mais rápido do que o tempo.");
            }
        }
    }
}
