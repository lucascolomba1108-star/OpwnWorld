using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class PregnancyState
    {
        public string motherId = "", fatherId = "";
        public long dueDay;
    }

    public class AdoptionState
    {
        public long arrivalDay;
        public int age;
    }

    /// <summary>The player's own family: a baby on the way, an adoption in progress and how the home's bills are split.</summary>
    public class FamilyState
    {
        public PregnancyState pregnancy;
        public AdoptionState adoption;
        /// <summary>0 in proportion to income, 1 equal parts, 2 the player pays everything, 3 everything in common.</summary>
        public int splitMode;
        public long lastTryDay = -1000;
        public double lastSharedCosts, lastPartnerShare, lastChildCosts;   // last weekly settlement, for the budget page
    }

    /// <summary>
    /// The family the player builds: a partner who moves in, a home budget shared between the adults who live
    /// there, children (born or adopted) who grow up in the house, and grown children who leave it.
    /// The player's home account stays the player's own; every other adult of the house keeps a personal account
    /// and pays a share of the bills from it, so money never appears or disappears.
    /// </summary>
    public class FamilySystem
    {
        readonly Simulation sim;
        public FamilySystem(Simulation sim) { this.sim = sim; }

        /// <summary>Three quarters of the 28-day year.</summary>
        public const int PregnancyDays = GameCalendar.DaysPerYear * 3 / 4;
        public const int TryCooldownDays = 2;
        public const int MaxHouseholdSize = 6;
        public const int AdoptionWaitDays = 7;
        /// <summary>Adoption paperwork, at price index 1.</summary>
        public const float AdoptionFee = 120;
        /// <summary>Cash an adult of the house keeps for themselves before sharing bills (at price index 1).</summary>
        public const float PersonalReserve = 15;
        public static readonly string[] SplitNames = { "Proporcional à renda", "Meio a meio", "Eu pago tudo", "Tudo em comum" };

        FamilyState State => sim.state.family;
        CharacterState P => sim.Player;

        // ------------------------------------------------------------------ who is who

        public CharacterState Partner => sim.GetCharacter(P.partnerId);

        public bool IsSpouse(CharacterState c)
        {
            var r = c != null ? P.GetRelationship(c.id) : null;
            return r != null && r.kind == RelationKind.Spouse;
        }

        public bool LivesWithPlayer(CharacterState c) => c != null && c.alive && c != P && c.householdId == P.householdId;

        /// <summary>The player's living children, oldest first.</summary>
        public List<CharacterState> Children()
        {
            var list = new List<CharacterState>();
            foreach (var r in P.relationships)
            {
                if (r.kind != RelationKind.Child) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c != null && c.alive) list.Add(c);
            }
            list.Sort((a, b) => a.birthDay.CompareTo(b.birthDay));
            return list;
        }

        int Living(HouseholdState h)
        {
            int n = 0;
            if (h != null) foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null && m.alive) n++; }
            return n;
        }

        bool PlayerHeadsHome
        {
            get { var h = sim.HouseholdOf(P); return h != null && h.accountId == P.accountId; }
        }

        /// <summary>Other adults of the player's home who pay their own way (partner, grown children).</summary>
        public List<CharacterState> PayingAdults()
        {
            var list = new List<CharacterState>();
            var h = sim.HouseholdOf(P);
            if (h == null || !PlayerHeadsHome) return list;
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m != null && m != P && m.alive && m.accountId != P.accountId && m.AgeYears(sim.Today) >= 18) list.Add(m);
            }
            return list;
        }

        double WeeklyIncome(CharacterState c)
        {
            if (c.job != null) return sim.career.WeeklyGross(c);
            if (c.retired) return sim.economy.Wage(sim.content.economy.pension);
            return c.informalIncome > 0 ? sim.economy.Wage(c.informalIncome) : 0;
        }

        // ------------------------------------------------------------------ living together

        public bool CanMoveIn(CharacterState npc, out string reason)
        {
            reason = "";
            var h = sim.HouseholdOf(P);
            if (npc == null || !npc.alive) { reason = "Indisponível"; return false; }
            if (LivesWithPlayer(npc)) { reason = "Vocês já moram juntos"; return false; }
            if (h == null || !PlayerHeadsHome) { reason = "Você precisa ter a sua própria casa"; return false; }
            if (Living(h) >= MaxHouseholdSize) { reason = "A casa está cheia"; return false; }
            return true;
        }

        /// <summary>
        /// A partner moves into the player's home, bringing the under-age children who live with them and a fair
        /// share of the money of the home they leave. They keep a personal account and share the bills from it.
        /// </summary>
        public bool MoveIn(CharacterState npc)
        {
            if (!CanMoveIn(npc, out _)) return false;
            var h = sim.HouseholdOf(P);
            var old = sim.HouseholdOf(npc);
            long day = sim.Today;
            var movers = new List<CharacterState> { npc };
            if (old != null)
                foreach (var r in npc.relationships)
                {
                    if (r.kind != RelationKind.Child) continue;
                    var kid = sim.GetCharacter(r.otherId);
                    if (kid != null && kid.alive && kid != P && kid.householdId == old.id && kid.AgeYears(day) < 18 && Living(h) + movers.Count < MaxHouseholdSize) movers.Add(kid);
                }

            var personal = sim.economy.CreateAccount("character", npc.id, npc.FullName, 0);
            if (old != null && old.accountId != P.accountId)
            {
                int adultsStaying = 0;
                foreach (var id in old.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m != null && m.alive && !movers.Contains(m) && m.AgeYears(day) >= 18) adultsStaying++;
                }
                var oldAcc = sim.GetAccount(old.accountId);
                if (oldAcc != null)
                {
                    if (adultsStaying == 0 && oldAcc.savings > 0)
                    {
                        oldAcc.balance = MathUtil.Round2(oldAcc.balance + oldAcc.savings);
                        oldAcc.savings = 0;
                    }
                    double share = adultsStaying == 0 ? oldAcc.balance : Math.Max(0, oldAcc.balance - sim.economy.Price(EconomySystem.HouseholdReserve)) / (adultsStaying + 1);
                    sim.economy.TransferUpTo(old.accountId, personal.id, share, "Mudança de " + npc.firstName);
                }
            }
            foreach (var m in movers)
            {
                old?.memberIds.Remove(m.id);
                if (!h.memberIds.Contains(m.id)) h.memberIds.Add(m.id);
                m.householdId = h.id;
                m.homePlaceId = h.homePlaceId;
                m.accountId = m == npc ? personal.id : h.accountId;
            }
            sim.Log(LogKind.Life, npc.firstName + " se mudou para a sua casa" + (movers.Count > 1 ? " com " + (movers.Count - 1) + (movers.Count == 2 ? " filho" : " filhos") : "") + ". As contas agora são divididas.", true);
            return true;
        }

        /// <summary>Someone leaves the player's home for a place of their own, taking their personal account along.</summary>
        public bool MoveOut(CharacterState npc, string why)
        {
            if (!LivesWithPlayer(npc)) return false;
            var h = sim.HouseholdOf(P);
            long day = sim.Today;
            string home = sim.npcs.HomeElsewhere();
            sim.content.places.TryGetValue(home, out var place);
            if (npc.accountId == null || npc.accountId == P.accountId) npc.accountId = sim.economy.CreateAccount("character", npc.id, npc.FullName, 0).id;
            var hh = new HouseholdState { id = sim.NewId("hh"), name = "Casa de " + npc.firstName, homePlaceId = home, rent = place != null ? place.rent : 0, foodStock = 10, accountId = npc.accountId };
            sim.Register(hh);
            var movers = new List<CharacterState> { npc };
            // Their own under-age children go along, unless they are the player's too.
            foreach (var r in npc.relationships)
            {
                if (r.kind != RelationKind.Child) continue;
                var kid = sim.GetCharacter(r.otherId);
                if (kid == null || !kid.alive || kid.householdId != h.id || kid.AgeYears(day) >= 18) continue;
                var mine = P.GetRelationship(kid.id);
                if (mine == null || mine.kind != RelationKind.Child) movers.Add(kid);
            }
            foreach (var m in movers)
            {
                h.memberIds.Remove(m.id);
                hh.memberIds.Add(m.id);
                m.householdId = hh.id;
                m.homePlaceId = home;
                m.accountId = hh.accountId;
            }
            if (!string.IsNullOrEmpty(why)) sim.Log(LogKind.Life, npc.firstName + " " + why, true);
            return true;
        }

        /// <summary>Called when the player marries: the spouse moves in when the player has a home of their own.</summary>
        public void OnMarried(CharacterState spouse)
        {
            if (!LivesWithPlayer(spouse) && PlayerHeadsHome) MoveIn(spouse);
        }

        /// <summary>Called when a romance ends: whoever was living in the player's home leaves it.</summary>
        public void OnSeparated(CharacterState ex)
        {
            if (LivesWithPlayer(ex)) MoveOut(ex, "saiu de casa.");
        }

        /// <summary>Called after the player moves to a new home: spouse and under-age children follow.</summary>
        public void OnPlayerMoved(HouseholdState previous)
        {
            var h = sim.HouseholdOf(P);
            if (h == null || !PlayerHeadsHome) return;
            long day = sim.Today;
            // When the whole home moves, everybody who lives in it changes address.
            foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null) m.homePlaceId = h.homePlaceId; }
            var spouse = Partner;
            if (spouse != null && IsSpouse(spouse) && !LivesWithPlayer(spouse)) MoveIn(spouse);
            if (previous == null || previous == h) return;
            foreach (var kid in Children())
            {
                if (kid.householdId != previous.id || kid.AgeYears(day) >= 18 || Living(h) >= MaxHouseholdSize) continue;
                previous.memberIds.Remove(kid.id);
                h.memberIds.Add(kid.id);
                kid.householdId = h.id;
                kid.homePlaceId = h.homePlaceId;
                kid.accountId = h.accountId;
            }
        }

        // ------------------------------------------------------------------ having children

        public bool Expecting => State.pregnancy != null;
        public int DaysUntilBirth => State.pregnancy != null ? (int)Math.Max(0, State.pregnancy.dueDay - sim.Today) : -1;
        public int DaysUntilAdoption => State.adoption != null ? (int)Math.Max(0, State.adoption.arrivalDay - sim.Today) : -1;

        public bool CanTryForBaby(out string reason)
        {
            if(sim.state.legacy.pausePlanning) { reason="Tentativas pausadas em Rede de apoio";return false; }
            reason = "";
            var partner = Partner;
            if (partner == null || !partner.alive) { reason = "Você precisa de um(a) parceiro(a)"; return false; }
            long day = sim.Today;
            int pa = sim.PlayerAge, na = partner.AgeYears(day);
            if (pa < 18 || na < 18) { reason = "Apenas maiores de 18 anos"; return false; }
            if (partner.gender == P.gender) { reason = "Para vocês, o caminho é a adoção"; return false; }
            if (State.pregnancy != null) { reason = "Já há um bebê a caminho"; return false; }
            if (State.adoption != null) { reason = "Há uma adoção em andamento"; return false; }
            var mother = P.gender == Gender.Female ? P : partner;
            if (mother.AgeYears(day) > 45) { reason = "Não é mais possível engravidar nessa idade"; return false; }
            var r = P.GetRelationship(partner.id);
            if (r == null || r.affinity < 70) { reason = "O relacionamento precisa estar mais forte"; return false; }
            if (Living(sim.HouseholdOf(mother)) >= MaxHouseholdSize) { reason = "A casa está cheia"; return false; }
            if (day - State.lastTryDay < TryCooldownDays) { reason = "Vocês tentaram há pouco tempo"; return false; }
            return true;
        }

        public ActionResult TryForBaby()
        {
            if (!CanTryForBaby(out string reason)) return ActionResult.Fail(reason);
            var partner = Partner;
            long day = sim.Today;
            State.lastTryDay = day;
            var mother = P.gender == Gender.Female ? P : partner;
            var father = mother == P ? partner : P;
            int age = mother.AgeYears(day);
            float chance = age < 30 ? 0.60f : age < 36 ? 0.45f : age < 41 ? 0.25f : 0.10f;
            sim.relationships.Converse(partner, 2f, "planejaram a família");
            if (!sim.Rng.Chance(chance)) return ActionResult.Ok("Ainda não foi desta vez. Vocês podem tentar de novo em alguns dias.");
            State.pregnancy = new PregnancyState { motherId = mother.id, fatherId = father.id, dueDay = day + PregnancyDays };
            P.needs.Add("happiness", 15);
            sim.Log(LogKind.Life, (mother == P ? "Você está grávida!" : partner.firstName + " está grávida!") + " O bebê nasce em " + GameCalendar.FormatDays(PregnancyDays) + ".", true);
            return ActionResult.Ok("Um bebê está a caminho!");
        }

        public bool CanAdopt(out string reason)
        {
            reason = "";
            if (sim.PlayerAge < 21) { reason = "Apenas maiores de 21 anos"; return false; }
            if (!PlayerHeadsHome) { reason = "Você precisa ter a sua própria casa"; return false; }
            if (State.pregnancy != null) { reason = "Já há um bebê a caminho"; return false; }
            if (State.adoption != null) { reason = "Há uma adoção em andamento"; return false; }
            if (Living(sim.HouseholdOf(P)) >= MaxHouseholdSize) { reason = "A casa está cheia"; return false; }
            if (P.job == null && !P.retired && sim.economy.NetWorth(P) < sim.economy.Price(AdoptionFee) * 8) { reason = "É preciso ter renda estável"; return false; }
            double fee = sim.economy.Price(AdoptionFee);
            if (sim.PlayerMoney < fee) { reason = "Precisa de " + GameCalendar.Money(fee); return false; }
            return true;
        }

        public ActionResult StartAdoption()
        {
            if (!CanAdopt(out string reason)) return ActionResult.Fail(reason);
            double fee = sim.economy.Price(AdoptionFee);
            if (!sim.economy.Transfer(P.accountId, sim.state.economy.treasuryAccountId, fee, "Taxas de adoção")) return ActionResult.Fail("Dinheiro insuficiente.");
            State.adoption = new AdoptionState { arrivalDay = sim.Today + AdoptionWaitDays, age = sim.Rng.Range(0, 7) };
            sim.Log(LogKind.Life, "Você deu entrada em um processo de adoção. A criança chega em " + GameCalendar.FormatDays(AdoptionWaitDays) + ".", true);
            return ActionResult.Ok("Processo de adoção iniciado.");
        }

        // ------------------------------------------------------------------ time

        public void DayStart(long day)
        {
            var preg = State.pregnancy;
            if (preg != null && day >= preg.dueDay)
            {
                State.pregnancy = null;
                var mother = sim.GetCharacter(preg.motherId);
                var father = sim.GetCharacter(preg.fatherId);
                var h = mother != null && mother.alive ? sim.HouseholdOf(mother) : null;
                if (h != null)
                {
                    var baby = sim.npcs.CreateChild(mother, father, h, day, 0);
                    baby.lastName = P.lastName;
                    if (mother == P) { P.needs.Add("energy", -25); }
                    P.needs.Add("happiness", 22);
                    sim.Log(LogKind.Life, "Nasceu " + baby.firstName + ", " + (baby.gender == Gender.Female ? "sua filha" : "seu filho") + "!", true);
                    sim.Notify(baby.firstName + " nasceu!");
                }
            }
            var adoption = State.adoption;
            if (adoption != null && day >= adoption.arrivalDay)
            {
                State.adoption = null;
                var h = sim.HouseholdOf(P);
                if (h != null && PlayerHeadsHome && P.alive)
                {
                    var spouse = Partner;
                    bool together = spouse != null && LivesWithPlayer(spouse);
                    CharacterState mother = P.gender == Gender.Female ? P : together && spouse.gender == Gender.Female ? spouse : null;
                    CharacterState father = P.gender == Gender.Male ? P : together && spouse.gender == Gender.Male ? spouse : null;
                    // Same-gender couples: both are parents all the same; the link kinds only name the relation.
                    if (together && mother == null) mother = spouse;
                    if (together && father == null) father = spouse;
                    var child = sim.npcs.CreateChild(mother, father, h, day, adoption.age);
                    child.lastName = P.lastName;
                    P.needs.Add("happiness", 22);
                    sim.Log(LogKind.Life, child.firstName + ", de " + adoption.age + (adoption.age == 1 ? " ano" : " anos") + ", chegou à sua casa: a adoção foi concluída!", true);
                    sim.Notify(child.firstName + " chegou em casa!");
                }
            }
            SettleEstatesAndAccounts(day);
        }

        /// <summary>Housekeeping of the player's home: inheritances, and a personal account for the young who start earning.</summary>
        void SettleEstatesAndAccounts(long day)
        {
            var h = sim.HouseholdOf(P);
            if (h == null || !PlayerHeadsHome) return;
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m == null || m == P) continue;
                if (!m.alive)
                {
                    if (m.accountId == P.accountId) continue;
                    var acc = sim.GetAccount(m.accountId);
                    if (acc != null)
                    {
                        double left = acc.balance + acc.savings;
                        acc.balance = MathUtil.Round2(left);
                        acc.savings = 0;
                        if (left > 0 && sim.economy.Transfer(acc.id, P.accountId, left, "Herança de " + m.firstName))
                            sim.Log(LogKind.Life, "Você herdou " + GameCalendar.Money(left) + " de " + m.firstName + ".", true);
                    }
                    m.accountId = P.accountId;
                }
                else if (m.accountId == P.accountId && m.job != null)
                    m.accountId = sim.economy.CreateAccount("character", m.id, m.FullName, 0).id;
            }
        }

        /// <summary>Once a week: grown children with a job eventually leave home.</summary>
        public void WeekTick(long day)
        {
            if (!PlayerHeadsHome) return;
            foreach (var kid in Children())
            {
                if (!LivesWithPlayer(kid) || kid.job == null || kid.AgeYears(day) < 20) continue;
                if (sim.Rng.Chance(0.2f))
                {
                    MoveOut(kid, "saiu de casa para morar por conta própria.");
                    P.needs.Add("happiness", -4);
                }
            }
        }

        // ------------------------------------------------------------------ the shared budget

        /// <summary>Weekly cost of raising a child of this age beyond food and utilities (at price index 1).</summary>
        public static float ChildCost(int age) => age < 4 ? 30 : age < 12 ? 20 : age < 18 ? 25 : 0;

        double ChildCostsOf(HouseholdState h, long day)
        {
            double total = 0;
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m != null && m.alive && m != P) total += sim.economy.Price(ChildCost(m.AgeYears(day)));
            }
            return total;
        }

        /// <summary>What a week of the player's home costs: rent, utilities, a week of meals and the children's expenses.</summary>
        public double WeeklyHomeCosts(HouseholdState h, long day)
        {
            int members = Living(h);
            var cfg = sim.content.economy;
            return sim.economy.RentOf(h) + sim.economy.Price(cfg.utilitiesPerPerson * members)
                + members * 3 * GameCalendar.DaysPerSeason * cfg.mealCost * sim.state.economy.priceIndex * FarmMarket.BasketFactor(sim) + ChildCostsOf(h, day);
        }

        /// <summary>
        /// Before the weekly bills of the player's home are paid, the other adults who live there put in their part,
        /// according to the split the player chose.
        /// </summary>
        public void CollectShares(HouseholdState h, long day)
        {
            State.lastSharedCosts = 0; State.lastPartnerShare = 0; State.lastChildCosts = 0;
            if (h == null || h.accountId != P.accountId) return;
            double costs = WeeklyHomeCosts(h, day);
            State.lastSharedCosts = MathUtil.Round2(costs);
            var adults = PayingAdults();
            if (adults.Count == 0 || State.splitMode == 2) return;
            double playerIncome = Math.Max(0, sim.state.meta.earnedThisWeek), total = playerIncome;
            foreach (var m in adults) total += WeeklyIncome(m);
            double reserve = sim.economy.Price(PersonalReserve);
            foreach (var m in adults)
            {
                var acc = sim.GetAccount(m.accountId);
                if (acc == null) continue;
                double available = Math.Max(0, acc.balance - reserve), amount;
                if (State.splitMode == 3) amount = available;
                else
                {
                    double share = State.splitMode == 1 ? 1.0 / (adults.Count + 1) : total > 0 ? WeeklyIncome(m) / total : 1.0 / (adults.Count + 1);
                    amount = Math.Min(available, costs * share);
                }
                State.lastPartnerShare += sim.economy.TransferUpTo(m.accountId, P.accountId, amount, "Parte de " + m.firstName + " nas contas");
            }
            State.lastPartnerShare = MathUtil.Round2(State.lastPartnerShare);
        }

        /// <summary>Daycare, school supplies and clothes for the children of the player's home, paid with the weekly bills.</summary>
        public void PayChildCosts(HouseholdState h, long day)
        {
            if (h == null || h.accountId != P.accountId) return;
            double total = ChildCostsOf(h, day);
            if (total <= 0) return;
            var biz = sim.BusinessAt("creche") ?? sim.BusinessAt("bazar");
            double paid = sim.economy.TransferUpTo(h.accountId, biz != null ? biz.accountId : sim.state.economy.worldAccountId, total, "Despesas com os filhos");
            if (biz != null) biz.weekRevenue += paid;
            State.lastChildCosts = paid;
        }

        public void CycleSplitMode() => State.splitMode = (State.splitMode + 1) % SplitNames.Length;

        // ------------------------------------------------------------------ phone page

        public UiPage Page()
        {
            var page = new UiPage { title = "Família" };
            long day = sim.Today;
            var partner = Partner;
            page.Header("Casal");
            if (partner == null) page.Text("Você não está em um relacionamento. Conheça pessoas pelo bairro: afinidade alta abre o namoro e, depois, o casamento.");
            else
            {
                var r = P.GetRelationship(partner.id);
                bool spouse = IsSpouse(partner);
                page.Row(partner.FullName, spouse ? "Casados" : "Namorando", LivesWithPlayer(partner) ? "Mora com você" : "Mora em " + PlaceName(partner.homePlaceId));
                if (r != null) page.Stat("Afinidade", r.affinity / 100f, Math.Round(r.affinity).ToString());
                if (!LivesWithPlayer(partner))
                {
                    bool can = CanMoveIn(partner, out string why) && (spouse || (r != null && r.affinity >= 80));
                    if (why == "" && !can) why = "Exige muita afinidade";
                    page.Button("Convidar para morar junto", can ? partner.firstName + " traz as próprias coisas e divide as contas" : why, () => { MoveIn(partner); return null; }, can);
                }
                if (State.pregnancy != null) page.Row("Bebê a caminho", "Nasce em " + GameCalendar.FormatDays(DaysUntilBirth));
                else
                {
                    bool can = CanTryForBaby(out string why);
                    page.Button("Tentar ter um filho", can ? "A gravidez dura " + GameCalendar.FormatDays(PregnancyDays) : why, () => { sim.Notify(TryForBaby().message); return null; }, can);
                }
            }

            page.Header("Filhos");
            var kids = Children();
            if (kids.Count == 0) page.Text("Você ainda não tem filhos.");
            foreach (var kid in kids)
            {
                int age = kid.AgeYears(day);
                page.Row(kid.firstName, age + (age == 1 ? " ano" : " anos"), LivesWithPlayer(kid) ? "Mora com você" : "Mora em " + PlaceName(kid.homePlaceId));
            }
            if (State.adoption != null) page.Row("Adoção em andamento", "Chegada em " + GameCalendar.FormatDays(DaysUntilAdoption));
            else
            {
                bool can = CanAdopt(out string why);
                page.Button("Adotar uma criança", can ? "Taxas de " + GameCalendar.Money(sim.economy.Price(AdoptionFee)) + " · a criança chega em " + GameCalendar.FormatDays(AdoptionWaitDays) : why,
                    () => { sim.Notify(StartAdoption().message); return null; }, can);
            }

            sim.kin.AddTo(page);

            var h = sim.HouseholdOf(P);
            if (h != null && PlayerHeadsHome)
            {
                page.Header("Orçamento da casa");
                page.Row("Custo semanal da casa", GameCalendar.Money(WeeklyHomeCosts(h, day)), Living(h) + (Living(h) == 1 ? " morador" : " moradores") + " · aluguel, contas, comida e filhos");
                var adults = PayingAdults();
                if (adults.Count > 0)
                {
                    page.Button("Divisão das contas: " + SplitNames[Math.Max(0, Math.Min(SplitNames.Length - 1, State.splitMode))],
                        "Como os adultos da casa dividem as despesas. Toque para mudar.", () => { CycleSplitMode(); return null; });
                    foreach (var m in adults)
                        page.Row("Renda de " + m.firstName, GameCalendar.Money(WeeklyIncome(m)) + " por semana", m.job != null ? sim.career.Title(m) : m.retired ? "Aposentadoria" : "Sem emprego");
                    page.Row("Recebido dos outros adultos", GameCalendar.Money(State.lastPartnerShare), "Última semana");
                }
                else page.Text("Quando outro adulto morar com você, as contas da casa passam a ser divididas.");
                if (State.lastChildCosts > 0) page.Row("Despesas com os filhos", GameCalendar.Money(State.lastChildCosts), "Última semana");
            }
            return page;
        }

        string PlaceName(string placeId) => placeId != null && sim.content.places.TryGetValue(placeId, out var p) ? p.name : "outro lugar";
    }
}
