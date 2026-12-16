using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class JobOpening
    {
        public string businessId, professionId, title, placeName;
        public int level;
        public bool partTime, apprentice, eligible;
        public bool intern;              // taken before the diploma, half a day
        public string reason = "";
        public double salary;
        public string shiftId = "";      // "" = the profession's standard hours (or the student half day)
        public string shiftName = "";    // "Período integral", "Meio período", "Plantão noturno"...
        public string hours = "";        // "8h–17h", "sáb e dom, 10h–18h"
        public string area = "";         // professional family of the profession
        public bool freelance;           // self-employed: no employer and no interview
    }

    /// <summary>
    /// Generic professional engine. Every profession is data (requirements, levels, salaries, skill, attribute weights);
    /// hiring, shifts, reviews (once per season), promotions, dismissals and payroll are the same code for all of them,
    /// and for NPCs and the player alike. Ladders may fork into tracks (management or specialist), experience in
    /// related professions is partly reused, and working hours come from the profession's shift variants.
    /// </summary>
    public partial class CareerSystem
    {
        readonly Simulation sim;
        public CareerSystem(Simulation sim) { this.sim = sim; }

        public const int FullStart = 8 * 60, PartStart = 13 * 60, ShiftEnd = 17 * 60;

        public ProfessionDef Prof(CharacterState c) => c.job != null && sim.content.professions.TryGetValue(c.job.professionId, out var p) ? p : null;

        public LevelDef Level(CharacterState c)
        {
            var p = Prof(c);
            return p == null ? null : p.levels[Math.Min(c.job.level, p.levels.Count - 1)];
        }

        public string Title(CharacterState c)
        {
            var p = Prof(c);
            if (p == null) return c.retired ? "Aposentado" : "Sem emprego";
            return c.job.apprentice ? "Aprendiz (" + p.name + ")" : Level(c).title;
        }

        public bool IsManager(CharacterState c)
        {
            var l = Level(c);
            return l != null && (l.managerial || Prof(c).incomeModel == "owner");
        }

        /// <summary>Self-employed people who live off clients: they keep working hours and a ladder, but have no employer.</summary>
        public static bool IsFreelance(ProfessionDef prof) => prof != null && prof.selfEmployed && prof.incomeModel == "clients";

        ProfessionDef ByIncomeModel(string model)
        {
            foreach (var prof in sim.content.professionList) if (prof.incomeModel == model) return prof;
            return null;
        }

        /// <summary>Pay for a full week of work (paid once per season): the employer's salary, or what a freelancer expects from clients.</summary>
        public double WeeklyGross(CharacterState c)
        {
            var p = Prof(c);
            if (p == null || (p.selfEmployed && !IsFreelance(p))) return 0;
            var b = sim.GetBusiness(c.job.businessId);
            return Math.Round(NominalWage(c, Level(c).salary * c.job.raise) * PayFactor(c) * (b != null ? b.wageFactor : 1f));
        }

        /// <summary>The part of somebody's pay that comes from having risen above the first step of the profession.</summary>
        public double PayAboveEntry(CharacterState c)
        {
            var p = Prof(c);
            if (p == null || c.job == null || p.levels.Count == 0) return 0;
            float entry = p.levels[0].salary, now = Level(c).salary;
            return now > entry && now > 0 ? WeeklyGross(c) * (1.0 - entry / now) : 0;
        }

        public bool HasShiftJob(CharacterState c)
        {
            var p = Prof(c);
            return p != null && (!p.selfEmployed || IsFreelance(p));
        }

        // ------------------------------------------------------------------ working hours

        static ShiftDef FindShift(ProfessionDef prof, string shiftId)
        {
            if (prof == null || string.IsNullOrEmpty(shiftId)) return null;
            foreach (var s in prof.shifts) if (s.id == shiftId) return s;
            return null;
        }

        ShiftDef ShiftOf(CharacterState c) => c.job == null || c.job.partTime ? null : FindShift(Prof(c), c.job.shift);

        /// <summary>Start and end of the working day, in minutes. Students and apprentices work the afternoon half day.</summary>
        public void ShiftWindow(CharacterState c, out int start, out int end)
        {
            start = FullStart; end = ShiftEnd;
            var prof = Prof(c);
            if (prof == null) return;
            if (c.job.partTime) { start = PartStart; return; }
            var s = FindShift(prof, c.job.shift);
            start = (s != null ? s.start : prof.workStart) * 60;
            end = (s != null ? s.end : prof.workEnd) * 60;
        }

        /// <summary>A day that spans noon stops for lunch from 12:00 to 13:00.</summary>
        static bool HasLunch(int start, int end) => start < 12 * 60 && end > 13 * 60;

        public int ShiftStart(CharacterState c) { ShiftWindow(c, out int start, out _); return start; }

        public int ShiftMinutes(CharacterState c)
        {
            ShiftWindow(c, out int start, out int end);
            return end - start - (HasLunch(start, end) ? 60 : 0);
        }

        /// <summary>Share of the level salary this contract pays (half day, night premium, weekends only...).</summary>
        public float PayFactor(CharacterState c)
        {
            if (c.job == null) return 1f;
            if (c.job.partTime) return 0.5f;
            var s = ShiftOf(c);
            return s != null ? s.pay : 1f;
        }

        /// <summary>Part of the shift that falls inside a period of the day (the routine works period by period).</summary>
        public bool ShiftBlock(CharacterState c, DayPeriod period, out int startMin, out int endMin)
        {
            ShiftWindow(c, out int start, out int end);
            int from, to;
            switch (period)
            {
                case DayPeriod.Morning: from = 6 * 60; to = 12 * 60; break;
                case DayPeriod.Afternoon: from = HasLunch(start, end) ? 13 * 60 : 12 * 60; to = 18 * 60; break;
                case DayPeriod.Evening: from = 18 * 60; to = 22 * 60; break;
                default: from = 22 * 60; to = 24 * 60; break;
            }
            startMin = Math.Max(start, from);
            endMin = Math.Min(end, to);
            return endMin - startMin >= 30;
        }

        static string Hour(int minutes) => minutes % 60 == 0 ? (minutes / 60) + "h" : (minutes / 60) + "h" + (minutes % 60).ToString("00");

        static string HoursLabel(int startMin, int endMin, ShiftDef s)
        {
            string hours = Hour(startMin) + "–" + Hour(endMin);
            if (s == null || s.days.Count == 0) return hours;
            var names = new List<string>();
            foreach (int d in s.days) names.Add(GameCalendar.WeekdayName(d).ToLowerInvariant());
            string days = names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1)) + " e " + names[names.Count - 1];
            return days + ", " + hours;
        }

        /// <summary>"Período integral (8h–17h)", "Meio período (13h–17h)", "Plantão noturno (18h–24h)"...</summary>
        public string ShiftLabel(CharacterState c)
        {
            if (!HasShiftJob(c)) return "";
            ShiftWindow(c, out int start, out int end);
            var s = ShiftOf(c);
            string name = c.job.partTime ? "Meio período" : s != null ? s.name : "Período integral";
            return name + " (" + HoursLabel(start, end, s) + ")";
        }

        /// <summary>Hours only, e.g. "8h–17h" (for labels that already say it is a shift).</summary>
        public string ShiftHours(CharacterState c)
        {
            if (!HasShiftJob(c)) return "";
            ShiftWindow(c, out int start, out int end);
            return HoursLabel(start, end, ShiftOf(c));
        }

        /// <summary>A shift a basic-school student can keep: after class on weekdays, or weekends only.</summary>
        static bool FitsSchool(ShiftDef s)
        {
            if (s.days.Count == 0) return s.start >= 13;
            foreach (int d in s.days) if (d < 5 && s.start < 13) return false;
            return true;
        }

        /// <summary>A shift someone taking an evening course can keep: one that does not run during the classes.</summary>
        static bool FitsCourse(ShiftDef s)
        {
            if (s.start * 60 >= EducationSystem.CourseEnd || s.end * 60 <= EducationSystem.CourseStart) return true;
            foreach (int d in s.days) if (d < 5) return false;
            return s.days.Count > 0;
        }

        /// <summary>Whether a shift variant fits the worker's studies (basic school in the morning, courses in the evening).</summary>
        static bool FitsStudies(CharacterState c, ShiftDef s) =>
            (!c.education.InBasicSchool || FitsSchool(s)) && (!c.education.InCourse || FitsCourse(s));

        /// <summary>Shift ids the worker may choose now ("" = standard hours). More than one entry means there is a choice.</summary>
        public List<string> ShiftOptions(CharacterState c)
        {
            var list = new List<string> { "" };
            var prof = Prof(c);
            if (prof == null || !HasShiftJob(c) || c.job.apprentice) return list;
            foreach (var s in prof.shifts)
                if (FitsStudies(c, s)) list.Add(s.id);
            return list;
        }

        /// <summary>Label of one of <see cref="ShiftOptions"/> for the current job.</summary>
        public string ShiftOptionLabel(CharacterState c, string shiftId)
        {
            var prof = Prof(c);
            var s = FindShift(prof, shiftId);
            if (s != null) return s.name + " (" + HoursLabel(s.start * 60, s.end * 60, s) + ")";
            if (prof == null) return "";
            return c.education.InBasicSchool ? "Meio período (" + Hour(PartStart) + "–" + Hour(ShiftEnd) + ")" : "Período integral (" + Hour(prof.workStart * 60) + "–" + Hour(prof.workEnd * 60) + ")";
        }

        /// <summary>Changes the working hours of the current job to one of its shift variants ("" = standard).</summary>
        public bool SetShift(CharacterState c, string shiftId)
        {
            shiftId = shiftId ?? "";
            if (c.job == null || !ShiftOptions(c).Contains(shiftId)) return false;
            c.job.shift = shiftId;
            // Students on standard hours work the afternoon half day; a chosen variant has its own hours and pay.
            c.job.partTime = shiftId == "" && (c.job.apprentice || c.education.InBasicSchool);
            if (c == sim.Player) sim.Log(LogKind.Career, "Novo horário de trabalho: " + ShiftLabel(c) + ". Salário: " + GameCalendar.Money(WeeklyGross(c)) + " por semana.");
            return true;
        }

        // ------------------------------------------------------------------ ladders

        static int NextInTrack(ProfessionDef prof, int level)
        {
            for (int i = level + 1; i < prof.levels.Count; i++)
                if (prof.levels[i].track == prof.levels[level].track) return i;
            return -1;
        }

        static int FirstOfTrack(ProfessionDef prof, string track)
        {
            for (int i = 0; i < prof.levels.Count; i++)
                if (prof.levels[i].track == track) return i;
            return -1;
        }

        /// <summary>
        /// Roles that can follow a level: the next step of the same ladder and the first step of every track that
        /// branches from it (e.g. senior developer -> tech lead, or -> specialist). Empty at the top of a ladder.
        /// </summary>
        public List<int> NextLevels(ProfessionDef prof, int level)
        {
            var list = new List<int>();
            if (prof == null || level < 0 || level >= prof.levels.Count) return list;
            int same = NextInTrack(prof, level);
            if (same >= 0) list.Add(same);
            foreach (var track in prof.levels[level].branches)
            {
                int first = FirstOfTrack(prof, track);
                if (first >= 0 && !list.Contains(first)) list.Add(first);
            }
            return list;
        }

        /// <summary>The next role the worker is heading to: the chosen track at a fork, otherwise the same ladder. -1 at the top.</summary>
        public int PromotionTarget(CharacterState c)
        {
            var prof = Prof(c);
            if (prof == null) return -1;
            var options = NextLevels(prof, Math.Min(c.job.level, prof.levels.Count - 1));
            if (options.Count == 0) return -1;
            foreach (int i in options) if (prof.levels[i].track == c.job.path) return i;
            return options[0];
        }

        /// <summary>The player's career plan: which track to follow when the ladder forks.</summary>
        public void SetPath(CharacterState c, string track)
        {
            if (c.job != null) c.job.path = track ?? "";
        }

        /// <summary>Months of experience that count for a profession (a season of work counts three): its own plus a share of related professions.</summary>
        public float EffectiveExperience(CharacterState c, ProfessionDef prof)
        {
            float exp = c.experience.TryGetValue(prof.id, out var own) ? own : 0;
            foreach (var kv in prof.related)
                if (c.experience.TryGetValue(kv.Key, out var other)) exp += other * kv.Value;
            return exp;
        }

        // ------------------------------------------------------------------ hiring

        public bool CheckRequirements(CharacterState c, ProfessionDef prof, out string reason, out bool apprentice)
        {
            reason = "";
            apprentice = false;
            int age = c.AgeYears(sim.Today);
            if (age < prof.minAge)
            {
                if (prof.apprenticeAge > 0 && age >= prof.apprenticeAge) apprentice = true;
                else { reason = "Idade mínima: " + (prof.apprenticeAge > 0 ? prof.apprenticeAge : prof.minAge) + " anos"; return false; }
            }
            if (c == sim.Player && sim.crime.BarsProfession(prof, out string record)) { reason = record; return false; }
            if (age >= ForcedRetirementAge && !prof.selfEmployed) { reason = "Contratam até os " + (ForcedRetirementAge - 1) + " anos"; return false; }
            if (apprentice && !c.education.InBasicSchool) { reason = "Aprendiz precisa estar estudando"; return false; }
            if (c.education.level < prof.RequiredLevel && !apprentice)
            {
                reason = "Exige " + EducationSystem.LevelName(prof.RequiredLevel);
                return false;
            }
            if (prof.requiredCourse != "" && !c.education.completedCourses.Contains(prof.requiredCourse))
            {
                bool accepted = false;
                foreach (var alt in prof.altCourses) if (c.education.completedCourses.Contains(alt)) accepted = true;
                if (!accepted) { reason = "Exige " + sim.content.courses[prof.requiredCourse].name; return false; }
            }
            if (prof.requiredExperience > 0 && EffectiveExperience(c, prof) < prof.requiredExperience)
            {
                reason = "Exige " + GameCalendar.FormatMonths(prof.requiredExperience) + " de experiência na área";
                return false;
            }
            return true;
        }

        int CountInProfession(BusinessState b, string professionId)
        {
            int n = 0;
            foreach (var id in b.employeeIds)
            {
                var e = sim.GetCharacter(id);
                if (e?.job != null && e.job.professionId == professionId) n++;
            }
            return n;
        }

        public List<JobOpening> GetOpenings(CharacterState c, string placeId = null)
        {
            var list = new List<JobOpening>();
            long season = GameCalendar.SeasonIndex(sim.Today);
            foreach (var b in sim.state.businesses)
            {
                if (placeId != null && b.placeId != placeId) continue;
                var type = sim.content.TypeOf(b.placeId);
                if (type == null) continue;
                foreach (var slot in type.jobs)
                {
                    var prof = sim.content.professions[slot.profession];
                    if (prof.selfEmployed) continue;
                    if (c.job != null && c.job.businessId == b.id && c.job.professionId == prof.id) continue;
                    // A vacancy exists when a slot is free, or through normal turnover (scarcer when unemployment is high).
                    bool free = CountInProfession(b, prof.id) < sim.business.Slots(b, slot);
                    float turnover = 0.55f - sim.state.economy.unemployment * 2.2f;
                    if (!free && Rng.Hash01(season, Rng.StableHash(b.id + prof.id)) > turnover) continue;
                    AddOpenings(list, c, prof, b.id, b.name, b.placeId);
                }
            }
            // Working on one's own account needs no employer: these are listed once, outside any establishment.
            if (placeId == null)
                foreach (var prof in sim.content.professionList)
                    if (IsFreelance(prof) && (c.job == null || c.job.professionId != prof.id)) AddOpenings(list, c, prof, "", "Por conta própria", null);
            return list;
        }

        /// <summary>The standard contract of a vacancy and, for whoever qualifies, one entry per shift variant.</summary>
        void AddOpenings(List<JobOpening> list, CharacterState c, ProfessionDef prof, string businessId, string placeName, string placeId)
        {
            var o = new JobOpening { businessId = businessId, professionId = prof.id, placeName = placeName, area = prof.area, freelance = IsFreelance(prof) };
            o.eligible = CheckRequirements(c, prof, out o.reason, out o.apprentice);
            // A student of the course the profession asks for can start before the diploma, as an intern.
            if (!o.eligible && !o.apprentice)
            {
                if (sim.work.CanIntern(c, prof, out string internReason)) { o.eligible = true; o.intern = true; o.reason = ""; }
                else if (internReason != "") o.reason = internReason;
            }
            o.partTime = o.apprentice || o.intern || c.education.InBasicSchool;
            o.level = o.apprentice || o.intern ? 0 : StartLevel(c, prof);
            o.title = o.apprentice ? "Aprendiz (" + prof.name + ")" : o.intern ? "Estágio (" + prof.name + ")" : prof.levels[o.level].title;
            o.salary = Math.Round(sim.economy.Wage(prof.levels[o.level].salary) * (o.partTime ? 0.5 : 1.0));
            o.shiftName = o.partTime ? "Meio período" : "Período integral";
            o.hours = o.partTime ? Hour(PartStart) + "–" + Hour(ShiftEnd) : Hour(prof.workStart * 60) + "–" + Hour(prof.workEnd * 60);
            // A job is held in the town one lives in: the coach to another city takes hours each way, every day.
            string town = sim.world.DistrictOf(placeId), home = sim.world.DistrictOf(c.homePlaceId);
            if (o.eligible && town != null && home != null && town != home)
            {
                o.eligible = false;
                o.reason = "Fica em " + sim.travel.DistrictName(town) + ": mude-se para lá para trabalhar";
            }
            if (o.eligible && sim.state.meta.cooldowns.TryGetValue(CooldownKey(o), out long until) && until > sim.Today)
            {
                o.eligible = false;
                o.reason = "Tente novamente em " + (until - sim.Today) + " dias";
            }
            list.Add(o);
            if (!o.eligible || o.apprentice || o.intern) return;
            foreach (var s in prof.shifts)
            {
                if (!FitsStudies(c, s)) continue;
                list.Add(new JobOpening
                {
                    businessId = businessId, professionId = prof.id, placeName = placeName, area = prof.area, freelance = o.freelance,
                    eligible = true, level = o.level, title = o.title, shiftId = s.id, shiftName = s.name,
                    hours = HoursLabel(s.start * 60, s.end * 60, s),
                    salary = Math.Round(sim.economy.Wage(prof.levels[o.level].salary) * s.pay)
                });
            }
        }

        static string CooldownKey(JobOpening o) => "apply:" + o.businessId + ":" + o.professionId;

        /// <summary>
        /// Experienced candidates may start above the entry level of the main ladder (never directly in a managerial role).
        /// Experience in related professions counts in part, which is what makes lateral moves worthwhile.
        /// </summary>
        public int StartLevel(CharacterState c, ProfessionDef prof)
        {
            float exp = EffectiveExperience(c, prof);
            float skill = c.Skill(prof.mainSkill);
            int level = 0;
            for (int i = NextInTrack(prof, 0); i >= 0; i = NextInTrack(prof, i))
            {
                var l = prof.levels[i];
                if (l.managerial || exp < l.minExperience || skill < l.minSkill) break;
                level = i;
            }
            return level;
        }

        public float WeightedAttributes(CharacterState c, ProfessionDef prof)
        {
            float sum = 0, w = 0;
            foreach (var kv in prof.weights) { sum += c.attr.Get(kv.Key) * kv.Value; w += kv.Value; }
            return w > 0 ? sum / w : 50;
        }

        public float InterviewScore(CharacterState c, ProfessionDef prof) =>
            30 + c.attr.communication * 0.25f + c.attr.charisma * 0.2f + c.Skill(prof.mainSkill) * 0.3f + c.attr.reputation * 0.15f
            + c.attr.discipline * 0.1f + WeightedAttributes(c, prof) * 0.2f - sim.state.economy.unemployment * 60f
            + Math.Min(8f, EffectiveExperience(c, prof) / 6f);

        /// <summary>Days before the player may apply again to the same vacancy after a rejected interview.</summary>
        public const int ReapplyDays = GameCalendar.DaysPerSeason;
        /// <summary>Days between two requests for a raise (half a year).</summary>
        public const int RaiseCooldownDays = GameCalendar.DaysPerYear / 2;

        /// <summary>The player applies: a one-hour interview whose outcome depends on attributes, skill and the job market.</summary>
        public ActionResult Apply(JobOpening o)
        {
            var p = sim.Player;
            var prof = sim.content.professions[o.professionId];
            if (!o.eligible) return ActionResult.Fail(o.reason);
            sim.time.Advance(60);
            if (o.freelance)
            {
                // No interview: the first hour goes into getting organized and spreading the word.
                Hire(p, null, prof, o.level, o.partTime, false, o.shiftId);
                string started = "Você começou a trabalhar por conta própria como " + o.title + " (em torno de " + GameCalendar.Money(WeeklyGross(p)) + " por semana, conforme o movimento).";
                sim.Log(LogKind.Career, started, true);
                return ActionResult.Ok(started);
            }
            float score = InterviewScore(p, prof) + sim.Rng.Noise(12) + sim.bonds.ReferralBonus(o.businessId);
            if (o.apprentice) score += 10;
            if (score >= prof.difficulty + 15)
            {
                Hire(p, sim.GetBusiness(o.businessId), prof, o.level, o.partTime, o.apprentice, o.shiftId);
                p.job.intern = o.intern;
                p.needs.Add("happiness", 12);
                string msg = "Contratado! Você agora é " + o.title + " em " + o.placeName + " (" + GameCalendar.Money(o.salary) + " por semana, " + ShiftLabel(p).ToLowerInvariant() + ").";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            sim.state.meta.cooldowns[CooldownKey(o)] = sim.Today + ReapplyDays;
            p.needs.Add("happiness", -5);
            p.attr.Add("communication", 0.4f);
            string fail = "Não foi dessa vez: " + o.placeName + " escolheu outro candidato para " + o.title + ".";
            sim.Log(LogKind.Career, fail);
            return ActionResult.Fail(fail);
        }

        // ------------------------------------------------------------------ the interview, question by question

        public const int InterviewQuestions = 3;
        /// <summary>What chance is left in an interview that was answered (the instant one swings four times as much).</summary>
        public const float InterviewNoise = 3f;

        /// <summary>
        /// The player applies and sits the interview: a few questions (events of context "interview") whose answers add to
        /// or take from the score that attributes, skill and the job market already give. Who interviews matters: the same
        /// answer lands differently with a kind manager and with a demanding one. Without questions to ask, or for
        /// self-employed work, it falls back to <see cref="Apply"/>.
        /// </summary>
        public ActionResult Interview(JobOpening o)
        {
            if (o == null) return ActionResult.Fail("Vaga indisponível.");
            if (!o.eligible || o.freelance || sim.events.HasPending || sim.state.events.interview != null) return Apply(o);
            var prof = sim.content.professions[o.professionId];
            var st = new InterviewState
            {
                businessId = o.businessId ?? "", professionId = o.professionId, title = o.title, placeName = o.placeName, shiftId = o.shiftId,
                level = o.level, partTime = o.partTime, apprentice = o.apprentice, intern = o.intern, salary = o.salary, cooldownKey = CooldownKey(o),
                npcId = Interviewer(sim.GetBusiness(o.businessId)),
                points = sim.bonds.ReferralBonus(o.businessId)   // somebody who works there put in a word
            };
            var referrer = sim.bonds.Referrer(o.businessId);
            sim.state.events.interview = st;
            if (PickQuestion(st, prof) == null) { sim.state.events.interview = null; return Apply(o); }
            sim.time.Advance(60);
            if (sim.events.HasPending || sim.state.meta.gameOver) { sim.state.events.interview = null; return ActionResult.Fail("A entrevista foi interrompida."); }
            AskNext();
            return ActionResult.Ok("Entrevista para " + o.title + " em " + o.placeName + "."
                + (referrer != null ? " " + referrer.firstName + " falou bem de você: a conversa já começa a seu favor." : ""));
        }

        /// <summary>Whoever runs the place talks to the candidates: the highest-ranking employee, a manager when there is one.</summary>
        string Interviewer(BusinessState b)
        {
            if (b == null) return "";
            CharacterState best = null;
            int bestRank = -1;
            foreach (var id in b.employeeIds)
            {
                var c = sim.GetCharacter(id);
                if (c == null || !c.alive || c == sim.Player || c.job == null) continue;
                int rank = c.job.level + (IsManager(c) ? 10 : 0);
                if (rank > bestRank) { bestRank = rank; best = c; }
            }
            return best != null ? best.id : "";
        }

        /// <summary>Professional family of the vacancy being interviewed for ("" when there is no interview).</summary>
        public string InterviewArea
        {
            get
            {
                var st = sim.state.events.interview;
                return st != null && sim.content.professions.TryGetValue(st.professionId, out var prof) ? prof.area : "";
            }
        }

        EventDef PickQuestion(InterviewState st, ProfessionDef prof)
        {
            var pool = new List<EventDef>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != "interview" || st.used.Contains(ev.id) || ev.choices.Count < 2) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                pool.Add(ev);
                total += Math.Max(0.01f, ev.weight);
            }
            if (pool.Count == 0) return null;
            float r = sim.Rng.Value() * total;
            foreach (var ev in pool) { r -= Math.Max(0.01f, ev.weight); if (r <= 0) return ev; }
            return pool[pool.Count - 1];
        }

        bool AskNext()
        {
            var st = sim.state.events.interview;
            if (st == null || !sim.content.professions.TryGetValue(st.professionId, out var prof)) return false;
            var q = PickQuestion(st, prof);
            if (q == null) return false;
            st.used.Add(q.id);
            sim.events.Ask(q, st.npcId);
            return true;
        }

        /// <summary>Effect "interview": points on the score (key ""), or percent on top of the offer (key "raise").</summary>
        public void InterviewEffect(string key, float value)
        {
            var st = sim.state.events.interview;
            if (st == null) return;
            if (key == "raise") st.raise = MathUtil.Clamp(st.raise + value, 0f, 15f);
            else st.points = MathUtil.Clamp(st.points + value, -24f, 24f);
        }

        /// <summary>An interview question was answered: the next one comes, or the verdict. Returns what to tell the player.</summary>
        public string AfterInterviewAnswer()
        {
            var st = sim.state.events.interview;
            if (st == null) return "";
            st.asked++;
            if (st.asked < InterviewQuestions && !sim.state.meta.gameOver && AskNext()) return "";
            sim.state.events.interview = null;
            var p = sim.Player;
            if (!sim.content.professions.TryGetValue(st.professionId, out var prof) || sim.state.meta.gameOver) return "";
            var b = sim.GetBusiness(st.businessId);
            float score = InterviewScore(p, prof) + st.points + sim.Rng.Noise(InterviewNoise) + (st.apprentice ? 10 : 0);
            if (b != null && score >= prof.difficulty + 15)
            {
                Hire(p, b, prof, st.level, st.partTime, st.apprentice, st.shiftId);
                p.job.intern = st.intern;
                if (st.raise > 0) { p.job.raise = Math.Min(RaiseCap, p.job.raise * (1f + st.raise / 100f)); StampPay(p); }
                p.needs.Add("happiness", 12);
                string msg = "Contratado! Você agora é " + st.title + " em " + st.placeName + " (" + GameCalendar.Money(WeeklyGross(p)) + " por semana, " + ShiftLabel(p).ToLowerInvariant() + ").";
                sim.Log(LogKind.Career, msg, true);
                return msg;
            }
            sim.state.meta.cooldowns[st.cooldownKey] = sim.Today + ReapplyDays;
            p.needs.Add("happiness", -5);
            p.attr.Add("communication", 0.4f);
            string fail = "Não foi dessa vez: " + st.placeName + " escolheu outro candidato para " + st.title + ".";
            sim.Log(LogKind.Career, fail);
            return fail;
        }

        public void Hire(CharacterState c, BusinessState b, ProfessionDef prof, int level, bool partTime, bool apprentice, string shift = "")
        {
            if (c.job != null) Leave(c);
            if (FindShift(prof, shift) == null) shift = "";
            else partTime = false;   // a shift variant brings its own hours and pay
            c.job = new JobState { professionId = prof.id, level = level, businessId = b != null ? b.id : "", partTime = partTime, apprentice = apprentice, startDay = sim.Today, performance = 50, shift = shift };
            c.retired = false;
            if (b != null && !b.employeeIds.Contains(c.id)) b.employeeIds.Add(c.id);
            if (c == sim.Player) { sim.bonds.OnHired(b != null ? b.id : null); StampPay(c); }   // a new job writes the pay at today's index
        }

        void Leave(CharacterState c)
        {
            if (c.job == null) return;
            var b = sim.GetBusiness(c.job.businessId);
            b?.employeeIds.Remove(c.id);
            c.job = null;
        }

        public void Quit(CharacterState c)
        {
            if (c.job == null) return;
            string title = Title(c);
            Leave(c);
            if (c == sim.Player)
            {
                sim.Log(LogKind.Career, "Você pediu demissão do cargo de " + title + ".", true);
                sim.bonds.OnJobEnded(false);
            }
        }

        public const int RetirementAge = 60;        // the player may ask for the pension from this age
        public const int ForcedRetirementAge = 75;  // employers let employees go at this age

        public bool CanRetire(CharacterState c) => c.alive && !c.retired && c.AgeYears(sim.Today) >= RetirementAge;

        /// <summary>Stops working for good and starts receiving the public pension. Owning a business is not a job: it is kept.</summary>
        public void Retire(CharacterState c)
        {
            if (c.retired) return;
            string title = c.job != null ? Title(c) : "";
            Leave(c);
            c.retired = true;
            if (c != sim.Player) return;
            c.needs.Add("happiness", 8);
            c.needs.Add("stress", -15);
            sim.Log(LogKind.Career, (title != "" ? "Você se aposentou do cargo de " + title : "Você se aposentou")
                + ". A aposentadoria de " + GameCalendar.Money(sim.economy.Wage(sim.content.economy.pension)) + " cai toda semana.", true);
        }

        /// <summary>Old age catches up with the player too: employees are retired at 75, and whoever is out of work at 65 gets the pension.</summary>
        void PlayerRetirementCheck(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive || p.retired) return;
            int age = p.AgeYears(day);
            var prof = Prof(p);
            if (p.job == null ? age >= 65 : (age >= ForcedRetirementAge && prof != null && !prof.selfEmployed)) Retire(p);
        }

        public void Fire(CharacterState c, string reason)
        {
            if (c.job == null) return;
            string title = Title(c);
            Leave(c);
            if (c == sim.Player)
            {
                c.needs.Add("happiness", -15);
                c.needs.Add("stress", 15);
                c.attr.Add("reputation", -3);
                sim.Log(LogKind.Career, "Você foi demitido do cargo de " + title + ". " + reason, true);
                sim.bonds.OnJobEnded(true);
            }
        }

        /// <summary>After selling a business: the owner's occupation moves to another business they own, or ends.</summary>
        public void StopOwning(BusinessState b)
        {
            var p = sim.Player;
            if (p.job == null || p.job.businessId != b.id) return;
            var prof = Prof(p);
            if (prof == null || prof.incomeModel != "owner") return;
            Leave(p);
            var others = sim.business.OwnedBy(p.id);
            if (others.Count > 0) BecomeOwner(others[0]);
        }

        public void BecomeOwner(BusinessState b)
        {
            var p = sim.Player;
            var prof = ByIncomeModel("owner");
            if (prof == null) return;
            if (p.job == null || p.job.businessId == b.id)
            {
                Leave(p);
                p.job = new JobState { professionId = prof.id, businessId = b.id, startDay = sim.Today, performance = 60 };
            }
        }

        // ------------------------------------------------------------------ shifts

        public bool IsWorkday(long day) => GameCalendar.Weekday(day) < 5;

        /// <summary>Days of the week this worker is expected at work (Monday to Friday unless the shift says otherwise).</summary>
        public bool IsWorkday(CharacterState c, long day)
        {
            var s = ShiftOf(c);
            return s != null && s.days.Count > 0 ? s.days.Contains(GameCalendar.Weekday(day)) : IsWorkday(day);
        }

        public bool CanWorkNow(out string reason)
        {
            reason = "";
            var p = sim.Player;
            if (!HasShiftJob(p)) { reason = "Você não trabalha aqui"; return false; }
            if (!IsWorkday(p, sim.Today)) { reason = "Hoje não é dia de expediente"; return false; }
            if (p.job.workedToday) { reason = "Você já cumpriu o turno de hoje"; return false; }
            int mod = GameCalendar.MinuteOfDay(sim.Now);
            ShiftWindow(p, out int shiftStart, out int shiftEnd);
            if (mod < 5 * 60) { reason = "Ainda é madrugada"; return false; }
            if (mod < shiftStart - 8 * 60) { reason = "Seu turno começa às " + Hour(shiftStart); return false; }
            if (mod > shiftEnd - ShiftMinutes(p) * 0.6f) { reason = "Tarde demais para começar o turno"; return false; }
            if (p.needs.energy < 10) { reason = "Você está exausto"; return false; }
            return true;
        }

        /// <summary>Routine/skip path: works for the given minutes inside the shift window.</summary>
        public void WorkBlock(int minutes, bool manual = false)
        {
            var p = sim.Player;
            var prof = Prof(p);
            if (prof == null || minutes <= 0) return;
            var act = sim.content.activities["work_shift"];
            // Presence is noted before the clock moves: a shift that runs until midnight closes its day inside the advance.
            p.job.minutesToday += minutes;
            if (p.job.minutesToday >= ShiftMinutes(p) * 0.6f) p.job.workedToday = true;
            sim.time.Advance(minutes, act);
            float h = minutes / 60f;
            p.AddSkill(prof.mainSkill, (manual ? 0.02f : 0.013f) * h * GameCalendar.LifePace);
            p.attr.Add("discipline", 0.004f * h * GameCalendar.LifePace);
        }

        /// <summary>Manual path: the player goes to work now and stays until the end of the shift. Triggers a work decision.</summary>
        public ActionResult WorkNow()
        {
            if (!CanWorkNow(out string reason)) return ActionResult.Fail(reason);
            var p = sim.Player;
            long dayStart = sim.Today * GameCalendar.MinutesPerDay;
            ShiftWindow(p, out int shiftStart, out int shiftEnd);
            long start = dayStart + shiftStart;
            if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), sim.content.activities["rest"]);
            if (HasLunch(shiftStart, shiftEnd))
            {
                long noon = dayStart + 12 * 60;
                if (sim.Now < noon)
                {
                    WorkBlock((int)(noon - sim.Now), true);
                    sim.activities.Meal(p, true);
                    long one = dayStart + 13 * 60;
                    if (sim.Now < one) sim.time.Advance((int)(one - sim.Now), sim.content.activities["rest"]);
                }
            }
            else if (shiftEnd - shiftStart >= 7 * 60)
            {
                // Long shifts away from lunchtime (evenings, nights) stop for a quick meal halfway through.
                long half = dayStart + (shiftStart + shiftEnd) / 2;
                if (sim.Now < half) { WorkBlock((int)(half - sim.Now), true); sim.activities.Meal(p, true); }
            }
            long end = dayStart + shiftEnd;
            if (sim.Now < end && sim.Today * GameCalendar.MinutesPerDay == dayStart) WorkBlock((int)(end - sim.Now), true);
            if (p.job != null)
            {
                p.job.weekManual++;
                p.job.performance = MathUtil.Clamp100(p.job.performance + 0.6f);
                sim.work.OnShift();
            }
            sim.events.TriggerContext(IsManager(p) ? "manager" : "work");
            return ActionResult.Ok("Turno concluído.");
        }

        /// <summary>Managers and owners: a two-hour management session with a strategic decision.</summary>
        public ActionResult Manage()
        {
            var p = sim.Player;
            if (!IsManager(p)) return ActionResult.Fail("Disponível para cargos de gestão");
            sim.time.Advance(120, sim.content.activities["work_shift"]);
            p.AddSkill("gestao", 0.5f * GameCalendar.LifePace);
            if (p.job != null) { p.job.weekManual++; p.job.mode = WorkMode.Managerial; }
            if (!sim.events.TriggerContext("manager")) return ActionResult.Ok("Reunião de gestão concluída sem novidades.");
            return ActionResult.Ok("Reunião de gestão concluída.");
        }

        /// <summary>The most negotiated raises can add up to, over the pay of the level.</summary>
        public const float RaiseCap = 1.8f;

        /// <summary>Effect "raise": a percent on top of the current pay, from an event (a negotiation, a counter-offer).</summary>
        public void GrantRaise(float percent)
        {
            var p = sim.Player;
            if (percent <= 0 || !HasShiftJob(p) || IsFreelance(Prof(p))) return;
            float before = p.job.raise;
            p.job.raise = Math.Min(RaiseCap, p.job.raise * (1f + percent / 100f));
            if (p.job.raise > before) StampPay(p);
            if (p.job.raise > before)
                sim.Log(LogKind.Career, "Seu salário passou para " + GameCalendar.Money(WeeklyGross(p)) + ".", true);
        }

        public ActionResult AskRaise()
        {
            var p = sim.Player;
            if (!HasShiftJob(p)) return ActionResult.Fail("Você não tem um emprego");
            // Who the boss is, how the team sees the player and what is on the table all weigh: see WorkLifeSystem.
            return sim.work.Negotiate("merit");
        }

        public void DayEnd(long day)
        {
            var p = sim.Player;
            if (p?.job == null || !p.alive) return;
            if (HasShiftJob(p) && IsWorkday(p, day))
            {
                p.job.weekWorkdays++;
                if (p.job.workedToday) p.job.weekWorked++;
            }
            sim.work.DayEnd(day, p.job.workedToday);
            p.job.workedToday = false;
            p.job.minutesToday = 0;
        }

        // ------------------------------------------------------------------ once per season (weekly pay)

        /// <summary>
        /// Weekly payroll, run when a season starts. Pay is one week of salary; the career clock (experience, time in the
        /// level, reviews and promotions) advances by <see cref="GameCalendar.MonthsPerSeason"/> months, so careers keep
        /// their pace per year of age.
        /// </summary>
        public void Payroll(long day)
        {
            PlayerRetirementCheck(day);
            var chars = sim.state.characters;
            for (int i = 0; i < chars.Count; i++)
            {
                var c = chars[i];
                if (!c.alive || c.job == null) continue;
                var prof = Prof(c);
                if (prof == null) { c.job = null; continue; }
                if (prof.selfEmployed && !IsFreelance(prof)) { SelfEmployedSeason(c, prof); continue; }
                bool isPlayer = c == sim.Player;
                bool freelance = IsFreelance(prof);
                var biz = freelance ? null : sim.GetBusiness(c.job.businessId);
                float ratio = isPlayer ? (c.job.weekWorkdays > 0 ? c.job.weekWorked / (float)c.job.weekWorkdays : 1f) : 0.97f;
                double gross = Math.Round(WeeklyGross(c) * ratio);
                double paid = 0;
                if (freelance) paid = FreelanceIncome(c, prof, gross);
                else if (biz != null && gross > 0)
                {
                    double tax = sim.economy.IncomeTax(gross);
                    var bacc = sim.GetAccount(biz.accountId);
                    if (bacc.balance >= gross)
                    {
                        sim.economy.Transfer(biz.accountId, c.accountId, gross - tax, "Salário: " + biz.name);
                        sim.economy.Transfer(biz.accountId, sim.state.economy.treasuryAccountId, tax, "Imposto sobre a renda");
                        paid = gross - tax;
                    }
                    else
                    {
                        paid = sim.economy.TransferUpTo(biz.accountId, c.accountId, gross - tax, "Salário parcial: " + biz.name);
                    }
                    biz.weekCosts += paid + (paid >= gross - tax ? tax : 0);
                    if (paid < gross - tax - 1)
                    {
                        // The employer cannot make payroll: it lets people go.
                        if (isPlayer) sim.Log(LogKind.Career, biz.name + " está em crise e atrasou parte do seu salário.", true);
                        if (!isPlayer || c.job.performance < 60) { Fire(c, "A empresa cortou custos."); continue; }
                    }
                }
                c.job.lastPay = paid;
                if (isPlayer) sim.economy.NoteEarned(paid);
                // Experience is counted in full-time months: a part-time or apprentice season is worth half.
                float months = ratio * Math.Min(1f, PayFactor(c)) * GameCalendar.MonthsPerSeason;
                c.experience[prof.id] = (c.experience.TryGetValue(prof.id, out var ex) ? ex : 0) + months;
                c.job.monthsInLevel += months;
                if (isPlayer)
                {
                    if (paid > 0) sim.Log(LogKind.Money, (freelance ? "Recebido dos clientes: " : "Salário recebido: ") + GameCalendar.Money(paid) + " (" + Title(c) + ").");
                    ReviewPlayer(c, prof, biz, ratio);
                }
                else ReviewNpc(c, prof);
                if (c.job != null) { c.job.weekWorked = 0; c.job.weekWorkdays = 0; c.job.weekManual = 0; }
            }
        }

        /// <summary>
        /// A freelancer's week: what the clients paid depends on the days worked, on the quality of the work and on how
        /// the economy is doing. The money comes from the rest of the city (world account); income tax goes to the treasury.
        /// </summary>
        double FreelanceIncome(CharacterState c, ProfessionDef prof, double fullWeek)
        {
            var eco = sim.state.economy;
            float demand = (eco.phase == 2 ? 0.8f : eco.phase == 0 ? 1.1f : 1f) * sim.Rng.Range(0.8f, 1.2f) * (0.6f + c.job.performance / 125f);
            double gross = Math.Round(fullWeek * demand);
            if (gross <= 0) return 0;
            double tax = sim.economy.IncomeTax(gross);
            sim.economy.Transfer(eco.worldAccountId, c.accountId, gross - tax, "Clientes: " + prof.name);
            sim.economy.Transfer(eco.worldAccountId, eco.treasuryAccountId, tax, "Imposto sobre a renda");
            return gross - tax;
        }

        void ReviewPlayer(CharacterState c, ProfessionDef prof, BusinessState biz, float ratio)
        {
            var job = c.job;
            bool hasBoss = !IsFreelance(prof);
            int age = c.AgeYears(sim.Today);
            // Contract changes as the worker grows up / leaves school.
            if (job.apprentice && age >= prof.minAge)
            {
                job.apprentice = false;
                sim.Log(LogKind.Career, "Seu contrato de aprendiz terminou e você foi efetivado como " + Level(c).title + ".", true);
            }
            if (job.intern && !sim.work.InternSeason(c, prof)) return;
            if (job.partTime && !job.apprentice && !job.intern && !c.education.InBasicSchool)
            {
                job.partTime = false;
                sim.Log(LogKind.Career, "Você passou a trabalhar em período integral. Novo salário: " + GameCalendar.Money(WeeklyGross(c)) + ".", true);
            }

            float target = 22 + WeightedAttributes(c, prof) * 0.4f + c.Skill(prof.mainSkill) * 0.3f + (c.needs.energy - 50) * 0.1f
                           - c.needs.stress * 0.1f + Math.Min(15, job.weekManual * 3) + (ratio - 0.9f) * 60f + sim.work.ReviewBonus();
            // A season's review weighs as much as three monthly ones did.
            job.performance = MathUtil.Clamp100(MathUtil.Lerp(job.performance, target, GameCalendar.PerSeason(0.4f)) + sim.Rng.Noise(4));

            if (!hasBoss) { TryPromoteSeason(c, prof, null, true); return; }   // nobody to warn or dismiss a freelancer
            if (job.weekWorkdays >= 5 && ratio < 0.6f)
            {
                job.warnings++;
                sim.Log(LogKind.Career, "Advertência por faltas no trabalho (" + job.warnings + "/2).", true);
            }
            else if (job.performance < sim.work.WarnLine())
            {
                job.warnings++;
                sim.Log(LogKind.Career, "Advertência por baixo desempenho (" + job.warnings + "/2).", true);
            }
            else if (job.performance > 55 && job.warnings > 0 && job.monthsInLevel > 3) job.warnings = 0;

            if (job.warnings >= 2) { Fire(c, "Advertências acumuladas."); return; }
            if (sim.state.economy.phase == 2 && job.performance < 45 && sim.Rng.Chance(GameCalendar.PerSeason(sim.state.economy.unemployment * 0.35f)))
            {
                Fire(c, "Corte de pessoal por causa da recessão.");
                return;
            }
            TryPromoteSeason(c, prof, biz, true);
        }

        /// <summary>A season gives a promotion the same chances three monthly reviews used to.</summary>
        void TryPromoteSeason(CharacterState c, ProfessionDef prof, BusinessState biz, bool isPlayer)
        {
            for (int m = 0; m < GameCalendar.MonthsPerSeason && c.job != null; m++)
            {
                int level = c.job.level;
                TryPromote(c, prof, biz, isPlayer);
                if (c.job.level != level) return;
            }
        }

        void TryPromote(CharacterState c, ProfessionDef prof, BusinessState biz, bool isPlayer)
        {
            var job = c.job;
            if (job.apprentice || job.partTime) return;
            int target = PromotionTarget(c);
            if (target < 0) return;
            var next = prof.levels[target];
            float exp = EffectiveExperience(c, prof);
            if (exp < next.minExperience || c.Skill(prof.mainSkill) < next.minSkill || job.performance < 60) return;
            // Leadership seats are scarce: they take longer to open up than technical steps.
            if (job.monthsInLevel < (next.managerial ? 24 : 12)) return;
            float chance = (next.managerial ? 0.05f : 0.10f) + (job.performance - 60) / 200f;
            CharacterState incumbent = null;
            if (next.managerial && biz != null)
            {
                foreach (var id in biz.employeeIds)
                {
                    var o = sim.GetCharacter(id);
                    if (o != null && o != c && o.job != null && o.job.professionId == prof.id && o.job.level == target) incumbent = o;
                }
                if (incumbent != null) chance *= 0.3f;
            }
            if (isPlayer) chance *= sim.work.PromotionFactor();
            if (!sim.Rng.Chance(chance)) return;
            if (incumbent != null)
            {
                int up = NextInTrack(prof, incumbent.job.level);
                if (up >= 0) incumbent.job.level = up; // moves up, freeing the seat
            }
            job.level = target;
            job.monthsInLevel = 0;
            if (isPlayer)
            {
                StampPay(c);   // a promotion writes the pay at today's index
                c.attr.Add("reputation", 3);
                c.needs.Add("happiness", 12);
                sim.Log(LogKind.Career, "Promoção! Você agora é " + next.title + ", com salário de " + GameCalendar.Money(WeeklyGross(c)) + " por semana.", true);
            }
        }

        /// <summary>A neighbour's season at work: three monthly reviews (performance, skill, a chance of promotion).</summary>
        void ReviewNpc(CharacterState c, ProfessionDef prof)
        {
            for (int m = 0; m < GameCalendar.MonthsPerSeason && c.job != null; m++) ReviewNpcMonth(c, prof);
        }

        void ReviewNpcMonth(CharacterState c, ProfessionDef prof)
        {
            var job = c.job;
            float target = 35 + WeightedAttributes(c, prof) * 0.35f + c.personality.diligence * 25f;
            job.performance = MathUtil.Clamp100(MathUtil.Lerp(job.performance, target, 0.3f) + sim.Rng.Noise(5));
            c.AddSkill(prof.mainSkill, 0.8f);
            int nextLevel = NpcTarget(c, prof);
            if (nextLevel >= 0)
            {
                var next = prof.levels[nextLevel];
                float exp = EffectiveExperience(c, prof);
                bool seatFree = !next.managerial || !SeatTaken(sim.GetBusiness(job.businessId), prof, nextLevel, c);
                if (seatFree && exp >= next.minExperience && job.monthsInLevel >= (next.managerial ? 24 : 12) && job.performance > 55 && sim.Rng.Chance(0.03f + c.personality.ambition * 0.04f))
                {
                    job.level = nextLevel;
                    job.monthsInLevel = 0;
                    sim.npcs.Notable(c, "foi promovido(a) a " + next.title);
                }
            }
        }

        /// <summary>
        /// Where a neighbour's career goes at a fork: the ambitious aim for the leadership seat while it is free,
        /// the others (or whoever finds the seat taken) follow the specialist track.
        /// </summary>
        int NpcTarget(CharacterState c, ProfessionDef prof)
        {
            var options = NextLevels(prof, Math.Min(c.job.level, prof.levels.Count - 1));
            if (options.Count == 0) return -1;
            if (options.Count == 1) return options[0];
            var main = prof.levels[options[0]];
            bool lead = !main.managerial || (c.personality.ambition >= 0.55f && !SeatTaken(sim.GetBusiness(c.job.businessId), prof, options[0], c));
            return lead ? options[0] : options[1];
        }

        /// <summary>True when someone else at the business already holds that level (or a higher one of the same ladder) of the profession.</summary>
        bool SeatTaken(BusinessState biz, ProfessionDef prof, int level, CharacterState except)
        {
            if (biz == null) return false;
            string track = prof.levels[level].track;
            foreach (var id in biz.employeeIds)
            {
                var o = sim.GetCharacter(id);
                if (o == null || o == except || o.job == null || o.job.professionId != prof.id) continue;
                int held = Math.Min(o.job.level, prof.levels.Count - 1);
                if (held >= level && prof.levels[held].track == track) return true;
            }
            return false;
        }

        void SelfEmployedSeason(CharacterState c, ProfessionDef prof)
        {
            if (c != sim.Player) return;
            if (prof.incomeModel == "followers")
            {
                float followers = sim.state.meta.Stat("followers");
                int level = 0;
                for (int i = 0; i < prof.levels.Count; i++) if (followers >= prof.levels[i].minExperience * 1000f) level = i;
                c.job.level = level;
                double income = Math.Round(followers * AdIncomePerFollower * sim.state.economy.priceIndex);
                if (income > 0 && sim.economy.Transfer(sim.state.economy.worldAccountId, c.accountId, income, "Publicidade"))
                {
                    sim.economy.NoteEarned(income);
                    sim.Log(LogKind.Money, "Receita de publicidade nas redes: " + GameCalendar.Money(income) + ".");
                }
                c.job.lastPay = income;
                c.experience[prof.id] = (c.experience.TryGetValue(prof.id, out var ex) ? ex : 0) + GameCalendar.MonthsPerSeason;
            }
            else if (prof.incomeModel == "owner")
            {
                double worth = sim.economy.NetWorth(c);
                int level = 0;
                for (int i = 0; i < prof.levels.Count; i++) if (worth >= prof.levels[i].salary) level = i;
                c.job.level = level; // for owners, "salary" in data is the net-worth threshold of each title
                c.experience[prof.id] = (c.experience.TryGetValue(prof.id, out var ex) ? ex : 0) + GameCalendar.MonthsPerSeason;
                if (sim.business.OwnedBy(c.id).Count == 0) c.job = null;
            }
        }

        /// <summary>Weekly advertising income per follower (at price index 1).</summary>
        public const double AdIncomePerFollower = 0.0075;

        /// <summary>Called when the player's follower count changes: becoming an influencer is automatic and data-driven.</summary>
        public void UpdateInfluencer()
        {
            var p = sim.Player;
            var prof = ByIncomeModel("followers");
            if (p.job != null || prof == null) return;
            if (sim.state.meta.Stat("followers") >= prof.levels[0].minExperience * 1000f && prof.levels[0].minExperience > 0 || sim.state.meta.Stat("followers") >= 1000)
            {
                p.job = new JobState { professionId = prof.id, businessId = "", startDay = sim.Today, performance = 60 };
                sim.Log(LogKind.Career, "Seu perfil cresceu: você agora é considerado influenciador e começa a receber por publicidade.", true);
            }
        }
    }
}
