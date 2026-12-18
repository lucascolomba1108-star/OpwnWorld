using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Somebody the game can go on as, after the life being played has ended.</summary>
    public class Successor
    {
        public CharacterState who;
        public string relation = "";
        public string detail = "";
        public bool possible;
        public string reason = "";
    }

    /// <summary>
    /// The next generation: when a life ends, the game can go on as a child, a grandchild or a great-grandchild, in the
    /// same city, with the same people, with what was left to them and with the name the family made.
    /// </summary>
    public partial class KinSystem
    {
        public const int MinSuccessorAge = 6;      // the age at which a life can be played: school has begun
        public const float LegacyShare = 0.25f;    // how much of what a parent was shows in the child

        /// <summary>Descendants of the player, the nearest generation first and the oldest first within it.</summary>
        public List<Successor> Successors()
        {
            var list = new List<Successor>();
            var seen = new HashSet<string> { P.id };
            var level = new List<CharacterState> { P };
            string[] he = { "Filho", "Neto", "Bisneto" }, she = { "Filha", "Neta", "Bisneta" };
            long day = sim.Today;
            for (int depth = 0; depth < he.Length && level.Count > 0; depth++)
            {
                var next = new List<CharacterState>();
                foreach (var parent in level)
                    foreach (var r in parent.relationships)
                    {
                        if (r.kind != RelationKind.Child) continue;
                        var c = sim.GetCharacter(r.otherId);
                        if (c != null && seen.Add(c.id)) next.Add(c);
                    }
                next.Sort((a, b) => a.birthDay != b.birthDay ? a.birthDay.CompareTo(b.birthDay) : string.CompareOrdinal(a.id, b.id));
                foreach (var c in next)
                {
                    if (!c.alive) continue;
                    int age = c.AgeYears(day);
                    var s = new Successor { who = c, relation = c.gender == Gender.Female ? she[depth] : he[depth] };
                    s.detail = age + (age == 1 ? " ano" : " anos") + (c.job != null ? " · " + sim.career.Title(c) : age < 18 ? " · na escola" : "");
                    s.possible = CanContinueAs(c, out s.reason);
                    list.Add(s);
                }
                level = next;
            }
            var chosen=sim.GetCharacter(sim.state.legacy.chosen);
            if(chosen!=null && chosen.alive && seen.Add(chosen.id))
            {
                var candidate=new Successor{who=chosen,relation="Pessoa escolhida",detail=chosen.FullName};
                candidate.possible=CanContinueAs(chosen,out candidate.reason);
                list.Add(candidate);
            }
            return list;
        }

        bool OnMap(string placeId) => sim.world.DistrictOf(placeId) != null;

        PlaceDef VacantHome()
        {
            PlaceDef best = null;
            foreach (var p in sim.housing.Rentables())
                if (sim.housing.IsVacant(p) && OnMap(p.id) && (best == null || p.rent < best.rent || (p.rent == best.rent && string.CompareOrdinal(p.id, best.id) < 0))) best = p;
            return best;
        }

        /// <summary>The adult who looks after a child once the player is gone: somebody at home, or the nearest relative with a home in town.</summary>
        CharacterState Guardian(CharacterState child)
        {
            long day = sim.Today;
            var h = sim.HouseholdOf(child);
            if (h != null && OnMap(h.homePlaceId))
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m != null && m.alive && m != P && m != child && m.AgeYears(day) >= 18) return m;
                }
            var near = new List<CharacterState>();
            void Kin(CharacterState of, Func<RelationKind, bool> kind)
            {
                if (of == null) return;
                foreach (var r in of.relationships)
                {
                    if (!kind(r.kind)) continue;
                    var c = sim.GetCharacter(r.otherId);
                    if (c != null && c.alive && c != P && c != child && c.AgeYears(day) >= 18 && !near.Contains(c)) near.Add(c);
                }
            }
            Kin(child, IsParent);
            Kin(child, k => k == RelationKind.Sibling);
            foreach (var r in child.relationships)
                if (IsParent(r.kind)) { var parent = sim.GetCharacter(r.otherId); Kin(parent, IsParent); Kin(parent, k => k == RelationKind.Sibling || k == RelationKind.Child); }
            foreach (var c in near)
            {
                var home = sim.HouseholdOf(c);
                if (home != null && OnMap(home.homePlaceId) && home.memberIds.Count < FamilySystem.MaxHouseholdSize + 2) return c;
            }
            return null;
        }

        public bool CanContinueAs(CharacterState c, out string reason)
        {
            reason = "";
            if (c == null || !c.alive || c == P) { reason = "Indisponível"; return false; }
            int age = c.AgeYears(sim.Today);
            if (age < MinSuccessorAge) { reason = "Ainda é pequeno demais: a partir dos " + MinSuccessorAge + " anos"; return false; }
            if (age < 18) { if (Guardian(c) == null) { reason = "Não há um adulto da família que possa criá-lo"; return false; } return true; }
            var h = sim.HouseholdOf(c);
            if ((h == null || !OnMap(h.homePlaceId)) && VacantHome() == null) { reason = "Mora longe e não há casa vaga na cidade"; return false; }
            return true;
        }

        /// <summary>
        /// Goes on as a descendant. The world stays as it is; what belonged to one life (its marks, its debts, its name
        /// with the bank, what people remembered of it) ends with that life. Returns the game to continue with, or null.
        /// </summary>
        public Simulation ContinueAs(string heirId)
        {
            var st = sim.state;
            var heir = sim.GetCharacter(heirId);
            var old = P;
            if (!st.meta.gameOver || !CanContinueAs(heir, out _)) return null;
            long day = sim.Today;
            int age = heir.AgeYears(day);
            sim.legacy.PassTo(heir);
            foreach(var plot in st.farms) if(plot.ownerId==old.id) plot.ownerId=heir.id;

            S.ancestors.Add(new AncestorRecord { id = old.id, name = old.FullName, birthDay = old.birthDay, deathDay = old.deathDay, cause = st.meta.causeOfDeath, left = S.estateLeft });
            if (S.ancestors.Count > 12) S.ancestors.RemoveAt(0);
            int generation = S.generation + 1;

            // Brothers and sisters know each other as such.
            if(old.GetRelationship(heir.id)?.kind==RelationKind.Child)
            foreach (var r in old.relationships)
            {
                if (r.kind != RelationKind.Child || r.otherId == heir.id) continue;
                var sibling = sim.GetCharacter(r.otherId);
                var tie = sibling != null ? heir.GetRelationship(sibling.id) : null;
                if (sibling != null && (tie == null || !RelationshipSystem.IsFamily(tie.kind)))
                    sim.relationships.Link(heir, sibling, RelationKind.Sibling, RelationKind.Sibling, Math.Max(tie != null ? tie.affinity : 0, 60));
            }

            bool sameHome = heir.householdId == old.householdId;
            if (age >= 18) SettleAdult(heir, old); else SettleChild(heir, old);
            var home = sim.HouseholdOf(heir);

            // The family home, when the heir is one of those who stayed in it.
            var credit = new CreditState { market = st.credit.market, trend = st.credit.trend };
            if (S.familyHome != null && sameHome && home != null && home.homePlaceId == S.familyHome.placeId && age >= 18)
            {
                credit.properties.Add(S.familyHome);
                home.rent = 0;
            }
            else if (S.familyHome != null && sameHome && home != null && home.homePlaceId == S.familyHome.placeId)
                home.rent = 0;   // the adults who stayed keep the house; the child lives in it
            else if (S.familyHome != null)
            {
                // Nobody of the new story lives there: those who stayed go on as tenants of whoever bought it.
                var stayed = sim.GetHousehold(old.householdId);
                if (stayed != null && sim.content.places.TryGetValue(S.familyHome.placeId, out var place)) stayed.rent = place.rent;
            }

            // What was the parent's shows in the child: a share of every attribute the parent had more of.
            foreach (var key in Attributes.Keys)
            {
                float mine = heir.attr.Get(key), theirs = old.attr.Get(key);
                if (key == "reputation") heir.attr.Set(key, Math.Max(mine, theirs * 0.4f));   // a family name opens doors
                else if (theirs > mine) heir.attr.Set(key, mine + (theirs - mine) * LegacyShare);
            }
            // Belongings stay in the family.
            foreach (var kv in old.items) heir.items[kv.Key] = (heir.items.TryGetValue(kv.Key, out int n) ? n : 0) + kv.Value;
            old.items.Clear();

            // School, for whoever is still of school age.
            var e = heir.education;
            if (age < 18 && !e.InBasicSchool && e.level < EducationLevel.Medio)
            {
                if (age <= 14) { e.stage = "fundamental"; e.grade = Math.Max(1, Math.Min(9, age - 5)); e.level = EducationLevel.None; }
                else { e.stage = "medio"; e.grade = Math.Max(1, Math.Min(3, age - 14)); e.level = EducationLevel.Fundamental; }
            }
            heir.mind = null;
            heir.informalIncome = 0;

            // People remember the one who died, not the one who goes on: every relationship starts from what it is.
            foreach (var c in st.characters)
            {
                if (c.mind == null) continue;
                c.mind.memories.Clear();
                c.mind.grudge = 0; c.mind.grudgeText = ""; c.mind.gossiped = false;
            }
            foreach (var r in heir.relationships)
            {
                var other = sim.GetCharacter(r.otherId);
                if (other == null) continue;
                var back = other.GetRelationship(heir.id);
                if (back == null) other.relationships.Add(new Relationship { otherId = heir.id, kind = Mirror(r.kind, heir), affinity = r.affinity, lastDay = day });
                r.lastDay = day;
            }

            // Everything that belonged to the life that ended.
            var crime = new CrimeState { gangAccountId = st.crime.gangAccountId, stashAccountId = st.crime.stashAccountId, gangHeat = st.crime.gangHeat };
            var news = st.phone.news;
            st.playerId = heir.id;
            st.emergency = new Emergency();
            st.credit = credit;
            st.crime = crime;
            st.phone = new PhoneState { news = news };
            st.routine = new RoutineState();
            st.events = new EventsState();
            st.dialogue = new DialogueState();
            st.initiative = new InitiativeState();
            st.family = new FamilyState();
            st.social = new SocialState();
            st.youth = new YouthState();
            SportsSystem.OnNewPlayer(st.sports, heir, day);
            MacroSystem.OnNewPlayer(st);   // the portfolio was sold into the estate
            MusicSystem.OnNewPlayer(st);   // the stage career was the parent's
            PoliticsSystem.OnNewPlayer(st.politics, sim.Player);   // the governments stay; the career in public life was the parent's
            st.opportunities = new OpportunityState();
            st.computer = new ComputerState();   // the city's leagues go on; the heir has their own place in them
            if (!sameHome) { st.furniture = new FurnitureState(); st.garage = new GarageState(); }
            st.kin = new KinState { generation = generation, ancestors = S.ancestors, pets = sameHome ? S.pets : new List<PetState>() };
            st.meta = new PlayerMeta
            {
                locationPlaceId = heir.homePlaceId ?? "", districtId = sim.world.DistrictOf(heir.homePlaceId) ?? "",
                lifestyle = st.meta.lifestyle, homeShare = st.meta.homeShare
            };

            var next = Simulation.FromState(sim.content, st);
            var spouse = next.GetCharacter(heir.partnerId);
            if (spouse != null && next.family.IsSpouse(spouse)) { next.state.kin.spouseId = spouse.id; next.state.kin.marriedDay = day; next.state.kin.worthAtWedding = next.kin.Worth(); }
            next.Log(LogKind.Life, "Uma nova geração: a história continua com " + heir.FullName + ", " + age + " anos. Legado de " + old.FullName + ".", true);
            return next;
        }

        static RelationKind Mirror(RelationKind kind, CharacterState self)
        {
            switch (kind)
            {
                case RelationKind.Mother: case RelationKind.Father: return RelationKind.Child;
                case RelationKind.Child: return self.gender == Gender.Female ? RelationKind.Mother : RelationKind.Father;
                case RelationKind.Boss: return RelationKind.Coworker;
                default: return kind;
            }
        }

        /// <summary>A grown heir runs a home: theirs is the home's account, and the other adults keep their own money.</summary>
        void SettleAdult(CharacterState heir, CharacterState old)
        {
            long day = sim.Today;
            var h = sim.HouseholdOf(heir);
            if (h == null || !OnMap(h.homePlaceId))
            {
                // Lived out of town: comes to the city, to the cheapest home that is free.
                var place = VacantHome();
                if (h == null)
                {
                    h = new HouseholdState { id = sim.NewId("hh"), name = "Casa de " + heir.firstName, foodStock = 10 };
                    h.accountId = sim.economy.CreateAccount("character", heir.id, heir.FullName, 0).id;
                    h.memberIds.Add(heir.id);
                    sim.Register(h);
                    heir.householdId = h.id;
                    heir.accountId = h.accountId;
                }
                h.homePlaceId = place.id;
                h.rent = place.rent;
                h.upgrades.Clear();
                foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null) m.homePlaceId = place.id; }
                if (heir.job != null) { var b = sim.GetBusiness(heir.job.businessId); if (b == null || !OnMap(b.placeId)) sim.career.Quit(heir); }
            }
            string homeAccount = h.accountId;
            if (heir.accountId != homeAccount)
            {
                // The heir had money of their own in a home somebody else ran: now it is the heir who runs it.
                var left = sim.GetAccount(homeAccount);
                if (left != null && homeAccount == old.accountId) sim.economy.TransferUpTo(homeAccount, heir.accountId, Math.Max(0, left.balance), "Contas da casa");
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m == null || m == heir || m.accountId != homeAccount) continue;
                    if (homeAccount == old.accountId || !m.alive || m.AgeYears(day) < 18) m.accountId = heir.accountId;
                }
                h.accountId = heir.accountId;
            }
            else
            {
                // A shared family account becomes the heir's; each other adult leaves with an equal part.
                var adults = new List<CharacterState>();
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m != null && m.alive && m != heir && m.accountId == homeAccount && m.AgeYears(day) >= 18) adults.Add(m);
                }
                var acc = sim.GetAccount(homeAccount);
                double part = acc != null ? Math.Floor(Math.Max(0, acc.balance) / (adults.Count + 1)) : 0;
                foreach (var m in adults)
                {
                    m.accountId = sim.economy.CreateAccount("character", m.id, m.FullName, 0).id;
                    sim.economy.TransferUpTo(homeAccount, m.accountId, part, "Conta própria de " + m.firstName);
                }
            }
        }

        /// <summary>
        /// A child goes on living with an adult of the family: at home when one stayed, with the nearest relative when
        /// not. The child has pocket money; what was left to them waits in a savings account.
        /// </summary>
        void SettleChild(CharacterState heir, CharacterState old)
        {
            long day = sim.Today;
            var guardian = Guardian(heir);
            var h = sim.HouseholdOf(heir);
            var to = sim.HouseholdOf(guardian);
            string oldAccount = old.accountId;
            if (h != null && to != null && h.id == to.id && h.accountId == oldAccount)
            {
                // The home was the player's: the adults who stayed now run it with their own money in the same account.
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m == null || !m.alive || m == heir || m.accountId == oldAccount) continue;
                    var personal = sim.GetAccount(m.accountId);
                    if (personal != null) { personal.balance = MathUtil.Round2(personal.balance + personal.savings); personal.savings = 0; sim.economy.TransferUpTo(personal.id, oldAccount, Math.Max(0, personal.balance), "Contas da casa"); }
                    m.accountId = oldAccount;
                }
                var acc = sim.GetAccount(oldAccount);
                if (acc != null) { acc.ownerKind = "household"; acc.ownerId = h.id; acc.name = h.name; }
            }
            else if (to != null && (h == null || h.id != to.id))
            {
                // Nobody grown stayed: the children go to live with the relative, and the money of the house goes along.
                var movers = new List<CharacterState> { heir };
                if (h != null)
                    foreach (var id in h.memberIds)
                    {
                        var m = sim.GetCharacter(id);
                        if (m != null && m.alive && m != heir && m.AgeYears(day) < 18) movers.Add(m);
                    }
                foreach (var m in movers)
                {
                    h?.memberIds.Remove(m.id);
                    if (!to.memberIds.Contains(m.id)) to.memberIds.Add(m.id);
                    m.householdId = to.id;
                    m.homePlaceId = to.homePlaceId;
                    m.accountId = to.accountId;
                }
                var left = h != null ? sim.GetAccount(h.accountId) : null;
                if (left != null && left.id != to.accountId) { left.balance = MathUtil.Round2(left.balance + left.savings); left.savings = 0; sim.economy.TransferUpTo(left.id, to.accountId, Math.Max(0, left.balance), "Guarda de " + heir.firstName); }
                var theirs = sim.relationships;
                if (heir.GetRelationship(guardian.id) == null) theirs.Link(heir, guardian, RelationKind.Acquaintance, RelationKind.Acquaintance, 55);
            }
            var home = sim.HouseholdOf(heir);
            var pocket = sim.economy.CreateAccount("character", heir.id, "Conta de " + heir.firstName, 0);
            heir.accountId = pocket.id;
            if (home != null)
            {
                sim.economy.TransferUpTo(home.accountId, pocket.id, sim.economy.Price(15), "Mesada");
                if (S.heldFor.TryGetValue(heir.id, out double held) && held > 0)
                {
                    double got = sim.economy.TransferUpTo(home.accountId, pocket.id, held, "Herança guardada");
                    pocket.balance = MathUtil.Round2(pocket.balance - got);
                    pocket.savings = MathUtil.Round2(pocket.savings + got);
                }
            }
        }
    }
}
