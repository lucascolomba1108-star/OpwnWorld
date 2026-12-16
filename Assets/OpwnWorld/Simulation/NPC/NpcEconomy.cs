using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Money in the neighbours' daily lives. NPCs share their household's account, so everything here is a real
    /// transfer out of it (or a move between its balance and its savings): lunches and purchases seen in the daily
    /// plans are charged to the businesses where they happened, within a weekly pocket budget; savers put money
    /// aside and spend it on what they were saving for. Nothing is created or destroyed.
    /// </summary>
    public partial class NpcSystem
    {
        /// <summary>Cash every household keeps untouched (at price index 1), the same cushion the weekly bills respect.</summary>
        const float HouseholdReserve = EconomySystem.HouseholdReserve;

        string PlayerAccountId => sim.GetCharacter(sim.state.playerId)?.accountId;

        double HouseholdWealth(CharacterState c)
        {
            var acc = sim.AccountOf(c);
            return acc == null || acc.id == PlayerAccountId ? 0 : acc.balance + acc.savings;
        }

        static void Deposit(AccountState acc, double amount)
        {
            amount = Math.Floor(Math.Min(amount, acc.balance));
            if (amount <= 0) return;
            acc.balance = MathUtil.Round2(acc.balance - amount);
            acc.savings = MathUtil.Round2(acc.savings + amount);
        }

        /// <summary>Moves a share of the savings back to the current balance.</summary>
        static void ReleaseSavings(AccountState acc, float share)
        {
            if (acc == null || acc.savings <= 0) return;
            double amount = share >= 1f ? acc.savings : Math.Min(acc.savings, Math.Ceiling(acc.savings * share));
            acc.savings = MathUtil.Round2(acc.savings - amount);
            acc.balance = MathUtil.Round2(acc.balance + amount);
        }

        /// <summary>The NPC's household pays a business (or the outside economy when the place has none). All or nothing.</summary>
        bool PayFromHousehold(CharacterState c, double amount, string placeId, string memo)
        {
            if (c.accountId == null || c.accountId == PlayerAccountId) return false;
            var biz = sim.BusinessAt(placeId);
            if (!sim.economy.Transfer(c.accountId, biz != null ? biz.accountId : sim.state.economy.worldAccountId, amount, memo)) return false;
            if (biz != null) biz.weekRevenue += MathUtil.Round2(amount);
            return true;
        }

        /// <summary>Savings that let a planner retire early (at price index 1; a stock sized for the short year).</summary>
        const float RetirementCushion = 250;

        bool HasRetirementCushion(CharacterState c)
        {
            var acc = sim.AccountOf(c);
            return acc != null && acc.savings >= sim.economy.Price(RetirementCushion);
        }

        // ------------------------------------------------------------------ daily: pay for what the plans showed

        struct Charge
        {
            public HouseholdState household;
            public string placeId;
            public float cost;
            public bool meal;
        }

        readonly List<Charge> charges = new List<Charge>();

        /// <summary>
        /// Charges the paid outings of a finished day (lunch out, snacks, shop purchases) to each household, as
        /// transfers to the businesses where they took place. Runs once per day, right after midnight.
        /// </summary>
        void SettleDay(long day)
        {
            var world = sim.state.npcWorld;
            if (world.settledDay >= day) return;
            world.settledDay = day;
            charges.Clear();
            var chars = sim.state.characters;
            double cheapest = sim.economy.Price(Math.Min(Places.snack, BaseMarketExtra));
            // First read every plan, then move money: a payment must not change what a relative's plan was.
            for (int i = 0; i < chars.Count; i++)
            {
                var c = chars[i];
                if (!c.alive || IsPlayer(c) || c.AgeYears(day) < PayingAge) continue;
                var h = sim.HouseholdOf(c);
                if (h == null || h.pocket < cheapest) continue;
                Build(c, day, scratchPlan);
                for (int s = 0; s < scratchPlan.count; s++)
                {
                    var seg = scratchPlan.segments[s];
                    if (seg.cost > 0) charges.Add(new Charge { household = h, placeId = seg.placeId, cost = seg.cost, meal = seg.activity == NpcActivity.EatOut });
                }
            }
            string playerAccount = PlayerAccountId;
            foreach (var ch in charges)
            {
                var h = ch.household;
                if (h.accountId == playerAccount) continue;
                double amount = Math.Min(ch.cost, h.pocket);
                if (amount < 0.01) continue;
                var biz = sim.BusinessAt(ch.placeId);
                double paid = sim.economy.TransferUpTo(h.accountId, biz != null ? biz.accountId : sim.state.economy.worldAccountId, amount, ch.meal ? "Refeição fora" : "Compras");
                if (paid <= 0) continue;
                h.pocket = Math.Max(0, MathUtil.Round2(h.pocket - paid));
                if (biz != null) biz.weekRevenue += paid;
            }
        }

        // ------------------------------------------------------------------ once per season: pocket money, savings, big purchases

        /// <summary>
        /// Sets every household's pocket money for the week from what is left above its reserve. Balances are smaller in
        /// the short year (a twelfth) while weekly spending is a quarter of a month's, so the share taken is three times the
        /// former monthly one; the cap is a week of outings per person.
        /// </summary>
        void RefreshPockets()
        {
            string playerAccount = PlayerAccountId;
            double reserve = sim.economy.Price(HouseholdReserve);
            long day = sim.Today;
            foreach (var h in sim.state.households)
            {
                h.pocket = 0;
                if (h.accountId == playerAccount || h.debt > 0) continue;
                var acc = sim.GetAccount(h.accountId);
                if (acc == null) continue;
                int living = 0, adults = 0;
                float ext = 0;
                bool saving = false;
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m == null || !m.alive || IsPlayer(m)) continue;
                    living++;
                    if (m.AgeYears(day) < 18) continue;
                    adults++;
                    ext += m.personality.extroversion;
                    if (Frugal(m)) saving = true;
                }
                if (living == 0) continue;
                float share = Math.Min(1f, (saving ? 0.12f : 0.22f + 0.16f * (adults > 0 ? ext / adults : 0.5f)) * GameCalendar.MonthsPerSeason);
                double surplus = Math.Max(0, acc.balance - reserve);
                h.pocket = MathUtil.Round2(Math.Min(surplus * share, sim.economy.Price(PocketPerPerson) * living));
            }
        }

        /// <summary>Most a household spends per person and week on outings (at price index 1).</summary>
        const float PocketPerPerson = 55;

        void HouseholdTick(long day)
        {
            RefreshPockets();
            string playerAccount = PlayerAccountId;
            double reserve = sim.economy.Price(HouseholdReserve);
            var households = sim.state.households;
            int count = households.Count;
            for (int i = 0; i < count; i++)
            {
                var h = households[i];
                if (h.accountId == playerAccount) continue;
                var acc = sim.GetAccount(h.accountId);
                if (acc == null) continue;

                // The adult whose plans guide the household's savings, if any.
                CharacterState saver = null;
                bool anyone = false;
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m == null || !m.alive || IsPlayer(m)) continue;
                    anyone = true;
                    if (saver == null && m.AgeYears(day) >= 18 && Frugal(m)) saver = m;
                }
                if (!anyone) continue;

                if (h.debt > 0)
                {
                    // Overdue bills come first: savings are broken into.
                    if (acc.savings > 0) ReleaseSavings(acc, (float)Math.Min(1.0, (h.debt + reserve) / acc.savings));
                    continue;
                }
                if (saver == null)
                {
                    ReleaseSavings(acc, 0.15f);   // nobody is saving for anything any more: the money goes back into circulation
                    continue;
                }

                var mind = saver.mind;
                double target = SavingsTarget(saver, mind);
                double spare = Math.Max(0, acc.balance - reserve - h.pocket);
                if (acc.savings < target) Deposit(acc, Math.Min(target - acc.savings, spare * 0.5));
                if (acc.savings + 0.5 < target) continue;

                int age = saver.AgeYears(day);
                if (mind.goal == NpcGoals.Save && sim.content.items.TryGetValue(mind.goalItem, out var item))
                {
                    ReleaseSavings(acc, 1f);
                    string shop = ShopSelling(item.category, IsOnMap(h.homePlaceId));
                    if (PayFromHousehold(saver, sim.economy.Price(item.price), shop, "Compra: " + item.name))
                    {
                        h.upgrades.Add(item.id);
                        Notable(saver, "juntou dinheiro e conseguiu comprar: " + item.name);
                        Achieve(saver, mind, age, day);
                    }
                }
                else if (mind.goal == NpcGoals.Move)
                {
                    string home = EmptyHome();
                    if (home == null || !sim.content.places.TryGetValue(home, out var place)) continue;
                    ReleaseSavings(acc, 1f);
                    if (!PayFromHousehold(saver, sim.economy.Price(place.rent) * 2, PickPlace("realestate", false, 0), "Caução e aluguel: " + place.name)) continue;
                    MoveHousehold(h, place);
                    Notable(saver, "se mudou com a família para " + place.name);
                    sim.Log(LogKind.Life, "Gente nova no bairro: a " + h.name + " se mudou para " + place.name + ".", true);
                    Achieve(saver, mind, age, day);
                }
            }
        }

        double SavingsTarget(CharacterState saver, NpcMind mind)
        {
            if (mind.goal == NpcGoals.Save && sim.content.items.TryGetValue(mind.goalItem, out var item)) return sim.economy.Price(item.price);
            if (mind.goal == NpcGoals.Move) return sim.economy.Price(135);
            return sim.economy.Price(500);
        }

        /// <summary>A shop that sells a given item category, preferably on the household's side of town.</summary>
        string ShopSelling(string category, bool preferOnMap)
        {
            string fallback = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || !type.sells.Contains(category)) continue;
                if (IsOnMap(b.placeId) == preferOnMap) return b.placeId;
                if (fallback == null) fallback = b.placeId;
            }
            return fallback;
        }

        // ------------------------------------------------------------------ moving house

        void MoveMember(CharacterState c, HouseholdState from, HouseholdState to)
        {
            from?.memberIds.Remove(c.id);
            if (!to.memberIds.Contains(c.id)) to.memberIds.Add(c.id);
            c.householdId = to.id;
            c.homePlaceId = to.homePlaceId;
            c.accountId = to.accountId;
            // Nobody keeps a job in a city they no longer live in: the commute would be a trip every day.
            if (c.job != null && !IsPlayer(c))
            {
                var b = sim.GetBusiness(c.job.businessId);
                string works = b != null ? CityOf(b.placeId) : null, lives = CityOf(c.homePlaceId);
                if (works != null && lives != null && works != lives) sim.career.Quit(c);
            }
        }

        void MoveHousehold(HouseholdState h, PlaceDef place)
        {
            h.homePlaceId = place.id;
            h.rent = place.rent;
            h.upgrades.Clear();
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m != null) m.homePlaceId = place.id;
            }
        }

        /// <summary>Moves a parent and the under-age children who live with them.</summary>
        void MoveWithChildren(CharacterState c, HouseholdState from, HouseholdState to, long day)
        {
            foreach (var r in c.relationships.ToArray())
            {
                if (r.kind != RelationKind.Child) continue;
                var kid = sim.GetCharacter(r.otherId);
                if (kid != null && kid.alive && !IsPlayer(kid) && kid.householdId == from.id && kid.AgeYears(day) < 18) MoveMember(kid, from, to);
            }
            MoveMember(c, from, to);
        }

        bool HasOtherAdult(HouseholdState h, CharacterState c, long day)
        {
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m != null && m != c && m.alive && m.AgeYears(day) >= 18) return true;
            }
            return false;
        }

        /// <summary>
        /// Newlyweds end up under one roof. Someone who still lives with relatives moves in with the spouse; when both
        /// do, the couple starts a household of its own, in an empty house of the neighbourhood when there is one,
        /// with a little help from both families. Two people who each run a home keep them.
        /// The player's household is never joined or dissolved.
        /// </summary>
        void MoveInTogether(CharacterState a, CharacterState b, long day)
        {
            var ha = sim.HouseholdOf(a);
            var hb = sim.HouseholdOf(b);
            if (ha == null || hb == null || ha == hb) return;
            var p = sim.Player;
            bool aLeaves = HasOtherAdult(ha, a, day), bLeaves = HasOtherAdult(hb, b, day);
            bool aHostable = p == null || (ha.id != p.householdId && ha.accountId != p.accountId);
            bool bHostable = p == null || (hb.id != p.householdId && hb.accountId != p.accountId);
            if (aLeaves && bLeaves)
            {
                string home = EmptyHome() ?? ElsewhereHome();
                if (!sim.content.places.TryGetValue(home, out var place)) return;
                var hh = new HouseholdState { id = sim.NewId("hh"), name = "Família " + a.lastName, homePlaceId = home, rent = place.rent, foodStock = 20 };
                hh.accountId = sim.economy.CreateAccount("household", hh.id, hh.name, 0).id;
                sim.Register(hh);
                foreach (var parents in new[] { ha, hb })
                {
                    if (parents.accountId == p?.accountId) continue;
                    var acc = sim.GetAccount(parents.accountId);
                    if (acc == null) continue;
                    double gift = Math.Min(sim.economy.Price(65), Math.Max(0, acc.balance - sim.economy.Price(HouseholdReserve)) * 0.25);
                    sim.economy.TransferUpTo(parents.accountId, hh.accountId, gift, "Ajuda para o casal");
                }
                MoveWithChildren(a, ha, hh, day);
                MoveWithChildren(b, hb, hh, day);
                if (!place.offMap)
                    sim.Log(LogKind.Life, "Gente nova no bairro: " + a.firstName + " e " + b.firstName + " se casaram e foram morar em " + place.name + ".", true);
            }
            else if (aLeaves && bHostable && LivingMembers(hb) < 5) MoveWithChildren(a, ha, hb, day);
            else if (bLeaves && aHostable && LivingMembers(ha) < 5) MoveWithChildren(b, hb, ha, day);
        }
    }
}
