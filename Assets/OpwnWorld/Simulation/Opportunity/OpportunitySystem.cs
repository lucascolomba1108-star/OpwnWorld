using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class OpenOffer
    {
        public string id = "";
        public long untilDay;
    }

    public class OpportunityState
    {
        public long salt;
        public List<OpenOffer> open = new List<OpenOffer>();
        public Dictionary<string, long> last = new Dictionary<string, long>();   // when each one last came, was sought or was turned down
        public List<string> taken = new List<string>();                         // accepted (for those that come once in a life)
    }

    /// <summary>
    /// Doors that open. What somebody prepared (skills, a name, contacts, a past) decides which doors exist for them and
    /// how likely each is; luck decides when one opens; and the player can always knock on a door that is within reach,
    /// seeing the odds. Nothing here is a fixed track: every opportunity of opportunities.json stands by itself.
    /// </summary>
    public class OpportunitySystem
    {
        readonly Simulation sim;
        public OpportunitySystem(Simulation sim) { this.sim = sim; }

        OpportunityState S => sim.state.opportunities;
        CharacterState P => sim.Player;

        public OpportunityDef Def(string id) => id != null && sim.content.opportunities.TryGetValue(id, out var d) ? d : null;

        float Roll(string key, long n) => Rng.Hash01(n * 40503L + S.salt, Rng.StableHash(key));

        /// <summary>One thing that makes a door likelier, as a number from 0 to 1.</summary>
        public float Boost(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0f;
            if (key.StartsWith("attr.")) return MathUtil.Clamp01(P.attr.Get(key.Substring(5)) / 100f);
            if (key.StartsWith("skill.")) return MathUtil.Clamp01(P.Skill(key.Substring(6)) / 100f);
            if (key.StartsWith("mark.")) return sim.events.HasMark(key.Substring(5)) ? 1f : 0f;
            if (key == "stat.followers") return MathUtil.Clamp01(sim.state.meta.Stat("followers") / 5000f);
            if (key.StartsWith("stat.")) return MathUtil.Clamp01(sim.state.meta.Stat(key.Substring(5)) / 100f);
            if (key.StartsWith("music.")) return sim.music.Boost(key.Substring(6));
            if (key == "friends")
            {
                int n = 0;
                foreach (var r in P.relationships) if (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) n++;
                return MathUtil.Clamp01(n / 8f);
            }
            if (key == "politics.standing") return MathUtil.Clamp01(sim.state.politics.standing / 100f);
            if (key == "politics.approval") return sim.politics.Mandate != null ? MathUtil.Clamp01(sim.politics.Mandate.approval / 100f) : 0f;
            if (key == "politics.recognition") return MathUtil.Clamp01(sim.politics.Recognition() / 100f);
            return 0f;
        }

        /// <summary>How ready the player is for a door, 0 to 1: what the door values, weighed.</summary>
        public float Readiness(OpportunityDef def)
        {
            if (def.boosts.Count == 0) return 0.5f;
            float sum = 0, weights = 0;
            foreach (var b in def.boosts) { sum += Boost(b.key) * b.weight; weights += b.weight; }
            return weights > 0 ? MathUtil.Clamp01(sum / weights) : 0.5f;
        }

        public bool Eligible(OpportunityDef def) => Conditions.Check(sim, def.conditions);
        public bool IsOpen(string id) => S.open.Exists(o => o.id == id);
        bool Spent(OpportunityDef def) => def.once && S.taken.Contains(def.id);

        long CooldownLeft(OpportunityDef def) => S.last.TryGetValue(def.id, out long last) ? Math.Max(0, last + def.cooldownDays - sim.Today) : 0;

        /// <summary>Chance that a door opens by itself in a given season, for who the player is today.</summary>
        public float SeasonChance(OpportunityDef def) => MathUtil.Clamp01(def.chance * (0.25f + 0.75f * Readiness(def) * 1.6f));

        /// <summary>Chance of getting it by going after it.</summary>
        public float KnockOdds(OpportunityDef def) => MathUtil.Clamp01(0.1f + Readiness(def) * 0.85f);

        /// <summary>Start of a season: what was offered and not answered lapses, and new doors may open.</summary>
        public void SeasonTick(long day)
        {
            if (P == null || !P.alive || sim.content.opportunityList.Count == 0) return;
            if (S.salt == 0) S.salt = Rng.StableHash("doors" + P.FullName) ^ (P.birthDay * 9176L) | 1L;
            for (int i = S.open.Count - 1; i >= 0; i--)
            {
                if (S.open[i].untilDay >= day && Def(S.open[i].id) != null) continue;
                var gone = Def(S.open[i].id);
                S.open.RemoveAt(i);
                if (gone != null) sim.Log(LogKind.Life, "Passou o prazo: " + gone.title + ".", false);
            }
            foreach (var def in sim.content.opportunityList)
            {
                if (IsOpen(def.id) || Spent(def) || CooldownLeft(def) > 0 || !Eligible(def)) continue;
                if (Roll(def.id, day) >= SeasonChance(def)) continue;
                S.open.Add(new OpenOffer { id = def.id, untilDay = day + def.days });
                S.last[def.id] = day;
                sim.Log(LogKind.Life, "Oportunidade: " + def.title + ". Responda pelo celular até " + GameCalendar.FormatDay(day + def.days) + ".", true);
                sim.phone.notices.Add("oportunidade", def.title, def.text);
                sim.Notify("Oportunidade: " + def.title);
            }
        }

        void Take(OpportunityDef def)
        {
            S.open.RemoveAll(o => o.id == def.id);
            S.last[def.id] = sim.Today;
            if (!S.taken.Contains(def.id)) S.taken.Add(def.id);
            Effects.Apply(sim, def.effects, null);
        }

        public ActionResult Accept(string id)
        {
            var def = Def(id);
            if (def == null || !IsOpen(id)) return ActionResult.Fail("Essa oportunidade não está mais de pé");
            if (!Eligible(def)) { S.open.RemoveAll(o => o.id == id); return ActionResult.Fail("A situação mudou e a oferta foi retirada"); }
            Take(def);
            sim.Log(LogKind.Life, "Você aceitou: " + def.title + ".", true);
            return ActionResult.Ok("Aceito: " + def.title + ".");
        }

        public ActionResult Decline(string id)
        {
            var def = Def(id);
            if (def == null || !IsOpen(id)) return ActionResult.Fail("Essa oportunidade não está mais de pé");
            S.open.RemoveAll(o => o.id == id);
            S.last[id] = sim.Today;
            return ActionResult.Ok("Você recusou: " + def.title + ".");
        }

        public bool CanKnock(OpportunityDef def, out string reason)
        {
            reason = "";
            if (def == null || def.knock == "") { reason = "Isso não se pede: acontece"; return false; }
            if (IsOpen(def.id)) { reason = "Já está na sua mesa"; return false; }
            if (Spent(def)) { reason = "Isso já aconteceu na sua vida"; return false; }
            if (!Eligible(def)) { reason = def.needs != "" ? def.needs : "Ainda fora do seu alcance"; return false; }
            long left = CooldownLeft(def);
            if (left > 0) { reason = "Tente de novo em " + left + " dias"; return false; }
            return true;
        }

        /// <summary>Goes after a door instead of waiting for it. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult Knock(string id, float? roll = null)
        {
            var def = Def(id);
            if (!CanKnock(def, out string reason)) return ActionResult.Fail(reason);
            float odds = KnockOdds(def);
            sim.time.Advance(60);
            S.last[def.id] = sim.Today;
            if ((roll ?? sim.Rng.Value()) < odds)
            {
                Take(def);
                sim.Log(LogKind.Life, "Você foi atrás e conseguiu: " + def.title + ".", true);
                return ActionResult.Ok("Deu certo: " + def.title + ".");
            }
            P.needs.Add("happiness", -2);
            return ActionResult.Fail("Ainda não foi desta vez. " + (def.needs != "" ? def.needs + "." : ""));
        }

        public int OpenCount => S.open.Count;

        static string OddsWord(float odds) => odds >= 0.75f ? "chance alta" : odds >= 0.5f ? "boa chance" : odds >= 0.3f ? "chance média" : odds >= 0.12f ? "chance baixa" : "quase impossível";

        /// <summary>The Opportunities app: what is on the table, what is within reach, and what it would take to reach the rest.</summary>
        public UiPage Page()
        {
            var page = new UiPage { title = "Oportunidades" };
            page.rebuild = Page;
            page.Header("Na sua mesa");
            if (S.open.Count == 0) page.Text("Nada no momento. As portas abrem para quem está preparado, e nem sempre na hora que se quer.");
            foreach (var offer in S.open)
            {
                var def = Def(offer.id);
                if (def == null) continue;
                string id = def.id;
                page.Row(def.title, "até " + GameCalendar.FormatDay(offer.untilDay), def.text);
                page.Button("Aceitar: " + def.title, "", () => { sim.Notify(Accept(id).message); return null; });
                page.Button("Recusar", "", () => { sim.Notify(Decline(id).message); return null; });
            }
            bool reach = false, far = false;
            foreach (var def in sim.content.opportunityList)
            {
                if (IsOpen(def.id) || Spent(def) || !Eligible(def)) continue;
                if (!reach) { page.Header("Ao seu alcance"); reach = true; }
                string id = def.id;
                page.Stat(def.title, Readiness(def), "preparo");
                if (def.needs != "") page.Text(def.needs);
                if (def.knock != "")
                {
                    bool can = CanKnock(def, out string why);
                    page.Button(def.knock, can ? "1 h · " + OddsWord(KnockOdds(def)) : why, () => { sim.Notify(Knock(id).message); return null; }, can);
                }
            }
            foreach (var def in sim.content.opportunityList)
            {
                if (IsOpen(def.id) || Spent(def) || Eligible(def) || def.needs == "") continue;
                if (!far) { page.Header("Ainda fora de alcance"); far = true; }
                page.Row(def.title, "", def.needs);
            }
            return page;
        }
    }
}
