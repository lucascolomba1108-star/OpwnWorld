using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ---------------------------------------------------------------------- content (pets.json)

    public class PetSpeciesDef
    {
        public string id, name;
        public float price;            // at the pet shop, at price index 1
        public float shelterFee;       // 0 = shelters do not have them
        public float upkeep;           // food and care per season, at price index 1
        public int lifeYears = 10;
        public bool walks;             // needs to be taken out
        public float joy = 1f;         // happiness a content pet gives each day
        public float calm = 1f;        // stress it takes away each day
        public List<string> names = new List<string>();
    }

    class PetFile { public List<PetSpeciesDef> species = new List<PetSpeciesDef>(); }

    // ---------------------------------------------------------------------- state

    public class WeddingPlan
    {
        public string partnerId = "";
        public long day;
        public string style = "civil";
        public string guests = "familia";
        public bool honeymoon;
        public double paid, partnerPaid;
    }

    public class PetState
    {
        public string id, name, species;
        public long birthDay, sinceDay, lastCareDay, lastWalkDay;
        public long lifeDays;              // drawn at adoption: how long this one lives when well looked after
        public float health = 85, joy = 70, bond = 25;
        public bool unfed;                 // the season's food was not paid
        public bool sick;
    }

    /// <summary>Money owed every season for a child who lives with the other parent after a divorce.</summary>
    public class SupportState
    {
        public string kidId = "", otherId = "";
        public bool playerPays;
    }

    /// <summary>Somebody the player has been in an earlier generation of the same family.</summary>
    public class AncestorRecord
    {
        public string id = "", name = "";
        public long birthDay, deathDay;
        public string cause = "";
        public double left;
    }

    public class KinState
    {
        public string engagedTo = "";
        public long engagedDay;
        public WeddingPlan wedding;
        public string spouseId = "";
        public long marriedDay;
        public double worthAtWedding, spouseWorthAtWedding;
        public bool prenup;
        public int marriages, divorces;
        public string settlementTo = "";
        public double settlementOwed;
        public List<SupportState> support = new List<SupportState>();
        public List<PetState> pets = new List<PetState>();
        public long lastPetAsk = -1000;
        public long lastGathering = -1000, lastEncounter = -1000;
        public int generation = 1;
        public List<AncestorRecord> ancestors = new List<AncestorRecord>();
        public double estateLeft;          // what the life that just ended left behind (shown on the last screen)
        public PropertyState familyHome;   // the home the family went on living in when its owner died
        public Dictionary<string, double> heldFor = new Dictionary<string, double>();   // inheritance kept by the family for a child
    }

    public class WeddingStyle
    {
        public string id, name, desc;
        public float baseCost, perGuest, joy, affinity, gifts, reputation;
        public bool party;
    }

    /// <summary>
    /// The family the player makes and keeps: getting engaged and choosing the wedding, what a divorce does to money and
    /// children, the animals of the house, the family tree, and the occasions when relatives and old friends turn up.
    /// (Living together, babies and the home budget are in <see cref="FamilySystem"/>.)
    /// </summary>
    public partial class KinSystem
    {
        readonly Simulation sim;
        public KinSystem(Simulation sim) { this.sim = sim; }

        KinState S => sim.state.kin;
        CharacterState P => sim.Player;
        EconomyState Eco => sim.state.economy;

        public static readonly WeddingStyle[] Styles =
        {
            new WeddingStyle { id = "civil", name = "Só o registro civil", desc = "Os dois, duas testemunhas e uma assinatura", baseCost = 40, joy = 18 },
            new WeddingStyle { id = "casa", name = "Festa em casa", desc = "Comida feita em casa, música e quem couber na sala", baseCost = 60, perGuest = 12, joy = 24, affinity = 4, gifts = 0.6f, reputation = 1, party = true },
            new WeddingStyle { id = "salao", name = "Festa num salão", desc = "Salão alugado, jantar servido e pista de dança", baseCost = 350, perGuest = 30, joy = 30, affinity = 6, gifts = 1f, reputation = 2, party = true },
            new WeddingStyle { id = "grande", name = "Grande celebração", desc = "Cerimônia, banda, flores e uma noite de que a cidade vai falar", baseCost = 1200, perGuest = 60, joy = 36, affinity = 8, gifts = 1.3f, reputation = 4, party = true },
        };
        public static readonly string[] GuestScopes = { "familia", "proximos", "todos" };
        public static readonly string[] GuestScopeNames = { "Só a família", "Família e amigos próximos", "Todo mundo que você conhece" };
        public static readonly int[] WeddingDates = { 7, 14, 28 };

        public const float HoneymoonCost = 450;
        public const float PartnerShare = 0.35f;        // of the party, when the partner can afford it
        public const float CancelRefund = 0.5f;
        public const int MaxGuests = 60;
        public const float FriendlyAffinity = 35;       // below this, nobody agrees on anything without a judge
        public const float LawyerFee = 180;             // at price index 1, plus a share of what is disputed
        public const float LawyerShare = 0.04f;
        public const float SupportPerKid = 45;          // per season, at price index 1
        public const int MaxPets = 3;
        public const int PetAskCooldown = 28;
        public const int GatheringEvery = 21;           // days, at least, between family occasions
        public const int EncounterEvery = 10;
        /// <summary>Marks this system gives by itself, and follow-up events it schedules without an event asking for them.</summary>
        public static readonly string[] CodeMarks = { "k_divorcio", "k_luto_pet" };
        public static readonly string[] CodeFollowUps = { "k_reuniao_familia", "k_encontro_rua" };
        public const string GatheringEvent = "k_reuniao_familia", EncounterEvent = "k_encontro_rua";

        public static WeddingStyle Style(string id)
        {
            foreach (var s in Styles) if (s.id == id) return s;
            return Styles[0];
        }

        // ------------------------------------------------------------------ engagement and wedding

        public CharacterState Fiance => S.engagedTo != "" && P.partnerId == S.engagedTo ? sim.GetCharacter(S.engagedTo) : null;
        public CharacterState Spouse
        {
            get
            {
                var c = sim.GetCharacter(P.partnerId);
                return c != null && sim.family.IsSpouse(c) ? c : null;
            }
        }

        /// <summary>The proposal was accepted: the two are engaged, and the wedding is theirs to choose.</summary>
        public void Engage(CharacterState npc)
        {
            S.engagedTo = npc.id;
            S.engagedDay = sim.Today;
            S.wedding = null;
            P.needs.Add("happiness", 14);
            sim.relationships.Adjust("npc", npc.id, 4);
            sim.npcs.Remember(npc, "pediu a minha mão", 8f);
            sim.Log(LogKind.Social, "Você e " + npc.firstName + " ficaram noivos! Escolham o casamento no app Família.", true);
        }

        /// <summary>Who would be there: the player's people by how close they are, and the partner's own family.</summary>
        public List<CharacterState> GuestList(string scope, CharacterState partner = null)
        {
            partner = partner ?? Fiance;
            var list = new List<CharacterState>();
            var rels = new List<Relationship>(P.relationships);
            rels.Sort((a, b) => b.affinity != a.affinity ? b.affinity.CompareTo(a.affinity) : string.CompareOrdinal(a.otherId, b.otherId));
            foreach (var r in rels)
            {
                var c = sim.GetCharacter(r.otherId);
                if (c == null || !c.alive || c == partner || list.Contains(c)) continue;
                bool family = RelationshipSystem.IsFamily(r.kind);
                bool close = r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend || r.affinity >= 50;
                bool known = r.affinity >= 20 && r.kind != RelationKind.Rival;
                if (family || (scope != "familia" && close) || (scope == "todos" && known)) list.Add(c);
                if (list.Count >= MaxGuests) break;
            }
            if (partner != null)
                foreach (var r in partner.relationships)
                {
                    if (!RelationshipSystem.IsFamily(r.kind)) continue;
                    var c = sim.GetCharacter(r.otherId);
                    if (c != null && c.alive && c != P && !list.Contains(c) && list.Count < MaxGuests + 8) list.Add(c);
                }
            return list;
        }

        /// <summary>Close people who would notice they were not asked.</summary>
        List<CharacterState> LeftOut(string styleId, string scope, CharacterState partner)
        {
            var invited = Style(styleId).party ? GuestList(scope, partner) : new List<CharacterState>();
            var list = new List<CharacterState>();
            foreach (var r in P.relationships)
            {
                var c = sim.GetCharacter(r.otherId);
                if (c == null || !c.alive || c == partner || invited.Contains(c) || c.AgeYears(sim.Today) < 10) continue;
                bool close = RelationshipSystem.IsFamily(r.kind) || r.kind == RelationKind.BestFriend || (r.kind == RelationKind.Friend && r.affinity >= 60);
                if (close) list.Add(c);
            }
            return list;
        }

        public double WeddingCost(string styleId, string scope, bool honeymoon, CharacterState partner = null)
        {
            var style = Style(styleId);
            int guests = style.party ? GuestList(scope, partner).Count : 0;
            return sim.economy.Price(style.baseCost + style.perGuest * guests + (honeymoon ? HoneymoonCost : 0));
        }

        /// <summary>What the partner puts in: a share of the bill, as far as their own money goes.</summary>
        double PartnerPart(CharacterState partner, double cost)
        {
            var acc = partner != null ? sim.GetAccount(partner.accountId) : null;
            if (acc == null || acc.id == P.accountId) return 0;
            bool personal = acc.ownerKind == "character";   // a shared family account is not theirs alone to spend
            return Math.Floor(Math.Min(cost * PartnerShare, Math.Max(0, acc.balance) * (personal ? 0.5 : 0.15)));
        }

        public bool CanPlan(string styleId, string scope, bool honeymoon, out string reason)
        {
            reason = "";
            var partner = Fiance;
            if (partner == null) { reason = "Vocês precisam estar noivos"; return false; }
            double cost = WeddingCost(styleId, scope, honeymoon), mine = cost - PartnerPart(partner, cost);
            if (sim.PlayerMoney < mine) { reason = "A sua parte é " + GameCalendar.Money(mine); return false; }
            return true;
        }

        public ActionResult Plan(string styleId, string scope, int days, bool honeymoon)
        {
            if (!CanPlan(styleId, scope, honeymoon, out string reason)) return ActionResult.Fail(reason);
            var partner = Fiance;
            if (S.wedding != null) CancelWedding(true);
            double cost = WeddingCost(styleId, scope, honeymoon);
            double theirs = sim.economy.TransferUpTo(partner.accountId, Eco.worldAccountId, PartnerPart(partner, cost), "Casamento");
            double mine = cost - theirs;
            if (!sim.economy.Transfer(P.accountId, Eco.worldAccountId, mine, "Casamento")) return ActionResult.Fail("Faltou dinheiro para a sua parte.");
            S.wedding = new WeddingPlan { partnerId = partner.id, day = sim.Today + Math.Max(1, days), style = styleId, guests = scope, honeymoon = honeymoon, paid = mine, partnerPaid = theirs };
            // Each one pictures the day in their own way.
            var style = Style(styleId);
            float wish = partner.personality.extroversion;
            if (!style.party && wish > 0.65f) { sim.relationships.Adjust("npc", partner.id, -3); sim.npcs.Remember(partner, "queria uma festa de casamento e não teve", -2f); }
            else if (style.id == "grande" && wish < 0.3f) sim.relationships.Adjust("npc", partner.id, -1);
            else sim.relationships.Adjust("npc", partner.id, 2);
            sim.Log(LogKind.Social, "Casamento marcado para " + GameCalendar.FormatDay(S.wedding.day) + ": " + style.name.ToLowerInvariant() + "."
                + (theirs > 0 ? " " + partner.firstName + " entrou com " + GameCalendar.Money(theirs) + "." : ""), true);
            return ActionResult.Ok("Casamento marcado.");
        }

        /// <summary>Calls the wedding off. Half of what was paid comes back; the rest was already spent.</summary>
        public ActionResult CancelWedding(bool replanning = false)
        {
            var plan = S.wedding;
            if (plan == null) return ActionResult.Fail("Não há casamento marcado.");
            var partner = sim.GetCharacter(plan.partnerId);
            sim.economy.Transfer(Eco.worldAccountId, P.accountId, Math.Floor(plan.paid * CancelRefund), "Casamento cancelado");
            if (partner != null && plan.partnerPaid > 0) sim.economy.Transfer(Eco.worldAccountId, partner.accountId, Math.Floor(plan.partnerPaid * CancelRefund), "Casamento cancelado");
            S.wedding = null;
            if (replanning) return ActionResult.Ok("");
            if (partner != null && partner.alive && P.partnerId == partner.id)
            {
                sim.relationships.Adjust("npc", partner.id, -12);
                sim.npcs.Remember(partner, "desmarcou o nosso casamento", -6f);
            }
            P.needs.Add("stress", 8);
            sim.Log(LogKind.Social, "O casamento foi desmarcado. Metade do que estava pago voltou.", true);
            return ActionResult.Ok("Casamento desmarcado.");
        }

        /// <summary>The two of them and a signature, today.</summary>
        public ActionResult MarryNow()
        {
            var partner = Fiance;
            if (partner == null) return ActionResult.Fail("Vocês precisam estar noivos.");
            if (S.wedding != null) CancelWedding(true);
            double cost = WeddingCost("civil", "familia", false);
            if (!sim.economy.Transfer(P.accountId, Eco.worldAccountId, cost, "Registro civil")) return ActionResult.Fail("O registro custa " + GameCalendar.Money(cost) + ".");
            Wed(partner, "civil", "familia", false);
            return ActionResult.Ok("Vocês estão casados.");
        }

        void HoldWedding()
        {
            var plan = S.wedding;
            var partner = sim.GetCharacter(plan.partnerId);
            if (partner == null || !partner.alive || P.partnerId != plan.partnerId) { CancelWedding(true); S.engagedTo = ""; return; }
            S.wedding = null;
            Wed(partner, plan.style, plan.guests, plan.honeymoon);
        }

        void Wed(CharacterState partner, string styleId, string scope, bool honeymoon)
        {
            var style = Style(styleId);
            var r = P.GetRelationship(partner.id);
            var guests = style.party ? GuestList(scope, partner) : new List<CharacterState>();
            var leftOut = LeftOut(styleId, scope, partner);
            sim.relationships.Link(P, partner, RelationKind.Spouse, RelationKind.Spouse, Math.Max(r != null ? r.affinity : 0, 90));
            S.engagedTo = "";
            S.spouseId = partner.id;
            S.marriedDay = sim.Today;
            S.marriages++;
            sim.family.OnMarried(partner);
            // What each one brings is theirs; what comes after is the couple's (unless they signed otherwise).
            S.worthAtWedding = Worth();
            S.spouseWorthAtWedding = SpouseWorth(partner);

            double gifts = 0;
            foreach (var g in guests)
            {
                var rel = P.GetRelationship(g.id);
                float affinity = rel != null ? rel.affinity : 30;
                if (rel == null) sim.relationships.Link(P, g, RelationKind.Acquaintance, RelationKind.Acquaintance, 30);   // the partner's family
                sim.relationships.Adjust("npc", g.id, style.affinity);
                sim.npcs.Remember(g, "esteve no seu casamento", 3f);
                if (g.AgeYears(sim.Today) < 18 || g.accountId == P.accountId || g.accountId == partner.accountId) continue;
                var acc = sim.GetAccount(g.accountId);
                if (acc == null) continue;
                double gift = Math.Floor(Math.Min(sim.economy.Price((8 + 30 * affinity / 100f) * style.gifts), Math.Max(0, acc.balance) * 0.05));
                if (gift > 0) gifts += sim.economy.TransferUpTo(acc.id, P.accountId, gift, "Presente de casamento");
            }
            foreach (var c in leftOut)
            {
                sim.relationships.Adjust("npc", c.id, -3);
                sim.npcs.Remember(c, "não me chamou para o casamento", -4f);
            }
            float joy = style.joy + (honeymoon ? 10 : 0);
            P.needs.Add("happiness", joy);
            if (honeymoon) { P.needs.Add("stress", -15); sim.relationships.Adjust("npc", partner.id, 5); sim.npcs.Remember(partner, "a nossa lua de mel", 6f); }
            if (style.reputation > 0) P.attr.Add("reputation", style.reputation * Math.Min(1f, guests.Count / 20f));
            sim.npcs.Remember(partner, "o dia do nosso casamento", 10f);
            sim.Log(LogKind.Social, "Você e " + partner.firstName + " se casaram" + (style.party ? " com " + guests.Count + " convidados" : " no registro civil") + "!"
                + (gifts > 0 ? " Os presentes somaram " + GameCalendar.Money(gifts) + "." : "")
                + (leftOut.Count > 0 ? " " + (leftOut.Count == 1 ? leftOut[0].firstName + " sentiu" : leftOut.Count + " pessoas próximas sentiram") + " falta do convite." : ""), true);
        }

        /// <summary>Signing, before the wedding, that each keeps what is theirs. Not everybody takes the idea well.</summary>
        public ActionResult SetPrenup(bool on)
        {
            var partner = Fiance;
            if (partner == null) return ActionResult.Fail("Só antes do casamento.");
            if (S.prenup == on) return ActionResult.Ok("");
            S.prenup = on;
            if (!on) { sim.relationships.Adjust("npc", partner.id, 1); return ActionResult.Ok("Sem acordo: o que vier depois do casamento é dos dois."); }
            float taken = partner.personality.ambition * 0.6f + (1f - partner.personality.kindness) * 0.4f;   // 0 = shrugs, 1 = offended
            if (taken > 0.55f)
            {
                sim.relationships.Adjust("npc", partner.id, -6);
                sim.npcs.Remember(partner, "quis um acordo para separar o dinheiro antes de casar", -3f);
                return ActionResult.Ok(partner.firstName + " assinou, mas não gostou da ideia.");
            }
            return ActionResult.Ok(partner.firstName + " achou justo e assinou.");
        }

        // ------------------------------------------------------------------ divorce

        /// <summary>What the player has: money, savings and the homes owned, less what is owed on them.</summary>
        public double Worth()
        {
            var acc = sim.AccountOf(P);
            return (acc != null ? acc.balance + acc.savings : 0) + sim.bank.Equity();
        }

        double SpouseWorth(CharacterState spouse)
        {
            var acc = spouse != null ? sim.GetAccount(spouse.accountId) : null;
            if (acc == null || acc.id == P.accountId || acc.ownerKind != "character") return 0;   // only money that is theirs alone
            return acc.balance + acc.savings;
        }

        public bool CanDivorceFriendly(CharacterState spouse, out string reason)
        {
            reason = "";
            var r = spouse != null ? P.GetRelationship(spouse.id) : null;
            if (r == null || r.kind != RelationKind.Spouse) { reason = "Vocês não são casados"; return false; }
            if (sim.bonds.HoldsDeep(spouse)) { reason = spouse.firstName + " está magoado demais para conversar"; return false; }
            if (r.affinity < FriendlyAffinity) { reason = "Com tão pouca afinidade, só na justiça"; return false; }
            return true;
        }

        /// <summary>
        /// What the player owes the spouse (negative: receives) when what each gained during the marriage is put
        /// together and shared, the player keeping <paramref name="keep"/> of the whole.
        /// </summary>
        public double SplitDue(CharacterState spouse, double keep = 0.5)
        {
            if (S.prenup || S.spouseId != spouse.id) return 0;
            double mine = Math.Max(0, Worth() - S.worthAtWedding), theirs = Math.Max(0, SpouseWorth(spouse) - S.spouseWorthAtWedding);
            return Math.Round(mine - (mine + theirs) * keep);
        }

        /// <summary>The couple's children under 18 who live in the player's home.</summary>
        public List<CharacterState> SharedKidsAtHome(CharacterState spouse)
        {
            var list = new List<CharacterState>();
            foreach (var kid in sim.family.Children())
            {
                if (kid.AgeYears(sim.Today) >= 18 || !sim.family.LivesWithPlayer(kid)) continue;
                var theirs = spouse.GetRelationship(kid.id);
                if (theirs != null && theirs.kind == RelationKind.Child) list.Add(kid);
            }
            return list;
        }

        /// <summary>
        /// Ends the marriage. Friendly: half and half, and the two decide where the children live. In court: lawyers
        /// are paid, the share depends on how well each side argues, and a judge decides about the children.
        /// </summary>
        public ActionResult Divorce(CharacterState spouse, bool friendly, bool kidsStay = true, bool spouseLeft = false)
        {
            var r = spouse != null ? P.GetRelationship(spouse.id) : null;
            if (r == null || r.kind != RelationKind.Spouse) return ActionResult.Fail("Vocês não são casados.");
            if (friendly && !CanDivorceFriendly(spouse, out string why)) return ActionResult.Fail(why + ".");
            var kids = SharedKidsAtHome(spouse);
            double keep = 0.5, fee = 0;
            if (!friendly)
            {
                float skill = P.Skill("negociacao") / 100f;
                keep = MathUtil.Clamp(0.5f + (skill - 0.5f) * 0.3f + sim.Rng.Noise(0.05f), 0.35f, 0.65f);
                double disputed = S.prenup ? 0 : Math.Max(0, Worth() - S.worthAtWedding);
                fee = Math.Floor(sim.economy.Price(LawyerFee) + disputed * LawyerShare);
                if (kids.Count > 0)
                {
                    float bond = 0;
                    foreach (var k in kids) { var kr = P.GetRelationship(k.id); bond += kr != null ? kr.affinity / 100f : 0.5f; }
                    float odds = 0.2f + 0.5f * bond / kids.Count + (P.job != null || P.retired ? 0.15f : 0f) - (sim.state.credit.defaulted ? 0.15f : 0f);
                    kidsStay = sim.Rng.Chance(MathUtil.Clamp(odds, 0.1f, 0.9f));
                }
            }
            double due = SplitDue(spouse, keep);
            bool prenup = S.prenup;

            sim.relationships.EndRomance(spouse);      // the ex leaves the house with what is theirs
            S.spouseId = "";
            S.divorces++;
            S.prenup = false;
            string exAccount = spouse.accountId;

            // Lawyers first, then the sharing: what cannot be paid today stays owed.
            if (fee > 0)
            {
                string law = AccountOfBusiness("office_law");
                PayFromPlayer(law, fee, "Advogados do divórcio");
                sim.economy.TransferUpTo(exAccount, law, Math.Floor(sim.economy.Price(LawyerFee)), "Advogados do divórcio");
            }
            double paid = 0;
            if (due > 0)
            {
                paid = PayFromPlayer(exAccount, due, "Partilha do divórcio");
                if (due - paid >= 1) { S.settlementTo = spouse.id; S.settlementOwed = MathUtil.Round2(S.settlementOwed + due - paid); }
            }
            else if (due < 0) paid = -sim.economy.TransferUpTo(exAccount, P.accountId, -due, "Partilha do divórcio");

            // Where the children live, and who helps to pay for them.
            var exHome = sim.HouseholdOf(spouse);
            foreach (var kid in kids)
            {
                if (!kidsStay && exHome != null && exHome.id != P.householdId)
                {
                    var from = sim.HouseholdOf(kid);
                    from?.memberIds.Remove(kid.id);
                    if (!exHome.memberIds.Contains(kid.id)) exHome.memberIds.Add(kid.id);
                    kid.householdId = exHome.id;
                    kid.homePlaceId = exHome.homePlaceId;
                    kid.accountId = exHome.accountId;
                }
                S.support.Add(new SupportState { kidId = kid.id, otherId = spouse.id, playerPays = !kidsStay });
                if (kid.AgeYears(sim.Today) >= 4)
                {
                    sim.npcs.Remember(kid, "meus pais se separaram", friendly ? -3f : -6f);
                    sim.relationships.Adjust("npc", kid.id, friendly ? -2 : -6);
                }
            }

            P.needs.Add("happiness", friendly ? -10 : -16);
            P.needs.Add("stress", friendly ? 10 : 18);
            if (!friendly) { P.attr.Add("reputation", -1); sim.npcs.Remember(spouse, spouseLeft ? "o nosso divórcio foi parar na justiça" : "me levou à justiça no divórcio", -6f); }
            else sim.npcs.Remember(spouse, "nos separamos sem briga", 2f);
            sim.events.SetMark("k_divorcio");

            string money = prenup || Math.Abs(due) < 1 ? "Cada um ficou com o que era seu."
                : due > 0 ? "Na partilha, " + spouse.firstName + " ficou com " + GameCalendar.Money(due) + (due - paid >= 1 ? " (" + GameCalendar.Money(due - paid) + " ainda a pagar)" : "") + "."
                : "Na partilha, você recebeu " + GameCalendar.Money(-paid) + ".";
            string children = kids.Count == 0 ? "" : kidsStay ? " " + (kids.Count == 1 ? kids[0].firstName + " fica" : "Os filhos ficam") + " com você, e " + spouse.firstName + " ajuda nas despesas."
                : " " + (kids.Count == 1 ? kids[0].firstName + " foi" : "Os filhos foram") + " morar com " + spouse.firstName + ", e você paga pensão a cada estação.";
            sim.Log(LogKind.Social, (spouseLeft ? spouse.firstName + " pediu o divórcio. " : "Você e " + spouse.firstName + " se divorciaram" + (friendly ? " em paz. " : " na justiça. "))
                + money + (fee > 0 ? " Os advogados custaram " + GameCalendar.Money(fee) + "." : "") + children, true);
            return ActionResult.Ok("Divórcio concluído.");
        }

        /// <summary>From the player's money, then from the savings: returns what could be paid.</summary>
        double PayFromPlayer(string to, double amount, string label)
        {
            var acc = sim.AccountOf(P);
            if (acc == null || amount <= 0) return 0;
            if (acc.balance < amount && acc.savings > 0)
            {
                double move = Math.Min(acc.savings, amount - Math.Max(0, acc.balance));
                acc.savings = MathUtil.Round2(acc.savings - move);
                acc.balance = MathUtil.Round2(acc.balance + move);
            }
            return sim.economy.TransferUpTo(acc.id, to, amount, label);
        }

        /// <summary>The account of a business of that kind (the player's city first), or the rest of the city.</summary>
        string AccountOfBusiness(string type)
        {
            string district = sim.world.DistrictOf(P.homePlaceId), other = null;
            foreach (var b in sim.state.businesses)
            {
                if (sim.content.TypeOf(b.placeId)?.id != type) continue;
                if (sim.world.DistrictOf(b.placeId) == district) return b.accountId;
                if (other == null) other = b.accountId;
            }
            return other ?? Eco.worldAccountId;
        }

        void SettleSeason()
        {
            // What is still owed from the sharing: whatever is above a week of living goes to the ex.
            if (S.settlementOwed >= 1)
            {
                var ex = sim.GetCharacter(S.settlementTo);
                if (ex == null || !ex.alive) { S.settlementOwed = 0; S.settlementTo = ""; }
                else
                {
                    double spare = Math.Max(0, sim.PlayerMoney - sim.economy.Price(EconomySystem.HouseholdReserve));
                    double paid = sim.economy.TransferUpTo(P.accountId, ex.accountId, Math.Min(S.settlementOwed, spare), "Partilha do divórcio");
                    S.settlementOwed = MathUtil.Round2(S.settlementOwed - paid);
                    if (paid < 1) { sim.bank.AddScore(-8); sim.npcs.Remember(ex, "ainda não me pagou a partilha", -2f); }
                    if (S.settlementOwed < 1) { S.settlementOwed = 0; S.settlementTo = ""; sim.Log(LogKind.Money, "A partilha do divórcio está paga.", true); }
                }
            }
            // The children of a divorce, until each comes of age.
            for (int i = S.support.Count - 1; i >= 0; i--)
            {
                var s = S.support[i];
                var kid = sim.GetCharacter(s.kidId);
                var other = sim.GetCharacter(s.otherId);
                if (kid == null || !kid.alive || kid.AgeYears(sim.Today) >= 18 || other == null || !other.alive) { S.support.RemoveAt(i); continue; }
                double amount = sim.economy.Price(SupportPerKid);
                if (s.playerPays)
                {
                    double paid = sim.economy.TransferUpTo(P.accountId, other.accountId, amount, "Pensão de " + kid.firstName);
                    if (paid < amount - 1)
                    {
                        sim.bank.AddScore(-10);
                        sim.npcs.Remember(kid, "a pensão não veio", -2f);
                        sim.Log(LogKind.Money, "A pensão de " + kid.firstName + " não foi paga inteira nesta estação.", true);
                    }
                }
                else sim.economy.TransferUpTo(other.accountId, P.accountId, amount, "Pensão de " + kid.firstName);
            }
        }

        // ------------------------------------------------------------------ pets

        public IReadOnlyList<PetState> Pets => S.pets;

        public bool HasPet(string need)
        {
            if (string.IsNullOrEmpty(need)) return true;
            foreach (var pet in S.pets) if (need == "any" || pet.species == need) return true;
            return false;
        }

        public static string PetNeedText(Simulation sim, string need) =>
            need == "any" ? "Você não tem um animal de estimação" : "Você não tem " + (sim.content.pets.TryGetValue(need, out var s) ? s.name.ToLowerInvariant() : need);

        /// <summary>Who pays for the animal: the player with a home of their own, or the family the player lives with.</summary>
        string PetPayer => sim.PlayerIsDependent ? sim.HouseholdOf(P).accountId : P.accountId;

        public bool CanGetPet(PetSpeciesDef species, bool shelter, out string reason)
        {
            reason = "";
            if (S.pets.Count >= MaxPets) { reason = "A casa já tem bichos demais"; return false; }
            if (shelter && species.shelterFee <= 0) { reason = "O abrigo não tem " + species.name.ToLowerInvariant(); return false; }
            if (sim.HouseholdOf(P) == null) { reason = "Você precisa de um lugar para morar"; return false; }
            if (sim.PlayerIsDependent)
            {
                if (sim.PlayerAge < 5) { reason = "A partir dos 5 anos"; return false; }
                if (sim.Today - S.lastPetAsk < PetAskCooldown) { reason = "Seus pais pediram um tempo para pensar"; return false; }
                return true;
            }
            double cost = sim.economy.Price(shelter ? species.shelterFee : species.price);
            if (sim.PlayerMoney < cost) { reason = "Custa " + GameCalendar.Money(cost); return false; }
            return true;
        }

        /// <summary>How likely the family is to say yes to an animal, when the player still lives with them.</summary>
        public float ParentsPetOdds(PetSpeciesDef species)
        {
            float kindness = 0.5f; int n = 0;
            foreach (var r in P.relationships)
            {
                if (r.kind != RelationKind.Mother && r.kind != RelationKind.Father) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c == null || !c.alive) continue;
                kindness = n == 0 ? c.personality.kindness : (kindness * n + c.personality.kindness) / (n + 1);
                n++;
            }
            var h = sim.HouseholdOf(P);
            var acc = h != null ? sim.GetAccount(h.accountId) : null;
            bool tight = h != null && (h.weeksInArrears > 0 || (acc != null && acc.balance < sim.economy.Price(species.upkeep * 6)));
            float odds = 0.15f + kindness * 0.5f + P.attr.discipline / 400f - (species.walks ? 0.1f : 0f) - (sim.youth.Grounded ? 0.3f : 0f);
            return tight ? Math.Min(0.05f, odds) : MathUtil.Clamp(odds, 0.05f, 0.9f);
        }

        public ActionResult GetPet(string speciesId, bool shelter)
        {
            if (!sim.content.pets.TryGetValue(speciesId, out var species)) return ActionResult.Fail("Espécie desconhecida.");
            if (!CanGetPet(species, shelter, out string reason)) return ActionResult.Fail(reason + ".");
            double cost = sim.economy.Price(shelter ? species.shelterFee : species.price);
            if (sim.PlayerIsDependent)
            {
                S.lastPetAsk = sim.Today;
                if (!sim.Rng.Chance(ParentsPetOdds(species)))
                {
                    P.needs.Add("happiness", -4);
                    return ActionResult.Fail("Seus pais disseram que agora não: um bicho é gasto e trabalho todo dia.");
                }
            }
            string to = shelter ? Eco.worldAccountId : AccountOfBusiness("pet_shop");
            if (sim.economy.TransferUpTo(PetPayer, to, cost, shelter ? "Adoção de " + species.name.ToLowerInvariant() : species.name) < cost - 0.01)
                return ActionResult.Fail("Faltou dinheiro.");
            long lifeDays = (long)(species.lifeYears * GameCalendar.DaysPerYear * sim.Rng.Range(0.8f, 1.2f));
            // The shelter's animals have a past: older, and not always in good health.
            long age = shelter ? (long)(lifeDays * sim.Rng.Range(0.1f, 0.5f)) : (long)(lifeDays * sim.Rng.Range(0.01f, 0.05f));
            var pet = new PetState
            {
                id = sim.NewId("pet"), species = species.id, name = PetName(species),
                birthDay = sim.Today - age, sinceDay = sim.Today, lastCareDay = sim.Today, lastWalkDay = sim.Today, lifeDays = lifeDays,
                health = shelter ? sim.Rng.Range(55f, 85f) : sim.Rng.Range(80f, 95f), joy = shelter ? 55 : 75, bond = shelter ? 30 : 20
            };
            S.pets.Add(pet);
            P.needs.Add("happiness", shelter ? 12 : 10);
            if (shelter) P.personality.kindness = MathUtil.Clamp01(P.personality.kindness + 0.01f);
            foreach (var kid in sim.family.Children()) if (sim.family.LivesWithPlayer(kid) && kid.AgeYears(sim.Today) >= 2) { sim.relationships.Adjust("npc", kid.id, 3); sim.npcs.Remember(kid, "trouxe " + pet.name + " para casa", 5f); }
            sim.Log(LogKind.Life, pet.name + ", " + AgeText(pet) + ", agora mora com você" + (shelter ? ": veio do abrigo." : "."), true);
            return ActionResult.Ok(pet.name + " chegou em casa.");
        }

        string PetName(PetSpeciesDef species)
        {
            var free = new List<string>();
            foreach (var n in species.names) if (!S.pets.Exists(p => p.name == n)) free.Add(n);
            return free.Count > 0 ? sim.Rng.Pick(free) : species.name + " " + (S.pets.Count + 1);
        }

        public string AgeText(PetState pet)
        {
            long days = sim.Today - pet.birthDay;
            int years = (int)(days / GameCalendar.DaysPerYear);
            return years >= 1 ? years + (years == 1 ? " ano" : " anos") : "filhote";
        }

        public string PetMood(PetState pet) =>
            pet.sick ? "Doente" : pet.unfed ? "Com fome" : pet.joy >= 70 ? "Feliz" : pet.joy >= 40 ? "Tranquilo" : pet.joy >= 20 ? "Carente" : "Triste";

        /// <summary>Gives the animal to somebody who can keep it. It is looked after; the house is emptier.</summary>
        public ActionResult GiveAway(PetState pet)
        {
            if (!S.pets.Remove(pet)) return ActionResult.Fail("Não está mais com você.");
            P.needs.Add("happiness", -4 - pet.bond / 12f);
            foreach (var kid in sim.family.Children()) if (sim.family.LivesWithPlayer(kid) && kid.AgeYears(sim.Today) >= 3) { sim.relationships.Adjust("npc", kid.id, -4); sim.npcs.Remember(kid, "deu " + pet.name + " embora", -5f); }
            sim.Log(LogKind.Life, pet.name + " foi morar com outra família.", true);
            return ActionResult.Ok(pet.name + " tem um novo lar.");
        }

        /// <summary>An activity of the "pets" kind was done: the animals it was about are better for it.</summary>
        public void OnPetCare(ActivityDef a, float scale)
        {
            if (a.category != "pets" || S.pets.Count == 0 || a.requiresPet == "") return;
            bool vet = a.places.Contains("vet"), groom = a.places.Contains("pet_shop") || a.id.Contains("banho"), walk = a.id.Contains("passear");
            foreach (var pet in S.pets)
            {
                if (a.requiresPet != "any" && pet.species != a.requiresPet) continue;
                pet.lastCareDay = sim.Today;
                if (walk) pet.lastWalkDay = sim.Today;
                pet.joy = MathUtil.Clamp100(pet.joy + (vet ? -4 : walk ? 16 : 10) * scale);
                pet.bond = MathUtil.Clamp100(pet.bond + (vet ? 1 : 2.5f) * scale);
                if (vet) { pet.health = MathUtil.Clamp100(pet.health + 30 * scale); if (pet.sick) { pet.sick = false; sim.Notify(pet.name + " está em tratamento e vai ficar bem."); } }
                else if (groom) pet.health = MathUtil.Clamp100(pet.health + 3 * scale);
            }
        }

        void PetsDay(long day)
        {
            if (S.pets.Count == 0) return;
            for (int i = S.pets.Count - 1; i >= 0; i--)
            {
                var pet = S.pets[i];
                if (!sim.content.pets.TryGetValue(pet.species, out var species)) { S.pets.RemoveAt(i); continue; }
                long age = day - pet.birthDay;
                bool lonely = day - pet.lastCareDay > 4, pent = species.walks && day - pet.lastWalkDay > 3;
                pet.joy = MathUtil.Clamp100(pet.joy - 1.5f - (lonely ? 1.5f : 0f) - (pent ? 2f : 0f) - (pet.unfed ? 4f : 0f));
                float health = 0.3f;
                if (pet.unfed) health -= 4f;
                if (pet.sick) health -= 2.5f;
                if (pet.joy < 25) health -= 0.6f;
                if (age > pet.lifeDays * 0.8f) health -= 0.6f;
                pet.health = MathUtil.Clamp(pet.health + health, 0, pet.sick ? 100 : 95);

                if (pet.health <= 0 || age >= pet.lifeDays) { PetDies(pet, age >= pet.lifeDays && !pet.unfed && !pet.sick); continue; }
                if (pet.joy <= 3 && (species.walks || species.id == "gato") && sim.Rng.Chance(0.15f))
                {
                    S.pets.RemoveAt(i);
                    P.needs.Add("happiness", -8);
                    sim.Log(LogKind.Life, pet.name + " fugiu de casa: fazia tempo que ninguém lhe dava atenção.", true);
                    continue;
                }
                // Company, for whoever looks after it.
                if (pet.joy >= 40 && P.alive)
                {
                    float close = 0.4f + pet.bond / 100f * 0.6f;
                    P.needs.Add("happiness", species.joy * close);
                    P.needs.Add("stress", -species.calm * close);
                }
            }
        }

        void PetDies(PetState pet, bool ofAge)
        {
            S.pets.Remove(pet);
            float grief = 6 + pet.bond / 8f;
            P.needs.Add("happiness", -grief);
            sim.events.SetMark("k_luto_pet");
            foreach (var kid in sim.family.Children()) if (sim.family.LivesWithPlayer(kid) && kid.AgeYears(sim.Today) >= 3) sim.npcs.Remember(kid, "perdemos " + pet.name, -2f);
            sim.Log(LogKind.Life, pet.name + (ofAge ? " morreu de velhice, depois de " + GameCalendar.FormatDays((int)(sim.Today - pet.sinceDay)) + " com você." : " não resistiu: faltou cuidado."), true);
        }

        void PetsSeason()
        {
            foreach (var pet in S.pets)
            {
                if (!sim.content.pets.TryGetValue(pet.species, out var species)) continue;
                double cost = sim.economy.Price(species.upkeep);
                double paid = sim.economy.TransferUpTo(PetPayer, AccountOfBusiness("pet_shop"), cost, "Ração e cuidados de " + pet.name);
                bool fed = paid >= cost - 0.01;
                if (!fed && !pet.unfed) sim.Log(LogKind.Money, "Não deu para comprar a ração de " + pet.name + " nesta estação.", true);
                pet.unfed = !fed;
                long age = sim.Today - pet.birthDay;
                float risk = 0.05f + (age > pet.lifeDays * 0.7f ? 0.12f : 0f) + (pet.joy < 30 ? 0.06f : 0f);
                if (!pet.sick && sim.Rng.Chance(risk))
                {
                    pet.sick = true;
                    sim.Log(LogKind.Life, pet.name + " adoeceu. Uma ida ao veterinário resolve; sem ela, piora a cada dia.", true);
                }
            }
        }

        // ------------------------------------------------------------------ family tree

        public class TreeLine { public string relation, name, detail; public bool alive; }

        static bool IsParent(RelationKind k) => k == RelationKind.Mother || k == RelationKind.Father;

        /// <summary>The family around the player, generation by generation, the dead included.</summary>
        public List<TreeLine> Tree()
        {
            var lines = new List<TreeLine>();
            var seen = new HashSet<string> { P.id };
            void Add(string relation, CharacterState c)
            {
                if (c == null || !seen.Add(c.id)) return;
                long day = sim.Today;
                string detail = c.alive ? c.AgeYears(day) + " anos" + (c.householdId == P.householdId ? " · mora com você" : "")
                    : GameCalendar.YearOf(c.birthDay) + "–" + GameCalendar.YearOf(c.deathDay);
                lines.Add(new TreeLine { relation = relation, name = c.FullName, detail = detail, alive = c.alive });
            }
            List<CharacterState> Of(CharacterState who, Func<RelationKind, bool> kind)
            {
                var list = new List<CharacterState>();
                if (who == null) return list;
                foreach (var r in who.relationships)
                {
                    if (!kind(r.kind)) continue;
                    var c = sim.GetCharacter(r.otherId);
                    if (c != null && !list.Contains(c)) list.Add(c);
                }
                list.Sort((a, b) => a.birthDay != b.birthDay ? a.birthDay.CompareTo(b.birthDay) : string.CompareOrdinal(a.id, b.id));
                return list;
            }
            string G(CharacterState c, string he, string she) => c.gender == Gender.Female ? she : he;

            var parents = Of(P, IsParent);
            foreach (var parent in parents)
                foreach (var grand in Of(parent, IsParent)) Add(G(grand, "Avô", "Avó"), grand);
            foreach (var parent in parents) Add(G(parent, "Pai", "Mãe"), parent);
            foreach (var parent in parents)
                foreach (var uncle in Of(parent, k => k == RelationKind.Sibling)) Add(G(uncle, "Tio", "Tia"), uncle);
            var siblings = Of(P, k => k == RelationKind.Sibling);
            foreach (var s in siblings) Add(G(s, "Irmão", "Irmã"), s);
            var partner = sim.GetCharacter(P.partnerId);
            if (partner != null) Add(sim.family.IsSpouse(partner) ? "Cônjuge" : G(partner, "Namorado", "Namorada"), partner);
            var kids = Of(P, k => k == RelationKind.Child);
            foreach (var kid in kids) Add(G(kid, "Filho", "Filha"), kid);
            foreach (var s in siblings)
                foreach (var n in Of(s, k => k == RelationKind.Child)) Add(G(n, "Sobrinho", "Sobrinha"), n);
            foreach (var kid in kids)
                foreach (var g in Of(kid, k => k == RelationKind.Child))
                {
                    Add(G(g, "Neto", "Neta"), g);
                    foreach (var gg in Of(g, k => k == RelationKind.Child)) Add(G(gg, "Bisneto", "Bisneta"), gg);
                }
            return lines;
        }

        /// <summary>Living relatives by blood or marriage, whoever they live with.</summary>
        public List<CharacterState> Relatives()
        {
            var list = new List<CharacterState>();
            foreach (var r in P.relationships)
            {
                if (!RelationshipSystem.IsFamily(r.kind) && r.kind != RelationKind.Spouse) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c != null && c.alive) list.Add(c);
            }
            return list;
        }

        // ------------------------------------------------------------------ occasions

        /// <summary>
        /// Relatives who live elsewhere call the family together from time to time, and somebody the player has not
        /// seen for a long while turns up in the street. Both arrive as decisions, the day after.
        /// </summary>
        void Occasions(long day)
        {
            if (sim.PlayerAge < 8 || sim.events.HasPending) return;
            if (day - S.lastGathering >= GatheringEvery && GameCalendar.Weekday(day) >= 4 && sim.content.events.ContainsKey(GatheringEvent))
            {
                var hosts = new List<CharacterState>();
                foreach (var c in Relatives()) if (c.householdId != P.householdId && c.AgeYears(day) >= 18) hosts.Add(c);
                if (hosts.Count >= 1 && sim.Rng.Chance(0.25f))
                {
                    S.lastGathering = day;
                    sim.events.Schedule(GatheringEvent, sim.Rng.Pick(hosts).id, 1);
                    return;
                }
            }
            if (day - S.lastEncounter >= EncounterEvery && sim.content.events.ContainsKey(EncounterEvent))
            {
                var old = new List<CharacterState>();
                foreach (var r in P.relationships)
                {
                    if (r.affinity < 35 || day - r.lastDay < 21 || RelationshipSystem.IsFamily(r.kind) || r.kind == RelationKind.Spouse || r.kind == RelationKind.Partner) continue;
                    var c = sim.GetCharacter(r.otherId);
                    if (c != null && c.alive && c.householdId != P.householdId && c.AgeYears(day) >= 8 && !sim.bonds.HoldsDeep(c)) old.Add(c);
                }
                if (old.Count > 0 && sim.Rng.Chance(0.12f))
                {
                    S.lastEncounter = day;
                    sim.events.Schedule(EncounterEvent, sim.Rng.Pick(old).id, 1);
                }
            }
        }

        // ------------------------------------------------------------------ time

        public void DayStart(long day)
        {
            if (!P.alive) return;
            if (S.engagedTo != "" && P.partnerId != S.engagedTo)
            {
                // The engagement ended with the romance.
                if (S.wedding != null) CancelWedding(true);
                S.engagedTo = "";
                S.prenup = false;
            }
            if (S.wedding != null && day >= S.wedding.day) HoldWedding();
            AdoptMarriage();
            PetsDay(day);
            Occasions(day);
        }

        /// <summary>
        /// A marriage this record does not know (a save from before weddings had terms, or a wedding made by an event):
        /// it is taken as it stands today, so that what the couple gains from now on is shared like any other.
        /// </summary>
        void AdoptMarriage()
        {
            var spouse = Spouse;
            if (spouse == null || S.spouseId == spouse.id) return;
            S.spouseId = spouse.id;
            S.engagedTo = "";
            S.marriedDay = P.partnerSince > 0 ? P.partnerSince : sim.Today;
            S.marriages = Math.Max(1, S.marriages);
            S.worthAtWedding = Worth();
            S.spouseWorthAtWedding = SpouseWorth(spouse);
        }

        public void SeasonTick(long day)
        {
            if (!P.alive) return;
            SettleSeason();
            PetsSeason();
        }

        // ------------------------------------------------------------------ pages

        /// <summary>The sections this system adds to the family app.</summary>
        public void AddTo(UiPage page)
        {
            sim.state.emergency.Describe(sim, page);
            if (sim.state.memorials.Count > 0)
            {
                page.Header("Cemitério da família");
                foreach (var id in sim.state.memorials)
                {
                    var person = sim.GetCharacter(id);
                    if (person == null) continue;
                    page.Button(person.FullName, "Visitar o túmulo · " + GameCalendar.FormatDay(person.deathDay), () =>
                    {
                        sim.state.visitGrave = person.id;
                        return null;
                    });
                }
            }
            var fiance = Fiance;
            var spouse = Spouse;
            if (fiance != null && spouse == null)
            {
                page.Header("Noivado");
                if (S.wedding != null)
                {
                    var style = Style(S.wedding.style);
                    long left = S.wedding.day - sim.Today;
                    page.Row("Casamento marcado", left <= 0 ? "hoje" : "em " + GameCalendar.FormatDays((int)left), style.name + (style.party ? " · " + GuestList(S.wedding.guests).Count + " convidados" : "") + (S.wedding.honeymoon ? " · com lua de mel" : ""));
                    page.Button("Desmarcar o casamento", "Metade do que foi pago volta; " + fiance.firstName + " não vai esquecer", () => { sim.Notify(CancelWedding().message); return null; });
                }
                page.Button(S.wedding != null ? "Mudar os planos" : "Planejar o casamento", "Estilo, convidados, data e lua de mel", WeddingPage);
                page.Button("Casar agora no registro civil", "Custa " + GameCalendar.Money(WeddingCost("civil", "familia", false)) + " · só vocês dois", () => { sim.Notify(MarryNow().message); return null; },
                    sim.PlayerMoney >= WeddingCost("civil", "familia", false));
                page.Button("Acordo antes do casamento: " + (S.prenup ? "cada um fica com o que é seu" : "não"), "Sem acordo, o que os dois ganharem depois de casados é dividido num divórcio",
                    () => { string m = SetPrenup(!S.prenup).message; if (m != "") sim.Notify(m); return null; });
            }
            if (spouse != null)
            {
                page.Header("Casamento");
                page.Row("Casados há", GameCalendar.FormatDays((int)Math.Max(0, sim.Today - S.marriedDay)), S.prenup ? "Com acordo: cada um fica com o que é seu" : "Sem acordo: o que veio depois é dos dois");
                page.Button("Divórcio", "Partilha, filhos e o que cada caminho custa", () => DivorcePage(spouse));
            }
            if (S.settlementOwed >= 1 || S.support.Count > 0)
            {
                page.Header("Depois do divórcio");
                if (S.settlementOwed >= 1) page.Row("Partilha a pagar", GameCalendar.Money(S.settlementOwed), "Sai do que sobrar a cada estação");
                foreach (var s in S.support)
                {
                    var kid = sim.GetCharacter(s.kidId);
                    if (kid != null) page.Row("Pensão de " + kid.firstName, GameCalendar.Money(sim.economy.Price(SupportPerKid)) + " por estação", s.playerPays ? "Você paga" : "Você recebe");
                }
            }
            page.Header("Animais de estimação");
            if (S.pets.Count == 0) page.Text("Nenhum bicho em casa.");
            foreach (var pet in S.pets)
            {
                var p = pet;
                page.Button(p.name, (sim.content.pets.TryGetValue(p.species, out var sp) ? sp.name : p.species) + " · " + AgeText(p) + " · " + PetMood(p), () => PetPage(p));
            }
            page.Button("Adotar ou comprar um bicho", sim.PlayerIsDependent ? "É preciso convencer a família" : "No abrigo ou na loja", PetsPage, S.pets.Count < MaxPets);
            page.Button("Árvore da família", S.generation > 1 ? S.generation + "ª geração" : "Quem veio antes e quem vem depois", TreePage);
        }

        UiPage WeddingPage() => WeddingPage(S.wedding != null ? S.wedding.style : "casa", S.wedding != null ? S.wedding.guests : "proximos", S.wedding != null && S.wedding.honeymoon);

        UiPage WeddingPage(string styleId, string scope, bool honeymoon)
        {
            var partner = Fiance;
            var page = new UiPage { title = "O casamento" };
            if (partner == null) { page.Text("Vocês não estão noivos."); return page; }
            var style = Style(styleId);
            double cost = WeddingCost(styleId, scope, honeymoon), theirs = PartnerPart(partner, cost);
            page.Row("Custo total", GameCalendar.Money(cost), theirs > 0 ? partner.firstName + " entra com " + GameCalendar.Money(theirs) : "Tudo por sua conta");
            page.Header("Estilo");
            foreach (var s in Styles)
            {
                var pick = s;
                page.Button((pick.id == styleId ? "● " : "○ ") + pick.name, pick.desc, () => WeddingPage(pick.id, scope, honeymoon), pick.id != styleId);
            }
            if (style.party)
            {
                page.Header("Convidados");
                for (int i = 0; i < GuestScopes.Length; i++)
                {
                    string pick = GuestScopes[i];
                    page.Button((pick == scope ? "● " : "○ ") + GuestScopeNames[i], GuestList(pick).Count + " pessoas", () => WeddingPage(styleId, pick, honeymoon), pick != scope);
                }
            }
            var missing = LeftOut(styleId, scope, partner);
            if (missing.Count > 0) page.Text((missing.Count == 1 ? missing[0].firstName + " é próximo de você e ficaria de fora." : missing.Count + " pessoas próximas ficariam de fora.") + " Elas vão lembrar.");
            page.Button("Lua de mel: " + (honeymoon ? "sim" : "não"), "Uma viagem a dois por " + GameCalendar.Money(sim.economy.Price(HoneymoonCost)), () => WeddingPage(styleId, scope, !honeymoon));
            page.Header("Data");
            bool can = CanPlan(styleId, scope, honeymoon, out string reason);
            foreach (int d in WeddingDates)
            {
                int days = d;
                page.Button("Marcar para daqui a " + GameCalendar.FormatDays(days), can ? "Você paga " + GameCalendar.Money(cost - theirs) + " agora" : reason,
                    () => { sim.Notify(Plan(styleId, scope, days, honeymoon).message); return sim.family.Page(); }, can);
            }
            return page;
        }

        UiPage DivorcePage(CharacterState spouse)
        {
            var page = new UiPage { title = "Divórcio" };
            if (Spouse != spouse) { page.Text("Vocês não são casados."); return page; }
            double due = SplitDue(spouse);
            page.Row("Partilha meio a meio", S.prenup ? "Não há" : due > 0 ? "Você paga " + GameCalendar.Money(due) : due < 0 ? "Você recebe até " + GameCalendar.Money(-due) : "Nada a dividir",
                S.prenup ? "Vocês assinaram que cada um fica com o que é seu" : "Divide-se o que cada um ganhou depois do casamento");
            var kids = SharedKidsAtHome(spouse);
            if (kids.Count > 0) page.Row("Filhos menores em casa", kids.Count.ToString(), "Quem não ficar com eles paga " + GameCalendar.Money(sim.economy.Price(SupportPerKid)) + " por filho, por estação");
            bool friendly = CanDivorceFriendly(spouse, out string why);
            page.Header("Em paz");
            if (kids.Count > 0)
            {
                page.Button("Separar em paz: os filhos ficam com você", friendly ? spouse.firstName + " ajuda nas despesas" : why, () => { sim.Notify(Divorce(spouse, true, true).message); return sim.family.Page(); }, friendly);
                page.Button("Separar em paz: os filhos vão com " + spouse.firstName, friendly ? "Você paga a pensão" : why, () => { sim.Notify(Divorce(spouse, true, false).message); return sim.family.Page(); }, friendly);
            }
            else page.Button("Separar em paz", friendly ? "Meio a meio, sem advogados" : why, () => { sim.Notify(Divorce(spouse, true).message); return sim.family.Page(); }, friendly);
            page.Header("Na justiça");
            page.Button("Levar ao juiz", "Advogados a partir de " + GameCalendar.Money(sim.economy.Price(LawyerFee)) + "; a sua parte fica entre 35% e 65%, conforme a sua negociação"
                + (kids.Count > 0 ? "; o juiz decide com quem os filhos ficam" : ""), () => { sim.Notify(Divorce(spouse, false).message); return sim.family.Page(); });
            return page;
        }

        UiPage PetsPage()
        {
            var page = new UiPage { title = "Um bicho para a casa" };
            bool dependent = sim.PlayerIsDependent;
            if (dependent) page.Text("Você mora com a família: quem decide, e quem paga, são eles. Boas notas, disciplina e contas em dia ajudam no sim.");
            foreach (var species in sim.content.petList)
            {
                var sp = species;
                page.Header(sp.name);
                page.Row("Vive cerca de", sp.lifeYears + " anos", "Ração e cuidados: " + GameCalendar.Money(sim.economy.Price(sp.upkeep)) + " por estação" + (sp.walks ? " · precisa passear" : ""));
                if (sp.shelterFee > 0)
                {
                    bool can = CanGetPet(sp, true, out string why);
                    page.Button(dependent ? "Pedir para adotar no abrigo" : "Adotar no abrigo", can ? "Taxa de " + GameCalendar.Money(sim.economy.Price(sp.shelterFee)) + " · já adulto, com uma história" : why,
                        () => { sim.Notify(GetPet(sp.id, true).message); return sim.family.Page(); }, can);
                }
                bool buy = CanGetPet(sp, false, out string whyNot);
                page.Button(dependent ? "Pedir um filhote da loja" : "Comprar um filhote", buy ? GameCalendar.Money(sim.economy.Price(sp.price)) : whyNot,
                    () => { sim.Notify(GetPet(sp.id, false).message); return sim.family.Page(); }, buy);
            }
            return page;
        }

        UiPage PetPage(PetState pet)
        {
            sim.content.pets.TryGetValue(pet.species, out var species);
            var page = new UiPage { title = pet.name, subtitle = (species != null ? species.name : pet.species) + " · " + AgeText(pet) };
            if (!S.pets.Contains(pet)) { page.Text("Não mora mais com você."); return page; }
            page.Stat("Saúde", pet.health / 100f, PetMood(pet));
            page.Stat("Alegria", pet.joy / 100f, Math.Round(pet.joy).ToString());
            page.Stat("Apego a você", pet.bond / 100f, Math.Round(pet.bond).ToString());
            page.Row("Com você há", GameCalendar.FormatDays((int)(sim.Today - pet.sinceDay)));
            if (pet.sick) page.Text("Está doente: leve ao veterinário.");
            if (pet.unfed) page.Text("A ração desta estação não foi paga.");
            if (species != null && species.walks && sim.Today - pet.lastWalkDay > 3) page.Text("Faz dias que não sai para passear.");
            page.Text("Brincar, alimentar, passear e levar ao veterinário são atividades de casa, da praça e das lojas.");
            page.Button("Dar para outra família", "Ele será bem cuidado; a casa fica mais vazia", () => { sim.Notify(GiveAway(pet).message); return sim.family.Page(); });
            return page;
        }

        UiPage TreePage()
        {
            var page = new UiPage { title = "Árvore da família", subtitle = P.FullName };
            if (S.ancestors.Count > 0)
            {
                page.Header("Vidas que você já viveu");
                foreach (var a in S.ancestors)
                    page.Row(a.name, GameCalendar.YearOf(a.birthDay) + "–" + GameCalendar.YearOf(a.deathDay), "Deixou " + GameCalendar.Money(a.left));
            }
            var tree = Tree();
            page.Header("Família");
            if (tree.Count == 0) page.Text("Você não tem família conhecida.");
            foreach (var line in tree) page.Row(line.relation, line.name, line.alive ? line.detail : "† " + line.detail);
            return page;
        }
    }
}
