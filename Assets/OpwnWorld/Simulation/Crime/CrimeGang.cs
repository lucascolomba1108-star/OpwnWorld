using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>The gang and its ladder, smuggling runs, buyers of stolen goods, cleaning money and covering tracks.</summary>
    public partial class CrimeSystem
    {
        public const float FenceShare = 0.6f, FenceShareMember = 0.72f, ScrapShare = 0.35f;
        public const float PawnFee = 0.25f, BusinessFee = 0.12f;
        public const int RunDays = 3;

        // ------------------------------------------------------------------------------------------ the gang

        public bool CanJoin(out string reason)
        {
            reason = "";
            if (S.member) { reason = "Você já é da facção"; return false; }
            if (Hostile) { reason = "Depois do que você fez, é melhor nem aparecer"; return false; }
            if (S.rep < Cfg.joinRep) { reason = "Ninguém aqui conhece você: faça seu nome primeiro"; return false; }
            return true;
        }

        public ActionResult Join()
        {
            if (!CanJoin(out string why)) return ActionResult.Fail(why);
            S.member = true;
            S.rank = 0;
            sim.Log(LogKind.Life, "Você entrou para " + Cfg.gangName + " como " + RankName(0).ToLowerInvariant() + ". Daqui em diante, a facção cobra lealdade.", true);
            return ActionResult.Ok("Você agora é " + RankName(0).ToLowerInvariant() + " de " + Cfg.gangName + ".");
        }

        public ActionResult Leave()
        {
            if (!S.member) return ActionResult.Fail("Você não é da facção.");
            if (S.rank >= 3) return ActionResult.Fail("Quem sabe tanto não sai andando.");
            LeaveGang(false);
            return ActionResult.Ok("Você saiu. Ninguém gostou, mas deixaram ir.");
        }

        void LeaveGang(bool informed)
        {
            var s = S;
            s.member = false;
            s.rank = 0;
            s.run = null;
            if (!informed) { s.rep = (float)Math.Floor(s.rep * 0.5f); return; }
            s.rep = 0;
            s.hostileUntilDay = sim.Today + 56;
            s.gangHeat = MathUtil.Clamp100(s.gangHeat + 40);
            Raid("Com informações de dentro, a polícia fechou pontos da facção.");
        }

        /// <summary>One step up the ladder when the name on the street allows it. Happens with the weekly settlement.</summary>
        void Promote()
        {
            var s = S;
            if (!s.member || s.rank + 1 >= Cfg.ranks.Count || s.rep < Cfg.ranks[s.rank + 1].rep) return;
            s.rank++;
            sim.Log(LogKind.Life, "Você subiu em " + Cfg.gangName + ": agora é " + RankName(s.rank).ToLowerInvariant() + ".", true);
        }

        public float RankProgress()
        {
            if (S.rank + 1 >= Cfg.ranks.Count) return 1f;
            float from = Cfg.ranks[S.rank].rep, to = Cfg.ranks[S.rank + 1].rep;
            return to <= from ? 1f : MathUtil.Clamp01((S.rep - from) / (to - from));
        }

        public bool CanDoJob(GangJobDef j, out string reason)
        {
            reason = "";
            if (!S.member) { reason = "Só para quem é da facção"; return false; }
            if (S.warrant || S.jailPending) { reason = "A polícia já está com você"; return false; }
            if (S.rank < j.minRank) { reason = "A partir de " + RankName(j.minRank).ToLowerInvariant(); return false; }
            if (S.cooldown.TryGetValue("job:" + j.id, out long until) && until > sim.Now) { reason = "De novo só em " + GameCalendar.FormatDuration((int)(until - sim.Now)); return false; }
            if (j.kind == "run" && S.run != null) { reason = "Termine a entrega que já pegou"; return false; }
            return true;
        }

        public ActionResult DoJob(GangJobDef j)
        {
            if (!CanDoJob(j, out string why)) return ActionResult.Fail(why);
            var s = S;
            double rate = sim.economy.Price(j.pay) * (1f + s.rank * 0.1f);
            switch (j.kind)
            {
                case "run":
                {
                    var spots = new List<string>();
                    foreach (var p in sim.content.placeList) if (Cfg.pickups.Contains(p.type) && sim.world.IsOnMap(p.id)) spots.Add(p.id);
                    if (spots.Count == 0) return ActionResult.Fail("Não há carga chegando.");
                    s.run = new RunState { pickup = sim.Rng.Pick(spots), drop = Cfg.hideout, pay = MathUtil.Round2(rate * sim.Rng.Range(0.85f, 1.25f)), deadlineDay = sim.Today + RunDays };
                    return ActionResult.Ok("Busque a encomenda em " + sim.content.PlaceName(s.run.pickup) + " e traga para cá em até " + GameCalendar.FormatDays(RunDays) + ". Paga " + GameCalendar.Money(s.run.pay) + ".");
                }
                case "collect":
                {
                    sim.time.Advance(j.minutes);
                    double total = 0;
                    int shops = 0;
                    foreach (var b in sim.state.businesses)
                    {
                        if (shops >= 4) break;
                        if (b.ownerId != "corp" || SectorOfPlace(b.placeId) != Cfg.gangSector) continue;
                        string type = TypeId(b.placeId);
                        if (type == "hideout" || type == "police" || type == "prison") continue;
                        double got = sim.economy.TransferUpTo(b.accountId, Gang.id, sim.economy.Price(25), "Proteção");
                        if (got <= 0) continue;
                        b.weekCosts += got; total += got; shops++;
                    }
                    double cut = sim.economy.TransferUpTo(Gang.id, Stash.id, total * 0.3, "Parte da cobrança");
                    AddRep(j.rep); AddHeat(j.heat);
                    s.gangHeat = MathUtil.Clamp100(s.gangHeat + 2);
                    OpenCase("extorsao", "Extorsão de comerciantes", false, 3, 10f * sim.Rng.Range(0.3f, 1f));
                    s.cooldown["job:" + j.id] = sim.Now + 20 * 60L;
                    return ActionResult.Ok("Você passou em " + shops + " comércios. Sua parte: " + GameCalendar.Money(cut) + ".");
                }
                case "calm":
                {
                    s.gangHeat = MathUtil.Clamp100(s.gangHeat - 25);
                    s.cooldown["job:" + j.id] = sim.Now + 7L * GameCalendar.MinutesPerDay;
                    return ActionResult.Ok("A ordem correu: todo mundo quieto por uns dias. A pressão da polícia diminui.");
                }
                default:
                {
                    sim.time.Advance(j.minutes);
                    double paid = sim.economy.TransferUpTo(Gang.id, Stash.id, rate, j.name);
                    AddRep(j.rep); AddHeat(j.heat);
                    s.gangHeat = MathUtil.Clamp100(s.gangHeat + 0.5f);
                    return ActionResult.Ok(paid > 0 ? "Turno feito. A facção pagou " + GameCalendar.Money(paid) + "." : "Turno feito, mas o caixa da facção está vazio: ficam devendo.");
                }
            }
        }

        // ------------------------------------------------------------------------------------------ smuggling

        /// <summary>Odds that the package is found when it is picked up.</summary>
        public float InspectionRisk(string placeId) =>
            MathUtil.Clamp(Presence(SectorOfPlace(placeId)) * 0.22f + S.heat / 350f - P.Skill("furtividade") / 400f, 0.02f, 0.6f);

        public ActionResult PickUp()
        {
            var run = S.run;
            if (run == null || run.carrying) return ActionResult.Fail("Não há nada para pegar.");
            float risk = InspectionRisk(run.pickup);
            sim.time.Advance(15);
            run.carrying = true;
            P.needs.Add("stress", 5);
            if (sim.Rng.Chance(risk))
            {
                var k = OpenCase("contrabando", "Contrabando", false, 3, 0);
                k.evidence = Math.Max(k.evidence, 80f);
                Arrest("A fiscalização abriu a encomenda que você carregava.");
                return ActionResult.Ok("Deu errado: a fiscalização parou você com a encomenda.");
            }
            P.AddSkill("furtividade", 1.5f);
            return ActionResult.Ok("Encomenda na mochila. Leve para " + sim.content.PlaceName(run.drop) + " sem chamar atenção.");
        }

        public ActionResult Deliver()
        {
            var run = S.run;
            if (run == null || !run.carrying) return ActionResult.Fail("Você não está com a encomenda.");
            sim.time.Advance(10);
            double paid = sim.economy.TransferUpTo(Gang.id, Stash.id, run.pay, "Entrega");
            S.run = null;
            AddRep(3); AddHeat(3);
            S.gangHeat = MathUtil.Clamp100(S.gangHeat + 2);
            OpenCase("contrabando", "Contrabando", false, 3, 6f * sim.Rng.Range(0.3f, 1f));
            return ActionResult.Ok("Entrega feita. " + (paid > 0 ? "Recebeu " + GameCalendar.Money(paid) + "." : "O caixa da facção está vazio: ficam devendo."));
        }

        void FailRun()
        {
            var s = S;
            bool carrying = s.run.carrying;
            s.run = null;
            AddRep(-4);
            if (carrying)
            {
                s.hostileUntilDay = sim.Today + 14;
                sim.Log(LogKind.Life, "Você sumiu com a encomenda da facção. Por duas semanas, é melhor não aparecer em " + sim.world.SectorName(Cfg.gangSector) + ".", true);
            }
            else sim.Log(LogKind.Life, "Você não buscou a encomenda no prazo. A facção anotou.");
        }

        // ------------------------------------------------------------------------------------------ buyers

        /// <summary>Sells what was stolen to a shop that does not ask questions. The shop pays what its till can.</summary>
        public ActionResult Fence(string placeId)
        {
            if (S.goods <= 0) return ActionResult.Fail("Você não tem mercadoria para vender.");
            float share = S.member ? FenceShareMember : FenceShare;
            double paid = sim.economy.TransferUpTo(AccountAt(placeId), Stash.id, S.goods * share, "Compra de usados");
            if (paid <= 0) return ActionResult.Fail("A loja está sem dinheiro em caixa. Volte depois.");
            var biz = sim.BusinessAt(placeId);
            if (biz != null) biz.weekCosts += paid;
            S.goods = MathUtil.Round2(Math.Max(0, S.goods - paid / share));
            if (S.goods < 0.5) S.goods = 0;
            sim.time.Advance(15);
            AddHeat(1);
            return ActionResult.Ok("Vendido por " + GameCalendar.Money(paid) + (S.goods > 0 ? ". O caixa não deu para levar tudo." : "."));
        }

        public ActionResult ScrapCar(string placeId)
        {
            if (S.hotCar <= 0) return ActionResult.Fail("Você não tem carro para entregar.");
            double paid = sim.economy.TransferUpTo(AccountAt(placeId), Stash.id, S.hotCar * ScrapShare, "Compra de peças");
            var biz = sim.BusinessAt(placeId);
            if (biz != null) biz.weekCosts += paid;
            S.hotCar = 0;
            sim.time.Advance(30);
            AddHeat(2);
            return ActionResult.Ok("O carro virou peças. Você recebeu " + GameCalendar.Money(paid) + ".");
        }

        // ------------------------------------------------------------------------------------------ cleaning money

        public double PawnLimit => Math.Max(0, sim.economy.Price(600) - S.launderedThisWeek);

        /// <summary>The pawn shop writes a receipt for a sale that never happened and keeps a quarter.</summary>
        public ActionResult LaunderAtPawn(string placeId, double amount)
        {
            amount = Math.Min(Math.Min(amount, Dirty), PawnLimit);
            if (amount < 1) return ActionResult.Fail(Dirty < 1 ? "Não há dinheiro guardado." : "A loja não esquenta mais nada esta semana.");
            double fee = MathUtil.Round2(amount * PawnFee);
            sim.economy.Transfer(Stash.id, AccountAt(placeId), fee, "Comissão");
            var biz = sim.BusinessAt(placeId);
            if (biz != null) biz.weekRevenue += fee;
            sim.economy.Transfer(Stash.id, P.accountId, MathUtil.Round2(amount - fee), "Venda de usados");
            S.launderedThisWeek += amount;
            sim.time.Advance(20);
            return ActionResult.Ok(GameCalendar.Money(amount - fee) + " entraram na sua conta com recibo. A loja ficou com " + GameCalendar.Money(fee) + ".");
        }

        public double BusinessLimit(BusinessState b) => Math.Max(sim.economy.Price(200), b.lastRevenue * 0.3);

        /// <summary>Mixes hidden money into the takings of an own business: tax is paid on it, and it comes out clean.</summary>
        public ActionResult LaunderThroughBusiness(BusinessState b, double amount)
        {
            if (b == null || b.ownerId != P.id) return ActionResult.Fail("A empresa não é sua.");
            amount = Math.Min(Math.Min(amount, Dirty), Math.Max(0, BusinessLimit(b) - S.launderedThisWeek));
            if (amount < 1) return ActionResult.Fail(Dirty < 1 ? "Não há dinheiro guardado." : "Mais do que isso o caixa não explica esta semana.");
            double fee = MathUtil.Round2(amount * BusinessFee);
            sim.economy.Transfer(Stash.id, Treasury, fee, "Impostos");
            sim.economy.Transfer(Stash.id, P.accountId, MathUtil.Round2(amount - fee), "Retirada de " + b.name);
            S.launderedThisWeek += amount;
            OpenCase("lavagem", "Lavagem de dinheiro", false, 3, (float)(amount / Math.Max(1, BusinessLimit(b))) * 6f);
            return ActionResult.Ok(GameCalendar.Money(amount - fee) + " saíram limpos pelo caixa de " + b.name + ".");
        }

        /// <summary>Walking into the bank with cash nobody can explain: free, and the bank reports it.</summary>
        public ActionResult DepositDirty(double amount)
        {
            amount = Math.Min(amount, Dirty);
            if (amount < 1) return ActionResult.Fail("Não há dinheiro guardado.");
            sim.economy.Transfer(Stash.id, P.accountId, MathUtil.Round2(amount), "Depósito em espécie");
            OpenCase("lavagem", "Lavagem de dinheiro", false, 3, 8f + (float)(amount / sim.economy.Price(25)));
            AddHeat(4);
            return ActionResult.Ok(GameCalendar.Money(amount) + " depositados. O banco registrou a origem como não declarada.");
        }

        // ------------------------------------------------------------------------------------------ covering tracks

        /// <summary>Staying out of sight for a night: at the hideout or at home.</summary>
        public ActionResult LayLow(bool hideout)
        {
            sim.time.Advance(480, sim.activities.Get("rest"));
            AddHeat(hideout ? -14 : -9);
            return ActionResult.Ok("Oito horas sem pôr o pé na rua. A poeira baixou um pouco.");
        }

        public double DestroyCost => sim.economy.Price(60);

        /// <summary>The scrapyard's press does not ask what goes into it.</summary>
        public ActionResult DestroyEvidence(string placeId)
        {
            var k = WorstCase(false);
            if (k == null) return ActionResult.Fail("Não há nada físico ligando você a nada.");
            if (!Pay(DestroyCost, AccountAt(placeId), "Serviço de prensa")) return ActionResult.Fail("Custa " + GameCalendar.Money(DestroyCost) + ".");
            sim.time.Advance(40);
            k.evidence = Math.Max(0, k.evidence - 25f);
            if (k.evidence <= 0) S.cases.Remove(k);
            return ActionResult.Ok("Roupas, ferramentas e o resto viraram um bloco de metal. O caso \"" + k.title.ToLowerInvariant() + "\" perdeu força.");
        }

        public double ContactCost => sim.economy.Price(150);

        /// <summary>The gang knows who can make a file disappear. It does not always work.</summary>
        public ActionResult BribeContact()
        {
            var k = WorstCase();
            if (k == null) return ActionResult.Fail("Não há investigação contra você.");
            if (!S.member || S.rank < 2) return ActionResult.Fail("Só a partir de " + RankName(2).ToLowerInvariant() + ".");
            if (!Pay(ContactCost, World, "Por fora")) return ActionResult.Fail("Custa " + GameCalendar.Money(ContactCost) + ".");
            if (sim.Rng.Chance(0.65f))
            {
                k.evidence = Math.Max(0, k.evidence - 35f);
                if (k.evidence <= 0) S.cases.Remove(k);
                return ActionResult.Ok("O contato fez uma pasta sumir da delegacia.");
            }
            k.evidence = MathUtil.Clamp100(k.evidence + 15f);
            AddHeat(8);
            return ActionResult.Ok("O contato foi afastado antes de agir, e a pergunta agora é quem tentou comprá-lo.");
        }

        public bool CanWipe(out string reason)
        {
            reason = "";
            if (S.trace <= 0) { reason = "Não há rastro para apagar"; return false; }
            if (S.cooldown.TryGetValue("wipe", out long until) && until > sim.Now) { reason = "De novo só em " + GameCalendar.FormatDuration((int)(until - sim.Now)); return false; }
            return true;
        }

        /// <summary>An hour cleaning up after oneself. The better at computers, the more goes away.</summary>
        public ActionResult WipeTraces()
        {
            if (!CanWipe(out string why)) return ActionResult.Fail(why);
            float skill = P.Skill("programacao");
            sim.time.Advance(60);
            S.cooldown["wipe"] = sim.Now + 20 * 60L;
            if (sim.Rng.Chance(MathUtil.Clamp(0.5f + skill / 150f, 0.1f, 0.95f)))
            {
                AddTrace(-(15f + skill / 5f));
                P.AddSkill("programacao", 0.6f);
                return ActionResult.Ok("Registros apagados. O rastro digital ficou menor.");
            }
            AddTrace(6);
            return ActionResult.Ok("Você mexeu onde não devia e deixou mais marcas do que tirou.");
        }

        public bool CanFalseLead(out string reason)
        {
            reason = "";
            if (WorstCase(true) == null) { reason = "Não há investigação digital contra você"; return false; }
            if (P.Skill("programacao") < 45) { reason = "Exige Programação 45"; return false; }
            if (S.cooldown.TryGetValue("lead", out long until) && until > sim.Now) { reason = "De novo só em " + GameCalendar.FormatDuration((int)(until - sim.Now)); return false; }
            return true;
        }

        /// <summary>Points the investigators somewhere else. Done badly, it points straight back.</summary>
        public ActionResult FalseLead()
        {
            if (!CanFalseLead(out string why)) return ActionResult.Fail(why);
            var k = WorstCase(true);
            float skill = P.Skill("programacao");
            sim.time.Advance(90);
            S.cooldown["lead"] = sim.Now + 3L * GameCalendar.MinutesPerDay;
            if (sim.Rng.Chance(MathUtil.Clamp(0.35f + skill / 160f, 0.1f, 0.9f)))
            {
                k.evidence = Math.Max(0, k.evidence - 30f);
                if (k.evidence <= 0) S.cases.Remove(k);
                return ActionResult.Ok("A pista falsa pegou: os investigadores foram atrás de outro endereço.");
            }
            k.evidence = MathUtil.Clamp100(k.evidence + 18f);
            return ActionResult.Ok("A pista falsa não convenceu, e alguém percebeu a tentativa.");
        }

        public double AnonCost => sim.economy.Price(40);

        /// <summary>Four weeks of an anonymous network: less trail from every job, and the old trail fades faster.</summary>
        public ActionResult BuyAnonymity()
        {
            if (!Pay(AnonCost, World, "Rede anônima")) return ActionResult.Fail("Custa " + GameCalendar.Money(AnonCost) + ".");
            S.anonUntilDay = Math.Max(S.anonUntilDay, sim.Today) + 28;
            return ActionResult.Ok("Rede anônima ativa por mais 28 dias.");
        }

        public double EquipmentCost => sim.economy.Price(150);

        /// <summary>New phone, new computer: most of the trail stays with the old ones.</summary>
        public ActionResult ReplaceEquipment(string placeId)
        {
            if (S.trace <= 0) return ActionResult.Fail("Não há rastro que justifique.");
            if (!Pay(EquipmentCost, AccountAt(placeId), "Aparelhos novos")) return ActionResult.Fail("Custa " + GameCalendar.Money(EquipmentCost) + ".");
            var biz = sim.BusinessAt(placeId);
            if (biz != null) biz.weekRevenue += EquipmentCost;
            sim.time.Advance(30);
            AddTrace(-45);
            return ActionResult.Ok("Aparelhos novos, contas novas. Boa parte do rastro ficou para trás.");
        }

        public double RetainerCost => sim.economy.Price(150);

        /// <summary>A defence lawyer on call for four weeks: any sentence in that time comes out shorter.</summary>
        public ActionResult RetainLawyer(string placeId)
        {
            if (!sim.economy.PlayerPay(RetainerCost, placeId, "Advogado de defesa")) return ActionResult.Fail("Custa " + GameCalendar.Money(RetainerCost) + ", em dinheiro limpo.");
            S.lawyerUntilDay = Math.Max(S.lawyerUntilDay, sim.Today) + 28;
            return ActionResult.Ok("Advogado de sobreaviso por 28 dias.");
        }

        public double DismissCost => sim.economy.Price(60);

        /// <summary>The lawyer asks the court to shelve what never got anywhere.</summary>
        public ActionResult DismissWeakCases(string placeId)
        {
            int weak = 0;
            foreach (var k in S.cases) if (k.evidence < 30f) weak++;
            if (weak == 0) return ActionResult.Fail("Não há caso fraco o bastante para pedir arquivamento.");
            if (!sim.economy.PlayerPay(DismissCost, placeId, "Pedido de arquivamento")) return ActionResult.Fail("Custa " + GameCalendar.Money(DismissCost) + ", em dinheiro limpo.");
            S.cases.RemoveAll(k => k.evidence < 30f);
            sim.time.Advance(30);
            return ActionResult.Ok(weak == 1 ? "Um caso foi arquivado." : weak + " casos foram arquivados.");
        }

        // ------------------------------------------------------------------------------------------ the week

        /// <summary>Weekly settlement: the gang's trade, police raids, promotions and the member's cut.</summary>
        public void SeasonTick(long day)
        {
            if (!Enabled) return;
            var s = S;
            s.launderedThisWeek = 0;
            BadgeWeek(day);
            var gang = Gang;
            // The gang trades with the rest of the country and spends most of it again: its cash stays within bounds.
            double income = sim.economy.Price(Cfg.gangWeeklyIncome) * (1f - s.gangHeat / 200f);
            sim.economy.Transfer(World, gang.id, income, "Comércio");
            double ceiling = sim.economy.Price(Cfg.gangWeeklyIncome) * 6;
            if (gang.balance > ceiling) sim.economy.Transfer(gang.id, World, gang.balance - ceiling, "Gastos");

            // Drawn from the calendar, not from the game's dice: the city's background does not change anyone's luck.
            s.gangHeat = MathUtil.Clamp100(s.gangHeat + Rng.Hash01(day, 7301) * 7f - 2f);
            if (Rng.Hash01(day, 7302) < 0.04f + s.gangHeat / 300f) Raid("A polícia entrou em " + sim.world.SectorName(Cfg.gangSector) + " durante a madrugada.");

            if (!s.member) return;
            Promote();
            float cut = Cfg.ranks.Count > s.rank ? Cfg.ranks[s.rank].weeklyCut : 0;
            if (cut <= 0) return;
            double paid = sim.economy.TransferUpTo(gang.id, Stash.id, sim.economy.Price(cut), "Parte da semana");
            if (paid > 0) sim.Log(LogKind.Money, "Sua parte da semana em " + Cfg.gangName + ": " + GameCalendar.Money(paid) + ", em dinheiro guardado.");
        }

        void Raid(string headline)
        {
            var s = S;
            double seized = sim.economy.TransferUpTo(Gang.id, Treasury, Gang.balance * 0.4, "Apreensão");
            s.gangHeat = MathUtil.Clamp100(s.gangHeat - 35);
            sim.phone.AddNews("Operação policial contra " + Cfg.gangName, headline + (seized > 0 ? " Foram apreendidos " + GameCalendar.Money(seized) + "." : ""));
            if (s.member) AddHeat(6);
        }
    }
}
