using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Character sheet screens (identity, needs, attributes, skills, career, wealth, relationships, history) as view models.</summary>
    public static class CharacterPages
    {
        public static UiPage Build(Simulation sim)
        {
            var p = sim.Player;
            var page = new UiPage { title = p.FullName, subtitle = CharacterState.StageLabel(p.Stage(sim.Today)) + " · " + sim.PlayerAge + " anos" };
            page.rebuild = () => Build(sim);
            var home = sim.content.places.TryGetValue(sim.housing.PlayerHome, out var h) ? h.name : "—";
            page.Row("Moradia", home);
            page.Row("Estudos", sim.education.Describe(p));
            page.Row("Trabalho", sim.career.Title(p), p.job != null && sim.career.HasShiftJob(p) ? GameCalendar.Money(sim.career.WeeklyGross(p)) + " por semana" : "");
            page.Row("Patrimônio", GameCalendar.Money(sim.economy.NetWorth(p)));

            page.Header("Necessidades");
            foreach (var k in Needs.Keys) page.Stat(Needs.Label(k), p.needs.Get(k) / 100f, p.needs.Get(k).ToString("0"));

            page.Header("Atributos");
            foreach (var k in Attributes.Keys) page.Stat(Attributes.Label(k), p.attr.Get(k) / 100f, p.attr.Get(k).ToString("0"));

            if (p.skills.Count > 0)
            {
                page.Header("Habilidades");
                foreach (var kv in p.skills) if (kv.Value >= 0.5f) page.Stat(sim.content.SkillName(kv.Key), kv.Value / 100f, kv.Value.ToString("0"));
            }

            sim.youth.AddTo(page);

            page.Header("Vida");
            page.Button("Relacionamentos", p.relationships.Count == 1 ? "1 pessoa" : p.relationships.Count + " pessoas", () => Relationships(sim));
            page.Button("Bens", Possessions(sim).items.Count > 0 ? "Itens e melhorias da casa" : "", () => Possessions(sim));
            page.Button("Histórico", p.history.Count == 1 ? "1 acontecimento" : p.history.Count + " acontecimentos", () => History(sim));
            int marks = sim.events.Marks().FindAll(m => !m.hidden).Count;
            page.Button("Marcas da vida", marks == 0 ? "O que suas escolhas deixaram em você" : marks == 1 ? "1 marca" : marks + " marcas", () => Marks(sim));
            return page;
        }

        static readonly string[] TraitLabels = { "Extroversão", "Ambição", "Gentileza", "Dedicação" };

        /// <summary>What the player's choices left behind: the temperament they shaped and the marks still carried.</summary>
        static UiPage Marks(Simulation sim)
        {
            var p = sim.Player;
            var page = new UiPage { title = "Marcas da vida", subtitle = "Escolhas que ficaram" };
            page.rebuild = () => Marks(sim);
            page.Header("Jeito de ser");
            for (int i = 0; i < Effects.Traits.Length; i++)
            {
                float v = Conditions.Trait(p, Effects.Traits[i]);
                page.Stat(TraitLabels[i], v / 100f, v.ToString("0"));
            }
            sim.youth.AddUpbringing(page);
            page.Header("Marcas");
            int shown = 0;
            foreach (var m in sim.events.Marks())
            {
                if (m.hidden) continue;
                long since = sim.Today - sim.state.events.flags[m.id];
                string when = since <= 0 ? "hoje" : "há " + GameCalendar.FormatDays(since);
                string left = m.fadeDays > 0 ? " · passa em " + GameCalendar.FormatDays(Math.Max(1, m.fadeDays - since)) : "";
                page.Row((m.tone == "good" ? "▲ " : m.tone == "bad" ? "▼ " : "• ") + m.name, when + left, m.desc);
                shown++;
            }
            if (shown == 0) page.Text("Nada ainda. Decisões importantes deixam marcas que voltam anos depois.");
            return page;
        }

        static UiPage Relationships(Simulation sim)
        {
            var p = sim.Player;
            var page = new UiPage { title = "Relacionamentos" };
            page.rebuild = () => Relationships(sim);
            var rels = new List<Relationship>(p.relationships);
            rels.Sort((a, b) => b.affinity.CompareTo(a.affinity));
            if (rels.Count == 0) page.Text("Você ainda não conhece ninguém. Toque nas pessoas pelo bairro para conversar.");
            foreach (var r in rels)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null) continue;
                var person = npc;
                var rel = r;
                string status = npc.alive ? RelationshipSystem.KindLabel(r.kind) + " · " + npc.AgeYears(sim.Today) + " anos" : RelationshipSystem.KindLabel(r.kind) + " · falecido(a)";
                page.Button(npc.FullName, status + " · afinidade " + r.affinity.ToString("0"), () => Person(sim, person, rel));
            }
            return page;
        }

        static UiPage Person(Simulation sim, CharacterState npc, Relationship r)
        {
            var page = new UiPage { title = npc.FullName, subtitle = RelationshipSystem.KindLabel(r.kind) };
            page.Stat("Afinidade", r.affinity / 100f, r.affinity.ToString("0"));
            page.Row("Idade", npc.AgeYears(sim.Today) + " anos");
            page.Row("Ocupação", npc.AgeYears(sim.Today) < 18 ? "Estudante" : sim.career.Title(npc));
            page.Row("Mora em", sim.content.PlaceName(npc.homePlaceId));
            if (npc.alive) page.Row("Agora", sim.npcs.ActivityAt(npc, sim.Now), sim.content.PlaceName(sim.npcs.PlaceAt(npc, sim.Now)));
            if (npc.goal != "") page.Row("Sonho", npc.goal);
            if (npc.alive && npc.mind != null)
            {
                page.Row("Humor", sim.npcs.MoodLabel(npc));
                if (sim.npcs.GoalLabel(npc) != "") page.Row("Objetivo", sim.npcs.GoalLabel(npc));
            }
            if (r.history.Count > 0)
            {
                page.Header("Lembranças");
                for (int i = r.history.Count - 1; i >= 0; i--) page.Text(r.history[i]);
            }
            sim.bonds.AddTo(page, npc);
            if (npc.history.Count > 0)
            {
                page.Header("Vida de " + npc.firstName);
                for (int i = npc.history.Count - 1; i >= 0 && i >= npc.history.Count - 8; i--)
                    page.Text(GameCalendar.FormatDay(npc.history[i].day) + ": " + npc.history[i].text);
            }
            return page;
        }

        static UiPage Possessions(Simulation sim)
        {
            var p = sim.Player;
            var page = new UiPage { title = "Bens" };
            var acc = sim.AccountOf(p);
            page.Row("Dinheiro", GameCalendar.Money(acc.balance));
            page.Row("Poupança", GameCalendar.Money(acc.savings));
            page.Header("Itens");
            bool any = false;
            foreach (var kv in p.items)
                if (kv.Value > 0 && sim.content.items.TryGetValue(kv.Key, out var item)) { page.Row(item.name, kv.Value > 1 ? "×" + kv.Value : ""); any = true; }
            if (!any) page.Text("Nenhum item ainda.");
            var hh = sim.HouseholdOf(p);
            if (hh != null && hh.upgrades.Count > 0)
            {
                page.Header("Melhorias da casa");
                foreach (var id in hh.upgrades) if (sim.content.items.TryGetValue(id, out var item)) page.Text(item.name);
            }
            var owned = sim.business.OwnedBy(p.id);
            if (owned.Count > 0)
            {
                page.Header("Negócios");
                foreach (var b in owned) page.Row(b.name, GameCalendar.MoneyShort(sim.business.Valuation(b)));
            }
            return page;
        }

        static UiPage History(Simulation sim)
        {
            var p = sim.Player;
            var page = new UiPage { title = "Histórico" };
            if (p.history.Count == 0) page.Text("Sua história está só começando.");
            for (int i = p.history.Count - 1; i >= 0 && i >= p.history.Count - 60; i--)
                page.Row(GameCalendar.FormatDay(p.history[i].day), "", p.history[i].text);
            return page;
        }
    }
}
