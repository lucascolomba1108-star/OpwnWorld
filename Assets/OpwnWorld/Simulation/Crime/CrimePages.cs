using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What places offer to someone living outside the law, and the phone app that keeps track of it.</summary>
    public partial class CrimeSystem
    {
        static readonly double[] LaunderSteps = { 100, 300, 600 };

        public void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (!Available || t.kind != TargetKind.Place || S.serving) return;
            string place = t.placeId;
            string type = TypeId(place);
            if (type == "") return;
            bool ownHome = type == "home" && sim.housing.PlayerHome == place;

            if (Busy) { into.Add(new InteractionOption { id = "operation", label = "Voltar ao que estava acontecendo", detail = "Não dá para deixar isso pela metade", page = OperationPage }); return; }
            Legal(place, type, into);
            HeistOptions(place, type, into);
            BadgeOptions(place, type, into);

            bool gangTurf = SectorOfPlace(place) == Cfg.gangSector && (type == "hideout" || type == "pawn_shop" || type == "scrapyard");
            if (Hostile && gangTurf)
            {
                into.Add(InteractionOption.Disabled("Você não é bem-vindo aqui", "Depois do que houve, a facção não quer ver você"));
                return;
            }
            if (Shady(place, type, ownHome).Count == 0) return;
            into.Add(new InteractionOption
            {
                id = "underworld", label = type == "hideout" ? Cfg.gangName : "Fora da lei",
                detail = type == "hideout" ? (S.member ? RankName(S.rank) : "Quem manda no bairro") : "Atenção da polícia: " + HeatLabel(S.heat),
                children = () => Shady(place, type, ownHome)
            });
        }

        /// <summary>Things done in the open: a lawyer, the police counter.</summary>
        void Legal(string place, string type, List<InteractionOption> into)
        {
            if (type == "office_law")
            {
                into.Add(Option("retain_lawyer", "Deixar um advogado de sobreaviso",
                    GameCalendar.Money(RetainerCost) + " · 28 dias · qualquer pena sai menor" + (HasLawyer ? " · já contratado" : ""),
                    sim.PlayerMoney >= RetainerCost, "", () => RetainLawyer(place)));
                if (S.cases.Count > 0)
                    into.Add(Option("dismiss_cases", "Pedir o arquivamento de casos fracos", GameCalendar.Money(DismissCost) + " · só o que ainda é boato",
                        sim.PlayerMoney >= DismissCost, "No escritório", () => DismissWeakCases(place)));
            }
            if (type == "police")
            {
                into.Add(new InteractionOption
                {
                    id = "record", label = "Consultar a sua ficha", detail = S.record.Count == 0 ? "Ficha limpa" : S.record.Count + (S.record.Count == 1 ? " condenação" : " condenações"),
                    children = () =>
                    {
                        var list = new List<InteractionOption>();
                        if (S.record.Count == 0) list.Add(InteractionOption.Disabled("Ficha limpa", "Nada consta em seu nome"));
                        foreach (var r in S.record) list.Add(InteractionOption.Disabled(GameCalendar.FormatDay(r.day) + " — " + GameCalendar.FormatDays(r.days), r.text));
                        return list;
                    }
                });
                if (S.cases.Count > 0 && !S.warrant)
                    into.Add(Option("surrender", "Entregar-se", "Confessar tudo: a pena cai pela metade (hoje, cerca de " + GameCalendar.FormatDays(SurrenderDays()) + ")", true, "", Surrender));
            }
        }

        int SurrenderDays()
        {
            var all = new List<CaseState>(S.cases);
            float days = BaseDays(all) * (1f + 0.25f * S.record.Count) * 0.5f * (HasLawyer ? 0.7f : 1f) * (P.attr.discipline >= 60 ? 0.85f : 1f);
            return (int)MathUtil.Clamp((float)Math.Round(days), 1, MaxSentenceDays);
        }

        List<InteractionOption> Shady(string place, string type, bool ownHome)
        {
            var list = new List<InteractionOption>();
            var s = S;

            // A package waiting to be picked up here.
            if (s.run != null && !s.run.carrying && s.run.pickup == place)
                list.Add(Option("pickup", "Pegar a encomenda da facção", "15 min · risco de fiscalização " + Pct(InspectionRisk(place)), !s.warrant, "Pegando a encomenda", PickUp));

            foreach (var c in Cfg.crimes)
            {
                bool here = c.places.Contains(type);
                if (type == "home") here = here && (c.kind == "cyber") == ownHome;   // one's own home is for the computer; the others are for breaking into
                if (!here) continue;
                if (c.kind == "cyber") continue;   // those are done at the computer itself, as a lock to pick (see Computer/ComputerSystem)
                if (c.minRank >= 0 && !s.member) continue;
                var crime = c;
                bool ok = CanCommit(crime, place, out string why);
                string detail = ok ? Pct(Chance(crime, place)) + " de dar certo · " + GameCalendar.FormatDuration(crime.minutes) + (crime.desc != "" ? " · " + crime.desc : "") : why;
                list.Add(Option("crime:" + crime.id, crime.name, detail, ok, "Agindo", () => Commit(crime, place)));
            }

            bool computer = type == "internet_cafe" || (ownHome && P.HasItem("computador"));
            if (computer && (s.trace > 0 || WorstCase(true) != null))
            {
                bool can = CanWipe(out string why);
                list.Add(Option("wipe", "Apagar registros", can ? "1 h · reduz o rastro digital (" + s.trace.ToString("0") + ")" : why, can, "Apagando registros", WipeTraces));
                bool lead = CanFalseLead(out string whyLead);
                list.Add(Option("false_lead", "Plantar uma pista falsa", lead ? "1 h 30 · enfraquece a investigação digital mais adiantada" : whyLead, lead, "Plantando pistas", FalseLead));
            }

            if (type == "hideout") Hideout(place, list);
            TradeOptions(place, type, list);
            if (type == "pawn_shop")
            {
                float share = s.member ? FenceShareMember : FenceShare;
                if (s.goods > 0) list.Add(Option("fence", "Vender mercadoria sem nota", "Pagam " + Pct(share) + ": " + GameCalendar.Money(s.goods * share), true, "Negociando", () => Fence(place)));
                if (Dirty >= 1)
                    list.Add(new InteractionOption
                    {
                        id = "launder", label = "Esquentar dinheiro", detail = "A loja fica com " + Pct(PawnFee) + " · até " + GameCalendar.Money(PawnLimit) + " nesta semana",
                        enabled = PawnLimit >= 1,
                        children = () =>
                        {
                            var steps = new List<InteractionOption>();
                            foreach (double v in LaunderSteps)
                            {
                                double amount = Math.Min(Math.Min(sim.economy.Price(v), Dirty), PawnLimit);
                                if (amount < 1 || steps.Exists(o => o.label == GameCalendar.Money(amount))) continue;
                                steps.Add(Option("launder:" + v, GameCalendar.Money(amount), "Entram " + GameCalendar.Money(amount * (1 - PawnFee)) + " na conta", true, "Acertando os recibos", () => LaunderAtPawn(place, amount)));
                            }
                            return steps;
                        }
                    });
            }
            if ((type == "pawn_shop" || type == "electronics_store") && s.trace > 0)
                list.Add(Option("new_gear", "Trocar celular e computador", GameCalendar.Money(EquipmentCost) + " · deixa para trás boa parte do rastro digital",
                    Dirty + sim.PlayerMoney >= EquipmentCost, "Comprando", () => ReplaceEquipment(place)));
            if (type == "scrapyard")
            {
                if (s.hotCar > 0) list.Add(Option("scrap_car", "Entregar o carro para virar peças", "Pagam " + GameCalendar.Money(s.hotCar * ScrapShare), true, "Desmontando", () => ScrapCar(place)));
                var k = WorstCase(false);
                if (k != null) list.Add(Option("destroy", "Dar fim a provas na prensa", GameCalendar.Money(DestroyCost) + " · enfraquece o caso \"" + k.title.ToLowerInvariant() + "\"",
                    Dirty + sim.PlayerMoney >= DestroyCost, "Prensando", () => DestroyEvidence(place)));
            }
            if (ownHome && s.heat > 0) list.Add(Option("lay_low", "Ficar em casa até a poeira baixar", "8 h · reduz a atenção da polícia", true, "Sumido", () => LayLow(false)));
            return list;
        }

        void Hideout(string place, List<InteractionOption> list)
        {
            var s = S;
            if (!s.member)
            {
                bool can = CanJoin(out string why);
                list.Add(Option("join", "Pedir para entrar", can ? "Começa como " + RankName(0).ToLowerInvariant() : why + " (nome na rua: " + s.rep.ToString("0") + " de " + Cfg.joinRep.ToString("0") + ")", can, "", Join));
                return;
            }
            if (s.run != null && s.run.carrying && s.run.drop == place)
                list.Add(Option("deliver", "Entregar a encomenda", "Paga " + GameCalendar.Money(s.run.pay), true, "Entregando", Deliver));
            foreach (var j in Cfg.jobs)
            {
                var job = j;
                bool ok = CanDoJob(job, out string why);
                string detail = ok ? (job.kind == "run" || job.kind == "calm" ? "" : GameCalendar.FormatDuration(job.minutes) + " · ") + job.desc : why;
                list.Add(Option("job:" + job.id, job.name, detail, ok, job.kind == "run" || job.kind == "calm" ? "" : "A serviço da facção", () => DoJob(job)));
            }
            if (s.heat > 0) list.Add(Option("lay_low", "Sumir por uma noite aqui", "8 h · reduz bastante a atenção da polícia", true, "Sumido", () => LayLow(true)));
            if (s.cases.Count > 0)
                list.Add(Option("contact", "Acionar o contato na delegacia", s.rank >= 2 ? GameCalendar.Money(ContactCost) + " · pode fazer um caso sumir, ou piorar tudo" : "A partir de " + RankName(2).ToLowerInvariant(),
                    s.rank >= 2 && Dirty + sim.PlayerMoney >= ContactCost, "", BribeContact));
            list.Add(Option("leave", "Sair da facção", s.rank >= 3 ? "Quem sabe tanto não sai andando" : "Seu nome na rua cai pela metade", s.rank < 3, "", Leave));
        }

        static InteractionOption Option(string id, string label, string detail, bool enabled, string verb, Func<ActionResult> execute) =>
            new InteractionOption { id = id, label = label, detail = detail, enabled = enabled, progressVerb = verb, execute = execute, instant = verb == "" };

        static string Pct(float v) => ((int)Math.Round(v * 100f)) + "%";

        // ------------------------------------------------------------------------------------------ phone app

        public UiPage Page()
        {
            var s = S;
            var page = new UiPage { title = "Sombra", subtitle = "O que não aparece no extrato" };
            if (!Available) { page.Text("Nada por aqui."); return page; }
            if (S.serving) return PrisonPage();
            PrisonFugitive(page);

            page.Header("Situação");
            page.Stat("Atenção da polícia", s.heat / 100f, HeatLabel(s.heat));
            page.Stat("Rastro digital", s.trace / 100f, s.trace.ToString("0") + (Anonymous ? " · rede anônima" : ""));
            page.Row("Dinheiro guardado", GameCalendar.Money(Dirty), "Não entra no banco sem ser esquentado");
            if (s.goods > 0) page.Row("Mercadoria", GameCalendar.Money(s.goods), "Casas de penhores compram sem perguntar");
            if (Carrying > 0) page.Row("Na mochila", Carrying + (Carrying == 1 ? " unidade" : " unidades"), "Para vender onde há movimento: bares, praças, casas noturnas");
            if (s.hotCar > 0) page.Row("Carro escondido", GameCalendar.Money(s.hotCar), "O ferro-velho transforma em peças");
            if (HasLawyer) page.Row("Advogado de sobreaviso", "até " + GameCalendar.FormatDay(s.lawyerUntilDay));
            if (Hostile) page.Text("A facção quer acertar contas com você até " + GameCalendar.FormatDay(s.hostileUntilDay) + ". Fique longe de " + sim.world.SectorName(Cfg.gangSector) + ".");

            page.Header(Cfg.gangName);
            if (s.member)
            {
                page.Row("Posto", RankName(s.rank), s.rank + 1 < Cfg.ranks.Count ? "Próximo: " + RankName(s.rank + 1) : "O topo da facção");
                page.Stat("Nome na rua", RankProgress(), s.rep.ToString("0"));
                float cut = Cfg.ranks[Math.Min(s.rank, Cfg.ranks.Count - 1)].weeklyCut;
                if (cut > 0) page.Row("Parte da semana", GameCalendar.Money(sim.economy.Price(cut)));
            }
            else page.Text("Nome na rua: " + s.rep.ToString("0") + ". Com " + Cfg.joinRep.ToString("0") + ", " + sim.content.PlaceName(Cfg.hideout) + " abre a porta.");
            if (s.run != null)
                page.Row("Entrega", s.run.carrying ? "Levar para " + sim.content.PlaceName(s.run.drop) : "Buscar em " + sim.content.PlaceName(s.run.pickup),
                    "Até " + GameCalendar.FormatDay(s.run.deadlineDay) + " · paga " + GameCalendar.Money(s.run.pay));

            PlansSection(page);
            page.Header("Investigações");
            if (s.cases.Count == 0) page.Text("Nenhuma investigação aberta contra você.");
            foreach (var k in s.cases) page.Stat(k.title + (k.counts > 1 ? " ×" + k.counts : ""), k.evidence / 100f, Level(k.evidence));
            if (Charges().Count > 0) page.Text("Se prenderem você hoje: cerca de " + GameCalendar.FormatDays(ExpectedDays()) + ".");

            page.Header("Limpar dinheiro");
            page.Button("Depositar no banco sem explicar", "Sem taxa, mas o banco comunica a polícia", () => { sim.Notify(DepositDirty(Dirty).message); return null; }, Dirty >= 1);
            foreach (var b in sim.business.OwnedBy(P.id))
            {
                var biz = b;
                double room = Math.Max(0, BusinessLimit(biz) - s.launderedThisWeek);
                page.Button("Passar pelo caixa de " + biz.name, "Imposto de " + Pct(BusinessFee) + " · até " + GameCalendar.Money(room) + " nesta semana",
                    () => { sim.Notify(LaunderThroughBusiness(biz, Dirty).message); return null; }, Dirty >= 1 && room >= 1);
            }
            page.Text("Casas de penhores também esquentam dinheiro, ficando com " + Pct(PawnFee) + ".");

            page.Header("Rastros");
            page.Button("Assinar rede anônima", GameCalendar.Money(AnonCost) + " · 28 dias" + (Anonymous ? " · ativa até " + GameCalendar.FormatDay(s.anonUntilDay) : ""),
                () => { sim.Notify(BuyAnonymity().message); return null; }, Dirty + sim.PlayerMoney >= AnonCost);
            page.Text("Num computador (em casa ou em um cyber café) dá para apagar registros e plantar pistas falsas. Aparelhos novos deixam boa parte do rastro para trás.");

            page.Header("Ficha");
            if (s.record.Count == 0) page.Text("Ficha limpa.");
            foreach (var r in s.record) page.Row(GameCalendar.FormatDay(r.day), GameCalendar.FormatDays(r.days), r.text);
            return page;
        }
    }
}
