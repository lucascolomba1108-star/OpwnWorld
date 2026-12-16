using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>One way to spend a week behind bars (crime.json, block "prison"). Everything is a game rule: odds and numbers.</summary>
    public class PrisonRoutineDef
    {
        public string id, name, desc = "";
        public bool work;                      // the week counts toward a shorter sentence, and is paid
        public bool plan;                      // the week goes into the escape plan
        public bool gangOnly;                  // only for who walks with the gang
        public float pay;                      // at price index 1, from the treasury
        public string skill = "";
        public float skillGain;
        public string attr = "";
        public float attrGain;
        public float health, happiness, stress, energy;
        public float behavior, respect, tension;
        public float rep;                      // name on the street (outside the walls), for the gang routine
    }

    /// <summary>The balance of prison life (crime.json, block "prison"). Defaults keep an old content pack playable.</summary>
    public class PrisonConfig
    {
        public int weekDays = 7;               // sentences shorter than this pass at once
        public int workDaysPerCut = 7;         // days worked for every day off the sentence
        public float cutCap = 0.25f;           // the most work can take off, as a share of the sentence
        public float behaviorStart = 55, behaviorGood = 70, behaviorBad = 20, behaviorQuiet = 1;
        public float paroleShare = 0.3f;       // early release: share of what is left that goes away
        public int paroleMinWeeks = 2;
        public int solitaryAdd = 3;            // extra days for a week in solitary
        public float solitaryHealth = 8, solitaryMood = 10, solitaryStress = 8;
        public float incidentChance = 0.7f;    // odds that a week brings an incident
        public float protectionBehavior = 3;   // protection of the gang costs the record of good behaviour
        public float favorCost = 25;           // what a favour owed costs to pay off in cash, price index 1
        public float joinRespect = 25;         // respect that opens the door of the gang inside
        public float contrabandFind = 0.2f;    // weekly odds that a stash is found
        public int contrabandDays = 4;
        public float contrabandBehavior = 15;
        public float cellHealth = 3, cellMood = 2;
        public float bribeVisit = 30, bribeCell = 60, bribeContraband = 50, bribeInfo = 45, bribeLookAway = 200;
        public float bribeRisk = 0.22f;        // odds that the guard turns the player in
        public int bribeDays = 5;
        public float bribeBehavior = 20;
        public int lookAwayWeeks = 4;
        public float escapeMinPlan = 50, planPerWeek = 8, planDecay = 2, toolPlan = 15, accompPlan = 12, escapeRoutineRisk = 0.15f;
        public int escapeFailDays = 14;
        public float toolCost = 40, toolRisk = 0.2f, accompRespect = 40;
        public float riotTension = 55, riotChance = 0.35f;
        public int riotJoinDays = 10, riotHelpCut = 5;
        public float visitBase = 0.8f;
        public int recaptureExtra = 21;
        public float fugitiveBase = 0.02f;
        public List<PrisonRoutineDef> routines = new List<PrisonRoutineDef>();
    }

    /// <summary>Where the sentence stands. Kept in the save while the player is inside, and after it for what follows the player out.</summary>
    public class PrisonState
    {
        public bool inside;
        public long startDay, releaseDay;
        public int sentence;                   // days handed down
        public int reduced, added, cutWork;    // days taken off (all / by work) and put on
        public int workedDays;
        public int weeks, terms;
        public string routine = "ficar";
        public float behavior = 55, respect = 20, tension = 20;
        public bool paroleDone;
        public bool solitaryNext, badWeek;
        public bool inGang, protection;
        public int post, favorsOwed;
        public bool contraband, betterCell;
        public int fights, bribes, visits, noVisit, solitaryWeeks;
        public float plan;
        public int tools, lookAway;
        public bool accomplice;
        public int escapeStage, riotStage, riotSide;
        public float points;
        public string summary = "";
        // On the run
        public bool fugitive;
        public int pendingDays;
        public long fugitiveSince;
    }

    public partial class CrimeSystem
    {
        /// <summary>Marks the prison gives by itself.</summary>
        public static readonly string[] PrisonMarks = { "pris_cumpriu", "pris_foragido", "pris_respeitado", "pris_devedor" };

        /// <summary>Keys of the "prison" condition and effect.</summary>
        public static readonly string[] PrisonKeys =
        {
            "inside", "behaviorAbove", "behaviorBelow", "respectAbove", "respectBelow", "tensionAbove", "inGang", "protected", "owes", "planAbove",
            "tools", "accomplice", "contraband", "fugitive", "weeksAbove", "bribed", "canPay", "member", "fought", "lookAway", "riot",
            "side", "behavior", "respect", "tension", "days", "solitary", "hurt", "plan", "lookaway", "protect", "gang", "favor", "fight", "bribe", "work", "lance", "retreat", "rep", "tools"
        };

        PrisonConfig Pc => Cfg.jail;
        PrisonState Pr => S.prison;
        bool manual;                           // a week the player asked for by hand: decisions wait for an answer
        int autoDepth;                         // >0 while a decision is being answered by the first option
        /// <summary>Decisions that come up while the clock runs by itself (a skip, the routine) are answered by the first option; the ones the player asked for wait.</summary>
        bool Auto => autoDepth > 0 || (sim.time.Advancing && !manual);

        /// <summary>The term in course, or null.</summary>
        PrisonState Live => S.serving && S.prison != null && S.prison.inside ? S.prison : null;
        public PrisonState Prison => S.prison;
        public bool OnTheRun => S.prison != null && S.prison.fugitive;
        public bool Inside => S.serving;
        public int DaysLeft => Live == null ? 0 : (int)Math.Max(0, Live.releaseDay - sim.Today);

        PrisonRoutineDef Routine(string id)
        {
            foreach (var r in Pc.routines) if (r.id == id) return r;
            return null;
        }

        // ------------------------------------------------------------------------------------------ start and end

        /// <summary>The sentence begins: a short one passes at once, a long one passes week by week.</summary>
        void BeginSentence()
        {
            var s = S;
            if (!s.jailPending || s.serving) return;
            int days = Math.Max(1, s.jailDays);
            if (days < Pc.weekDays || Pc.routines.Count == 0) { ServeAtOnce(days); return; }
            s.jailPending = false;
            BeginTerm(days);
        }

        void BeginTerm(int days)
        {
            var s = S;
            var old = s.prison;
            var pr = new PrisonState
            {
                inside = true, startDay = sim.Today, releaseDay = sim.Today + days, sentence = days, behavior = Pc.behaviorStart,
                terms = (old != null ? old.terms : 0) + 1
            };
            s.prison = pr;
            s.serving = true;
            s.jailPending = false;
            s.jailDays = days;
            sim.travel.Relocate(Cfg.prison);
            string text = "Você entrou em " + sim.content.PlaceName(Cfg.prison) + " para cumprir " + GameCalendar.FormatDays(days) + ". A pena passa uma semana de cada vez.";
            if (s.member)
            {
                pr.inGang = true; pr.protection = true; pr.post = s.rank; pr.respect = 35 + s.rank * 5;
                text += " A facção de fora tem gente aqui dentro: você entra como " + RankName(s.rank).ToLowerInvariant() + ".";
            }
            sim.Log(LogKind.Life, text, true);
        }

        /// <summary>A sentence of a few days: it goes by in one go, as it always did.</summary>
        void ServeAtOnce(int days)
        {
            var s = S;
            s.jailPending = false;
            s.serving = true;
            try
            {
                sim.travel.Relocate(Cfg.prison);
                long release = (sim.Today + days) * GameCalendar.MinutesPerDay + 8 * 60;
                int guard = 0;
                while (sim.Now < release && !sim.state.meta.gameOver && guard++ < days * 8 + 16)
                {
                    sim.time.Advance((int)Math.Min(360, release - sim.Now));
                    Floors();
                }
            }
            finally { s.serving = false; }
            s.jailDays = 0;
            s.daysServed += days;
            P.attr.Add("fitness", Math.Min(3f, days * 0.15f));
            if (s.member) AddRep(Math.Min(8f, days * 0.4f));
            sim.events.SetMark("pris_cumpriu");
            if (sim.state.meta.gameOver) return;
            sim.travel.Relocate(Cfg.prison);
            sim.Log(LogKind.Life, "Você cumpriu " + GameCalendar.FormatDays(days) + " em " + sim.content.PlaceName(Cfg.prison) + " e está em liberdade. A ficha fica.", true);
        }

        /// <summary>There is food and a bed, and not much else.</summary>
        void Floors()
        {
            var n = P.needs;
            n.satiety = Math.Max(n.satiety, 55);
            n.energy = Math.Max(n.energy, 55);
            n.hygiene = Math.Max(n.hygiene, 40);
            n.Add("stress", 1.5f);
            n.Add("happiness", -1.2f);
        }

        /// <summary>Called by the routine for every block of time while the player is inside: the time goes by behind bars.</summary>
        public bool ServingBlock(long blockEnd)
        {
            if (!S.serving || !Enabled) return false;
            PrisonAdvance(blockEnd);
            return true;
        }

        void PrisonAdvance(long until)
        {
            int guard = 0;
            while (sim.Now < until && S.serving && !sim.state.meta.gameOver && guard++ < 512)
            {
                if (manual && sim.events.HasPending) break;   // the week waits for an answer
                sim.time.Advance((int)Math.Min(360, until - sim.Now));
                if (S.serving) Floors();
            }
        }

        /// <summary>Every morning of the term. The sentence ends here, and every seventh day closes a week.</summary>
        void PrisonDay(long day)
        {
            if (S.prison == null || !S.prison.inside)
            {
                // A save from before the weeks: the sentence goes on from where it was.
                BeginTerm(Math.Max(Pc.weekDays, S.jailDays));
                return;
            }
            var pr = S.prison;
            if (!P.alive || sim.state.meta.gameOver) return;
            if (sim.state.meta.locationPlaceId != Cfg.prison) sim.travel.Relocate(Cfg.prison);
            if (day >= pr.releaseDay) { Release(day); return; }
            if (day > pr.startDay && (day - pr.startDay) % Pc.weekDays == 0)
            {
                WeekEnd(day);
                if (S.serving && day >= pr.releaseDay) Release(day);
            }
        }

        void Release(long day)
        {
            var s = S;
            var pr = s.prison;
            int served = (int)Math.Max(0, day - pr.startDay);
            s.serving = false;
            pr.inside = false;
            s.jailDays = 0;
            s.daysServed += served;
            pr.escapeStage = 0; pr.riotStage = 0;
            P.attr.Add("fitness", Math.Min(2f, pr.weeks * 0.2f));
            if (s.member) AddRep(Math.Min(8f, served * 0.4f));
            else if (pr.inGang) AddRep(pr.respect / 12f);

            // What was owed to the gang inside is collected outside.
            string debt = "";
            if (pr.favorsOwed > 0)
            {
                double paid = sim.economy.TransferUpTo(P.accountId, Gang.id, sim.economy.Price(Pc.favorCost) * pr.favorsOwed, "Dívida da cadeia");
                if (s.member) { AddRep(-2f * pr.favorsOwed); s.gangHeat = MathUtil.Clamp100(s.gangHeat + 3f * pr.favorsOwed); }
                else { AddRep(-pr.favorsOwed); s.hostileUntilDay = Math.Max(s.hostileUntilDay, sim.Today + Math.Min(56, 7 * pr.favorsOwed)); }
                debt = " A facção de dentro cobra o que ficou devendo" + (paid > 0 ? ": " + GameCalendar.Money(paid) : "") + ".";
                sim.events.SetMark("pris_devedor");
            }
            sim.events.SetMark("pris_cumpriu");
            if (pr.respect >= 70) sim.events.SetMark("pris_respeitado");
            P.attr.Add("reputation", pr.behavior >= Pc.behaviorGood ? 2f : pr.behavior < 30f ? -2f : 0f);

            pr.summary = "Cumpriu " + GameCalendar.FormatDays(served) + " (pena de " + GameCalendar.FormatDays(pr.sentence) + "): "
                + GameCalendar.FormatDays(pr.reduced) + " a menos, " + GameCalendar.FormatDays(pr.added) + " a mais. Comportamento " + Math.Round(pr.behavior) + ", respeito " + Math.Round(pr.respect) + ".";
            sim.travel.Relocate(Cfg.prison);
            sim.Log(LogKind.Life, "Você está em liberdade. " + pr.summary + debt + " A ficha fica.", true);
            pr.favorsOwed = 0; pr.protection = false; pr.contraband = false;
        }

        // ------------------------------------------------------------------------------------------ the week

        void Reduce(int days)
        {
            var pr = S.prison;
            pr.releaseDay -= days; pr.reduced += days;
            S.jailDays = (int)(pr.releaseDay - pr.startDay);
        }

        void AddDays(int days, string why = "")
        {
            var pr = S.prison;
            if (pr == null || days <= 0) return;
            pr.releaseDay += days; pr.added += days; pr.badWeek = true;
            S.jailDays = (int)(pr.releaseDay - pr.startDay);
            if (why != "") sim.Log(LogKind.Life, why + " Mais " + GameCalendar.FormatDays(days) + " de pena.", true);
        }

        void AddBehavior(float v) { var pr = S.prison; if (pr != null) pr.behavior = MathUtil.Clamp100(pr.behavior + v); }
        void AddRespect(float v) { var pr = S.prison; if (pr != null) pr.respect = MathUtil.Clamp100(pr.respect + v); }
        void AddTension(float v) { var pr = S.prison; if (pr != null) pr.tension = MathUtil.Clamp100(pr.tension + v); }

        void WorkDays(int days)
        {
            var pr = S.prison;
            pr.workedDays += days;
            int cap = (int)Math.Floor(pr.sentence * Pc.cutCap);
            while (pr.workedDays >= Pc.workDaysPerCut && pr.cutWork < cap)
            {
                pr.workedDays -= Pc.workDaysPerCut; pr.cutWork++;
                Reduce(1);
            }
            if (pr.cutWork >= cap) pr.workedDays = Math.Min(pr.workedDays, Pc.workDaysPerCut - 1);
        }

        void WeekEnd(long day)
        {
            var pr = S.prison;
            pr.weeks++;
            var r = Routine(pr.routine) ?? Routine("ficar") ?? new PrisonRoutineDef { id = "ficar", name = "Ficar na sua" };
            if (r.gangOnly && !pr.inGang) r = Routine("ficar") ?? r;

            if (pr.solitaryNext)
            {
                pr.solitaryNext = false;
                Solitary("Uma semana na solitária: a rotina ficou para trás.");
            }
            else ApplyRoutine(r, day);

            if (pr.protection) { AddBehavior(-Pc.protectionBehavior); if (!S.member) pr.favorsOwed++; }   // the gang does not charge its own
            if (pr.betterCell) { P.needs.Add("health", Pc.cellHealth); P.needs.Add("happiness", Pc.cellMood); }
            if (pr.contraband && Rng.Hash01(day, 8102) < Pc.contrabandFind)
            {
                pr.contraband = false; pr.badWeek = true;
                AddBehavior(-Pc.contrabandBehavior);
                AddDays(Pc.contrabandDays, "Os guardas acharam o que você escondia na cela.");
            }
            else if (pr.contraband) { AddBehavior(-2); AddTension(2); }
            if (!pr.badWeek) AddBehavior(Pc.behaviorQuiet);

            // The ward: tension builds with the gangs and the stash, and eases with work and time.
            AddTension(1f + (pr.inGang ? 2f : 0f) + (pr.contraband ? 2f : 0f) + (pr.badWeek ? 3f : 0f) - 3f);
            if (pr.lookAway > 0) pr.lookAway--;
            if (pr.routine != "fuga") pr.plan = Math.Max(0, pr.plan - Pc.planDecay);
            if (pr.fights > 0 && pr.badWeek) AddRespect(-0.5f);

            // Good conduct is rewarded once; bad conduct costs a week in solitary.
            if (!pr.paroleDone && pr.behavior >= Pc.behaviorGood && pr.weeks >= Pc.paroleMinWeeks)
            {
                int left = (int)(pr.releaseDay - day);
                int cut = (int)Math.Floor(left * Pc.paroleShare);
                if (cut >= 1)
                {
                    pr.paroleDone = true;
                    Reduce(cut);
                    sim.Log(LogKind.Life, "Pelo bom comportamento, a pena foi reduzida em " + GameCalendar.FormatDays(cut) + ": liberdade antecipada.", true);
                }
            }
            if (pr.behavior < Pc.behaviorBad)
            {
                pr.behavior = 30;
                Solitary("Mau comportamento: uma semana na solitária.");
                AddDays(Pc.solitaryAdd);
            }

            Visits(day);
            pr.routine = "ficar";
            pr.badWeek = false;
            if (!S.serving || sim.state.meta.gameOver) return;
            if (pr.releaseDay <= day) return;

            if (pr.riotStage == 0 && pr.tension >= Pc.riotTension && Rng.Hash01(day, 8111) < Pc.riotChance)
            {
                pr.riotStage = 1; pr.riotSide = 0; pr.points = 0;
                sim.Log(LogKind.Life, "A ala está em ebulição: a rebelião começou.", true);
                if (!AskPrison("pt_1", null)) pr.riotStage = 0;
                return;
            }
            Incident(day);
        }

        void Solitary(string text)
        {
            var pr = S.prison;
            pr.solitaryWeeks++; pr.badWeek = true;
            P.needs.Add("health", -Pc.solitaryHealth);
            P.needs.Add("happiness", -Pc.solitaryMood);
            P.needs.Add("stress", Pc.solitaryStress);
            sim.Log(LogKind.Life, text, true);
        }

        void ApplyRoutine(PrisonRoutineDef r, long day)
        {
            var pr = S.prison;
            if (r.work)
            {
                WorkDays(Pc.weekDays);
                if (r.pay > 0) sim.economy.TransferUpTo(Treasury, P.accountId, sim.economy.Price(r.pay), "Remuneração do trabalho na prisão");
            }
            if (r.skill != "") P.AddSkill(r.skill, r.skillGain);
            if (r.attr != "") P.attr.Add(r.attr, r.attrGain);
            P.needs.Add("health", r.health); P.needs.Add("happiness", r.happiness); P.needs.Add("stress", r.stress); P.needs.Add("energy", r.energy);
            AddBehavior(r.behavior); AddRespect(r.respect); AddTension(r.tension);
            if (r.rep != 0) AddRep(r.rep);
            if (r.gangOnly && pr.favorsOwed > 0) pr.favorsOwed--;
            if (r.plan)
            {
                float stealth = P.Skill("furtividade");
                if (Rng.Hash01(day, 8106) < Pc.escapeRoutineRisk * (1f - stealth / 150f))
                {
                    pr.plan = (float)Math.Floor(pr.plan * 0.5f);
                    AddBehavior(-15);
                    pr.badWeek = true;
                    AddDays(3, "Um guarda desconfiou do que você andava fazendo, e parte do plano foi por água abaixo.");
                }
                else pr.plan = MathUtil.Clamp100(pr.plan + Pc.planPerWeek + stealth / 10f + pr.tools * 2f + (pr.accomplice ? 3f : 0f));
            }
        }

        // ------------------------------------------------------------------------------------------ incidents and visits

        void Visits(long day)
        {
            var pr = S.prison;
            string who = null;
            foreach (var rel in P.relationships)
            {
                bool partner = rel.kind == RelationKind.Partner || rel.kind == RelationKind.Spouse;
                if (!partner && rel.kind != RelationKind.Mother && rel.kind != RelationKind.Father && rel.kind != RelationKind.Child && rel.kind != RelationKind.Sibling) continue;
                var npc = sim.GetCharacter(rel.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(sim.Today) < 12) continue;
                float chance = MathUtil.Clamp(rel.affinity / 100f * Pc.visitBase, 0f, 0.9f) * (partner ? 1f : 0.85f);
                if (Rng.Hash01(day, Rng.StableHash(rel.otherId)) < chance) { who = rel.otherId; break; }
            }
            if (who != null)
            {
                pr.visits++; pr.noVisit = 0;
                var rel = P.GetRelationship(who);
                if (rel != null) rel.lastDay = sim.Today;
                var back = sim.GetCharacter(who)?.GetRelationship(P.id);
                if (back != null) back.lastDay = sim.Today;
                AskPrison("pv_visita", who);
                return;
            }
            pr.noVisit++;
            // Without a visit the bond cools: a partner faster than the family (the weekly settlement of the relationships does the rest).
            foreach (var rel in P.relationships)
            {
                bool partner = rel.kind == RelationKind.Partner || rel.kind == RelationKind.Spouse;
                if (!partner && !RelationshipSystem.IsFamily(rel.kind)) continue;
                var npc = sim.GetCharacter(rel.otherId);
                if (npc == null || !npc.alive) continue;
                if (partner && pr.noVisit >= 2) sim.relationships.Nudge(npc, -(1.5f + pr.noVisit * 0.25f));
                else if (!partner && pr.noVisit >= 3 && rel.affinity > 25) sim.relationships.Nudge(npc, -1f);
            }
        }

        void Incident(long day)
        {
            var pr = S.prison;
            if (sim.events.HasPending) return;
            if (Rng.Hash01(day, 8103) >= Pc.incidentChance) return;
            var pool = new List<EventDef>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != "prison" || !ev.id.StartsWith("pr_") || ev.choices.Count == 0) continue;
                if (sim.state.events.lastFired.TryGetValue(ev.id, out long last) && (ev.once || day - last < ev.cooldownDays)) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                pool.Add(ev); total += Math.Max(0.01f, ev.weight);
            }
            if (pool.Count == 0) return;
            float roll = Rng.Hash01(day, 8104) * total;
            EventDef pick = pool[pool.Count - 1];
            foreach (var ev in pool) { roll -= Math.Max(0.01f, ev.weight); if (roll <= 0) { pick = ev; break; } }
            string npcId = null;
            if (pick.npcRole == "guard") npcId = GuardId();
            AskPrison(pick.id, npcId);
        }

        /// <summary>Puts a decision of the prison in front of the player; on an automatic week the first option available answers it.</summary>
        bool AskPrison(string eventId, string npcId)
        {
            if (sim.events.HasPending || sim.state.meta.gameOver) return false;
            if (!sim.content.events.TryGetValue(eventId, out var ev)) return false;
            sim.events.Ask(ev, npcId);
            if (sim.events.HasPending && Auto) ResolveFirst();
            return true;
        }

        void ResolveFirst()
        {
            var view = sim.events.GetPending();
            if (view == null) return;
            int pick = 0;
            for (int i = 0; i < view.choices.Count; i++) if (view.choices[i].enabled) { pick = i; break; }
            autoDepth++;
            try { sim.events.Resolve(pick); }
            finally { autoDepth--; }
        }

        string GuardId()
        {
            foreach (var c in sim.state.characters)
                if (c.alive && c != P && c.job != null && c.job.professionId == "agente_penitenciario") return c.id;
            return null;
        }

        /// <summary>Where the money for a guard goes: a resident who works in the prison, or else the world.</summary>
        string GuardAccount()
        {
            string id = GuardId();
            var guard = id != null ? sim.GetCharacter(id) : null;
            return guard != null && sim.GetAccount(guard.accountId) != null ? guard.accountId : World;
        }

        // ------------------------------------------------------------------------------------------ after a decision

        /// <summary>A decision of the prison was answered: the next move of an escape or a riot comes, or it ends. Returns what to tell the player.</summary>
        public string AfterPrisonMoment()
        {
            var pr = S.prison;
            if (pr == null || !pr.inside || sim.state.meta.gameOver) return "";
            if (pr.escapeStage > 0)
            {
                if (pr.points <= -50f)
                {
                    pr.escapeStage = 0; pr.points = 0;
                    return "Você recuou a tempo: ninguém viu. O plano perdeu força.";
                }
                pr.escapeStage++;
                bool caught = pr.escapeStage == 3 && pr.points <= -3f;
                if (!caught && pr.escapeStage <= 3 && AskPrison("pe_" + pr.escapeStage, null)) return "";
                return ConcludeEscape(caught);
            }
            if (pr.riotStage > 0)
            {
                pr.riotStage++;
                if (pr.riotStage <= 2 && AskPrison("pt_" + pr.riotStage, null)) return "";
                return ConcludeRiot();
            }
            return "";
        }

        // ------------------------------------------------------------------------------------------ the player's moves

        public ActionResult SetRoutine(string id)
        {
            var pr = Live;
            if (pr == null) return ActionResult.Fail("Você não está preso.");
            var r = Routine(id);
            if (r == null) return ActionResult.Fail("Essa rotina não existe.");
            if (r.gangOnly && !pr.inGang) return ActionResult.Fail("Só para quem anda com a gangue.");
            pr.routine = id;
            return ActionResult.Ok("Rotina da semana: " + r.name.ToLowerInvariant() + ".");
        }

        /// <summary>Lives the week by hand: what comes up waits for an answer.</summary>
        public ActionResult RunWeek()
        {
            var pr = Live;
            if (pr == null) return ActionResult.Fail("Você não está preso.");
            if (sim.events.HasPending) return ActionResult.Fail("Há uma decisão esperando por você.");
            long weekIndex = (sim.Today - pr.startDay) / Pc.weekDays + 1;
            long boundary = Math.Min(pr.startDay + weekIndex * Pc.weekDays, pr.releaseDay) * GameCalendar.MinutesPerDay;
            manual = true;
            try { PrisonAdvance(boundary); }
            finally { manual = false; }
            if (!S.serving) return ActionResult.Ok(pr.summary);
            if (sim.events.HasPending) return ActionResult.Ok("A semana parou: há uma decisão esperando por você.");
            return ActionResult.Ok("Mais uma semana. Faltam " + GameCalendar.FormatDays(DaysLeft) + ".");
        }

        public ActionResult AskProtection()
        {
            var pr = Live;
            if (pr == null) return ActionResult.Fail("Você não está preso.");
            if (pr.protection) return ActionResult.Fail("Você já tem proteção.");
            pr.protection = true; pr.favorsOwed++;
            AddBehavior(-3);
            return ActionResult.Ok("Um homem da gangue passou a vigiar a sua cela. Em troca, você deve favores.");
        }

        public ActionResult JoinInmateGang()
        {
            var pr = Live;
            if (pr == null) return ActionResult.Fail("Você não está preso.");
            if (pr.inGang) return ActionResult.Fail("Você já anda com a gangue.");
            if (pr.respect < Pc.joinRespect) return ActionResult.Fail("Ninguém na ala dá atenção a quem não tem respeito.");
            pr.inGang = true; pr.protection = true; pr.post = 0; pr.favorsOwed++;
            AddBehavior(-8); AddTension(4);
            return ActionResult.Ok("Você agora anda com a gangue da ala.");
        }

        public double FavorDebt => Live == null ? 0 : sim.economy.Price(Pc.favorCost) * Live.favorsOwed;

        public ActionResult PayFavors()
        {
            var pr = Live;
            if (pr == null || pr.favorsOwed <= 0) return ActionResult.Fail("Você não deve nada.");
            double due = FavorDebt;
            if (!Pay(due, Gang.id, "Favores da cadeia")) return ActionResult.Fail("Custa " + GameCalendar.Money(due) + ".");
            pr.favorsOwed = 0;
            return ActionResult.Ok("Dívida paga: " + GameCalendar.Money(due) + ".");
        }

        public ActionResult ProvokeFight()
        {
            var pr = Live;
            if (pr == null) return ActionResult.Fail("Você não está preso.");
            if (sim.events.HasPending) return ActionResult.Fail("Há uma decisão esperando por você.");
            float enemy = 45f + pr.weeks * 1.5f + Rng.Hash01(sim.Today, 8130) * 15f;
            return ActionResult.Ok(ResolveFight((int)enemy, true));
        }

        float FightPower() => P.attr.fitness * 0.55f + P.Skill("esporte") * 0.2f + Live.respect * 0.2f + (Live.protection ? 4f : 0f);

        string ResolveFight(int enemy, bool provoked)
        {
            float odds = MathUtil.Clamp(0.5f + (FightPower() - enemy) / 120f, 0.1f, 0.9f);
            return SettleFight(sim.Rng.Chance(odds), enemy, provoked);
        }

        /// <summary>The outcome of a fight, once it is known: body, respect, solitary, days, and maybe the end of the game.</summary>
        public string SettleFight(bool won, int enemy, bool provoked = false)
        {
            var pr = Live;
            if (pr == null) return "";
            pr.fights++; pr.badWeek = true;
            AddBehavior(provoked ? -12 : -8);
            AddTension(6);
            string text;
            if (won)
            {
                AddRespect(8);
                text = "Você levou a melhor na briga.";
                Hurt(3f + enemy * 0.05f, "Morreu depois de uma briga na prisão.");
            }
            else
            {
                AddRespect(-6);
                text = "Você apanhou feio.";
                Hurt(10f + enemy * 0.25f, "Morreu depois de uma briga na prisão.");
            }
            if (sim.state.meta.gameOver) return text;
            if (sim.Rng.Chance(0.4f)) { pr.solitaryNext = true; AddDays(Pc.solitaryAdd); text += " Os guardas separaram a briga: solitária e dias a mais."; }
            P.needs.Add("stress", 6);
            sim.Log(LogKind.Health, text, true);
            return text;
        }

        void Hurt(float amount, string cause)
        {
            P.needs.Add("health", -amount);
            if (P.needs.health <= 0.01f) sim.EndGame(cause);
        }

        public double BribeCostOf(string kind)
        {
            float c = kind == "visita" ? Pc.bribeVisit : kind == "cela" ? Pc.bribeCell : kind == "contrabando" ? Pc.bribeContraband : kind == "info" ? Pc.bribeInfo : Pc.bribeLookAway;
            return sim.economy.Price(c);
        }

        public static readonly string[] BribeKinds = { "visita", "cela", "contrabando", "info", "vista" };

        public bool CanBribe(string kind, out string reason)
        {
            reason = "";
            var pr = Live;
            if (pr == null) { reason = "Você não está preso"; return false; }
            if (Array.IndexOf(BribeKinds, kind) < 0) { reason = "Isso não se compra"; return false; }
            if (Dirty + sim.PlayerMoney + 1e-6 < BribeCostOf(kind)) { reason = "Custa " + GameCalendar.Money(BribeCostOf(kind)); return false; }
            if (kind == "vista" && pr.plan <= 0) { reason = "Sem um plano, ninguém olha para o lado"; return false; }
            if (kind == "cela" && pr.betterCell) { reason = "Você já tem uma cela melhor"; return false; }
            return true;
        }

        /// <summary>Money for a guard, from the hidden money first. It can buy a favour, or the guard can turn the player in.</summary>
        public ActionResult Bribe(string kind)
        {
            if (!CanBribe(kind, out string why)) return ActionResult.Fail(why);
            var pr = Live;
            double cost = BribeCostOf(kind);
            if (!Pay(cost, GuardAccount(), "Por fora")) return ActionResult.Fail("Custa " + GameCalendar.Money(cost) + ".");
            float risk = MathUtil.Clamp(Pc.bribeRisk + pr.bribes * 0.04f - P.attr.charisma / 500f - P.Skill("negociacao") / 600f, 0.05f, 0.6f);
            pr.bribes++;
            if (sim.Rng.Chance(risk))
            {
                AddBehavior(-Pc.bribeBehavior);
                AddDays(Pc.bribeDays, "O guarda ficou com o dinheiro e ainda denunciou você.");
                return ActionResult.Ok("Deu errado: o guarda denunciou a tentativa. Mais " + GameCalendar.FormatDays(Pc.bribeDays) + " de pena.");
            }
            switch (kind)
            {
                case "visita":
                {
                    string who = null; float best = 0;
                    foreach (var rel in P.relationships)
                        if ((RelationshipSystem.IsFamily(rel.kind) || rel.kind == RelationKind.Partner || rel.kind == RelationKind.Spouse) && rel.affinity > best && (sim.GetCharacter(rel.otherId)?.alive ?? false)) { best = rel.affinity; who = rel.otherId; }
                    P.needs.Add("happiness", 8);
                    var npc = who != null ? sim.GetCharacter(who) : null;
                    if (npc != null) { sim.relationships.Nudge(npc, 3f); var rel = P.GetRelationship(who); if (rel != null) rel.lastDay = sim.Today; pr.noVisit = 0; pr.visits++; }
                    return ActionResult.Ok(npc != null ? "O guarda deixou " + npc.firstName + " entrar fora do horário." : "O guarda arranjou uma conversa com um advogado.");
                }
                case "cela": pr.betterCell = true; AddTension(-5); return ActionResult.Ok("Você foi para uma cela melhor.");
                case "contrabando": pr.contraband = true; return ActionResult.Ok("O guarda deixou uma encomenda na sua cela.");
                case "info": pr.plan = MathUtil.Clamp100(pr.plan + 8f); AddTension(-3); return ActionResult.Ok("O guarda contou como é a troca de plantão e o que anda no ar na ala (tensão " + Math.Round(pr.tension) + ").");
                default: pr.lookAway = Pc.lookAwayWeeks; return ActionResult.Ok("O guarda vai olhar para o outro lado na hora certa, por " + Pc.lookAwayWeeks + " semanas.");
            }
        }

        // ------------------------------------------------------------------------------------------ escape

        public bool CanTools(out string reason)
        {
            reason = "";
            var pr = Live;
            if (pr == null) { reason = "Você não está preso"; return false; }
            if (!pr.contraband && !pr.inGang && Dirty + sim.PlayerMoney < sim.economy.Price(Pc.toolCost)) { reason = "Precisa de contrabando, da gangue ou de " + GameCalendar.Money(sim.economy.Price(Pc.toolCost)); return false; }
            if (pr.tools >= 3) { reason = "Já tem o bastante"; return false; }
            return true;
        }

        /// <summary>Tools for the escape come from the stash, the gang or the guards.</summary>
        public ActionResult GetTools()
        {
            if (!CanTools(out string why)) return ActionResult.Fail(why);
            var pr = Live;
            if (pr.contraband) pr.contraband = false;
            else if (!pr.inGang) { if (!Pay(sim.economy.Price(Pc.toolCost), GuardAccount(), "Por fora")) return ActionResult.Fail("Falta dinheiro."); }
            else { pr.favorsOwed++; }
            pr.tools++; pr.plan = MathUtil.Clamp100(pr.plan + Pc.toolPlan);
            if (sim.Rng.Chance(Pc.toolRisk * (1f - P.Skill("furtividade") / 150f)))
            {
                AddBehavior(-12);
                AddDays(Pc.bribeDays, "Acharam o que você escondia.");
                pr.tools--; pr.plan = Math.Max(0, pr.plan - Pc.toolPlan);
                return ActionResult.Ok("Deu errado: acharam o material.");
            }
            return ActionResult.Ok("Você escondeu o material na cela. Plano: " + Math.Round(pr.plan) + ".");
        }

        public ActionResult RecruitAccomplice()
        {
            var pr = Live;
            if (pr == null) return ActionResult.Fail("Você não está preso.");
            if (pr.accomplice) return ActionResult.Fail("Você já tem um cúmplice.");
            if (pr.respect < Pc.accompRespect && !pr.inGang) return ActionResult.Fail("Ninguém confia em quem não tem respeito.");
            pr.accomplice = true; pr.plan = MathUtil.Clamp100(pr.plan + Pc.accompPlan);
            AddBehavior(-5);
            return ActionResult.Ok("Um detento topou ajudar na fuga. Plano: " + Math.Round(pr.plan) + ".");
        }

        public bool CanEscape(out string reason)
        {
            reason = "";
            var pr = Live;
            if (pr == null) { reason = "Você não está preso"; return false; }
            if (pr.plan < Pc.escapeMinPlan) { reason = "O plano precisa de " + Math.Round(Pc.escapeMinPlan) + " (hoje " + Math.Round(pr.plan) + ")"; return false; }
            if (pr.escapeStage > 0 || pr.riotStage > 0) { reason = "Já está acontecendo"; return false; }
            if (sim.events.HasPending) { reason = "Há uma decisão esperando por você"; return false; }
            return true;
        }

        /// <summary>The attempt: two or three moves, each one a decision.</summary>
        public ActionResult TryEscape()
        {
            if (!CanEscape(out string why)) return ActionResult.Fail(why);
            var pr = Live;
            pr.escapeStage = 1; pr.points = 0;
            if (!AskPrison("pe_1", null)) { pr.escapeStage = 0; return ActionResult.Fail("Não é a hora."); }
            return ActionResult.Ok("Na calada da noite, você começa a se mexer.");
        }

        public float EscapeChance()
        {
            var pr = S.prison;
            if (pr == null) return 0;
            float ch = 0.08f + pr.plan * 0.0035f + P.Skill("furtividade") * 0.003f + pr.tools * 0.04f + (pr.accomplice ? 0.08f : 0f) + (pr.lookAway > 0 ? 0.2f : 0f) + pr.points * 0.07f;
            return MathUtil.Clamp(ch, 0.03f, 0.9f);
        }

        string ConcludeEscape(bool caught)
        {
            var pr = S.prison;
            pr.escapeStage = 0;
            bool escaped = !caught && sim.Rng.Chance(EscapeChance());
            return escaped ? BecomeFugitive() : FailEscape();
        }

        /// <summary>The attempt failed: more days, solitary, and the good name gone.</summary>
        public string FailEscape()
        {
            var pr = S.prison;
            if (pr == null) return "";
            pr.escapeStage = 0;
            AddDays(Pc.escapeFailDays);
            pr.solitaryNext = true;
            pr.behavior = 0; pr.plan = 0; pr.tools = 0; pr.accomplice = false; pr.lookAway = 0;
            AddTension(5);
            string text = "A fuga falhou: os guardas pegaram você. Mais " + GameCalendar.FormatDays(Pc.escapeFailDays) + " de pena, solitária e o comportamento zerado.";
            sim.Log(LogKind.Life, text, true);
            return text;
        }

        /// <summary>The player is out: the sentence waits, the police is looking, and nobody gives a formal job to a fugitive.</summary>
        public string BecomeFugitive()
        {
            var s = S;
            var pr = s.prison;
            if (pr == null) return "";
            int served = (int)Math.Max(0, sim.Today - pr.startDay);
            pr.pendingDays = (int)Math.Max(1, pr.releaseDay - sim.Today);
            pr.fugitive = true; pr.fugitiveSince = sim.Today;
            pr.inside = false; pr.escapeStage = 0; pr.riotStage = 0;
            s.serving = false; s.jailDays = 0; s.daysServed += served;
            s.heat = 100f;
            s.warrant = true; s.surrendered = false;
            s.arrestText = "Você fugiu da prisão.";
            if (P.job != null) sim.career.Fire(P, "Foragido não tem emprego.");
            if (sim.politics.Mandate != null) sim.politics.Resign();
            sim.events.SetMark("pris_foragido");
            P.needs.Add("stress", 15);
            sim.travel.Relocate(sim.housing.PlayerHome != "" ? sim.housing.PlayerHome : Cfg.hideout);
            sim.phone.AddNews("Fuga de presídio", "Um detento fugiu de " + sim.content.PlaceName(Cfg.prison) + ". A polícia faz buscas na região.");
            string text = "Você conseguiu fugir. A pena fica pendente (" + GameCalendar.FormatDays(pr.pendingDays) + ") e a polícia procura você.";
            sim.Log(LogKind.Life, text, true);
            return text;
        }

        /// <summary>Daily, for whoever is on the run: sooner or later the police finds them.</summary>
        void FugitiveDay(long day)
        {
            var pr = S.prison;
            if (pr == null || !pr.fugitive || S.jailPending || S.serving) return;
            float odds = Pc.fugitiveBase + S.heat / 100f * 0.04f + Presence(sim.travel.Sector) * 0.03f + (day - pr.fugitiveSince) * 0.0005f - P.Skill("furtividade") / 6000f;
            if (Rng.Hash01(day, 8120) < odds) Recapture("A polícia encontrou você.");
        }

        public void Recapture(string how, int extra = -1)
        {
            var s = S;
            var pr = s.prison;
            if (pr == null || !pr.fugitive) return;
            if (extra < 0) extra = Pc.recaptureExtra;
            s.record.Add(new ConvictionState { day = sim.Today, days = extra, text = "fuga da prisão" });
            pr.fugitive = false;
            s.warrant = false; s.surrendered = false;
            s.heat = 0;
            s.jailDays = pr.pendingDays + extra;
            pr.pendingDays = 0;
            s.jailPending = true;
            sim.events.ClearMark("pris_foragido");
            AddRep(-2);
            sim.travel.Relocate(Cfg.station);
            sim.Log(LogKind.Life, how + " Você volta para a prisão: o que faltava da pena mais " + GameCalendar.FormatDays(extra) + " pela fuga.", true);
            sim.phone.AddNews("Foragido recapturado", "O fugitivo de " + sim.content.PlaceName(Cfg.prison) + " foi preso de novo.");
            if (!sim.time.Advancing) Serve();
        }

        /// <summary>Walking into the station: less than being caught.</summary>
        public ActionResult SurrenderFugitive()
        {
            if (!OnTheRun) return ActionResult.Fail("Não há nada a entregar.");
            Recapture("Você se entregou.", Math.Max(1, Pc.recaptureExtra / 2));
            return ActionResult.Ok("Você se entregou.");
        }

        bool FugitiveBars(ProfessionDef prof, out string reason)
        {
            reason = "";
            if (!OnTheRun || prof.selfEmployed) return false;
            reason = "Foragido: ninguém contrata quem a polícia procura";
            return true;
        }

        // ------------------------------------------------------------------------------------------ riot

        string ConcludeRiot()
        {
            var pr = S.prison;
            pr.riotStage = 0;
            string text;
            switch (pr.riotSide)
            {
                case 1:
                    AddDays(Pc.riotJoinDays); AddBehavior(-30); AddRespect(20); Hurt(12f, "Morreu na rebelião da prisão.");
                    if (sim.state.meta.gameOver) return "";
                    pr.plan = MathUtil.Clamp100(pr.plan + 25f); pr.lookAway = 2;
                    text = "Você esteve na rebelião: mais " + GameCalendar.FormatDays(Pc.riotJoinDays) + " de pena, respeito de sobra e uma brecha para fugir.";
                    break;
                case 3:
                    Reduce(Pc.riotHelpCut); AddBehavior(25); AddRespect(-25); pr.protection = false; pr.inGang = false;
                    Hurt(4f, "Morreu na rebelião da prisão.");
                    if (sim.state.meta.gameOver) return "";
                    text = "Você ajudou os guardas: " + GameCalendar.FormatDays(Pc.riotHelpCut) + " a menos de pena, e a ala não esquece.";
                    break;
                default:
                    Hurt(4f, "Morreu na rebelião da prisão.");
                    if (sim.state.meta.gameOver) return "";
                    AddBehavior(3);
                    text = "Você se escondeu até a rebelião passar.";
                    break;
            }
            pr.tension = 15; pr.riotSide = 0; pr.points = 0;
            sim.Log(LogKind.Life, text, true);
            return text;
        }

        // ------------------------------------------------------------------------------------------ events vocabulary

        /// <summary>Conditions "prison": the state of the term, as events and choices ask for it.</summary>
        public bool CheckPrison(string key, float value)
        {
            bool want = value != 0;
            var pr = Live;
            switch (key)
            {
                case "inside": return (pr != null) == want;
                case "fugitive": return OnTheRun == want;
                case "member": return S.member == want;
                case "canPay": return Dirty + sim.PlayerMoney + 1e-6 >= sim.economy.Price(value);
            }
            if (pr == null) return false;
            switch (key)
            {
                case "behaviorAbove": return pr.behavior > value;
                case "behaviorBelow": return pr.behavior < value;
                case "respectAbove": return pr.respect > value;
                case "respectBelow": return pr.respect < value;
                case "tensionAbove": return pr.tension > value;
                case "inGang": return pr.inGang == want;
                case "protected": return pr.protection == want;
                case "owes": return (pr.favorsOwed > 0) == want;
                case "planAbove": return pr.plan > value;
                case "tools": return pr.tools >= value;
                case "accomplice": return pr.accomplice == want;
                case "contraband": return pr.contraband == want;
                case "weeksAbove": return pr.weeks > value;
                case "bribed": return (pr.bribes > 0) == want;
                case "fought": return (pr.fights > 0) == want;
                case "lookAway": return (pr.lookAway > 0) == want;
                case "riot": return (pr.riotStage > 0) == want;
                case "side": return pr.riotSide == (int)value;
            }
            return false;
        }

        /// <summary>Effect "prison": what a decision does to the term.</summary>
        public void ApplyPrison(EffectDef e, float v)
        {
            var pr = Live;
            if (pr == null) return;
            switch (e.key)
            {
                case "behavior": AddBehavior(v); break;
                case "respect": AddRespect(v); break;
                case "tension": AddTension(v); break;
                case "days": if (v > 0) AddDays((int)Math.Round(v)); else if (v < 0) Reduce((int)Math.Round(-v)); break;
                case "solitary": if (v > 0) { pr.solitaryNext = true; pr.badWeek = true; } break;
                case "hurt": Hurt(v, "Morreu na prisão."); break;
                case "plan": pr.plan = MathUtil.Clamp100(pr.plan + v); break;
                case "tools": pr.tools = Math.Max(0, pr.tools + (int)Math.Round(v)); break;
                case "accomplice": pr.accomplice = v > 0; break;
                case "lookaway": pr.lookAway = v > 0 ? (int)Math.Round(v) : 0; break;
                case "contraband": pr.contraband = v > 0; break;
                case "protect": pr.protection = v > 0; if (v <= 0) pr.inGang = false; break;
                case "gang": pr.inGang = v > 0; if (v > 0) pr.protection = true; break;
                case "favor": pr.favorsOwed = Math.Max(0, pr.favorsOwed + (int)Math.Round(v)); break;
                case "fight": ResolveFight((int)Math.Round(v), false); break;
                case "bribe": Pay(sim.economy.Price(Math.Abs(v)), GuardAccount(), "Por fora"); pr.bribes++; break;
                case "work": WorkDays((int)Math.Round(v)); break;
                case "lance": pr.points += v; break;
                case "retreat": pr.points = -99f; break;
                case "side": pr.riotSide = (int)Math.Round(v); break;
                case "rep": AddRep(v); break;
            }
        }

        /// <summary>Placeholders of the prison events.</summary>
        string FillPrison(string text)
        {
            var pr = S.prison;
            if (pr == null) return text;
            return text.Replace("{left}", DaysLeft.ToString()).Replace("{behavior}", Math.Round(pr.behavior).ToString());
        }

        // ------------------------------------------------------------------------------------------ the page

        UiPage PrisonPage()
        {
            var pr = S.prison;
            var page = new UiPage { title = "Prisão", subtitle = sim.content.PlaceName(Cfg.prison) };
            if (pr == null || !pr.inside) { page.Text("Você está cumprindo uma pena curta."); return page; }
            page.Header("Pena");
            page.Row("Pena restante", GameCalendar.FormatDays(DaysLeft), "Semana " + (pr.weeks + 1) + " · pena de " + GameCalendar.FormatDays(pr.sentence) + " · " + GameCalendar.FormatDays(pr.reduced) + " a menos, " + GameCalendar.FormatDays(pr.added) + " a mais");
            page.Stat("Comportamento", pr.behavior / 100f, Math.Round(pr.behavior) + (pr.behavior >= Pc.behaviorGood ? " · bom o bastante para a liberdade antecipada" : pr.behavior < Pc.behaviorBad + 10 ? " · perto da solitária" : ""));
            page.Stat("Respeito na ala", pr.respect / 100f, Math.Round(pr.respect).ToString());
            page.Stat("Tensão na ala", pr.tension / 100f, Math.Round(pr.tension).ToString());

            page.Header("Rotina da semana");
            foreach (var r in Pc.routines)
            {
                var routine = r;
                bool ok = !r.gangOnly || pr.inGang;
                page.Button((pr.routine == r.id ? "● " : "") + r.name, ok ? r.desc : "Só para quem anda com a gangue", () => { sim.Notify(SetRoutine(routine.id).message); return null; }, ok);
            }
            page.Button("Passar a semana", "Vive a semana com a rotina escolhida; o que acontecer espera por você", () => { sim.Notify(RunWeek().message); return null; }, !sim.events.HasPending);

            page.Header("Gangue da ala");
            if (pr.inGang) page.Row("Você anda com a gangue", pr.protection ? "Protegido" : "Sem proteção", pr.favorsOwed > 0 ? "Favores devidos: " + pr.favorsOwed : "Sem dívidas");
            else if (pr.protection) page.Row("Proteção", "Sim", pr.favorsOwed > 0 ? "Favores devidos: " + pr.favorsOwed : "");
            else page.Text("Sem proteção, a ala não perdoa. A gangue protege, mas cobra.");
            page.Button("Pedir proteção", "Menos agressões; cobra favores e derruba o comportamento", () => { sim.Notify(AskProtection().message); return null; }, !pr.protection);
            page.Button("Entrar para a gangue da ala", "Exige respeito (" + Math.Round(Pc.joinRespect) + ")", () => { sim.Notify(JoinInmateGang().message); return null; }, !pr.inGang && pr.respect >= Pc.joinRespect);
            if (pr.favorsOwed > 0) page.Button("Pagar o que deve", GameCalendar.Money(FavorDebt), () => { sim.Notify(PayFavors().message); return null; }, Dirty + sim.PlayerMoney >= FavorDebt);
            page.Button("Provocar uma briga", "Depende do seu corpo e do respeito; arrisca solitária e a saúde", () => { sim.Notify(ProvokeFight().message); return null; });

            page.Header("Guarda");
            page.Text("O dinheiro vai para um agente da prisão (limpo ou guardado). Pode dar errado: " + Math.Round(MathUtil.Clamp(Pc.bribeRisk + pr.bribes * 0.04f, 0.05f, 0.6f) * 100) + "% de ser denunciado.");
            string[] names = { "Uma visita fora do horário", "Uma cela melhor", "Contrabando", "Informação do plantão", "Vista grossa na fuga" };
            for (int i = 0; i < BribeKinds.Length; i++)
            {
                string kind = BribeKinds[i];
                bool ok = CanBribe(kind, out string why);
                page.Button(names[i], ok ? GameCalendar.Money(BribeCostOf(kind)) : why, () => { sim.Notify(Bribe(kind).message); return null; }, ok);
            }

            page.Header("Fuga");
            page.Stat("Plano", pr.plan / 100f, Math.Round(pr.plan) + " de " + Math.Round(Pc.escapeMinPlan) + " para tentar");
            page.Row("Ferramentas", pr.tools.ToString(), pr.accomplice ? "Com cúmplice" : "Sem cúmplice");
            bool tools = CanTools(out string whyTools);
            page.Button("Conseguir ferramentas", tools ? "Contrabando, a gangue ou " + GameCalendar.Money(sim.economy.Price(Pc.toolCost)) : whyTools, () => { sim.Notify(GetTools().message); return null; }, tools);
            page.Button("Recrutar um cúmplice", "Exige respeito (" + Math.Round(Pc.accompRespect) + ") ou a gangue", () => { sim.Notify(RecruitAccomplice().message); return null; }, !pr.accomplice);
            bool can = CanEscape(out string whyEscape);
            page.Button("Tentar a fuga", can ? "Chance de sair: cerca de " + Math.Round(EscapeChance() * 100) + "%. Dá errado: dias a mais e solitária" : whyEscape, () => { sim.Notify(TryEscape().message); return null; }, can);
            page.Text("Planejar a fuga é uma rotina da semana. Ferramentas e cúmplices ajudam; furtividade também.");

            page.Header("Visitas");
            page.Row("Visitas recebidas", pr.visits.ToString(), pr.noVisit > 0 ? pr.noVisit + (pr.noVisit == 1 ? " semana sem visita" : " semanas sem visita") + ": quem não é visto esfria" : "Quem vem vê você");
            return page;
        }

        void PrisonFugitive(UiPage page)
        {
            var pr = S.prison;
            if (pr == null || !pr.fugitive) return;
            page.Header("Foragido");
            page.Row("Pena pendente", GameCalendar.FormatDays(pr.pendingDays), "Mais " + GameCalendar.FormatDays(Pc.recaptureExtra) + " se for pego");
            page.Text("Nenhum emprego formal aceita quem a polícia procura, e todo dia pode ser o último.");
            page.Button("Entregar-se", "Mais " + GameCalendar.FormatDays(Math.Max(1, Pc.recaptureExtra / 2)) + " em vez de " + GameCalendar.FormatDays(Pc.recaptureExtra), () => { sim.Notify(SurrenderFugitive().message); return null; });
        }
    }
}
