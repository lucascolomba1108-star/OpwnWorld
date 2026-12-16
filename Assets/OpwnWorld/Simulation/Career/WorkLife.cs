using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>An invitation from another employer to do the same job for more.</summary>
    public class OutsideOffer
    {
        public string businessId = "";
        public string professionId = "";
        public double pay;          // per pay, at the level the player holds today
        public long untilDay;
    }

    public class WorkState
    {
        public string jobKey = "";          // employer and profession what follows was agreed with
        public int remoteDays;              // days a week agreed to be worked from home (the last ones of the week)
        public long remoteAskDay = -1000;
        public bool officeToday;            // went in today, even though the day could be worked from home
        public int remoteSeason;            // days worked from home since the last review
        public OutsideOffer offer;
        public long lastOfferDay = -1000;
        public int trustLost;               // bluffs the boss saw through
        public int sabotaged;               // times a colleague with a grudge got in the way
    }

    /// <summary>
    /// The people around a job: a boss with a way of leading, colleagues who make the days lighter or heavier, pay
    /// negotiated with arguments (results, an offer from outside, or a bluff), days worked from home and internships
    /// for students of the course a profession asks for.
    /// </summary>
    public class WorkLifeSystem
    {
        readonly Simulation sim;
        public WorkLifeSystem(Simulation sim) { this.sim = sim; }

        WorkState S => sim.state.work;
        CharacterState P => sim.Player;
        bool fromHome;   // inside WorkFromHome: the shift being worked is not at the office

        public const int MaxRemoteDays = 3;
        public const int RemoteAskCooldown = 14;
        public const int OfferDays = 14;
        public const float OfferPerformance = 68f;
        public const float InternShareDone = 1f / 3f;     // how much of the course must be done before a firm takes an intern
        public const int InternMinAge = 16;

        public static readonly string[] StyleIds = { "exigente", "parceiro", "politico", "ausente", "equilibrado" };

        public static string StyleName(string id)
        {
            switch (id)
            {
                case "exigente": return "Exigente";
                case "parceiro": return "Parceiro";
                case "politico": return "Político";
                case "ausente": return "Ausente";
                default: return "Equilibrado";
            }
        }

        public static string StyleText(string id)
        {
            switch (id)
            {
                case "exigente": return "Cobra muito e reconhece quem entrega: aumento difícil, mas maior. Os dias pesam mais.";
                case "parceiro": return "Ouve a equipe e tem paciência com quem erra. Os dias pesam menos.";
                case "politico": return "Promove quem está por perto: a relação com ele vale tanto quanto o resultado.";
                case "ausente": return "Quase nunca está: ninguém cobra, mas também ninguém repara no seu trabalho.";
                default: return "Nem duro nem mole: decide pelo desempenho.";
            }
        }

        // ------------------------------------------------------------------ who is around

        BusinessState Biz() => P?.job != null && P.job.businessId != "" ? sim.GetBusiness(P.job.businessId) : null;

        /// <summary>Employed by somebody, with hours and a boss (not on one's own account).</summary>
        public bool Salaried
        {
            get
            {
                if (P?.job == null || !P.alive || !sim.career.HasShiftJob(P)) return false;
                return !CareerSystem.IsFreelance(sim.career.Prof(P)) && Biz() != null;
            }
        }

        /// <summary>Whoever the player answers to: the highest in the same establishment, or its owner.</summary>
        public CharacterState Boss()
        {
            var biz = Biz();
            if (biz == null || !Salaried) return null;
            CharacterState best = null;
            int bestRank = -1;
            foreach (var id in biz.employeeIds)
            {
                var c = sim.GetCharacter(id);
                if (c == null || c == P || !c.alive || c.job == null) continue;
                bool manager = sim.career.IsManager(c);
                if (!manager && !(c.job.professionId == P.job.professionId && c.job.level > P.job.level)) continue;
                int rank = (manager ? 100 : 0) + c.job.level;
                if (rank > bestRank || (rank == bestRank && string.CompareOrdinal(c.id, best.id) < 0)) { best = c; bestRank = rank; }
            }
            if (best != null && sim.career.IsManager(P) && !sim.career.IsManager(best)) best = null;
            if (best == null && biz.ownerId != "corp" && biz.ownerId != "gov" && biz.ownerId != P.id)
            {
                var owner = sim.GetCharacter(biz.ownerId);
                if (owner != null && owner.alive) best = owner;
            }
            return best;
        }

        public string StyleOf(CharacterState boss)
        {
            if (boss == null) return "equilibrado";
            var k = boss.personality;
            if (k.diligence >= 0.62f && k.kindness < 0.5f) return "exigente";
            if (k.kindness >= 0.65f) return "parceiro";
            if (k.ambition >= 0.68f) return "politico";
            if (k.diligence < 0.36f) return "ausente";
            return "equilibrado";
        }

        public string Style => StyleOf(Boss());

        float BossAffinity()
        {
            var boss = Boss();
            var r = boss != null ? P.GetRelationship(boss.id) : null;
            return r != null ? r.affinity : 30f;
        }

        public List<CharacterState> Colleagues()
        {
            var list = new List<CharacterState>();
            var biz = Biz();
            if (biz == null) return list;
            foreach (var id in biz.employeeIds)
            {
                var c = sim.GetCharacter(id);
                if (c != null && c != P && c.alive && c.job != null) list.Add(c);
            }
            return list;
        }

        /// <summary>How it feels to be there, 0 to 100: what the player has with each colleague, grudges weighing double.</summary>
        public float Climate()
        {
            var all = Colleagues();
            if (all.Count == 0) return 50f;
            float sum = 0;
            foreach (var c in all)
            {
                var r = P.GetRelationship(c.id);
                float a = r != null ? r.affinity : 30f;
                if (sim.bonds.Holds(c)) a -= 25f;
                sum += a;
            }
            return MathUtil.Clamp100(sum / all.Count);
        }

        /// <summary>The colleague who would most like to see the player fall, if any.</summary>
        public CharacterState Saboteur()
        {
            CharacterState worst = null;
            foreach (var c in Colleagues())
                if (sim.bonds.Holds(c) && (worst == null || sim.bonds.Grudge(c) > sim.bonds.Grudge(worst))) worst = c;
            return worst;
        }

        void Sync()
        {
            string key = P?.job != null ? P.job.businessId + ":" + P.job.professionId : "";
            if (key == S.jobKey) return;
            S.jobKey = key;
            S.remoteDays = 0;
            S.remoteSeason = 0;
            S.trustLost = 0;
            S.officeToday = false;
            if (S.offer != null && P?.job != null && S.offer.businessId == P.job.businessId) S.offer = null;
        }

        // ------------------------------------------------------------------ what the boss changes in a career

        /// <summary>Below this performance a review ends in a warning.</summary>
        public float WarnLine()
        {
            switch (Style)
            {
                case "exigente": return 28f;
                case "parceiro": return 17f;
                case "ausente": return 15f;
                default: return 22f;
            }
        }

        /// <summary>What the people around add to (or take from) the result of a season.</summary>
        public float ReviewBonus()
        {
            if (!Salaried) return 0f;
            float bonus = (Climate() - 40f) * 0.08f;
            string style = Style;
            if (style == "exigente" && P.job.weekManual >= 2) bonus += 2f;   // pushed, and it shows
            else if (style == "ausente") bonus -= 1.5f;
            if (Saboteur() != null) bonus -= 3f;
            return bonus;
        }

        /// <summary>How the boss and the days away from the office weigh on the chance of a promotion.</summary>
        public float PromotionFactor()
        {
            if (!Salaried) return 1f;
            string style = Style;
            float f = 1f;
            switch (style)
            {
                case "exigente": f = P.job.performance >= 75 ? 1.15f : 0.9f; break;
                case "parceiro": f = 1.05f; break;
                case "politico": f = 0.5f + BossAffinity() / 100f; break;
                case "ausente": f = 0.85f; break;
            }
            // Out of sight: whoever is seldom at the office is remembered less when a seat opens.
            if (style != "ausente") f *= 1f - 0.07f * S.remoteDays;
            return f;
        }

        // ------------------------------------------------------------------ pay

        public bool HasOffer => S.offer != null && S.offer.untilDay >= sim.Today && sim.GetBusiness(S.offer.businessId) != null
                                && P?.job != null && S.offer.professionId == P.job.professionId;
        public OutsideOffer Offer => HasOffer ? S.offer : null;

        public bool CanNegotiate(out string reason)
        {
            reason = "";
            if (P?.job == null || !sim.career.HasShiftJob(P)) { reason = "Você não tem um emprego"; return false; }
            if (CareerSystem.IsFreelance(sim.career.Prof(P))) { reason = "Quem trabalha por conta própria não tem a quem pedir aumento"; return false; }
            if (sim.state.meta.cooldowns.TryGetValue("raise", out long until) && until > sim.Today)
            { reason = "Você pediu aumento há pouco tempo. Aguarde " + (until - sim.Today) + " dias."; return false; }
            return true;
        }

        /// <summary>Chance of leaving the room with more pay. Approach: "merit", "offer" (a real one) or "bluff".</summary>
        public float RaiseOdds(string approach)
        {
            if (P?.job == null) return 0f;
            string style = Style;
            float perf = P.job.performance, comm = P.attr.communication, affinity = BossAffinity();
            float odds;
            switch (approach)
            {
                case "offer":
                    if (!HasOffer) return 0f;
                    odds = 0.45f + (perf - 50f) / 100f + (style == "exigente" && perf >= 70 ? 0.1f : 0f) - (style == "ausente" ? 0.1f : 0f)
                           + (style == "politico" ? (affinity - 50f) / 200f : 0f);
                    break;
                case "bluff":
                    odds = 0.15f + comm / 250f + P.Skill("negociacao") / 250f - (style == "exigente" ? 0.1f : 0f) - S.trustLost * 0.15f;
                    break;
                default:
                    odds = (perf - 55f) / 40f + (comm - 50f) / 200f + (affinity - 40f) / (style == "politico" ? 120f : 300f)
                           + (style == "parceiro" ? 0.1f : style == "exigente" ? -0.1f : style == "ausente" ? -0.05f : 0f) - S.trustLost * 0.1f;
                    break;
            }
            return MathUtil.Clamp01(odds);
        }

        /// <summary>The conversation about pay. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult Negotiate(string approach, float? roll = null)
        {
            Sync();
            if (!CanNegotiate(out string reason)) return ActionResult.Fail(reason);
            if (approach == "offer" && !HasOffer) return ActionResult.Fail("Você não tem uma proposta de outra empresa");
            var job = P.job;
            var boss = Boss();
            string style = Style;
            sim.time.Advance(15);
            sim.state.meta.cooldowns["raise"] = sim.Today + CareerSystem.RaiseCooldownDays;
            float odds = RaiseOdds(approach);
            bool yes = (roll ?? sim.Rng.Value()) < odds;
            string who = boss != null ? boss.firstName : "O gerente";

            if (yes)
            {
                float before = job.raise;
                if (approach == "offer")
                {
                    // Covers what the other side offered, and a little on top.
                    double now = sim.career.WeeklyGross(P);
                    float factor = now > 0 ? (float)Math.Min(1.25, Math.Max(1.04, S.offer.pay * 1.02 / now)) : 1.04f;
                    job.raise = Math.Min(CareerSystem.RaiseCap, job.raise * factor);
                    S.offer = null;
                }
                else job.raise = Math.Min(CareerSystem.RaiseCap, job.raise * (approach == "bluff" ? 1.10f : style == "exigente" ? 1.08f : 1.06f));
                if (job.raise <= before) return ActionResult.Fail("Você já ganha o máximo que este cargo paga. Só uma promoção muda isso.");
                sim.career.StampPay(P);   // a negotiated raise writes the pay at today's index
                P.AddSkill("negociacao", 0.6f);
                string msg = (approach == "offer" ? who + " cobriu a proposta. " : approach == "bluff" ? who + " acreditou. " : "Aumento concedido! ")
                             + "Seu salário passou para " + GameCalendar.Money(sim.career.WeeklyGross(P)) + ".";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }

            P.needs.Add("stress", 4);
            if (approach == "bluff")
            {
                S.trustLost++;
                job.performance = MathUtil.Clamp100(job.performance - 5f);
                if (boss != null) { sim.relationships.Adjust("npc", boss.id, -10); sim.npcs.Remember(boss, "inventou uma proposta de emprego para pedir aumento", -5f); }
                string hard = "";
                if (style == "exigente" || style == "politico")
                {
                    job.warnings++;
                    hard = " Você levou uma advertência (" + job.warnings + "/2).";
                }
                string caught = who + " pediu para ver a proposta, e não havia proposta." + hard;
                sim.Log(LogKind.Career, caught, true);
                if (job.warnings >= 2) sim.career.Fire(P, "Perdeu a confiança da chefia.");
                return ActionResult.Fail(caught);
            }
            if (approach == "offer")
                return ActionResult.Fail(who + " não vai cobrir a proposta. Ela continua de pé até " + GameCalendar.FormatDay(S.offer.untilDay) + ".");
            return ActionResult.Fail(who + " disse que ainda não é o momento. Melhore seu desempenho e tente de novo.");
        }

        /// <summary>Leaves for the employer that made the offer, at the same level and for the pay it promised.</summary>
        public ActionResult AcceptOffer()
        {
            Sync();
            if (!HasOffer) return ActionResult.Fail("A proposta não está mais de pé");
            var o = S.offer;
            var biz = sim.GetBusiness(o.businessId);
            var prof = sim.career.Prof(P);
            var oldBoss = Boss();
            string oldStyle = Style;
            int level = P.job.level;
            float months = P.job.monthsInLevel, perf = P.job.performance;
            string path = P.job.path;
            sim.career.Hire(P, biz, prof, level, false, false, "");
            P.job.path = path;
            P.job.monthsInLevel = months * 0.5f;          // a new house: part of the way has to be walked again
            P.job.performance = MathUtil.Lerp(50f, perf, 0.5f);
            double standard = sim.career.WeeklyGross(P);
            P.job.raise = standard > 0 ? MathUtil.Clamp((float)(o.pay / standard), 1f, CareerSystem.RaiseCap) : 1f;
            sim.career.StampPay(P);
            S.offer = null;
            S.lastOfferDay = sim.Today;
            Sync();
            if (oldBoss != null && oldStyle != "parceiro") { sim.relationships.Adjust("npc", oldBoss.id, -4); sim.npcs.Remember(oldBoss, "trocou a gente pela concorrência", -3f); }
            string msg = "Você agora trabalha em " + biz.name + " por " + GameCalendar.Money(sim.career.WeeklyGross(P)) + ".";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>Good work gets noticed outside: now and then another employer of the same trade calls.</summary>
        void MaybeOffer(long day)
        {
            if (S.offer != null && (S.offer.untilDay < day || !HasOffer)) S.offer = null;
            if (!Salaried || S.offer != null) return;
            var job = P.job;
            if (job.partTime || job.apprentice || job.intern || sim.career.IsManager(P) || job.performance < OfferPerformance) return;
            if (day - S.lastOfferDay < GameCalendar.DaysPerYear) return;
            if (!sim.Rng.Chance(0.25f + P.attr.reputation / 400f)) return;
            string town = sim.world.DistrictOf(P.homePlaceId);
            var options = new List<BusinessState>();
            foreach (var b in sim.state.businesses)
            {
                if (b.id == job.businessId || b.ownerId == P.id || sim.world.DistrictOf(b.placeId) != town) continue;
                var type = sim.content.TypeOf(b.placeId);
                if (type == null) continue;
                foreach (var slot in type.jobs) if (slot.profession == job.professionId) { options.Add(b); break; }
            }
            if (options.Count == 0) return;
            var pick = sim.Rng.Pick(options);
            S.offer = new OutsideOffer
            {
                businessId = pick.id, professionId = job.professionId,
                pay = Math.Round(sim.career.WeeklyGross(P) * sim.Rng.Range(1.08f, 1.20f)), untilDay = day + OfferDays
            };
            S.lastOfferDay = day;
            string text = pick.name + " quer você: " + GameCalendar.Money(S.offer.pay) + " pelo mesmo cargo. A proposta vale até " + GameCalendar.FormatDay(S.offer.untilDay) + ".";
            sim.Log(LogKind.Career, text, true);
            sim.Notify(text);
        }

        // ------------------------------------------------------------------ working from home

        /// <summary>The profession can be done away from the office, and there is somebody to agree it with.</summary>
        public bool RemoteCapable
        {
            get
            {
                if (!Salaried) return false;
                var prof = sim.career.Prof(P);
                return prof != null && prof.remote && !P.job.partTime && !P.job.apprentice && !P.job.intern;
            }
        }

        public int RemoteDays { get { Sync(); return RemoteCapable ? S.remoteDays : 0; } }

        public float RemoteOdds(int days)
        {
            if (!RemoteCapable) return 0f;
            string style = Style;
            float years = (sim.Today - P.job.startDay) / (float)GameCalendar.DaysPerYear;
            float odds = 0.35f + (P.job.performance - 50f) / 100f + Math.Min(0.2f, years * 0.1f) - (days - 1) * 0.15f - S.trustLost * 0.1f
                         + (style == "ausente" ? 0.3f : style == "parceiro" ? 0.15f : style == "exigente" ? -0.25f : style == "politico" ? (BossAffinity() - 50f) / 200f : 0f);
            return MathUtil.Clamp01(odds);
        }

        public bool CanAskRemote(int days, out string reason)
        {
            reason = "";
            Sync();
            if (!Salaried) { reason = "Você não tem um emprego com chefe"; return false; }
            if (!RemoteCapable) { reason = "Este trabalho só se faz no local"; return false; }
            if (days < 0 || days > MaxRemoteDays) { reason = "No máximo " + MaxRemoteDays + " dias por semana"; return false; }
            if (days == S.remoteDays) { reason = "É o que já está combinado"; return false; }
            if (days > S.remoteDays && sim.Today - S.remoteAskDay < RemoteAskCooldown)
            { reason = "Você pediu há pouco. Aguarde " + (RemoteAskCooldown - (sim.Today - S.remoteAskDay)) + " dias."; return false; }
            return true;
        }

        /// <summary>Asks to work some days of the week from home (0 = back to the office every day, always accepted).</summary>
        public ActionResult AskRemote(int days, float? roll = null)
        {
            if (!CanAskRemote(days, out string reason)) return ActionResult.Fail(reason);
            if (days < S.remoteDays)
            {
                S.remoteDays = days;
                return ActionResult.Ok(days == 0 ? "Combinado: você volta a trabalhar no local todos os dias." : "Combinado: " + RemoteLabel(days) + ".");
            }
            sim.time.Advance(10);
            S.remoteAskDay = sim.Today;
            var boss = Boss();
            string who = boss != null ? boss.firstName : "O gerente";
            if ((roll ?? sim.Rng.Value()) < RemoteOdds(days))
            {
                S.remoteDays = days;
                string msg = who + " concordou: " + RemoteLabel(days) + ".";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            return ActionResult.Fail(who + " prefere você por perto, por enquanto.");
        }

        static readonly string[] DayNames = { "segunda", "terça", "quarta", "quinta", "sexta" };

        public static string RemoteLabel(int days)
        {
            if (days <= 0) return "todos os dias no local";
            if (days == 1) return "sexta em casa";
            return DayNames[5 - days] + " a sexta em casa";
        }

        /// <summary>A day agreed to be worked from home: the last ones of the working week.</summary>
        public bool IsRemoteDay(long day)
        {
            if (RemoteDays <= 0 || !sim.career.IsWorkday(P, day)) return false;
            int weekday = GameCalendar.Weekday(day);
            return weekday < 5 && weekday >= 5 - S.remoteDays;
        }

        public bool AtHome => sim.state.meta.locationPlaceId != "" && sim.state.meta.locationPlaceId == sim.housing.PlayerHome;

        public bool CanWorkFromHome(out string reason)
        {
            reason = "";
            if (!IsRemoteDay(sim.Today)) { reason = S.remoteDays > 0 ? "Hoje é dia de ir ao local" : "Nada combinado com a chefia"; return false; }
            if (!AtHome) { reason = "Você precisa estar em casa"; return false; }
            return sim.career.CanWorkNow(out reason);
        }

        /// <summary>The shift, at the table of the living room.</summary>
        public ActionResult WorkFromHome()
        {
            if (!CanWorkFromHome(out string reason)) return ActionResult.Fail(reason);
            fromHome = true;
            try { return sim.career.WorkNow(); }
            finally { fromHome = false; }
        }

        /// <summary>Called by the career system when a shift is worked by hand (at the counter of the workplace or from home).</summary>
        public void OnShift() { if (!fromHome) S.officeToday = true; }

        /// <summary>How well one works with nobody watching: 0.75 for the easily distracted up to 1.35.</summary>
        public float Focus() => 0.55f + P.attr.discipline / 110f;

        // ------------------------------------------------------------------ internships

        /// <summary>
        /// A student of the course a profession asks for may be taken as an intern before finishing it: half a day, half
        /// the entry pay, a place kept for the day of the diploma.
        /// </summary>
        public bool CanIntern(CharacterState c, ProfessionDef prof, out string reason)
        {
            reason = "";
            if (c != P || prof == null || prof.selfEmployed || prof.requiredCourse == "" || prof.requiredExperience > 0) return false;
            var edu = c.education;
            if (!edu.InCourse) return false;
            if (edu.courseId != prof.requiredCourse && !prof.altCourses.Contains(edu.courseId)) return false;
            if (edu.completedCourses.Contains(edu.courseId)) return false;
            if (!sim.content.courses.TryGetValue(edu.courseId, out var course)) return false;
            if (c.AgeYears(sim.Today) < InternMinAge) { reason = "Estágio a partir dos " + InternMinAge + " anos"; return false; }
            if (sim.crime.BarsProfession(prof, out string record)) { reason = record; return false; }
            if (edu.courseMonthsDone < course.months * InternShareDone)
            {
                reason = "Estágio depois de " + GameCalendar.FormatMonths((float)Math.Ceiling(course.months * InternShareDone)) + " de " + course.name;
                return false;
            }
            return true;
        }

        /// <summary>The intern's season. False when the internship ended in a dismissal.</summary>
        public bool InternSeason(CharacterState c, ProfessionDef prof)
        {
            var job = c.job;
            if (job == null || !job.intern) return true;
            var edu = c.education;
            bool graduated = edu.completedCourses.Contains(prof.requiredCourse);
            foreach (var alt in prof.altCourses) if (edu.completedCourses.Contains(alt)) graduated = true;
            if (graduated)
            {
                job.intern = false;
                job.partTime = false;
                job.level = Math.Max(job.level, sim.career.StartLevel(c, prof));
                sim.career.StampPay(c);
                job.monthsInLevel = 0;
                job.performance = MathUtil.Clamp100(job.performance + 5f);
                sim.Log(LogKind.Career, "Diploma na mão: o estágio virou emprego. Você agora é " + sim.career.Title(c) + ", por " + GameCalendar.Money(sim.career.WeeklyGross(c)) + ".", true);
                return true;
            }
            bool studying = edu.InCourse && (edu.courseId == prof.requiredCourse || prof.altCourses.Contains(edu.courseId));
            if (!studying)
            {
                sim.career.Fire(c, "O estágio exige matrícula no curso.");
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ clock

        /// <summary>End of a day: what the boss, the colleagues and the place of work did to it.</summary>
        public void DayEnd(long day, bool worked)
        {
            Sync();
            if (!Salaried) { S.officeToday = false; return; }
            if (worked)
            {
                bool home = IsRemoteDay(day) && !S.officeToday;
                if (home)
                {
                    // No commute and no open-plan office; no corridor either, and only one's own discipline to keep the pace.
                    P.needs.Add("stress", -4f);
                    P.needs.Add("happiness", -1f);
                    P.job.performance = MathUtil.Clamp100(P.job.performance + (Focus() - 1f) * 0.8f);
                    S.remoteSeason++;
                }
                else
                {
                    string style = Style;
                    if (style == "exigente") P.needs.Add("stress", 1.5f);
                    else if (style == "parceiro") P.needs.Add("stress", -1f);
                    float climate = Climate();
                    if (climate < 30f) P.needs.Add("stress", 1f);
                    else if (climate >= 65f) P.needs.Add("happiness", 1f);
                }
            }
            S.officeToday = false;
        }

        /// <summary>After the season's review: offers from outside, a colleague's revenge, a boss who calls people back.</summary>
        public void SeasonTick(long day)
        {
            Sync();
            if (Salaried)
            {
                var job = P.job;
                var rival = Saboteur();
                if (rival != null && sim.Rng.Chance(0.25f))
                {
                    job.performance = MathUtil.Clamp100(job.performance - 4f);
                    S.sabotaged++;
                    sim.Log(LogKind.Career, "Alguém contou à chefia uma versão ruim do seu trabalho. Você desconfia de " + rival.firstName + ".", true);
                }
                if (S.remoteDays > 0 && job.performance < 40f && Style != "ausente")
                {
                    S.remoteDays = 0;
                    sim.Log(LogKind.Career, "Com o desempenho em queda, a chefia quer você no local todos os dias.", true);
                }
            }
            S.remoteSeason = 0;
            MaybeOffer(day);
        }

        // ------------------------------------------------------------------ pages and menus

        static string OddsWord(float odds) => odds >= 0.75f ? "chance alta" : odds >= 0.5f ? "boa chance" : odds >= 0.3f ? "chance média" : odds >= 0.12f ? "chance baixa" : "quase impossível";

        /// <summary>Rows of the career app about the people and the terms of the job.</summary>
        public void AddTo(UiPage page)
        {
            Sync();
            if (!Salaried) return;
            var boss = Boss();
            string style = Style;
            page.Header("O dia a dia");
            page.Row(boss != null ? "Chefe: " + boss.FullName : "Chefia", StyleName(style), StyleText(style));
            page.Stat("Clima com a equipe", Climate() / 100f);
            var rival = Saboteur();
            if (rival != null) page.Text(rival.firstName + " guarda mágoa de você, e isso aparece nas avaliações.");
            if (P.job.intern) page.Text("Estágio: meio período. Com o diploma, a vaga vira emprego em período integral.");

            if (HasOffer)
            {
                var biz = sim.GetBusiness(S.offer.businessId);
                page.Row("Proposta de " + biz.name, GameCalendar.Money(S.offer.pay), "Vale até " + GameCalendar.FormatDay(S.offer.untilDay) + ". Hoje você ganha " + GameCalendar.Money(sim.career.WeeklyGross(P)) + ".");
                page.Button("Aceitar a proposta", "Mesmo cargo em " + biz.name + ". Parte do caminho até a promoção recomeça.", () => { var r = AcceptOffer(); sim.Notify(r.message); return null; });
                bool can = CanNegotiate(out string why);
                page.Button("Levar a proposta à chefia", can ? "15 min · " + OddsWord(RaiseOdds("offer")) + " de cobrirem" : why, () => { var r = Negotiate("offer"); sim.Notify(r.message); return null; }, can);
            }

            if (RemoteCapable)
            {
                page.Row("Trabalho de casa", S.remoteDays == 0 ? "Não combinado" : S.remoteDays + (S.remoteDays == 1 ? " dia" : " dias") + " por semana",
                    S.remoteDays == 0 ? "Menos estresse, menos gente; rende conforme a sua disciplina e pesa nas promoções." : RemoteLabel(S.remoteDays) + ". Foco em casa: " + Math.Round(Focus() * 100) + "%.");
                if (IsRemoteDay(sim.Today))
                {
                    bool can = CanWorkFromHome(out string why);
                    page.Button("Trabalhar de casa", can ? "Cumprir o turno de hoje (" + sim.career.ShiftHours(P) + ")" : why, () => { var r = WorkFromHome(); sim.Notify(r.message); return null; }, can);
                }
                for (int d = S.remoteDays + 1; d <= MaxRemoteDays; d++)
                {
                    int days = d;
                    bool can = CanAskRemote(days, out string why);
                    page.Button("Pedir " + days + (days == 1 ? " dia" : " dias") + " em casa", can ? "10 min · " + OddsWord(RemoteOdds(days)) : why, () => { var r = AskRemote(days); sim.Notify(r.message); return null; }, can);
                }
                if (S.remoteDays > 0) page.Button("Voltar ao local todos os dias", "A chefia sempre aceita", () => { var r = AskRemote(0); sim.Notify(r.message); return null; });
            }
        }

        /// <summary>What can be said to the boss about pay and terms (menu of the workplace).</summary>
        public List<InteractionOption> BossOptions()
        {
            Sync();
            var list = new List<InteractionOption>();
            bool can = CanNegotiate(out string why);
            list.Add(new InteractionOption
            {
                id = "raise", label = "Pedir aumento pelo que você entrega", detail = can ? "15 min · " + OddsWord(RaiseOdds("merit")) : why, enabled = can,
                progressVerb = "Negociando", execute = () => Negotiate("merit")
            });
            if (HasOffer)
                list.Add(new InteractionOption
                {
                    id = "raise_offer", label = "Mostrar a proposta de " + sim.GetBusiness(S.offer.businessId).name, detail = can ? "15 min · " + OddsWord(RaiseOdds("offer")) + " de cobrirem" : why,
                    enabled = can, progressVerb = "Negociando", execute = () => Negotiate("offer")
                });
            else if (Salaried)
                list.Add(new InteractionOption
                {
                    id = "raise_bluff", label = "Dizer que tem uma proposta de fora", detail = can ? "15 min · " + OddsWord(RaiseOdds("bluff")) + " · se descobrirem, custa caro" : why,
                    enabled = can, progressVerb = "Negociando", execute = () => Negotiate("bluff")
                });
            if (RemoteCapable)
            {
                for (int d = S.remoteDays + 1; d <= MaxRemoteDays; d++)
                {
                    int days = d;
                    bool ok = CanAskRemote(days, out string no);
                    list.Add(new InteractionOption
                    {
                        id = "remote_" + days, label = "Pedir " + days + (days == 1 ? " dia" : " dias") + " por semana em casa", detail = ok ? "10 min · " + OddsWord(RemoteOdds(days)) : no,
                        enabled = ok, progressVerb = "Conversando", execute = () => AskRemote(days)
                    });
                }
                if (S.remoteDays > 0)
                    list.Add(new InteractionOption { id = "remote_0", label = "Voltar ao local todos os dias", detail = "A chefia sempre aceita", progressVerb = "Conversando", execute = () => AskRemote(0) });
            }
            return list;
        }
    }
}
