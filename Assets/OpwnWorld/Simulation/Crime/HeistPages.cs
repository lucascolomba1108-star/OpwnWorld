using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>The screens of a planned robbery: the plan, the moments inside, the exchange of fire and the getaway.</summary>
    public partial class CrimeSystem
    {
        /// <summary>Somebody who has never stepped outside the law is not shown a robbery at their own bank.</summary>
        bool KnowsTheStreet => S.member || S.crimes > 0 || S.rep > 0;

        void HeistOptions(string place, string type, List<InteractionOption> into)
        {
            var h = HeistAt(place);
            if (h == null || !KnowsTheStreet) return;
            int wait = CooldownLeft(h, place);
            into.Add(new InteractionOption
            {
                id = "heist", label = "Planejar um assalto",
                detail = wait > 0 ? "O lugar ainda está cheio de polícia: " + GameCalendar.FormatDays(wait) : "Você conhece " + Intel(place).ToString("0") + "% do lugar",
                page = () => PlanPage(h, place)
            });
        }

        /// <summary>The phone's page: every place being studied, who is in, and where the police is still standing guard.</summary>
        void PlansSection(UiPage page)
        {
            if (Busy) { page.Header("Agora"); page.Button("Voltar ao que estava acontecendo", "Não dá para deixar isso pela metade", OperationPage); }
            bool any = false;
            foreach (var kv in S.plans)
            {
                var h = HeistAt(kv.Key);
                var plan = kv.Value;
                int wait = h != null ? CooldownLeft(h, kv.Key) : 0;
                if (h == null || (plan.intel <= 0 && plan.crew.Count == 0 && wait == 0)) continue;
                if (!any) { page.Header("Planos"); any = true; }
                string crew = plan.crew.Count == 0 ? "sozinho" : plan.crew.Count + (plan.crew.Count == 1 ? " pessoa no grupo" : " pessoas no grupo");
                page.Stat(sim.content.PlaceName(kv.Key), Intel(kv.Key) / 100f,
                    wait > 0 ? "cheio de polícia por " + GameCalendar.FormatDays(wait) : "conhece " + Intel(kv.Key).ToString("0") + "% · " + crew);
            }
        }

        string Feedback(ActionResult r) { if (r != null && !string.IsNullOrEmpty(r.message)) sim.Notify(r.message); return null; }

        static string Guess(double value)
        {
            double step = value >= 10000 ? 5000 : value >= 2000 ? 1000 : 500;
            return "por volta de " + GameCalendar.Money(Math.Max(step, Math.Round(value / step) * step));
        }

        /// <summary>What is known of the place, who is in, and the two ways of going in.</summary>
        public UiPage PlanPage(HeistDef h, string place)
        {
            if (Busy) return OperationPage();
            var plan = PlanOf(place);
            float intel = Intel(place);
            var page = new UiPage { title = h.name, subtitle = sim.content.PlaceName(place) };
            page.rebuild = () => PlanPage(h, place);
            page.Text(h.desc);

            page.Header("O lugar");
            page.Stat("O que você sabe", intel / 100f, intel.ToString("0") + "%" + (Insider(place) ? " · você trabalha aqui" : ""));
            page.Row("Seguranças", intel >= 30 ? h.guards.ToString() : "?", intel >= 30 ? "" : "Observe mais para saber");
            page.Row("Cofre", intel >= 50 ? VaultLabel(h) : "?", intel >= 50 ? "À mão, sem abrir o cofre: " + Pct(h.counter) + " do total" : "");
            page.Row("O que há para levar", intel >= 70 ? Guess(sim.economy.Price((h.lootMin + h.lootMax) / 2f)) : "?", h.loot == "goods" ? "Em peças: depois é preciso achar quem compre" : "Em dinheiro que não dá para explicar");
            page.Row("Polícia na região", PresenceLabel(Presence(SectorOfPlace(place))), "Mais polícia, alarme mais rápido");
            page.Row("Seu nome na rua", S.rep.ToString("0"), "Este lugar pede " + h.minRep.ToString("0"));
            bool study = CanStudy(h, place, out string whyStudy);
            page.Button("Observar o lugar", study ? "1 h · conhecer melhor deixa o alarme mais lento e menos pistas para trás" : whyStudy, () => { Feedback(Study(h, place)); return null; }, study);

            page.Header("O grupo");
            if (h.crewMax == 0) page.Text("Este é um serviço para fazer sozinho.");
            else page.Text((h.crewMin > 0 ? "Precisa de pelo menos " + h.crewMin + ". " : "Dá para ir sozinho. ") + "Cabem " + h.crewMax + ". Cada um fica com uma parte do que sair.");
            foreach (var m in plan.crew)
            {
                var member = m;
                page.Row(member.name, Role(member.role)?.name ?? member.role, "Nível " + member.level.ToString("0") + " · fica com " + Pct(member.share));
                page.Button("Dispensar " + member.name, "", () => { Feedback(Dismiss(place, member.npcId)); return null; });
            }
            if (plan.crew.Count < h.crewMax)
                foreach (var role in Hx.roles)
                {
                    if (plan.crew.Exists(m => m.role == role.id)) continue;
                    var r = role;
                    page.Button("Chamar: " + r.name, r.desc, () => CrewPage(h, place, r));
                }

            page.Header("Entrar");
            bool quiet = CanStart(h, place, "quiet", out string whyQuiet);
            page.Button("De madrugada, sem barulho", quiet ? "Com o kit de arrombamento. O alarme anda mais devagar" : whyQuiet,
                () => { var r = Start(h, place, "quiet"); if (!r.success) { sim.Notify(r.message); return null; } return OperationPage(); }, quiet);
            bool armed = CanStart(h, place, "armed", out string whyArmed);
            page.Button("De dia, armado", armed ? "Com o lugar aberto. Mais rápido, mais barulho" : whyArmed,
                () => { var r = Start(h, place, "armed"); if (!r.success) { sim.Notify(r.message); return null; } return OperationPage(); }, armed);
            return page;
        }

        static string PresenceLabel(float p) => p < 0.3f ? "quase nenhuma" : p < 0.55f ? "pouca" : p < 0.75f ? "bastante" : "muita";

        UiPage CrewPage(HeistDef h, string place, CrewRoleDef role)
        {
            var page = new UiPage { title = role.name, subtitle = role.desc };
            page.rebuild = () => PlanPage(h, place);
            page.Text("Quem aceitaria nesta temporada. Gente melhor cobra mais e só segue um nome conhecido.");
            foreach (var m in Candidates(place, role))
            {
                var member = m;
                bool can = CanHire(h, place, member, out string why);
                page.Button(member.name, can ? "Nível " + member.level.ToString("0") + " · fica com " + Pct(member.share) : why,
                    () => { Feedback(Hire(h, place, member)); return PlanPage(h, place); }, can);
            }
            page.Button("Voltar", "", () => PlanPage(h, place));
            return page;
        }

        /// <summary>Whatever is under way: the getaway first, then the exchange of fire, then the robbery itself; afterwards, how it ended.</summary>
        public UiPage OperationPage()
        {
            if (S.chase != null) return ChasePage();
            if (S.fight != null) return FightPage();
            if (S.heist != null) return HeistPage();
            var page = new UiPage { title = "Acabou" };
            page.Text(LastOperation != "" ? LastOperation : "Não há nada acontecendo.");
            page.Row("Atenção da polícia", HeatLabel(S.heat));
            if (S.goods > 0) page.Row("Mercadoria para vender", GameCalendar.Money(S.goods));
            if (Dirty > 0) page.Row("Dinheiro guardado", GameCalendar.Money(Dirty));
            return page;
        }

        static string AlarmLabel(float alarm) =>
            alarm < 25 ? "ninguém percebeu" : alarm < CleanExitBelow ? "alguém estranhou" : alarm < 80 ? "a polícia foi chamada" : alarm < 100 ? "sirenes ao longe" : "a polícia chegou";

        void Shared(UiPage page, List<string> log)
        {
            foreach (var line in log) page.Text(line);
            page.Stat("Saúde", P.needs.health / 100f, P.needs.health.ToString("0"));
        }

        public UiPage HeistPage()
        {
            var op = S.heist;
            if (op == null) return OperationPage();
            var h = HeistDef(op.targetId);
            var page = new UiPage { title = h.name, subtitle = sim.content.PlaceName(op.placeId) };
            page.rebuild = OperationPage;
            page.Stat("Alarme", op.alarm / 100f, AlarmLabel(op.alarm));
            page.Stat("Na sacola", op.bagged, GameCalendar.Money(Math.Round(op.haul * op.bagged)));
            Shared(page, op.log);

            if (op.phase == "entry")
            {
                page.Header("Como entrar");
                for (int i = 0; i < 2; i++)
                {
                    int choice = i;
                    page.Button(EntryLabel(op.approach, choice), Pct(EntryOdds(choice)) + " de dar certo · " + EntryDetail(op.approach, choice), () => { Enter(choice); return null; });
                }
            }
            else if (op.phase == "inside")
            {
                page.Header("Lá dentro");
                string step = "Cada escolha soma cerca de " + AlarmStep(op).ToString("0") + " ao alarme";
                float cap = GrabCap(op);
                bool more = op.bagged < cap - 0.001f;
                page.Button("Encher a sacola", more ? step : op.vaultOpen ? "Não sobrou nada" : "O que estava à mão já foi: o resto está no cofre", () => { Grab(); return null; }, more);
                page.Button("Trabalhar no cofre", op.vaultOpen ? "Já está aberto" : step + " · o grosso está lá dentro", () => { Vault(); return null; }, !op.vaultOpen);
                page.Button("Sair agora", op.alarm < CleanExitBelow ? "Ainda dá para sair andando" : "A polícia já está a caminho: vai ser correndo", () => { Feedback(WalkOut()); return null; });
            }
            else
            {
                page.Header("A polícia está na porta");
                bool gun = P.HasItem("arma");
                page.Button("Sair atirando", gun ? "Abre caminho à força. Quem atira responde por isso, e pode não sair vivo" : "Você não tem arma", () => { Corner("fight"); return null; }, gun);
                page.Button("Correr pela porta lateral", "A fuga começa com eles bem perto", () => { Corner("run"); return null; });
                page.Button("Largar tudo e se render", "Preso, mas a pena cai pela metade", () => { Feedback(Corner("surrender")); return null; });
            }
            return page;
        }

        public UiPage FightPage()
        {
            var f = S.fight;
            if (f == null) return OperationPage();
            var page = new UiPage { title = "Troca de tiros", subtitle = "Contra " + f.foe };
            page.rebuild = OperationPage;
            page.Stat("Pressão deles", f.pressure / 100f, f.pressure < 30 ? "recuando" : f.pressure < 60 ? "firmes" : f.pressure < 90 ? "avançando" : "por todos os lados");
            page.Stat("Sua cobertura", f.cover / 100f, f.cover < 30 ? "exposto" : f.cover < 65 ? "parcial" : "boa");
            Shared(page, f.log);
            if (f.critical) page.Text("Você está gravemente ferido. Se for atingido de novo, pode ser o fim.");
            page.Header("Rodada " + (f.round + 1));
            bool gun = P.HasItem("arma");
            page.Button("Atirar", gun ? Pct(ShootOdds()) + " de acertar · risco de ser atingido " + Pct(HitRisk()) : "Você não tem arma", () => { FightShoot(); return null; }, gun);
            page.Button("Ficar abaixado", "Risco de ser atingido " + Pct(HitRisk(0.4f)) + " · melhora a cobertura, mas chegam mais viaturas", () => { FightCover(); return null; });
            page.Button("Correr para fugir", Pct(RunOdds()) + " de sair do cerco · falhando, o risco é " + Pct(HitRisk(1.2f)), () => { FightRun(); return null; });
            page.Button("Largar a arma e se render", "Preso, mas vivo, e a pena cai pela metade", () => { Feedback(FightSurrender()); return null; });
            return page;
        }

        public UiPage ChasePage()
        {
            var c = S.chase;
            if (c == null) return OperationPage();
            bool wheels = OnWheels(c);
            var page = new UiPage { title = "Fuga", subtitle = c.ride == "foot" ? "A pé" : "Com " + c.rideName };
            page.rebuild = OperationPage;
            page.Stat("Vantagem", c.lead / 100f, c.lead < 25 ? "colados em você" : c.lead < VanishFrom ? "logo atrás" : c.lead < 85 ? "ficando para trás" : "quase sumindo");
            page.Stat(wheels ? "Estado do carro" : "Fôlego", 1f - c.damage / 100f, c.damage < 35 ? "inteiro" : c.damage < 70 ? "sentindo" : "no limite");
            Shared(page, c.log);
            page.Header("Trecho " + (c.round + 1));
            page.Button(wheels ? "Pisar fundo" : "Correr com tudo", Pct(FastOdds()) + " · abre muita vantagem; errando, " + (wheels ? "o carro sofre" : "o fôlego acaba"), () => { ChaseFast(); return null; });
            page.Button("Cortar caminho", Pct(CutOdds()) + " · abre um pouco, com pouco risco", () => { ChaseCut(); return null; });
            bool far = c.lead >= VanishFrom;
            page.Button(wheels ? "Largar o carro e sumir a pé" : "Sumir no meio das pessoas", far ? Pct(VanishOdds()) + " · acaba a fuga de uma vez" : "Eles estão perto demais para isso", () => { ChaseVanish(); return null; }, far);
            page.Button("Parar e se render", "Preso, e a pena cai pela metade", () => { Feedback(ChaseGiveUp()); return null; });
            return page;
        }
    }
}
