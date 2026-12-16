using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ------------------------------------------------------------------------------------------ content (badge.json)

    /// <summary>One way of selling influence from inside the force (badge.json).</summary>
    public class BadgeInfluenceDef
    {
        public string id, name, desc = "";
        public string kind = "warn";           // warn | inquiry | record | release
        public float price;                    // at price index 1
        public float baseOdds = 0.5f, perLevel = 0.05f;
        public float suspOk = 8, suspFail = 20;
        public int minutes = 30, cooldownDays = 3;
        public float effect;                   // warn: pressure taken off the gang; record: evidence taken off the worst case
        public float rep;                      // name made on the street
    }

    /// <summary>Numbers of "a polícia por dentro". Everything is an abstract game rule.</summary>
    public class BadgeFile
    {
        public string profession = "policial";
        // The seized-goods room
        public int depotStart = 4, depotMax = 8, gunsMax = 3, gangStockMax = 12;
        public float depotRefill = 0.5f, depotPerHeat = 0.03f;
        public float gangStockChance = 0.35f;
        // Suspicion
        public float inquiryAt = 50, arrestAt = 100, inquiryEnd = 30, inquiryMult = 1.5f, inquiryPenalty = 0.2f;
        public float decayBase = 0.25f, decayPerf = 0.5f;
        public int inquiryCooldownDays = 14;
        public float minOdds = 0.1f, maxOdds = 0.9f;
        // Taking a weapon
        public int takeMinutes = 45;
        public float takeBase = 0.42f, takeDiscipline = 300, takeSkill = 250, takeLevel = 0.05f, takeSusp = 400;
        public float takeOkSusp = 3, takeFailSusp = 22, badFail = 0.3f;
        // Selling to the gang
        public float sellPrice = 220;
        public int sellMax = 3, sellMinutes = 30;
        public float sellSusp = 2.5f, sellRep = 1.5f, keepSusp = 1;
        // The criminal's side
        public float buyShare = 0.6f;
        public int runMinRank = 2, runDays = 3, runGuns = 2;
        public float runPay = 110, runRisk = 0.12f, runPresence = 0.25f, runHeat = 320, runSkill = 300, runEvidence = 85;
        // Influence
        public List<BadgeInfluenceDef> influence = new List<BadgeInfluenceDef>();
        // Protection money
        public int protectBase = 1, protectPerLevel = 1, protectMinutes = 30;
        public float protectPay = 20, protectShare = 0.15f, protectSusp = 2f;
        public float protectOdds = 0.6f, protectOddsLevel = 0.07f, protectFailSusp = 10;
        public float complaintBase = 0.07f, complaintSusp = 500, complaintJump = 10;
        // The honest side
        public float reportBelow = 20, reportPerf = 12, reportReputation = 4, reportGangHeat = 15;
        public int reportHostileDays = 28, reportMinutes = 60;
        // The inquiry
        public float blameBase = 0.45f, blameDiscipline = 400, blameLevel = 0.05f, blameOkTo = 25, blameFail = 20;
        public float lowProfileDrop = 15, lowProfileTo = 40;
        public float payTo = 25;
    }

    /// <summary>A diverted-weapons run for the gang, from the criminal's side.</summary>
    public class ArmsRunState
    {
        public string pickup = "", drop = "";
        public bool carrying;
        public double pay;
        public long deadlineDay;
    }

    /// <summary>The officer's side business, and what internal affairs knows of it.</summary>
    public class BadgeState
    {
        public float suspicion;                // 0..100: internal affairs looking at the officer
        public int guns;                       // weapons taken from the seized-goods room and not yet sold
        public int depot = -1;                 // weapons available in that room (-1: not yet filled from the content)
        public int gangGuns;                   // what the gang keeps of what it bought
        public List<string> protectedBiz = new List<string>();   // businesses paying the officer
        public int taken, sold, deals, complaints, kept;
        public double earned, collected;       // all that came in by the side door / by protection alone
        public bool inquiry, inquiryAsked;
        public long inquiryDay = -1000, inquiryBlockedUntil = -1;
        public long lastDirtyDay = -100, lowUntil = -1;
        public bool barred;                    // fired or convicted: the force never takes this person back
        public bool reported;
        public Dictionary<string, long> cool = new Dictionary<string, long>();
        public ArmsRunState armsRun;
    }

    public partial class CrimeSystem
    {
        /// <summary>Marks the police side gives by itself.</summary>
        public static readonly string[] BadgeMarks = { "pol_integro", "pol_expulso" };

        /// <summary>Keys of the "badge" condition and effect (events_badge.json is checked against these).</summary>
        public static readonly string[] BadgeConditionKeys =
        {
            "officer", "suspicionAbove", "suspicionBelow", "inquiry", "dirty", "honest", "protected", "guns", "gangRank", "canPay", "levelAtLeast", "barred", "depotAbove", "gangStock"
        };

        public static readonly string[] BadgeEffectKeys =
        {
            "susp", "lowprofile", "blame", "pay", "confess", "share", "heat", "street", "returnGun", "buy", "close"
        };

        public const string InquiryEvent = "bd_inquerito";

        BadgeFile Bf => sim.content.badge;
        BadgeState Bd => S.badge;

        /// <summary>The player's job is the police one.</summary>
        public bool OnTheForce => P != null && P.job != null && P.job.professionId == Bf.profession;

        public BadgeState Badge => S.badge;

        /// <summary>The rank on the force, capped for the formulas (0 = the first one).</summary>
        int Lvl => P.job == null ? 0 : Math.Min(Math.Max(P.job.level, 0), 4);

        /// <summary>Never took anything for what was sold: weapons, influence or protection.</summary>
        public bool NeverSold => Bd.sold == 0 && Bd.deals == 0 && Bd.collected <= 0;

        public int Depot { get { if (Bd.depot < 0) Bd.depot = Bf.depotStart; return Bd.depot; } }

        static bool Quiet(string type) => type == "hideout" || type == "police" || type == "prison";

        // ------------------------------------------------------------------------------------------ suspicion

        public string SuspicionLabel(float v) =>
            v < 15 ? "ninguém reparou" : v < 35 ? "comentários nos corredores" : v < Bf.inquiryAt ? "assuntos internos está de olho" : v < 80 ? "sob inquérito" : "prestes a ser preso";

        /// <summary>Raises the meter: with an inquiry open everything weighs more. Opens the inquiry or arrests when a line is crossed.</summary>
        void AddSusp(float v, bool touch = true)
        {
            if (v > 0 && Bd.inquiry) v *= Bf.inquiryMult;
            Bd.suspicion = MathUtil.Clamp100(Bd.suspicion + v);
            if (v > 0 && touch) Bd.lastDirtyDay = sim.Today;
            CheckSuspicion();
        }

        void CheckSuspicion()
        {
            var b = Bd;
            if (!OnTheForce) return;
            if (b.suspicion >= Bf.arrestAt) { ArrestOfficer("Assuntos internos chegou ao fundo do que você fazia por fora.", false); return; }
            if (b.suspicion >= Bf.inquiryAt && !b.inquiry && sim.Today >= b.inquiryBlockedUntil)
            {
                b.inquiry = true; b.inquiryDay = sim.Today; b.inquiryAsked = false;
                sim.Log(LogKind.Career, "Assuntos internos abriu um inquérito sobre você.", true);
            }
            if (b.inquiry && !b.inquiryAsked) AskInquiry();
        }

        void AskInquiry()
        {
            if (sim.events.HasPending) return;
            if (!sim.content.events.TryGetValue(InquiryEvent, out var ev)) return;
            Bd.inquiryAsked = true;
            sim.events.Ask(ev, null);
        }

        /// <summary>The bad turn of a failed dirty action: sometimes it goes straight to an inquiry.</summary>
        void BadFailure()
        {
            if (!sim.Rng.Chance(Bf.badFail)) return;
            if (Bd.suspicion < Bf.inquiryAt) Bd.suspicion = Bf.inquiryAt;
            CheckSuspicion();
        }

        float Odds(float v) => MathUtil.Clamp(v, Bf.minOdds, Bf.maxOdds);

        // ------------------------------------------------------------------------------------------ the clock

        /// <summary>Once a day: suspicion falls on quiet days, the inquiry opens or closes, and a diverted run can expire.</summary>
        public void BadgeDay(long day)
        {
            var b = Bd;
            if (b.armsRun != null && (!S.member || day > b.armsRun.deadlineDay)) FailArmsRun();
            if (!OnTheForce)
            {
                if (b.inquiry) { b.inquiry = false; b.inquiryAsked = false; }
                if (b.suspicion > 0) b.suspicion = Math.Max(0, b.suspicion - 1f);
                return;
            }
            bool quiet = day - b.lastDirtyDay >= 2;
            if (quiet && b.suspicion > 0)
                b.suspicion = Math.Max(0, b.suspicion - (Bf.decayBase + P.job.performance / 100f * Bf.decayPerf));
            if (b.inquiry && b.suspicion < Bf.inquiryEnd)
            {
                b.inquiry = false; b.inquiryAsked = false;
                b.inquiryBlockedUntil = day + Bf.inquiryCooldownDays;
                sim.Log(LogKind.Career, "O inquérito contra você foi arquivado por falta de provas.", true);
            }
            CheckSuspicion();
        }

        /// <summary>Weekly: the seized-goods room fills again, the gang's stock grows by itself without an officer, protection is collected.</summary>
        public void BadgeWeek(long day)
        {
            var b = Bd;
            float add = Bf.depotRefill + S.gangHeat * Bf.depotPerHeat;
            int n = (int)Math.Floor(add);
            if (Rng.Hash01(day, 9101) < add - n) n++;
            b.depot = Math.Min(Bf.depotMax, Depot + n);

            if (!OnTheForce)
            {
                // An abstract corrupt contact feeds the gang's stock slowly.
                if (Rng.Hash01(day, 9102) < Bf.gangStockChance) b.gangGuns = Math.Min(Bf.gangStockMax, b.gangGuns + 1);
                if (b.protectedBiz.Count > 0) b.protectedBiz.Clear();
                return;
            }
            ProtectionWeek(day);
        }

        void ProtectionWeek(long day)
        {
            var b = Bd;
            double total = 0;
            var stash = sim.GetAccount(S.stashAccountId);   // made when the first shop was added: the clock never creates accounts
            if (stash == null) return;
            for (int i = b.protectedBiz.Count - 1; i >= 0; i--)
            {
                var biz = sim.GetBusiness(b.protectedBiz[i]);
                if (biz == null) { b.protectedBiz.RemoveAt(i); continue; }
                var acc = sim.GetAccount(biz.accountId);
                double want = Math.Min(sim.economy.Price(Bf.protectPay), Math.Max(0, acc?.balance ?? 0) * Bf.protectShare);
                double paid = sim.economy.TransferUpTo(biz.accountId, stash.id, want, "Proteção");
                biz.weekCosts += paid;
                total += paid;
                b.collected += paid; b.earned += paid;
                AddSusp(Bf.protectSusp);
                if (!OnTheForce) return;   // the suspicion arrested the officer
                if (Rng.Hash01(day, Rng.StableHash(biz.id) + 9301) < Bf.complaintBase + b.suspicion / Bf.complaintSusp)
                {
                    b.complaints++;
                    sim.Log(LogKind.Career, "Um comerciante reclamou de um policial que cobra para \"proteger\" a loja.", true);
                    AddSusp(Bf.complaintJump);
                    if (!OnTheForce) return;
                }
            }
            if (total > 0) sim.Log(LogKind.Money, "A proteção da semana rendeu " + GameCalendar.Money(total) + " em dinheiro guardado.");
        }

        // ------------------------------------------------------------------------------------------ guards

        bool CanDirty(out string why)
        {
            why = "";
            if (!Available) { why = "A partir dos " + Cfg.minAge + " anos"; return false; }
            if (!OnTheForce) { why = "Só para quem é policial"; return false; }
            if (Held) { why = "A polícia já está com você"; return false; }
            if (Bd.lowUntil >= sim.Today) { why = "Quieto até " + GameCalendar.FormatDay(Bd.lowUntil)  + ", como combinado"; return false; }
            return true;
        }

        bool CoolLeft(string id, out string why)
        {
            why = "";
            if (Bd.cool.TryGetValue(id, out long until) && until > sim.Today) { why = "De novo só em " + GameCalendar.FormatDays((int)(until - sim.Today)); return false; }
            return true;
        }

        // ------------------------------------------------------------------------------------------ the seized-goods room

        public float TakeChance() =>
            Odds(Bf.takeBase + P.attr.discipline / Bf.takeDiscipline + P.Skill("furtividade") / Bf.takeSkill + Lvl * Bf.takeLevel
                 - (Bd.inquiry ? Bf.inquiryPenalty : 0f) - Bd.suspicion / Bf.takeSusp);

        public bool CanTake(out string why)
        {
            if (!CanDirty(out why)) return false;
            if (Depot <= 0) { why = "O depósito está vazio: espere a próxima apreensão"; return false; }
            if (Bd.guns >= Bf.gunsMax) { why = "Você já carrega " + Bd.guns + ": venda antes de pegar mais"; return false; }
            return true;
        }

        /// <summary>One weapon out of the seized-goods room. A failure draws attention; a bad one opens an inquiry.</summary>
        public ActionResult TakeWeapon()
        {
            if (!CanTake(out string why)) return ActionResult.Fail(why);
            float odds = TakeChance();
            sim.time.Advance(Bf.takeMinutes);
            var b = Bd;
            P.needs.Add("stress", 5);
            if (sim.Rng.Chance(odds))
            {
                b.depot = Depot - 1; b.guns++; b.taken++;
                P.AddSkill("furtividade", 1.2f);
                AddSusp(Bf.takeOkSusp);
                return ActionResult.Ok("Uma arma saiu do depósito de apreensões sem registro. Você está com " + b.guns + ".");
            }
            P.AddSkill("furtividade", 0.5f);
            P.needs.Add("stress", 6);
            AddSusp(Bf.takeFailSusp);
            if (OnTheForce) BadFailure();
            return ActionResult.Ok("Um colega entrou no depósito na hora errada. Você largou tudo, mas ele estranhou.");
        }

        // ------------------------------------------------------------------------------------------ selling to the gang

        public double WeaponPrice => sim.economy.Price(Bf.sellPrice);

        public bool CanSell(string place, out string why)
        {
            if (!CanDirty(out why)) return false;
            if (TypeId(place) != "hideout") { why = "A facção compra no esconderijo"; return false; }
            if (Hostile) { why = "Depois do que houve, a facção não quer ver você"; return false; }
            if (Bd.guns <= 0) { why = "Você não tem armas desviadas"; return false; }
            if (Gang.balance + 1e-6 < WeaponPrice) { why = "O caixa da facção está vazio: volte depois"; return false; }
            return true;
        }

        /// <summary>The gang buys what was diverted: money from the gang account to the hidden money, street name up, suspicion a little up.</summary>
        public ActionResult SellWeapons(string place)
        {
            if (!CanSell(place, out string why)) return ActionResult.Fail(why);
            var b = Bd;
            sim.time.Advance(Bf.sellMinutes);
            int count = 0;
            double total = 0;
            while (b.guns > 0 && count < Bf.sellMax && Gang.balance + 1e-6 >= WeaponPrice)
            {
                if (!sim.economy.Transfer(Gang.id, Stash.id, WeaponPrice, "Venda de armas")) break;
                b.guns--; b.sold++; b.gangGuns++; count++;
                total += WeaponPrice;
                AddRep(Bf.sellRep);
                AddSusp(Bf.sellSusp);
                if (!OnTheForce) break;   // arrested by its own weight
            }
            b.earned += total;
            if (count == 0) return ActionResult.Fail("A facção não fechou negócio.");
            return ActionResult.Ok(count + (count == 1 ? " arma vendida" : " armas vendidas") + " por " + GameCalendar.Money(total) + ", em dinheiro guardado." + (b.guns > 0 ? " Sobraram " + b.guns + "." : ""));
        }

        /// <summary>Keeps one for oneself: it becomes the item "arma".</summary>
        public ActionResult KeepWeapon()
        {
            if (!CanDirty(out string why)) return ActionResult.Fail(why);
            if (Bd.guns <= 0) return ActionResult.Fail("Você não tem armas desviadas.");
            Bd.guns--; Bd.kept++;
            P.items["arma"] = P.ItemCount("arma") + 1;
            AddSusp(Bf.keepSusp);
            return ActionResult.Ok("Você guardou uma para si.");
        }

        // ------------------------------------------------------------------------------------------ the criminal's side

        public bool IsBuyer => !OnTheForce && S.member && S.rank >= Bf.runMinRank;

        public double GangWeaponPrice => sim.economy.Price(sim.content.items.TryGetValue("arma", out var it) ? it.price * Bf.buyShare : 500);

        public bool CanBuyGun(out string why)
        {
            why = "";
            if (!IsBuyer) { why = "A partir de " + RankName(Bf.runMinRank).ToLowerInvariant(); return false; }
            if (Held) { why = "A polícia já está com você"; return false; }
            if (Bd.gangGuns <= 0) { why = "A facção está sem armas desviadas"; return false; }
            if (Dirty + sim.PlayerMoney + 1e-6 < GangWeaponPrice) { why = "Custa " + GameCalendar.Money(GangWeaponPrice); return false; }
            return true;
        }

        /// <summary>A diverted weapon from the gang's stock, cheaper than the anonymous market.</summary>
        public ActionResult BuyGun()
        {
            if (!CanBuyGun(out string why)) return ActionResult.Fail(why);
            if (!Pay(GangWeaponPrice, Gang.id, "Arma da facção")) return ActionResult.Fail("Custa " + GameCalendar.Money(GangWeaponPrice) + ".");
            Bd.gangGuns--;
            P.items["arma"] = P.ItemCount("arma") + 1;
            AddRep(0.5f);
            return ActionResult.Ok("Você levou uma pistola do estoque da facção por " + GameCalendar.Money(GangWeaponPrice) + ".");
        }

        public bool CanTakeArmsJob(out string why)
        {
            why = "";
            if (!IsBuyer) { why = "A partir de " + RankName(Bf.runMinRank).ToLowerInvariant(); return false; }
            if (Held || S.jailPending) { why = "A polícia já está com você"; return false; }
            if (Hostile) { why = "A facção não confia em você agora"; return false; }
            if (S.run != null || Bd.armsRun != null) { why = "Termine a entrega que já pegou"; return false; }
            if (!CoolLeft("armsjob", out why)) return false;
            return true;
        }

        public float ArmsRisk() =>
            MathUtil.Clamp(Bf.runRisk + Presence(SectorOfPlace(Cfg.station)) * Bf.runPresence + S.heat / Bf.runHeat - P.Skill("furtividade") / Bf.runSkill, 0.03f, 0.6f);

        public ActionResult TakeArmsJob()
        {
            if (!CanTakeArmsJob(out string why)) return ActionResult.Fail(why);
            double pay = MathUtil.Round2(sim.economy.Price(Bf.runPay) * (1f + S.rank * 0.1f) * sim.Rng.Range(0.9f, 1.2f));
            Bd.armsRun = new ArmsRunState { pickup = Cfg.station, drop = Cfg.hideout, pay = pay, deadlineDay = sim.Today + Bf.runDays };
            Bd.cool["armsjob"] = sim.Today + 1;
            return ActionResult.Ok("Busque o pacote perto de " + sim.content.PlaceName(Cfg.station) + " e traga para cá em até " + GameCalendar.FormatDays(Bf.runDays) + ". Paga " + GameCalendar.Money(pay) + ".");
        }

        public ActionResult PickUpArms()
        {
            var run = Bd.armsRun;
            if (run == null || run.carrying) return ActionResult.Fail("Não há nada para pegar.");
            float risk = ArmsRisk();
            sim.time.Advance(20);
            P.needs.Add("stress", 6);
            if (sim.Rng.Chance(risk))
            {
                var k = OpenCase("armas_policia", "Tráfico de armas desviadas", false, 4, 0);
                k.evidence = Math.Max(k.evidence, Bf.runEvidence);
                Bd.armsRun = null;
                Arrest("Pegaram você com armas que saíram da delegacia.");
                return ActionResult.Ok("Deu errado: você foi pego com o pacote.");
            }
            run.carrying = true;
            P.AddSkill("furtividade", 1.5f);
            return ActionResult.Ok("Pacote na mochila. Leve para " + sim.content.PlaceName(run.drop) + " sem chamar atenção.");
        }

        public ActionResult DeliverArms()
        {
            var run = Bd.armsRun;
            if (run == null || !run.carrying) return ActionResult.Fail("Você não está com o pacote.");
            sim.time.Advance(10);
            double paid = sim.economy.TransferUpTo(Gang.id, Stash.id, run.pay, "Entrega de armas");
            Bd.armsRun = null;
            Bd.gangGuns = Math.Min(Bf.gangStockMax, Bd.gangGuns + Bf.runGuns);
            AddRep(4); AddHeat(3);
            S.gangHeat = MathUtil.Clamp100(S.gangHeat + 2);
            OpenCase("armas_policia", "Tráfico de armas desviadas", false, 4, 6f * sim.Rng.Range(0.3f, 1f));
            return ActionResult.Ok("Entrega feita. " + (paid > 0 ? "Recebeu " + GameCalendar.Money(paid) + "." : "O caixa da facção está vazio: ficam devendo."));
        }

        void FailArmsRun()
        {
            var run = Bd.armsRun;
            Bd.armsRun = null;
            if (run == null || !S.member) return;
            AddRep(-3);
            if (run.carrying)
            {
                S.hostileUntilDay = Math.Max(S.hostileUntilDay, sim.Today + 14);
                sim.Log(LogKind.Life, "Você sumiu com o pacote de armas da facção. Por duas semanas, é melhor não aparecer em " + sim.world.SectorName(Cfg.gangSector) + ".", true);
            }
            else sim.Log(LogKind.Life, "Você não buscou o pacote de armas no prazo. A facção anotou.");
        }

        // ------------------------------------------------------------------------------------------ selling influence

        public BadgeInfluenceDef InfluenceDef(string id) { foreach (var d in Bf.influence) if (d.id == id) return d; return null; }

        public float InfluenceOdds(BadgeInfluenceDef d) =>
            Odds(d.baseOdds + Lvl * d.perLevel + (P.attr.discipline - 50f) / 400f - (Bd.inquiry ? Bf.inquiryPenalty : 0f) - Bd.suspicion / 500f);

        public bool CanInfluence(BadgeInfluenceDef d, out string why)
        {
            if (!CanDirty(out why)) return false;
            if (!CoolLeft("inf:" + d.id, out why)) return false;
            if (d.kind == "record" && WorstCase() == null) { why = "Não há investigação contra você"; return false; }
            if (d.kind == "record" && Dirty + sim.PlayerMoney + 1e-6 < sim.economy.Price(d.price)) { why = "Custa " + GameCalendar.Money(sim.economy.Price(d.price)); return false; }
            return true;
        }

        /// <summary>A business that can pay a client's price, picked by a stable hash of the day; the world account when none can.</summary>
        string PickClient(string salt, double price)
        {
            var list = new List<BusinessState>();
            foreach (var biz in sim.state.businesses)
            {
                if (biz.ownerId == "gov" || biz.ownerId == P.id || Quiet(TypeId(biz.placeId))) continue;
                if ((sim.GetAccount(biz.accountId)?.balance ?? 0) >= price) list.Add(biz);
            }
            if (list.Count == 0) return World;
            return list[(int)(Rng.Hash01(sim.Today, Rng.StableHash(salt) + 9401) * list.Count) % list.Count].accountId;
        }

        string PickHouseholdAccount(string salt, double price)
        {
            var list = new List<HouseholdState>();
            foreach (var h in sim.state.households)
                if (h.id != P.householdId && (sim.GetAccount(h.accountId)?.balance ?? 0) > price) list.Add(h);
            if (list.Count == 0) return null;
            return list[(int)(Rng.Hash01(sim.Today, Rng.StableHash(salt) + 9402) * list.Count) % list.Count].accountId;
        }

        public ActionResult DoInfluence(BadgeInfluenceDef d)
        {
            if (!CanInfluence(d, out string why)) return ActionResult.Fail(why);
            var b = Bd;
            float odds = InfluenceOdds(d);
            double price = sim.economy.Price(d.price);
            sim.time.Advance(d.minutes);
            b.cool["inf:" + d.id] = sim.Today + d.cooldownDays;
            P.needs.Add("stress", 4);
            if (!sim.Rng.Chance(odds))
            {
                if (d.kind == "record") { var k = WorstCase(); if (k != null) k.evidence = MathUtil.Clamp100(k.evidence + 10f); }
                AddSusp(d.suspFail);
                if (OnTheForce) BadFailure();
                return ActionResult.Ok("Não deu certo: alguém viu o movimento e fez perguntas.");
            }
            string msg;
            switch (d.kind)
            {
                case "warn":
                {
                    double paid = sim.economy.TransferUpTo(Gang.id, Stash.id, price, d.name);
                    S.gangHeat = MathUtil.Clamp100(S.gangHeat - d.effect);
                    AddRep(d.rep);
                    b.earned += paid;
                    msg = "A facção ficou de sobreaviso: a pressão da polícia sobre ela cai." + (paid > 0 ? " Pagaram " + GameCalendar.Money(paid) + "." : " O caixa estava vazio: ficam devendo.");
                    break;
                }
                case "inquiry":
                {
                    string from = PickClient(d.id, price);
                    double paid = sim.economy.TransferUpTo(from, Stash.id, price, d.name);
                    foreach (var x in sim.state.businesses) if (x.accountId == from) { x.weekCosts += paid; break; }
                    b.earned += paid;
                    msg = "O inquérito de um cliente sumiu da mesa. Ele pagou " + GameCalendar.Money(paid) + ".";
                    break;
                }
                case "record":
                {
                    Pay(price, World, "Por fora");
                    var k = WorstCase();
                    if (k != null)
                    {
                        k.evidence = Math.Max(0, k.evidence - d.effect);
                        if (k.evidence <= 0) S.cases.Remove(k);
                    }
                    msg = "Um colega do arquivo mexeu na sua ficha. O caso perdeu força.";
                    break;
                }
                default:   // release
                {
                    string acc = PickHouseholdAccount(d.id, price);
                    double paid = 0;
                    if (acc != null) paid = sim.economy.TransferUpTo(acc, Stash.id, Math.Min(price, sim.GetAccount(acc).balance * 0.5), d.name);
                    b.earned += paid;
                    msg = acc != null ? "Um detido saiu antes da hora. A família pagou " + GameCalendar.Money(paid) + "." : "Não havia ninguém com dinheiro para pagar.";
                    break;
                }
            }
            b.deals++;
            AddSusp(d.suspOk);
            return ActionResult.Ok(msg);
        }

        // ------------------------------------------------------------------------------------------ protection money

        public int ProtectMax => Bf.protectBase + Lvl * Bf.protectPerLevel;

        public float ProtectOdds() => Odds(Bf.protectOdds + Lvl * Bf.protectOddsLevel - (Bd.inquiry ? Bf.inquiryPenalty : 0f));

        /// <summary>Businesses of the station's neighbourhood that could be asked.</summary>
        public List<BusinessState> ProtectCandidates(string place)
        {
            var list = new List<BusinessState>();
            string sector = SectorOfPlace(place);
            foreach (var biz in sim.state.businesses)
            {
                if (biz.ownerId == "gov" || biz.ownerId == P.id || Quiet(TypeId(biz.placeId))) continue;
                if (SectorOfPlace(biz.placeId) != sector || Bd.protectedBiz.Contains(biz.id)) continue;
                list.Add(biz);
            }
            return list;
        }

        public bool CanProtect(out string why)
        {
            if (!CanDirty(out why)) return false;
            if (Bd.protectedBiz.Count >= ProtectMax) { why = "No seu posto, no máximo " + ProtectMax; return false; }
            return true;
        }

        public ActionResult AddProtection(BusinessState biz)
        {
            if (!CanProtect(out string why)) return ActionResult.Fail(why);
            if (biz == null || Bd.protectedBiz.Contains(biz.id)) return ActionResult.Fail("Esse comércio já paga.");
            float odds = ProtectOdds();
            var keep = Stash;   // the hidden account exists from the first shop on
            sim.time.Advance(Bf.protectMinutes);
            if (sim.Rng.Chance(odds))
            {
                Bd.protectedBiz.Add(biz.id);
                AddSusp(Bf.protectSusp);
                return ActionResult.Ok(biz.name + " passa a pagar toda semana.");
            }
            AddSusp(Bf.protectFailSusp);
            return ActionResult.Ok(biz.name + " recusou e comentou com os vizinhos.");
        }

        public ActionResult DropProtection(string bizId)
        {
            if (!Bd.protectedBiz.Remove(bizId)) return ActionResult.Fail("Esse comércio não paga.");
            return ActionResult.Ok("Você deixou o comércio em paz.");
        }

        // ------------------------------------------------------------------------------------------ the honest side

        public bool CanReport(out string why)
        {
            why = "";
            if (!OnTheForce) { why = "Só para quem é policial"; return false; }
            if (Held) { why = "A polícia já está com você"; return false; }
            if (Bd.reported || sim.events.HasMark("pol_integro")) { why = "Você já denunciou um esquema"; return false; }
            if (Bd.suspicion >= Bf.reportBelow) { why = "Com a sua ficha, ninguém ouviria"; return false; }
            if (!NeverSold) { why = "Quem já recebeu por fora não denuncia"; return false; }
            if (Bd.guns > 0) { why = "Você está com armas desviadas"; return false; }
            return true;
        }

        public ActionResult ReportScheme()
        {
            if (!CanReport(out string why)) return ActionResult.Fail(why);
            sim.time.Advance(Bf.reportMinutes);
            Bd.reported = true;
            P.job.performance = MathUtil.Clamp100(P.job.performance + Bf.reportPerf);
            P.attr.Add("reputation", Bf.reportReputation);
            if (S.member) LeaveGang(false);
            S.hostileUntilDay = Math.Max(S.hostileUntilDay, sim.Today + Bf.reportHostileDays);
            S.gangHeat = MathUtil.Clamp100(S.gangHeat + Bf.reportGangHeat);
            Raid("Uma denúncia de dentro da polícia levou a operação a pontos da facção.");
            sim.events.SetMark("pol_integro");
            sim.phone.AddNews("Policial denuncia um esquema", "Uma denúncia feita por um agente de " + sim.world.layout.name + " abriu uma frente contra " + Cfg.gangName + ".");
            return ActionResult.Ok("Você levou o que sabia aos seus superiores. A corporação ouviu, e a facção não esquece: fique longe de " + sim.world.SectorName(Cfg.gangSector) + " até " + GameCalendar.FormatDay(S.hostileUntilDay) + ".");
        }

        // ------------------------------------------------------------------------------------------ arrest of the officer

        void ArrestOfficer(string text, bool confessed)
        {
            var b = Bd;
            var pe = sim.state.events.pending;
            if (pe != null && pe.eventId == InquiryEvent) sim.state.events.pending = null;
            sim.career.Fire(P, "Corrupção policial.");
            OpenCase("corrupcao_policial", "Corrupção policial", false, 4, 95f);
            b.depot = Math.Min(Bf.depotMax, Depot + b.guns);   // the weapons held are seized and go back to the room
            b.guns = 0;
            b.protectedBiz.Clear();
            b.barred = true;
            b.suspicion = 0;
            b.inquiry = false; b.inquiryAsked = false;
            sim.events.SetMark("pol_expulso");
            if (confessed) S.surrendered = true;
            Arrest(text);
        }

        /// <summary>The force never takes back someone it fired or convicted.</summary>
        bool BadgeBars(ProfessionDef prof, out string reason)
        {
            reason = "";
            if (prof.id != Bf.profession || !Bd.barred) return false;
            reason = "Expulso da corporação por corrupção";
            return true;
        }

        // ------------------------------------------------------------------------------------------ events vocabulary

        /// <summary>Conditions "badge".</summary>
        public bool CheckBadge(string key, float value)
        {
            bool want = value != 0;
            var b = Bd;
            switch (key)
            {
                case "officer": return OnTheForce == want;
                case "suspicionAbove": return b.suspicion > value;
                case "suspicionBelow": return b.suspicion < value;
                case "inquiry": return b.inquiry == want;
                case "dirty": return (b.sold > 0 || b.deals > 0 || b.collected > 0 || b.taken > 0) == want;
                case "honest": return NeverSold == want;
                case "protected": return (b.protectedBiz.Count > 0) == want;
                case "guns": return b.guns >= value;
                case "gangRank": return S.member && S.rank >= (int)value;
                case "canPay": return Dirty + sim.PlayerMoney + 1e-6 >= sim.economy.Price(value);
                case "levelAtLeast": return OnTheForce && P.job.level >= (int)value;
                case "barred": return b.barred == want;
                case "depotAbove": return Depot > value;
                case "gangStock": return b.gangGuns >= value;
            }
            return true;
        }

        /// <summary>Effects "badge": what a decision does to the officer's side business.</summary>
        public void ApplyBadge(EffectDef e, float v)
        {
            var b = Bd;
            switch (e.key)
            {
                case "susp": if (OnTheForce) { if (v >= 0) AddSusp(v); else b.suspicion = MathUtil.Clamp100(b.suspicion + v); } break;
                case "heat": S.gangHeat = MathUtil.Clamp100(S.gangHeat + v); break;
                case "street": AddRep(v); break;
                case "share":
                {
                    if (!OnTheForce) break;
                    double got = sim.economy.TransferUpTo(World, Stash.id, sim.economy.Price(v), "Parte combinada");
                    b.earned += got; b.deals++;
                    break;
                }
                case "lowprofile":
                    if (!OnTheForce) break;
                    b.lowUntil = sim.Today + (long)Math.Round(v);
                    b.suspicion = Math.Min(Bf.lowProfileTo, MathUtil.Clamp100(b.suspicion - Bf.lowProfileDrop));
                    CloseInquiry();
                    sim.Log(LogKind.Career, "Você ficou quieto por " + GameCalendar.FormatDays((int)Math.Round(v)) + ". O inquérito esfriou.", true);
                    break;
                case "blame":
                {
                    if (!OnTheForce) break;
                    float odds = Odds(Bf.blameBase + P.attr.discipline / Bf.blameDiscipline + Lvl * Bf.blameLevel);
                    if (sim.Rng.Chance(odds))
                    {
                        b.suspicion = Math.Min(b.suspicion, Bf.blameOkTo);
                        CloseInquiry();
                        P.attr.Add("reputation", -1f);
                        sim.Log(LogKind.Career, "A culpa recaiu sobre um colega. O inquérito contra você foi encerrado.", true);
                    }
                    else
                    {
                        sim.Log(LogKind.Career, "A história da culpa do colega não parou em pé.", true);
                        AddSusp(Bf.blameFail);
                    }
                    break;
                }
                case "pay":
                {
                    if (!OnTheForce) break;
                    if (Pay(sim.economy.Price(v), World, "Por fora"))
                    {
                        b.suspicion = Math.Min(b.suspicion, Bf.payTo);
                        CloseInquiry();
                        sim.Log(LogKind.Career, "Um superior fez o seu nome sair da pasta.", true);
                    }
                    break;
                }
                case "confess":
                    if (OnTheForce) ArrestOfficer("Você confessou tudo a assuntos internos.", true);
                    break;
                case "close": CloseInquiry(); break;
                case "returnGun":
                    if (b.guns > 0) { b.guns--; b.depot = Math.Min(Bf.depotMax, Depot + 1); b.suspicion = MathUtil.Clamp100(b.suspicion - 5f); }
                    break;
                case "buy":
                    if (CanBuyGun(out _)) sim.Notify(BuyGun().message);
                    break;
            }
        }

        void CloseInquiry()
        {
            Bd.inquiry = false; Bd.inquiryAsked = false;
            Bd.inquiryBlockedUntil = sim.Today + Bf.inquiryCooldownDays;
        }

        // ------------------------------------------------------------------------------------------ options and page

        void BadgeOptions(string place, string type, List<InteractionOption> into)
        {
            var b = Bd;
            if (type == "police" && OnTheForce)
            {
                into.Add(new InteractionOption
                {
                    id = "badge", label = "Por fora", detail = "Suspeita: " + SuspicionLabel(b.suspicion) + " · depósito: " + Depot + (b.guns > 0 ? " · você carrega " + b.guns : ""),
                    page = () => BadgePage(place)
                });
            }
            if (type == "police" && b.armsRun != null && !b.armsRun.carrying && S.member && !Held)
                into.Add(Option("badge_pickup", "Pegar o pacote combinado", "20 min · risco de ser pego " + Pct(ArmsRisk()) + " · caso grave, com prisão", true, "Pegando o pacote", PickUpArms));
            if (type == "hideout" && !Hostile)
            {
                if (OnTheForce)
                    into.Add(new InteractionOption
                    {
                        id = "badge", label = "Vender armas desviadas", detail = b.guns > 0 ? "Você carrega " + b.guns + " · a facção paga " + GameCalendar.Money(WeaponPrice) + " cada" : "Nada para vender",
                        page = () => BadgePage(place)
                    });
                else if (IsBuyer || (S.member && b.armsRun != null))
                    into.Add(new InteractionOption
                    {
                        id = "badge", label = "Armas da polícia", detail = "Estoque da facção: " + b.gangGuns + " · " + GameCalendar.Money(GangWeaponPrice) + " cada",
                        page = () => BadgePage(place)
                    });
            }
        }

        public UiPage BadgePage(string place)
        {
            var b = Bd;
            string type = TypeId(place);
            var page = new UiPage { title = type == "hideout" ? "Armas da polícia" : "Por fora", subtitle = sim.content.PlaceName(place) };
            page.rebuild = () => BadgePage(place);
            if (!Available) { page.Text("Nada por aqui."); return page; }

            if (OnTheForce)
            {
                page.Header("Situação");
                page.Stat("Suspeita de assuntos internos", b.suspicion / 100f, Math.Round(b.suspicion) + " · " + SuspicionLabel(b.suspicion));
                if (b.inquiry) page.Text("Há um inquérito aberto contra você: tudo por fora fica mais arriscado e a suspeita pesa mais.");
                if (b.lowUntil >= sim.Today) page.Text("Você prometeu ficar quieto até " + GameCalendar.FormatDay(b.lowUntil) + ".");
                page.Row("Armas com você", b.guns + " de " + Bf.gunsMax, "Vendidas até hoje: " + b.sold);
                page.Row("Dinheiro guardado", GameCalendar.Money(Dirty), "Ganho por fora até hoje: " + GameCalendar.Money(b.earned));
                page.Text("A suspeita cai devagar nos dias quietos (mais depressa com bom desempenho: " + Math.Round(P.job.performance) + ") e abre o inquérito em " + Math.Round(Bf.inquiryAt) + ". Em " + Math.Round(Bf.arrestAt) + ", você é preso.");
            }
            if (type == "police" && OnTheForce) StationSection(page, place);
            if (type == "hideout" && OnTheForce) SellSection(page, place);
            if (type == "hideout" && !OnTheForce) CriminalSection(page, place);
            return page;
        }

        /// <summary>A button was pressed: say how it went and rebuild the same page.</summary>
        UiPage Act(ActionResult r) { Feedback(r); return null; }

        void StationSection(UiPage page, string place)
        {
            var b = Bd;
            page.Header("Depósito de apreensões");
            page.Row("Armas no depósito", Depot + " de " + Bf.depotMax, "Reabastece toda semana, mais quando a pressão sobre a facção é alta (" + Math.Round(S.gangHeat) + ")");
            bool take = CanTake(out string whyTake);
            page.Button("Desviar armas do depósito", take ? Pct(TakeChance()) + " de dar certo · " + GameCalendar.FormatDuration(Bf.takeMinutes) + " · suspeita +" + Math.Round(Bf.takeOkSusp) + ", ou +" + Math.Round(Bf.takeFailSusp) + " se falhar" : whyTake,
                () => Act(TakeWeapon()), take);
            if (b.guns > 0)
            {
                bool keep = CanDirty(out string whyKeep);
                page.Button("Ficar com uma arma", keep ? "Passa a ser sua (pistola) · suspeita +" + Math.Round(Bf.keepSusp) : whyKeep, () => Act(KeepWeapon()), keep);
                page.Text("Para vender, leve as armas ao esconderijo.");
            }

            page.Header("Influência");
            foreach (var d in Bf.influence)
            {
                var def = d;
                bool ok = CanInfluence(def, out string why);
                string price = GameCalendar.Money(sim.economy.Price(def.price));
                string detail = ok ? (def.kind == "record" ? "Você paga " + price : "Rende até " + price) + " · " + Pct(InfluenceOdds(def)) + " de dar certo · suspeita +" + Math.Round(def.suspOk) + ", ou +" + Math.Round(def.suspFail) + " se falhar · " + def.desc : why;
                page.Button(def.name, detail, () => Act(DoInfluence(def)), ok);
            }

            page.Header("Proteção dos comércios");
            page.Text("Cada comércio da vizinhança paga cerca de " + GameCalendar.Money(sim.economy.Price(Bf.protectPay)) + " por semana. Cada um soma suspeita toda semana, e às vezes reclama. No seu posto: " + b.protectedBiz.Count + " de " + ProtectMax + ".");
            foreach (var id in new List<string>(b.protectedBiz))
            {
                var biz = sim.GetBusiness(id);
                if (biz == null) continue;
                string bizId = id;
                page.Row(biz.name, "Paga", "Suspeita +" + Math.Round(Bf.protectSusp) + " por semana");
                page.Button("Deixar " + biz.name + " em paz", "Para de cobrar", () => Act(DropProtection(bizId)));
            }
            bool can = CanProtect(out string whyProtect);
            int shown = 0;
            foreach (var biz in ProtectCandidates(place))
            {
                if (shown++ >= 6) break;
                var target = biz;
                page.Button("Cobrar de " + target.name, can ? Pct(ProtectOdds()) + " de aceitar · " + GameCalendar.FormatDuration(Bf.protectMinutes) + " · se recusar, suspeita +" + Math.Round(Bf.protectFailSusp) : whyProtect,
                    () => Act(AddProtection(target)), can);
            }

            page.Header("O outro caminho");
            bool report = CanReport(out string whyReport);
            page.Button("Denunciar um esquema", report ? "Sem risco de recusa · desempenho e reputação sobem · a facção fica hostil por " + GameCalendar.FormatDays(Bf.reportHostileDays) : whyReport,
                () => Act(ReportScheme()), report);
        }

        void SellSection(UiPage page, string place)
        {
            var b = Bd;
            page.Header("A facção compra");
            page.Row("Preço por arma", GameCalendar.Money(WeaponPrice), "Caixa da facção: " + GameCalendar.Money(Gang.balance));
            bool sell = CanSell(place, out string why);
            page.Button("Vender armas desviadas", sell ? "Até " + Math.Min(b.guns, Bf.sellMax) + " · " + GameCalendar.Money(WeaponPrice) + " cada · sem risco de recusa · suspeita +" + Math.Round(Bf.sellSusp) + " cada · nome na rua sobe" : why,
                () => Act(SellWeapons(place)), sell);
            bool keep = CanDirty(out string whyKeep) && b.guns > 0;
            page.Button("Ficar com uma arma", keep ? "Passa a ser sua · suspeita +" + Math.Round(Bf.keepSusp) : b.guns > 0 ? whyKeep : "Você não tem armas desviadas", () => Act(KeepWeapon()), keep);
        }

        void CriminalSection(UiPage page, string place)
        {
            var b = Bd;
            page.Header("Estoque da facção");
            page.Row("Armas desviadas", b.gangGuns.ToString(), "Mais barato que o mercado anônimo (" + GameCalendar.Money(sim.economy.Price(sim.content.items.TryGetValue("arma", out var it) ? it.price : 0)) + ")");
            bool buy = CanBuyGun(out string why);
            page.Button("Comprar uma arma desviada", buy ? GameCalendar.Money(GangWeaponPrice) + " · sem risco de recusa" : why, () => Act(BuyGun()), buy);

            page.Header("Buscar armas desviadas");
            if (b.armsRun != null && b.armsRun.carrying)
            {
                page.Row("Entrega", "Pacote na mochila", "Até " + GameCalendar.FormatDay(b.armsRun.deadlineDay) + " · paga " + GameCalendar.Money(b.armsRun.pay));
                page.Button("Entregar o pacote", "Paga " + GameCalendar.Money(b.armsRun.pay), () => Act(DeliverArms()));
            }
            else if (b.armsRun != null)
                page.Row("Entrega", "Buscar perto de " + sim.content.PlaceName(b.armsRun.pickup), "Até " + GameCalendar.FormatDay(b.armsRun.deadlineDay) + " · paga " + GameCalendar.Money(b.armsRun.pay));
            else
            {
                bool job = CanTakeArmsJob(out string whyJob);
                page.Button("Buscar armas desviadas", job ? "Paga cerca de " + GameCalendar.Money(sim.economy.Price(Bf.runPay) * (1f + S.rank * 0.1f)) + " · risco de ser pego " + Pct(ArmsRisk()) + " · se pegarem, é caso grave e prisão" : whyJob,
                    () => Act(TakeArmsJob()), job);
            }
        }
    }
}
