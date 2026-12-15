using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Social life among the neighbours themselves. Ties live in <see cref="CharacterState.relationships"/> (the same
    /// structure the player uses) and are kept symmetric. Once a month of life (three times per season) people meet someone new around them, existing
    /// ties drift towards how well the two get along, and now and then something worth telling happens: a new
    /// friendship, a falling-out, a reconciliation, a friend helping another through a hard month.
    /// Friends are who NPCs arrange to meet in their daily plans; rivals never do.
    /// </summary>
    public partial class NpcSystem
    {
        /// <summary>Most non-family ties an NPC keeps track of.</summary>
        public const int MaxTies = 8;

        /// <summary>True while the initial society is being seeded: ties form without making news.</summary>
        bool quietSocial;

        static bool IsSocialKind(RelationKind k) =>
            !RelationshipSystem.IsFamily(k) && k != RelationKind.Partner && k != RelationKind.Spouse && k != RelationKind.Boss;

        int SocialTieCount(CharacterState c)
        {
            int n = 0;
            foreach (var r in c.relationships)
                if (IsSocialKind(r.kind) && r.otherId != sim.state.playerId) n++;
            return n;
        }

        float PlayerAffinity(CharacterState c)
        {
            var r = sim.Player?.GetRelationship(c.id);
            return r != null ? r.affinity : 0f;
        }

        /// <summary>0..1: how well two people get along. Part personality, part a chemistry that belongs to the pair.</summary>
        float Compatibility(CharacterState a, CharacterState b)
        {
            float chemistry = Rng.Hash01(PairKey(a, b), 777);
            float v = 0.25f + 0.35f * (1f - Math.Abs(a.personality.extroversion - b.personality.extroversion))
                      + 0.2f * (a.personality.kindness + b.personality.kindness) * 0.5f + 0.4f * (chemistry - 0.5f);
            return MathUtil.Clamp01(v);
        }

        bool SameWorkplace(CharacterState a, CharacterState b) =>
            a.job != null && b.job != null && a.job.businessId != "" && a.job.businessId == b.job.businessId;

        /// <summary>Ambitious colleagues in the same profession compete for the same promotion.</summary>
        bool Competing(CharacterState a, CharacterState b) =>
            SameWorkplace(a, b) && a.job.professionId == b.job.professionId && a.personality.ambition > 0.6f && b.personality.ambition > 0.6f;

        bool Schoolmates(int ageA, int ageB) => ageA >= 6 && ageA < 18 && ageB >= 6 && ageB < 18 && Math.Abs(ageA - ageB) <= 3;

        /// <summary>Do their lives cross regularly (work, school, street)?</summary>
        bool SharedContext(CharacterState a, CharacterState b, long day)
        {
            if (SameWorkplace(a, b)) return true;
            if (Schoolmates(a.AgeYears(day), b.AgeYears(day))) return true;
            return a.homePlaceId != b.homePlaceId && IsOnMap(a.homePlaceId) && IsOnMap(b.homePlaceId);
        }

        RelationKind BaseKind(CharacterState a, CharacterState b, long day)
        {
            if (SameWorkplace(a, b)) return RelationKind.Coworker;
            if (Schoolmates(a.AgeYears(day), b.AgeYears(day))) return RelationKind.Classmate;
            if (IsOnMap(a.homePlaceId) && IsOnMap(b.homePlaceId)) return RelationKind.Neighbor;
            return RelationKind.Acquaintance;
        }

        void AddHistory(CharacterState c, string text)
        {
            c.history.Add(new HistoryEntry { day = sim.Today, text = text });
            if (c.history.Count > 30) c.history.RemoveAt(0);
        }

        /// <summary>
        /// Something happened between two NPCs. Both remember it; the player hears about it from whichever of the two
        /// they are closer to, and not too often from the same person.
        /// </summary>
        void SocialNews(CharacterState a, CharacterState b, string verb, long day, bool tell = true)
        {
            if (quietSocial) return;
            var teller = PlayerAffinity(a) >= PlayerAffinity(b) ? a : b;
            var other = teller == a ? b : a;
            var mind = EnsureMind(teller, day);
            if (tell && day - mind.lastNewsDay >= 2 * GameCalendar.DaysPerSeason)
            {
                mind.lastNewsDay = day;
                Notable(teller, verb + " " + other.firstName);
            }
            else AddHistory(teller, verb + " " + other.firstName);
            AddHistory(other, verb + " " + teller.firstName);
        }

        void RemoveTie(CharacterState a, CharacterState b)
        {
            var ra = a.GetRelationship(b.id);
            if (ra != null) a.relationships.Remove(ra);
            var rb = b.GetRelationship(a.id);
            if (rb != null) b.relationships.Remove(rb);
        }

        void SocialTick(long day)
        {
            var chars = sim.state.characters;
            int count = chars.Count;
            var rng = sim.Rng;

            // 1. Existing ties drift, break and mend.
            for (int i = 0; i < count; i++)
            {
                var c = chars[i];
                if (IsPlayer(c) || !c.alive) continue;
                for (int k = c.relationships.Count - 1; k >= 0; k--)
                {
                    if (k >= c.relationships.Count) continue;
                    var r = c.relationships[k];
                    if (!IsSocialKind(r.kind)) continue;
                    var o = sim.GetCharacter(r.otherId);
                    if (o == null || IsPlayer(o)) continue;
                    if (!o.alive) { c.relationships.RemoveAt(k); continue; }
                    var back = o.GetRelationship(c.id);
                    if (back != null && string.CompareOrdinal(c.id, o.id) > 0) continue;   // each pair once, from the lower id
                    if (back == null)
                    {
                        sim.relationships.Link(o, c, r.kind, r.kind, r.affinity);
                        back = o.GetRelationship(c.id);
                    }
                    if (!IsSocialKind(back.kind)) continue;
                    EvolveTie(c, o, r, back, day);
                }
            }

            // 2. Meeting someone new at work, at school or on the street.
            for (int i = 0; i < count; i++)
            {
                var c = chars[i];
                if (IsPlayer(c) || !c.alive) continue;
                int age = c.AgeYears(day);
                if (age < 6 || !rng.Chance((0.06f + 0.14f * c.personality.extroversion) * (quietSocial ? 3f : 1f))) continue;
                if (SocialTieCount(c) >= MaxTies && !DropWeakestTie(c)) continue;
                var o = SomeoneAround(c, age, day);
                if (o == null) continue;
                var kind = BaseKind(c, o, day);
                sim.relationships.Link(c, o, kind, kind, 26f + Compatibility(c, o) * 16f + rng.Noise(5f));
            }

            if (!quietSocial) FriendsInNeed(day);
        }

        void EvolveTie(CharacterState a, CharacterState b, Relationship ra, Relationship rb, long day)
        {
            var rng = sim.Rng;
            float aff = (ra.affinity + rb.affinity) * 0.5f;
            bool together = SharedContext(a, b, day);
            bool competing = Competing(a, b);
            float target = 22f + 55f * Compatibility(a, b) + (together ? 8f : 0f) - (competing ? 22f : 0f);
            if (a.needs.happiness < 35 || b.needs.happiness < 35) target -= 4f;   // hard times strain friendships
            aff += (target - aff) * 0.07f + rng.Noise(3.5f);
            float kindness = (a.personality.kindness + b.personality.kindness) * 0.5f;
            if (rng.Chance(0.006f + (1f - kindness) * 0.02f + (competing ? 0.02f : 0f))) aff -= rng.Range(10f, 24f);   // an argument
            else if (rng.Chance(0.012f + 0.02f * kindness)) aff += rng.Range(6f, 12f);                                  // a favour
            aff = MathUtil.Clamp100(aff);

            var old = ra.kind;
            var kind = old;
            bool wasFriend = old == RelationKind.Friend || old == RelationKind.BestFriend;
            if (aff >= 85) kind = RelationKind.BestFriend;
            else if (aff >= 55) kind = old == RelationKind.BestFriend && aff >= 75 ? RelationKind.BestFriend : RelationKind.Friend;
            else if (aff <= 12) kind = RelationKind.Rival;
            else if (wasFriend) kind = aff < 42 ? BaseKind(a, b, day) : RelationKind.Friend;
            else if (old == RelationKind.Rival) kind = aff > 28 ? BaseKind(a, b, day) : RelationKind.Rival;
            else kind = BaseKind(a, b, day);

            ra.affinity = rb.affinity = aff;
            ra.kind = rb.kind = kind;
            ra.lastDay = rb.lastDay = day;

            if (kind != old)
            {
                bool isFriend = kind == RelationKind.Friend || kind == RelationKind.BestFriend;
                if (kind == RelationKind.BestFriend) SocialNews(a, b, "ficou inseparável de", day);
                else if (isFriend && !wasFriend) { SocialNews(a, b, "fez amizade com", day); Cheer(a, b, 4, day); }
                else if (kind == RelationKind.Rival) { SocialNews(a, b, "brigou feio com", day); Cheer(a, b, -6, day); }
                else if (old == RelationKind.Rival) { SocialNews(a, b, "fez as pazes com", day); Cheer(a, b, 4, day); }
                else if (wasFriend && !isFriend) SocialNews(a, b, "se afastou de", day, false);
            }
            // People who neither like nor dislike each other and no longer cross paths lose touch.
            else if (!together && !wasFriend && kind != RelationKind.Rival && aff < 45 && rng.Chance(0.04f)) RemoveTie(a, b);
        }

        void Cheer(CharacterState a, CharacterState b, float mood, long day)
        {
            if (quietSocial) return;
            EnsureMind(a, day).moodPending += mood;
            EnsureMind(b, day).moodPending += mood;
        }

        /// <summary>Makes room for a new acquaintance by forgetting the weakest tie that is neither friendship nor feud.</summary>
        bool DropWeakestTie(CharacterState c)
        {
            Relationship weakest = null;
            foreach (var r in c.relationships)
            {
                if (!IsSocialKind(r.kind) || r.otherId == sim.state.playerId) continue;
                if (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend || r.kind == RelationKind.Rival) continue;
                if (weakest == null || r.affinity < weakest.affinity) weakest = r;
            }
            if (weakest == null) return false;
            var o = sim.GetCharacter(weakest.otherId);
            if (o != null) RemoveTie(c, o); else c.relationships.Remove(weakest);
            return true;
        }

        /// <summary>Someone the NPC could plausibly get to know this month: a colleague, a schoolmate, a neighbour, a friend of a friend.</summary>
        CharacterState SomeoneAround(CharacterState c, int age, long day)
        {
            var chars = sim.state.characters;
            var rng = sim.Rng;
            bool minor = age < 18;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var o = chars[rng.Range(0, chars.Count)];
                if (o == c || IsPlayer(o) || !o.alive || o.householdId == c.householdId || c.GetRelationship(o.id) != null) continue;
                int oa = o.AgeYears(day);
                if (oa < 6 || (oa < 18) != minor || SocialTieCount(o) >= MaxTies) continue;
                if (minor ? Math.Abs(oa - age) > 3 : Math.Abs(oa - age) > 25) continue;
                if (SharedContext(c, o, day)) return o;
                // A friend of a friend, or (less often) someone met by chance.
                foreach (var r in c.relationships)
                    if ((r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) && o.GetRelationship(r.otherId) != null) return o;
                if (rng.Chance(0.2f)) return o;
            }
            return null;
        }

        /// <summary>Now and then a friend with money to spare helps a friend whose bills are overdue. A real transfer between households.</summary>
        void FriendsInNeed(long day)
        {
            var rng = sim.Rng;
            string playerAccount = PlayerAccountId;
            double reserve = sim.economy.Price(HouseholdReserve);
            foreach (var needy in sim.state.households)
            {
                if (needy.debt <= 0 || needy.accountId == playerAccount || !rng.Chance(0.25f)) continue;
                CharacterState helper = null, helped = null;
                float best = 60f;
                foreach (var id in needy.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m == null || !m.alive || IsPlayer(m)) continue;
                    foreach (var r in m.relationships)
                    {
                        if ((r.kind != RelationKind.Friend && r.kind != RelationKind.BestFriend) || r.affinity < best) continue;
                        var o = sim.GetCharacter(r.otherId);
                        if (o == null || !o.alive || IsPlayer(o) || o.householdId == needy.id || o.accountId == playerAccount) continue;
                        var acc = sim.AccountOf(o);
                        if (acc == null || acc.balance < reserve * 3) continue;
                        best = r.affinity; helper = o; helped = m;
                    }
                }
                if (helper == null) continue;
                double amount = Math.Min(sim.economy.Price(40), needy.debt);
                if (sim.economy.TransferUpTo(helper.accountId, needy.accountId, amount, "Ajuda de " + helper.firstName) <= 0) continue;
                var tie = helper.GetRelationship(helped.id);
                var back = helped.GetRelationship(helper.id);
                if (tie != null && back != null) tie.affinity = back.affinity = MathUtil.Clamp100(tie.affinity + 8f);
                EnsureMind(helped, day).moodPending += 6;
                string gave = "ajudou " + helped.firstName + " num aperto de dinheiro", got = "recebeu uma ajuda de " + helper.firstName + " numa semana difícil";
                if (PlayerAffinity(helper) >= PlayerAffinity(helped)) { Notable(helper, gave); AddHistory(helped, got); }
                else { Notable(helped, got); AddHistory(helper, gave); }
            }
        }

        /// <summary>
        /// Gives a brand-new world its starting society: everyone gets a mind, people who share a workplace, a school
        /// or a street already know each other, and the households start the week with pocket money.
        /// </summary>
        public void SeedSociety(long day)
        {
            foreach (var c in sim.state.characters)
                if (!IsPlayer(c) && c.alive) EnsureMind(c, day);
            quietSocial = true;
            for (int round = 0; round < 14; round++) SocialTick(day);
            quietSocial = false;
            RefreshPockets();
        }
    }
}
