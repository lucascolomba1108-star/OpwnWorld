using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Childhood and adolescence: the allowance and the negotiation with the parents, grounding and family conflict,
    /// popularity and the crowd, the school clubs with their finales and the way the upbringing bends the personality.
    /// Everything applies while the player is under 18 and lives with the family, except popularity and the clubs, which
    /// belong to school (ages 6 to 17). All state is in <see cref="YouthState"/>; nothing derived is cached.
    /// </summary>
    public class YouthSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public YouthSystem(Simulation sim) { this.sim = sim; }

        public const int RaiseCooldownDays = GameCalendar.DaysPerSeason;   // one season between two requests
        public const int MaxGroundDays = 21;
        public const int ChoresPromised = 5;       // chores in a season that keep a "do more at home" promise
        public const int MaxClubs = 2;
        public const float MinFinaleWeeks = 2f;    // weeks of the school year the player must have been in the club
        public const float MinAllowanceFactor = 0.5f, MaxAllowanceFactor = 2f;

        public const string EventSneakInvite = "youth_convite_castigo", EventFinale = "youth_final_decisao";

        public static readonly string[] Crowds = { "atletas", "estudiosos", "artistas", "populares", "rebeldes" };

        public static string CrowdName(string id)
        {
            switch (id)
            {
                case "atletas": return "Os atletas";
                case "estudiosos": return "Os estudiosos";
                case "artistas": return "Os artistas";
                case "populares": return "Os populares";
                case "rebeldes": return "Os rebeldes";
            }
            return "";
        }

        YouthState S => sim.state.youth;
        CharacterState P => sim.Player;

        /// <summary>The rules of family life: a child or teenager who lives with the family.</summary>
        public bool Active => P != null && P.alive && sim.PlayerAge < 18 && sim.PlayerIsDependent;
        /// <summary>School life: popularity and the crowd run from 6 to 17.</summary>
        public bool AtSchoolAge => P != null && P.alive && sim.PlayerAge >= 6 && sim.PlayerAge < 18;

        // ------------------------------------------------------------------ the parents

        List<KeyValuePair<CharacterState, Relationship>> Parents()
        {
            var list = new List<KeyValuePair<CharacterState, Relationship>>();
            foreach (var r in P.relationships)
            {
                if (r.kind != RelationKind.Mother && r.kind != RelationKind.Father) continue;
                var npc = sim.GetCharacter(r.otherId);
                if (npc != null && npc.alive) list.Add(new KeyValuePair<CharacterState, Relationship>(npc, r));
            }
            return list;
        }

        float ParentsDiligence(bool max)
        {
            var parents = Parents();
            if (parents.Count == 0) return 0.5f;
            float sum = 0, top = 0;
            foreach (var kv in parents) { sum += kv.Key.personality.diligence; top = Math.Max(top, kv.Key.personality.diligence); }
            return max ? top : sum / parents.Count;
        }

        CharacterState Strictest()
        {
            CharacterState best = null;
            foreach (var kv in Parents()) if (best == null || kv.Key.personality.diligence > best.personality.diligence) best = kv.Key;
            return best;
        }

        // ------------------------------------------------------------------ allowance

        public float AllowanceFactor => MathUtil.Clamp(S.allowanceFactor, MinAllowanceFactor, MaxAllowanceFactor);

        /// <summary>Base weekly allowance for an age, from economy.json (0 when the age gets none).</summary>
        public double BaseAllowance(int age)
        {
            var list = sim.content.economy.allowanceByAge;
            return age >= 0 && age < list.Count ? sim.economy.Price(list[age]) : 0;
        }

        /// <summary>What the family pays this week: the base value for the age, times the factor the player negotiated.</summary>
        public double AllowanceNow(int age) => BaseAllowance(age) * AllowanceFactor;

        /// <summary>True (and told to the player) when the allowance is not paid because of the grounding.</summary>
        public bool AllowanceSuspended()
        {
            if (!Grounded) return false;
            sim.Log(LogKind.Money, "Sem mesada esta semana: você está de castigo.");
            return true;
        }

        // ------------------------------------------------------------------ asking for a raise

        public bool InRaiseCooldown => sim.Today - S.raiseAskedDay < RaiseCooldownDays;

        /// <summary>Average of the marks of the year (or of the last report card).</summary>
        public float GradeAverage()
        {
            var e = P.education;
            if (e.exams.Count > 0) { float sum = 0; foreach (var g in e.exams) sum += g; return sum / e.exams.Count; }
            return e.lastFinalGrade >= 0 ? e.lastFinalGrade : 6.5f;
        }

        /// <summary>Why a family cannot give more right now ("" when it can): arrears, no reserve, or the ceiling already reached.</summary>
        public string FamilyCannotGive()
        {
            var h = sim.HouseholdOf(P);
            var acc = h != null ? sim.GetAccount(h.accountId) : null;
            if (h == null || acc == null) return "Sua família não está em condições de dar mais";
            if (h.weeksInArrears > 0 || h.debt > 0) return "As contas de casa estão atrasadas";
            if (acc.balance < sim.economy.Price(EconomySystem.HouseholdReserve)) return "O dinheiro da casa está curto";
            if (AllowanceFactor >= MaxAllowanceFactor - 0.001f) return "Sua mesada já é a maior que a família pode pagar";
            return "";
        }

        /// <summary>Chance (0..1) that this parent says yes to this way of asking: "ask", "grades" or "chores".</summary>
        public float RaiseOdds(CharacterState parent, string method)
        {
            var r = parent != null ? P.GetRelationship(parent.id) : null;
            float affinity = r != null ? r.affinity : 40f;
            float kind = parent != null ? parent.personality.kindness : 0.5f;
            float strict = parent != null ? parent.personality.diligence : 0.5f;
            float odds = 0.30f + (affinity - 50f) / 200f + (kind - 0.5f) * 0.30f + P.attr.communication / 400f
                       + MathUtil.Clamp((GradeAverage() - 6f) * 0.05f, -0.15f, 0.15f) + S.trust * 0.01f
                       - (strict - 0.5f) * 0.20f - S.askPenalty - Math.Max(0f, AllowanceFactor - 1f) * 0.2f;
            if (method == "grades") odds += 0.18f + (strict - 0.5f) * 0.2f;      // demanding parents like to bet on grades
            else if (method == "chores") odds += 0.12f + (0.5f - strict) * 0.1f;
            return MathUtil.Clamp(odds, 0.05f, 0.92f);
        }

        string RaiseBlock()
        {
            if (!Active) return "Só quem mora com a família pede mesada";
            if (BaseAllowance(sim.PlayerAge) <= 0) return "Você ainda não recebe mesada";
            return "";
        }

        float GradeTarget() => MathUtil.Clamp(GradeAverage() + 0.5f, 6.5f, 8.5f);

        public ActionResult AskRaise(CharacterState parent, string method, float? roll = null)
        {
            string block = RaiseBlock();
            if (block != "") return ActionResult.Fail(block + ".");
            if (S.promiseKind != "" && method != "ask") return ActionResult.Fail("Você já tem uma promessa em andamento.");
            if (method == "grades" && !P.education.InBasicSchool) return ActionResult.Fail("Só quem estuda promete notas.");
            var snap = Snapshot.Take(sim);
            string name = parent.firstName;
            string msg;
            if (InRaiseCooldown)
            {
                // Insisting before the season is over: the parent takes it badly, and keeps count (the grudge system).
                S.askPenalty = Math.Min(0.3f, S.askPenalty + 0.04f);
                sim.relationships.Converse(parent, -1.5f);
                sim.npcs.Remember(parent, "insisti em pedir aumento da mesada logo depois de ouvir não", -3f);
                P.needs.Add("stress", 3);
                msg = name + ": \"Eu já respondi. Você pediu há pouco, " + P.firstName + ". Insistir só piora.\"";
            }
            else if (Grounded)
            {
                S.raiseAskedDay = sim.Today;
                sim.relationships.Converse(parent, -0.5f);
                msg = name + ": \"De castigo e querendo aumento? Primeiro cumpra o castigo.\"";
            }
            else
            {
                string cannot = FamilyCannotGive();
                if (cannot != "")
                {
                    S.raiseAskedDay = sim.Today;   // an honest no: nobody is annoyed, but the answer stands for the season
                    msg = name + ": \"" + cannot + ". Não dá para aumentar agora, filho(a).\"";
                }
                else
                {
                    S.raiseAskedDay = sim.Today;
                    float odds = RaiseOdds(parent, method);
                    float draw = roll ?? sim.Rng.Value();
                    if (draw < odds) msg = GrantRaise(parent, method);
                    else
                    {
                        S.askPenalty = Math.Min(0.3f, S.askPenalty + 0.02f);
                        sim.relationships.Converse(parent, -0.5f);
                        msg = name + ": \"Ainda não. Vamos ver como as coisas andam e conversamos de novo.\"";
                    }
                }
            }
            sim.time.Advance(15, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
            var res = ActionResult.Ok(msg);
            res.deltas = snap.Diff(sim, 3);
            return res;
        }

        string GrantRaise(CharacterState parent, string method)
        {
            float step = method == "ask" ? 0.25f : 0.30f;
            float before = AllowanceFactor;
            S.allowanceFactor = MathUtil.Clamp(before + step, MinAllowanceFactor, MaxAllowanceFactor);
            float gained = S.allowanceFactor - before;
            S.askPenalty = 0;
            sim.relationships.Converse(parent, 1.5f, "aceitei aumentar a mesada");
            string now = GameCalendar.Money(AllowanceNow(sim.PlayerAge));
            string name = parent.firstName;
            if (method == "grades")
            {
                S.promiseKind = "grades"; S.promiseDay = sim.Today; S.promiseRaise = gained; S.promiseTarget = GradeTarget();
                sim.Log(LogKind.Life, "Promessa feita: nota " + S.promiseTarget.ToString("0.0") + " na próxima prova, ou o aumento da mesada se perde.", true);
                return name + ": \"Combinado. Nota " + S.promiseTarget.ToString("0.0") + " na próxima prova e a mesada sobe para " + now + " por semana. Se não der, volta ao que era.\"";
            }
            if (method == "chores")
            {
                S.promiseKind = "chores"; S.promiseDay = sim.Today; S.promiseRaise = gained; S.promiseChoresBase = S.choresDone;
                sim.Log(LogKind.Life, "Promessa feita: ao menos " + ChoresPromised + " tarefas em casa até a próxima estação, ou o aumento da mesada se perde.", true);
                return name + ": \"Combinado. Se você der conta de pelo menos " + ChoresPromised + " tarefas em casa nesta estação, a mesada sobe para " + now + " por semana.\"";
            }
            sim.Log(LogKind.Money, "Sua mesada subiu: agora são " + now + " por semana.", true);
            return name + ": \"Está bem, a mesada sobe para " + now + " por semana. Não vira hábito, hein?\"";
        }

        void KeepPromise(string what)
        {
            S.promisesKept++;
            S.trust = Math.Min(20f, S.trust + 5f);
            S.promiseKind = ""; S.promiseRaise = 0;
            sim.relationships.FamilyReaction(3);
            sim.Log(LogKind.Life, "Você cumpriu o que prometeu (" + what + "): o aumento da mesada fica e seus pais confiam mais em você.", true);
        }

        void BreakPromise(string what)
        {
            S.promisesBroken++;
            S.trust = Math.Max(-20f, S.trust - 6f);
            float lost = S.promiseRaise;
            S.allowanceFactor = MathUtil.Clamp(S.allowanceFactor - lost, MinAllowanceFactor, MaxAllowanceFactor);
            S.askPenalty = Math.Min(0.3f, S.askPenalty + 0.15f);
            S.promiseKind = ""; S.promiseRaise = 0;
            sim.relationships.FamilyReaction(-3);
            foreach (var kv in Parents()) sim.npcs.Remember(kv.Key, "você prometeu " + what + " e não cumpriu", -3f);
            sim.Log(LogKind.Life, "Você não cumpriu o que prometeu (" + what + "): o aumento da mesada foi cancelado e o próximo pedido vai ser mais difícil.", true);
        }

        /// <summary>An exam was graded: a promise of better grades is settled by it.</summary>
        public void OnExam(float grade)
        {
            if (S.promiseKind != "grades" || sim.Today <= S.promiseDay) return;
            if (grade >= S.promiseTarget) KeepPromise("nota " + S.promiseTarget.ToString("0.0")); else BreakPromise("nota " + S.promiseTarget.ToString("0.0"));
        }

        /// <summary>The report card closes the year: a demanding parent punishes bad results.</summary>
        public void OnReportCard(float finalGrade, bool passed)
        {
            if (!Active) return;
            float demanding = ParentsDiligence(true);
            if ((!passed || finalGrade < 5f) && demanding >= 0.5f)
                Ground(4 + (int)Math.Round(6f * (demanding - 0.5f)), "o boletim veio ruim");
            else if (finalGrade < 6f && demanding >= 0.8f)
                Ground(3, "o boletim ficou abaixo do esperado");
        }

        // ------------------------------------------------------------------ grounding

        public bool Grounded => Active && sim.Today < S.groundedUntil;
        public int GroundedDaysLeft => Grounded ? (int)(S.groundedUntil - sim.Today) : 0;

        /// <summary>Grounds the player for <paramref name="days"/> (negative shortens it). The effect <c>ground</c> of the content.</summary>
        public void Ground(int days, string why = "")
        {
            if (days == 0 || !Active) return;
            if (days > 0)
            {
                bool was = Grounded;
                long start = Math.Max(S.groundedUntil, sim.Today);
                S.groundedUntil = Math.Min(start + days, sim.Today + MaxGroundDays);
                S.groundedNotified = true;
                string tail = why != "" ? ": " + why : "";
                if (!was)
                {
                    sim.events.SetMark("y_castigado");
                    sim.Log(LogKind.Life, "Você ficou de castigo por " + GameCalendar.FormatDays(GroundedDaysLeft) + tail + ".", true);
                    int declined = sim.initiative.CancelForGrounding();
                    if (declined > 0) sim.Log(LogKind.Social, "Os convites combinados foram desmarcados: você está de castigo.");
                }
                else sim.Log(LogKind.Life, "O castigo foi prorrogado: faltam " + GameCalendar.FormatDays(GroundedDaysLeft) + tail + ".", true);
                return;
            }
            if (!Grounded) return;
            S.groundedUntil = Math.Max(sim.Today, S.groundedUntil + days);
            if (!Grounded)
            {
                S.groundedNotified = false;
                sim.Log(LogKind.Life, "O castigo acabou: você está livre para sair de novo.", true);
            }
        }

        /// <summary>Why an activity is refused while grounded: leisure and social outings outside the home. School, courses, work, health and chores go on.</summary>
        public bool BlocksActivity(ActivityDef a, string placeId, out string reason)
        {
            reason = "";
            if (!Grounded || a == null) return false;
            // The routine runs around the house (no place): only what the player starts at a place outside home counts.
            if (string.IsNullOrEmpty(placeId)) return false;
            string type = sim.content.TypeOf(placeId)?.id ?? "";
            if (type == "home" || type == "school") return false;
            bool leisure = a.category == "lazer" || a.category == "social" || a.category == "parceria" || a.special == "play" || a.special == "social";
            if (!leisure) return false;
            reason = "De castigo (mais " + GameCalendar.FormatDays(GroundedDaysLeft) + "): nada de sair para se divertir";
            return true;
        }

        public bool CanSneak(ActivityDef a, string placeId) =>
            BlocksActivity(a, placeId, out _) && sim.activities.CanPerform(a, out _, placeId, true);

        /// <summary>Chance of the parents noticing a sneak: stricter parents (diligence) are harder to fool.</summary>
        public float SneakRisk() => MathUtil.Clamp(0.15f + 0.6f * ParentsDiligence(false) + (Parents().Count > 1 ? 0.05f : 0f) - P.attr.communication / 800f, 0.1f, 0.85f);

        /// <summary>The player sneaks out. True when the parents caught them (and the grounding grew).</summary>
        public bool Sneak(float? roll = null)
        {
            float draw = roll ?? sim.Rng.Value();
            P.needs.Add("stress", 4);
            if (draw >= SneakRisk()) { P.attr.Add("discipline", -0.1f); return false; }
            S.timesCaught++;
            Ground(4, "pego saindo escondido");
            var parent = Strictest();
            if (parent != null) sim.npcs.Remember(parent, "te flagrou saindo escondido durante o castigo", -4f);
            sim.relationships.FamilyReaction(-3);
            P.needs.Add("happiness", -5);
            return true;
        }

        public ActionResult SneakOut(ActivityDef act, string placeId, float? roll = null)
        {
            if (!CanSneak(act, placeId)) return ActionResult.Fail("Não dá para sair escondido agora.");
            sim.time.Advance(10, sim.content.activities.TryGetValue("socialize", out var s) ? s : null);
            if (Sneak(roll))
            {
                var parent = Strictest();
                return ActionResult.Fail((parent != null ? parent.firstName + " te viu" : "Seus pais te viram") + " na porta: o castigo aumentou, e a confiança também levou um golpe.");
            }
            var r = sim.activities.PerformManual(act, placeId, true);
            if (r.success) r.message = "Você escapou sem ninguém notar. " + r.message;
            return r;
        }

        /// <summary>Called for every household chore the player does: it counts for the promises and takes time off a grounding.</summary>
        public void OnChore(ActivityDef a, float scale)
        {
            if (!Active || a == null || a.IsBundle || a.household.Count == 0 || scale < 0.5f) return;
            S.choresDone++;
            S.stageChores++;
            if (!Grounded) return;
            if (S.reliefDay != sim.Today) { S.reliefDay = sim.Today; S.reliefToday = 0; }
            if (S.reliefToday >= 2) return;
            S.reliefToday++;
            Ground(-1);
        }

        public bool CanApologize(CharacterState parent, out string reason)
        {
            reason = "";
            if (!Grounded) { reason = "Você não está de castigo"; return false; }
            if (sim.state.meta.cooldowns.TryGetValue("castigo:" + parent.id, out long until) && until > sim.Today) { reason = "Dê um tempo antes de tentar de novo"; return false; }
            return true;
        }

        public float ApologyChance(CharacterState parent)
        {
            var r = P.GetRelationship(parent.id);
            float affinity = r != null ? r.affinity : 40f;
            return MathUtil.Clamp(0.25f + parent.personality.kindness * 0.35f + (affinity - 40f) / 250f + P.attr.communication / 500f, 0.05f, 0.9f);
        }

        public ActionResult ApologizeGrounded(CharacterState parent, float? roll = null)
        {
            if (!CanApologize(parent, out string reason)) return ActionResult.Fail(reason + ".");
            var snap = Snapshot.Take(sim);
            sim.state.meta.cooldowns["castigo:" + parent.id] = sim.Today + 2;
            string msg;
            if ((roll ?? sim.Rng.Value()) < ApologyChance(parent))
            {
                int cut = parent.personality.kindness >= 0.7f ? 3 : 2;
                Ground(-cut);
                sim.relationships.Converse(parent, 2f, "pedi desculpas pelo castigo");
                P.needs.Add("stress", -3);
                msg = parent.firstName + " ouviu até o fim: \"Reconhecer o erro conta. Vou abreviar o castigo.\"";
            }
            else
            {
                sim.relationships.Converse(parent, -0.5f);
                P.needs.Add("stress", 2);
                msg = parent.firstName + ": \"Pedir desculpas é um bom começo, mas o castigo fica como está.\"";
            }
            sim.time.Advance(15, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
            var res = ActionResult.Ok(msg);
            res.deltas = snap.Diff(sim, 3);
            return res;
        }

        // ------------------------------------------------------------------ popularity and the crowd

        public float Popularity => S.popularity;
        public string Group => S.group;

        public void AddPopularity(float delta)
        {
            if (!AtSchoolAge) return;
            S.popularity = MathUtil.Clamp100(S.popularity + delta);
            S.popBonus = MathUtil.Clamp(S.popBonus + delta * 0.6f, -20f, 20f);
        }

        bool IsSchoolMate(CharacterState npc) { int a = npc.AgeYears(sim.Today); return a >= 6 && a < 18; }

        int Count(Func<Relationship, bool> match)
        {
            int n = 0;
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || !IsSchoolMate(npc) || !match(r)) continue;
                n++;
            }
            return n;
        }

        public int ClassmateFriends() => Count(r => r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend);
        public int ClassmateRivals() => Count(r => r.kind == RelationKind.Rival);

        ClubDef ClubOf(ClubMembership m) => sim.content.clubs.TryGetValue(m.clubId, out var c) ? c : null;

        int ClubsOfCrowd(string crowd)
        {
            int n = 0;
            foreach (var m in S.clubs) { var c = ClubOf(m); if (c != null && c.crowd == crowd) n++; }
            return n;
        }

        /// <summary>Where the weekly pull of the popularity points to: who the player is, who they are friends with, what they do.</summary>
        public float PopularityTarget()
        {
            var a = P.attr;
            float t = 15f + a.charisma * 0.35f + a.fitness * 0.12f + a.communication * 0.10f + (a.reputation - 20f) * 0.10f
                    + Math.Min(20f, ClassmateFriends() * 4f) + S.clubs.Count * 3f + S.popBonus
                    - Math.Min(2, ClassmateRivals()) * 7f;
            return MathUtil.Clamp(t, 0f, 100f);
        }

        /// <summary>How much more (or less) the classmates call: 0.55 for the invisible kid up to 1.45 for the star of the school.</summary>
        public float InviteFactor(CharacterState npc)
        {
            if (npc == null || !AtSchoolAge || !IsSchoolMate(npc)) return 1f;
            return 0.55f + S.popularity / 100f * 0.9f;
        }

        void PopularityWeek()
        {
            float target = PopularityTarget();
            float move = MathUtil.Clamp((target - S.popularity) * 0.3f, -5f, 5f);
            // A rival in the class keeps pulling the player down for as long as the rivalry lasts.
            S.popularity = MathUtil.Clamp100(S.popularity + move - Math.Min(2, ClassmateRivals()) * 1f);
            S.popBonus *= 0.85f;
        }

        float CrowdWeekScore(string id)
        {
            var a = P.attr;
            switch (id)
            {
                case "atletas": return 2f * ClubsOfCrowd(id) + MathUtil.Clamp((a.fitness - 40f) / 20f, 0f, 2f) + (sim.events.HasMark("y_atleta") ? 1f : 0f) + (sim.events.HasMark("y_campeao") ? 1f : 0f);
                case "estudiosos": return 2f * ClubsOfCrowd(id) + MathUtil.Clamp(GradeAverage() - 6.5f, 0f, 2.5f) + MathUtil.Clamp((a.discipline - 45f) / 25f, 0f, 1.5f) + (sim.events.HasMark("y_estudioso") ? 1f : 0f);
                case "artistas": return 2f * ClubsOfCrowd(id) + MathUtil.Clamp((a.creativity - 45f) / 20f, 0f, 2f) + (sim.events.HasMark("y_musico") ? 1f : 0f);
                case "populares": return MathUtil.Clamp((S.popularity - 60f) / 10f, 0f, 3f) + 2f * ClubsOfCrowd(id);
                case "rebeldes":
                {
                    float marks = 0;
                    foreach (var m in new[] { "y_gazeteiro", "y_trapaceiro", "y_festeiro_cedo", "y_fumou_cedo" }) if (sim.events.HasMark(m)) marks += 1f;
                    return MathUtil.Clamp((40f - a.discipline) / 10f, 0f, 2f) + Math.Min(2f, S.weekGroundedDays / 3f) + Math.Min(2f, marks) + Math.Min(1f, S.timesCaught * 0.5f);
                }
            }
            return 0f;
        }

        void CrowdWeek()
        {
            string best = ""; float top = 0;
            foreach (var id in Crowds)
            {
                S.crowd.TryGetValue(id, out float old);
                float score = old * 0.65f + CrowdWeekScore(id);
                S.crowd[id] = score;
                if (score > top) { top = score; best = id; }
            }
            // The current crowd is kept unless another one clearly overtakes it.
            if (S.group != "" && S.crowd.TryGetValue(S.group, out float cur) && cur >= 2.5f && best != S.group && top < cur + 0.75f) best = S.group;
            string next = top >= 2.5f ? best : "";
            if (next != S.group)
            {
                S.group = next;
                if (next != "") sim.Log(LogKind.Social, "Você passou a andar com " + CrowdName(next).ToLowerInvariant() + ".", true);
                else sim.Log(LogKind.Social, "Você não anda mais com uma turma específica.");
            }
            switch (S.group)
            {
                case "atletas": P.attr.Add("fitness", 0.06f); break;
                case "estudiosos": P.attr.Add("intelligence", 0.05f); break;
                case "artistas": P.attr.Add("creativity", 0.06f); break;
                case "populares": P.attr.Add("charisma", 0.05f); break;
                case "rebeldes": P.attr.Add("discipline", -0.05f); P.needs.Add("happiness", 1f); break;
            }
        }

        // ------------------------------------------------------------------ conditions and effects of the content

        public bool Check(ConditionDef c)
        {
            switch (c.type)
            {
                case "grounded": return Grounded == (c.value != 0);
                case "popularityAbove": return S.popularity > c.value;
                case "popularityBelow": return S.popularity < c.value;
                case "crowd": return (S.group == c.key) == (c.value != 0);
            }
            return true;
        }

        public void ApplyEffect(EffectDef e, float value)
        {
            if (e.type == "ground") Ground((int)Math.Round(value));
            else if (e.type == "popularity") AddPopularity(value);
        }

        // ------------------------------------------------------------------ clubs

        public IList<ClubMembership> Memberships => S.clubs;
        public bool InClub(string id) { foreach (var m in S.clubs) if (m.clubId == id) return true; return false; }

        public bool CanJoin(ClubDef club, out string reason)
        {
            reason = "";
            int age = sim.PlayerAge;
            if (!AtSchoolAge || !P.education.InBasicSchool) { reason = "Só quem estuda na escola participa"; return false; }
            if (InClub(club.id)) { reason = "Você já participa"; return false; }
            if (age < club.minAge) { reason = "A partir de " + club.minAge + " anos"; return false; }
            if (age > club.maxAge) { reason = "Você já passou da idade"; return false; }
            if (S.clubs.Count >= MaxClubs) { reason = "No máximo " + MaxClubs + " clubes ao mesmo tempo"; return false; }
            return true;
        }

        public ActionResult Join(ClubDef club)
        {
            if (!CanJoin(club, out string reason)) return ActionResult.Fail(reason + ".");
            S.clubs.Add(new ClubMembership { clubId = club.id, since = sim.Today });
            if (club.joinMark != "") sim.events.SetMark(club.joinMark);
            sim.time.Advance(10, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
            sim.Log(LogKind.Education, "Você entrou para " + club.name + ".", true);
            return ActionResult.Ok("Você entrou para " + club.name + ". Os treinos acontecem nos dias de aula, depois da aula: " + club.sessions + " por semana.");
        }

        public ActionResult Leave(ClubDef club)
        {
            int i = S.clubs.FindIndex(m => m.clubId == club.id);
            if (i < 0) return ActionResult.Fail("Você não participa.");
            S.clubs.RemoveAt(i);
            sim.Log(LogKind.Education, "Você saiu de " + club.name + ".", true);
            return ActionResult.Ok("Você saiu de " + club.name + ".");
        }

        /// <summary>School interactions: the clubs are joined and left at the school.</summary>
        public void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind != TargetKind.Place || sim.content.TypeOf(t.placeId)?.id != "school" || !AtSchoolAge || !P.education.InBasicSchool) return;
            if (sim.content.clubList.Count == 0) return;
            into.Add(new InteractionOption
            {
                id = "clubs", label = "Clubes e times da escola",
                detail = S.clubs.Count == 0 ? "Você não participa de nenhum" : S.clubs.Count + (S.clubs.Count == 1 ? " clube" : " clubes") + " · até " + MaxClubs,
                children = ClubOptions
            });
        }

        List<InteractionOption> ClubOptions()
        {
            var list = new List<InteractionOption>();
            foreach (var m in S.clubs)
            {
                var club = ClubOf(m);
                if (club == null) continue;
                var c = club;
                list.Add(new InteractionOption { id = "club_leave:" + c.id, label = "Sair: " + c.name, detail = "Você treina " + c.sessions + " vezes por semana", instant = true, execute = () => Leave(c) });
            }
            foreach (var def in sim.content.clubList)
            {
                var c = def;
                if (InClub(c.id) || sim.PlayerAge > c.maxAge) continue;
                bool can = CanJoin(c, out string reason);
                list.Add(new InteractionOption
                {
                    id = "club_join:" + c.id, label = "Entrar: " + c.name, enabled = can, progressVerb = "Se inscrevendo",
                    detail = can ? c.sessions + " treinos por semana · " + Trains(c) + (c.finale != "none" ? " · " + c.finaleName + " no fim do ano" : "") : reason,
                    execute = () => Join(c)
                });
            }
            return list;
        }

        string Trains(ClubDef c)
        {
            var names = new List<string>();
            foreach (var kv in c.trains) names.Add(Array.IndexOf(Attributes.Keys, kv.Key) >= 0 ? Attributes.Label(kv.Key) : sim.content.SkillName(kv.Key));
            return string.Join(", ", names);
        }

        float KeyLevel(string key) => Array.IndexOf(Attributes.Keys, key) >= 0 ? P.attr.Get(key) : P.Skill(key);

        /// <summary>
        /// Rule: the club sessions are part of going to school (after class on school days). They are applied once a week in
        /// proportion to the school days the player actually attended, with the club's cost in energy and stress. While
        /// grounded the sessions only stop when the parents are strict (average diligence of 0.5 or more): lenient parents
        /// let the school activity go on, strict ones forbid it.
        /// </summary>
        void ClubsWeek()
        {
            float attendance = S.weekSchoolDays > 0 ? MathUtil.Clamp01(S.weekAttended / (float)S.weekSchoolDays) : 0f;
            bool forbidden = Grounded && ParentsDiligence(false) >= 0.5f;
            for (int i = S.clubs.Count - 1; i >= 0; i--)
            {
                var m = S.clubs[i];
                var club = ClubOf(m);
                if (club == null || sim.PlayerAge > club.maxAge || !P.education.InBasicSchool) { S.clubs.RemoveAt(i); continue; }
                m.weeks += 1;
                if (forbidden)
                {
                    if (!m.forbidden) { m.forbidden = true; sim.Log(LogKind.Education, "Seus pais não deixam você ir aos treinos de " + club.name + " enquanto estiver de castigo."); }
                    continue;
                }
                m.forbidden = false;
                float done = club.sessions * attendance;
                m.attended += attendance;
                S.stageClubWeeks++;
                if (club.service) S.stageServiceWeeks++;
                if (done <= 0) continue;
                foreach (var kv in club.trains)
                {
                    if (Array.IndexOf(Attributes.Keys, kv.Key) >= 0) P.attr.Add(kv.Key, kv.Value * done);
                    else P.AddSkill(kv.Key, kv.Value * done);
                }
                P.needs.Add("energy", -club.energy * done);
                P.needs.Add("stress", club.stress * done);
            }
        }

        /// <summary>Start of a day: grounding wears on the player, and the decision before the final comes up.</summary>
        public void DayStart(long day)
        {
            if (P == null || !P.alive) return;
            if (Grounded)
            {
                P.needs.Add("happiness", -1f);
                S.stageGroundedDays++;
                S.weekGroundedDays++;
            }
            else if (S.groundedNotified)
            {
                S.groundedNotified = false;
                sim.Log(LogKind.Life, "O castigo acabou: você está livre para sair de novo.", true);
            }
            // Three days before the final of the year the club asks for a decision: train harder, rest or help a teammate.
            if (GameCalendar.SeasonOf(day) == GameCalendar.SeasonsPerYear && GameCalendar.DayOfSeason(day) >= 3 && GameCalendar.DayOfSeason(day) <= 5)
                AskFinaleDecision(day);
        }

        void AskFinaleDecision(long day)
        {
            if (!AtSchoolAge || !P.education.InBasicSchool || sim.events.HasPending || sim.events.DecidedToday(day)) return;
            if (!sim.content.events.TryGetValue(EventFinale, out var ev)) return;
            foreach (var m in S.clubs)
            {
                var club = ClubOf(m);
                if (club == null || club.finale == "none" || S.finaleAsked.Contains(club.id) || m.weeks < MinFinaleWeeks) continue;
                S.finaleAsked.Add(club.id);
                S.finaleClub = club.id;
                sim.Log(LogKind.Education, "A final de " + club.finaleName + " (" + club.name + ") é nesta semana.", true);
                sim.events.Ask(ev, "");
                if (!sim.events.HasPending) S.finaleClub = "";
                return;
            }
        }

        /// <summary>School day ended (called before the school closes its own books for the day).</summary>
        public void DayEnd(long day)
        {
            if (P == null || !P.alive || !AtSchoolAge) return;
            var e = P.education;
            if (!e.InBasicSchool) return;
            if (sim.education.IsSchoolDay(day))
            {
                S.weekSchoolDays++;
                if (e.attendedToday) S.weekAttended++;
            }
            if (EducationSystem.IsExamDay(day) && GameCalendar.SeasonOf(day) == GameCalendar.SeasonsPerYear) RunFinales();
        }

        /// <summary>Every Monday: the week that closed is settled (clubs, popularity, crowd, promises).</summary>
        public void WeekTick(long day)
        {
            if (P == null || !P.alive) return;
            if (AtSchoolAge)
            {
                ClubsWeek();
                PopularityWeek();
                CrowdWeek();
            }
            if (S.promiseKind == "chores" && day - S.promiseDay >= GameCalendar.DaysPerSeason)
            {
                if (S.choresDone - S.promiseChoresBase >= ChoresPromised) KeepPromise(ChoresPromised + " tarefas em casa"); else BreakPromise(ChoresPromised + " tarefas em casa");
            }
            else if (S.promiseKind != "" && !Active) { S.promiseKind = ""; S.promiseRaise = 0; }
            S.weekSchoolDays = 0; S.weekAttended = 0; S.weekGroundedDays = 0;
        }

        // ------------------------------------------------------------------ the finale of the school year

        void RunFinales()
        {
            for (int i = 0; i < S.clubs.Count; i++)
            {
                var m = S.clubs[i];
                var club = ClubOf(m);
                if (club == null) continue;
                if (club.finale != "none") Finale(m, club);
                m.weeks = 0; m.attended = 0;
            }
            S.finaleAsked.Clear();
            S.finaleEdge.Clear();
            S.finaleClub = "";
        }

        /// <summary>Strength of the player in the finale of a club (about 0.2 .. 0.9): the level of the trained quality, attendance, the choices before the final and a little luck.</summary>
        public float FinaleStrength(ClubMembership m, ClubDef club, float noise)
        {
            float participation = m.weeks > 0 ? MathUtil.Clamp01(m.attended / m.weeks) : 0f;
            S.finaleEdge.TryGetValue(club.id, out float edge);
            return 0.5f * MathUtil.Clamp01(KeyLevel(club.finaleKey) / 100f) + 0.3f * participation + edge + noise;
        }

        public const float WinStrength = 0.58f, PodiumStrength = 0.42f;

        void Finale(ClubMembership m, ClubDef club)
        {
            float participation = m.weeks > 0 ? m.attended / m.weeks : 0f;
            if (m.weeks < MinFinaleWeeks || participation < 0.4f)
            {
                sim.Log(LogKind.Education, "Você faltou demais aos treinos de " + club.name + " e ficou fora de " + club.finaleName + ".", true);
                AddPopularity(-1);
                return;
            }
            float strength = FinaleStrength(m, club, sim.Rng.Noise(0.12f));
            string what = club.finale == "match" ? "A disputa" : club.finale == "recital" ? "A apresentação" : "A prova";
            if (strength >= WinStrength)
            {
                m.wins++;
                S.stageWins++;
                AddPopularity(8f);
                sim.relationships.FamilyReaction(5);
                P.needs.Add("happiness", 10);
                if (club.winMark != "") sim.events.SetMark(club.winMark);
                string extra = "";
                if (club.finale == "olympiad")
                {
                    S.entranceBonus = Math.Min(1.2f, S.entranceBonus + 0.4f);
                    extra = " O resultado vai pesar no exame de admissão.";
                }
                sim.Log(LogKind.Education, what + " de " + club.finaleName + " foi um sucesso: " + club.name + " venceu!" + extra, true);
            }
            else if (strength >= PodiumStrength)
            {
                AddPopularity(3f);
                sim.relationships.FamilyReaction(2);
                P.needs.Add("happiness", 4);
                if (club.finale == "olympiad") S.entranceBonus = Math.Min(1.2f, S.entranceBonus + 0.1f);
                sim.Log(LogKind.Education, what + " de " + club.finaleName + " rendeu um bom segundo plano: " + club.name + " fez bonito, mas não levou o título.", true);
            }
            else
            {
                P.needs.Add("happiness", -3);
                sim.Log(LogKind.Education, what + " de " + club.finaleName + " não foi o que você queria. Ano que vem tem mais.", true);
            }
        }

        /// <summary>Lasting bonus the academic finales add to the entrance score.</summary>
        public float EntranceBonus => S.entranceBonus;

        // ------------------------------------------------------------------ the decisions that come as events

        /// <summary>Raises the choice between staying home and sneaking out for an invitation that arrived while grounded.</summary>
        public void InviteWhileGrounded(Invitation inv)
        {
            if (inv == null) return;
            if (!sim.events.HasPending && !sim.events.DecidedToday(sim.Today) && !sim.skipper.Running && sim.content.events.TryGetValue(EventSneakInvite, out var ev))
            {
                S.sneakInvite = inv.id;
                sim.events.Ask(ev, inv.npcId);
                if (sim.events.HasPending) return;
                S.sneakInvite = "";
            }
            sim.initiative.DeclineForGrounding(inv);
        }

        /// <summary>What a decision event of the "youth" context does once it is answered. Returns a sentence to add to the result.</summary>
        public string AfterEvent(string eventId, int choice)
        {
            if (eventId == EventSneakInvite)
            {
                var inv = sim.initiative.Find(S.sneakInvite);
                S.sneakInvite = "";
                if (inv == null || inv.status != InviteStatus.Pending) return "";
                if (choice != 1) { sim.initiative.DeclineForGrounding(inv); return "O convite foi recusado."; }
                if (Sneak())
                {
                    sim.initiative.DeclineForGrounding(inv);
                    var parent = Strictest();
                    return (parent != null ? parent.firstName : "Seus pais") + " percebeu antes de você sair: o castigo aumentou.";
                }
                sim.initiative.AcceptSneaking(inv);
                return "Você escapou sem ser notado. Está combinado: vá com cuidado.";
            }
            if (eventId == EventFinale)
            {
                string club = S.finaleClub;
                S.finaleClub = "";
                if (club == "") return "";
                float edge = choice == 0 ? 0.12f : choice == 1 ? 0.05f : 0.07f;
                S.finaleEdge[club] = edge;
                if (choice == 2) AddPopularity(2f);
                return "";
            }
            return "";
        }

        // ------------------------------------------------------------------ upbringing

        static readonly string[] TraitNouns = { "extroversão", "ambição", "gentileza", "dedicação" };

        /// <summary>At 6, 12 and 18 the way the player was raised moves the traits a few hundredths.</summary>
        public void OnBirthday(int age)
        {
            if (age != 6 && age != 12 && age != 18) return;
            var traits = Effects.Traits;
            var delta = new float[traits.Length];
            foreach (var kv in Parents())
            {
                // Close to a parent the child grows towards their ways; resenting one, away from them.
                float closeness = MathUtil.Clamp((kv.Value.affinity - 50f) / 50f, -1f, 1f);
                for (int i = 0; i < traits.Length; i++)
                    delta[i] += closeness * (Conditions.Trait(kv.Key, traits[i]) - Conditions.Trait(P, traits[i])) / 100f * 0.12f;
            }
            // What the childhood actually was.
            delta[3] += MathUtil.Clamp01(S.stageChores / 12f) * 0.02f;
            if (S.stageGroundedDays >= 10) { delta[3] -= 0.015f; delta[2] -= 0.01f; }
            else if (S.stageGroundedDays == 0) delta[3] += 0.005f;
            if (S.stageClubWeeks >= 4) { delta[0] += 0.01f; delta[3] += 0.01f; }
            delta[2] += Math.Min(3, S.stageServiceWeeks) * 0.005f;
            delta[1] += Math.Min(2, S.stageWins) * 0.01f;
            if (S.popularity >= 65f) delta[0] += 0.015f; else if (S.popularity <= 25f) delta[0] -= 0.015f;
            float grades = GradeAverage();
            if (grades >= 7.5f) { delta[1] += 0.01f; delta[3] += 0.01f; } else if (grades < 5f) delta[1] -= 0.01f;

            var up = new List<string>(); var down = new List<string>();
            for (int i = 0; i < traits.Length; i++)
            {
                float step = MathUtil.Clamp(delta[i], -0.04f, 0.04f);
                float before = Conditions.Trait(P, traits[i]);
                Conditions.AddTrait(P, traits[i], step);
                float real = Conditions.Trait(P, traits[i]) - before;
                if (real >= 0.5f) up.Add("mais " + TraitNouns[i]); else if (real <= -0.5f) down.Add("menos " + TraitNouns[i]);
            }
            var parts = new List<string>(up); parts.AddRange(down);
            string line = "Sua criação deixou marcas: " + (parts.Count > 0 ? string.Join(", ", parts) : "quase nada mudou no seu jeito de ser") + ".";
            sim.Log(LogKind.Life, line, true);
            S.upbringing.Add("Aos " + age + " anos. " + line);
            if (S.upbringing.Count > 3) S.upbringing.RemoveAt(0);
            ResetStage();
        }

        void ResetStage() { S.stageChores = 0; S.stageGroundedDays = 0; S.stageClubWeeks = 0; S.stageWins = 0; S.stageServiceWeeks = 0; }

        // ------------------------------------------------------------------ the parent's menu

        public void CollectParentActions(CharacterState parent, Relationship r, List<InteractionOption> into)
        {
            if (!Active || parent == null || (r.kind != RelationKind.Mother && r.kind != RelationKind.Father)) return;
            string block = RaiseBlock();
            var raise = new InteractionOption { id = "raise_allowance", label = "Pedir aumento da mesada", enabled = block == "", detail = block };
            if (block == "")
            {
                raise.detail = (InRaiseCooldown ? "Você pediu há pouco: insistir irrita · " : "") + "Mesada: " + GameCalendar.Money(AllowanceNow(sim.PlayerAge));
                raise.children = () => RaiseMethods(parent);
            }
            into.Add(raise);
            if (Grounded)
            {
                bool can = CanApologize(parent, out string why);
                into.Add(new InteractionOption
                {
                    id = "ground_apology", label = "Pedir desculpas pelo castigo", enabled = can, progressVerb = "Conversando",
                    detail = can ? "15 min · " + ChanceWord(ApologyChance(parent)) : why, execute = () => ApologizeGrounded(parent)
                });
            }
        }

        List<InteractionOption> RaiseMethods(CharacterState parent)
        {
            bool promised = S.promiseKind != "";
            return new List<InteractionOption>
            {
                new InteractionOption
                {
                    id = "raise_ask", label = "Simplesmente pedir", progressVerb = "Negociando",
                    detail = "15 min · " + ChanceWord(RaiseOdds(parent, "ask")), execute = () => AskRaise(parent, "ask")
                },
                new InteractionOption
                {
                    id = "raise_grades", label = "Prometer notas melhores", progressVerb = "Negociando",
                    enabled = !promised && P.education.InBasicSchool,
                    detail = promised ? "Você já tem uma promessa em andamento" : !P.education.InBasicSchool ? "Só para quem estuda"
                        : "Nota " + GradeTarget().ToString("0.0") + " na próxima prova · " + ChanceWord(RaiseOdds(parent, "grades")),
                    execute = () => AskRaise(parent, "grades")
                },
                new InteractionOption
                {
                    id = "raise_chores", label = "Oferecer fazer mais em casa", progressVerb = "Negociando", enabled = !promised,
                    detail = promised ? "Você já tem uma promessa em andamento" : ChoresPromised + " tarefas em uma estação · " + ChanceWord(RaiseOdds(parent, "chores")),
                    execute = () => AskRaise(parent, "chores")
                }
            };
        }

        static string ChanceWord(float chance) => chance >= 0.7f ? "boa chance" : chance >= 0.4f ? "chance razoável" : "chance pequena";

        // ------------------------------------------------------------------ pages

        /// <summary>Rows of the character sheet while the player is a child or a teenager.</summary>
        public void AddTo(UiPage page)
        {
            if (P == null || sim.PlayerAge >= 18) return;
            page.Header("Em casa e na escola");
            if (Active && BaseAllowance(sim.PlayerAge) > 0)
                page.Row("Mesada", GameCalendar.Money(AllowanceNow(sim.PlayerAge)) + " por semana", AllowanceFactor != 1f ? "Combinada com seus pais (" + AllowanceFactor.ToString("0.00").Replace('.', ',') + " vez o valor base)" : "");
            if (S.promiseKind == "grades")
                page.Row("Promessa", "Nota " + S.promiseTarget.ToString("0.0"), "Na próxima prova, para manter o aumento da mesada");
            else if (S.promiseKind == "chores")
            {
                int left = Math.Max(0, ChoresPromised - (S.choresDone - S.promiseChoresBase));
                page.Row("Promessa", ChoresPromised + " tarefas em casa", left > 0 ? "Faltam " + left + " até a próxima estação" : "Cumprida: o aumento vale na próxima conferência");
            }
            if (Grounded) page.Row("Castigo", "mais " + GameCalendar.FormatDays(GroundedDaysLeft), "Sem mesada e sem sair para se divertir. Tarefas em casa e um pedido de desculpas abreviam.");
            if (AtSchoolAge)
            {
                page.Stat("Popularidade", S.popularity / 100f, S.popularity.ToString("0"));
                page.Row("Turma", S.group != "" ? CrowdName(S.group) : "Ainda sem turma", S.group == "" ? "A turma vem do que você faz: clubes, notas, popularidade e disciplina." : "");
                foreach (var m in S.clubs)
                {
                    var c = ClubOf(m);
                    if (c != null) page.Row("Clube", c.name, c.finale != "none" ? c.finaleName + " no fim do ano" : "");
                }
            }
        }

        /// <summary>How the upbringing marked the player (the page of the life marks).</summary>
        public void AddUpbringing(UiPage page)
        {
            if (S.upbringing.Count == 0) return;
            page.Header("Criação");
            foreach (var line in S.upbringing) page.Text(line);
        }
    }
}
