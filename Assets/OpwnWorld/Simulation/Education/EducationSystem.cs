using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Basic school (9 years of primary + 3 of secondary), exams, report cards, and data-driven courses
    /// (college, technical courses, adult education) with tuition, scholarships and entrance exams.
    /// A school year is one game year: 20 school days (Monday to Friday of the four seasons). There is an exam on the
    /// last school day (Friday) of every season, and the report card closes the year on the Friday of Inverno.
    /// </summary>
    public class EducationSystem
    {
        readonly Simulation sim;
        public EducationSystem(Simulation sim) { this.sim = sim; }

        public const int ClassStart = 7 * 60, ClassEnd = 12 * 60;
        public const int CourseStart = 19 * 60, CourseEnd = 22 * 60;

        public static string LevelName(EducationLevel l)
        {
            switch (l)
            {
                case EducationLevel.Fundamental: return "Escola primária";
                case EducationLevel.Medio: return "Escola secundária";
                case EducationLevel.Superior: return "Universidade";
                default: return "Sem escolaridade";
            }
        }

        public static string StageName(string stage) => stage == "fundamental" ? "escola primária" : stage == "medio" ? "escola secundária" : "";

        /// <summary>School runs all year: with only 28 days a year, every weekday is a school day (no holiday season).</summary>
        public bool InTerm(long day) => true;

        /// <summary>School days in a school year (5 per season).</summary>
        public const int SchoolDaysPerYear = 5 * GameCalendar.SeasonsPerYear;

        /// <summary>
        /// How much more a school day teaches than in the former long year (180 school days a year then, 20 now),
        /// so a pupil reaches each grade with the same attributes as before.
        /// </summary>
        public const float SchoolPace = 180f / SchoolDaysPerYear;

        /// <summary>Evening course classes per month of course content (a season of 5 class days stands for 3 months).</summary>
        public const float CourseDaysPerMonth = 5f / GameCalendar.MonthsPerSeason;

        /// <summary>True on the Friday that closes a season: exam day.</summary>
        public static bool IsExamDay(long day) => GameCalendar.DayOfSeason(day) == 5;

        public bool IsSchoolDay(long day) => GameCalendar.Weekday(day) < 5 && InTerm(day);

        public string Describe(CharacterState c)
        {
            var e = c.education;
            if (e.InBasicSchool) return e.grade + "º ano da " + StageName(e.stage);
            if (e.InCourse) return sim.content.courses[e.courseId].name;
            return LevelName(e.level);
        }

        /// <summary>Knowledge gained per full school day. Hungry or exhausted students learn much less.</summary>
        public float LearnRate(CharacterState c)
        {
            float rate = 0.55f + c.attr.intelligence / 200f + c.attr.discipline / 400f;
            if (c.needs.energy < 25 || c.needs.satiety < 25) rate *= 0.6f;
            if (c.needs.stress > 80) rate *= 0.8f;
            rate *= 1f + sim.politics.Schools(sim.politics.TownOf(c)) * 0.08f;   // what the town decided to give its schools
            return rate;
        }

        // ------------------------------------------------------------------ basic school

        public bool CanAttendNow(out string reason)
        {
            reason = "";
            var p = sim.Player;
            if (!p.education.InBasicSchool) { reason = "Você não está matriculado"; return false; }
            if (!IsSchoolDay(sim.Today)) { reason = "Não há aula no fim de semana"; return false; }
            if (p.education.attendedToday) { reason = "Você já assistiu à aula de hoje"; return false; }
            int mod = GameCalendar.MinuteOfDay(sim.Now);
            if (mod < 5 * 60) { reason = "A escola ainda está fechada"; return false; }
            if (mod > 9 * 60 + 30) { reason = "A aula começou às 07:00 — tarde demais para entrar"; return false; }
            return true;
        }

        /// <summary>Attends class from now until 12:00 (waiting for 07:00 if early).</summary>
        public ActionResult AttendNow()
        {
            if (!CanAttendNow(out string reason)) return ActionResult.Fail(reason);
            if (sim.Player.needs.energy < 6) return ActionResult.Fail("Você está exausto demais para ir à aula.");
            long dayStart = sim.Today * GameCalendar.MinutesPerDay;
            if (sim.Now < dayStart + ClassStart) sim.time.Advance((int)(dayStart + ClassStart - sim.Now), sim.content.activities["rest"]);
            float before = sim.Player.education.knowledge;
            ClassBlock((int)(dayStart + ClassEnd - sim.Now));
            return ActionResult.Ok("Aula concluída. Aprendizado do dia: +" + (sim.Player.education.knowledge - before).ToString("0.0") + ".");
        }

        public void ClassBlock(int minutes)
        {
            if (minutes <= 0) return;
            var p = sim.Player;
            var e = p.education;
            float share = minutes / 300f;
            e.knowledge += LearnRate(p) * share;
            sim.time.Advance(minutes, sim.content.activities["attend_class"]);
            p.needs.Add("satiety", 22 * share);   // school lunch
            p.attr.Add("intelligence", 0.035f * share * SchoolPace);
            p.attr.Add("discipline", 0.02f * share * SchoolPace);
            p.attr.Add("communication", 0.012f * share * SchoolPace);
            if (minutes >= 180) e.attendedToday = true;
            sim.relationships.PassiveContact("classmate", 0.25f * SchoolPace);
        }

        /// <summary>Extra study (homework, library): counts towards the next exam while enrolled.</summary>
        public void OnStudy(CharacterState c, int minutes)
        {
            if (c != sim.Player) return;
            float factor = LearnRate(c) / 0.9f * (c.HasItem("livros") ? 1.12f : 1f);
            if (c.education.InBasicSchool) c.education.knowledge += 0.26f * (minutes / 60f) * factor;
        }

        public void DayEnd(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            var e = p.education;
            bool schoolDay = IsSchoolDay(day);
            if (e.InBasicSchool && schoolDay)
            {
                e.periodSchoolDays++;
                e.yearSchoolDays++;
                if (e.attendedToday) e.yearAttended++;
                // One exam per season, on its Friday; the year closes after the Inverno exam.
                if (IsExamDay(day)) RunExam(day);
                if (IsExamDay(day) && GameCalendar.SeasonOf(day) == GameCalendar.SeasonsPerYear) YearEnd(day);
            }
            if (e.InCourse && schoolDay)
            {
                e.weekSchoolDays++;
                if (e.courseAttendedToday) e.weekAttended++;
            }
            e.attendedToday = false;
            e.courseAttendedToday = false;
        }

        void RunExam(long day)
        {
            var p = sim.Player;
            var e = p.education;
            float ratio = e.periodSchoolDays > 0 ? e.knowledge / (e.periodSchoolDays * 1.15f) : 0;
            float grade = MathUtil.Clamp(ratio * 8.0f + sim.Rng.Noise(0.7f), 0, 10);
            grade = (float)Math.Round(grade, 1);
            e.exams.Add(grade);
            e.knowledge = 0;
            e.periodSchoolDays = 0;
            p.needs.Add("happiness", (grade - 6f) * 2f);
            p.needs.Add("stress", grade < 5 ? 8 : -3);
            sim.Log(LogKind.Education, "Prova da estação: nota " + grade.ToString("0.0") + ".", grade < 5 || grade >= 9);
            sim.relationships.FamilyReaction(grade >= 7 ? 2 : grade < 5 ? -3 : 0);
            sim.youth.OnExam(grade);
        }

        void YearEnd(long day)
        {
            var p = sim.Player;
            var e = p.education;
            float final = 0;
            foreach (var g in e.exams) final += g;
            final = e.exams.Count > 0 ? final / e.exams.Count : 0;
            float attendance = e.yearSchoolDays > 0 ? e.yearAttended / (float)e.yearSchoolDays : 1;
            bool passed = final >= 5f && attendance >= 0.75f;
            e.transcript.Add(new YearResult { year = GameCalendar.YearOf(day), stage = e.stage, grade = e.grade, finalGrade = final, attendance = attendance, passed = passed });
            e.lastFinalGrade = final;
            string label = e.grade + "º ano da " + StageName(e.stage);
            if (!passed)
            {
                string why = attendance < 0.75f ? "por excesso de faltas" : "por nota";
                sim.Log(LogKind.Education, "Reprovado " + why + " no " + label + " (média " + final.ToString("0.0") + "). Você repetirá o ano.", true);
                p.needs.Add("happiness", -12);
                sim.relationships.FamilyReaction(-6);
            }
            else
            {
                int last = e.stage == "fundamental" ? 9 : 3;
                if (e.grade < last)
                {
                    e.grade++;
                    sim.Log(LogKind.Education, "Aprovado no " + label + " com média " + final.ToString("0.0") + ".", true);
                }
                else if (e.stage == "fundamental")
                {
                    e.level = EducationLevel.Fundamental;
                    e.stage = "medio";
                    e.grade = 1;
                    sim.Log(LogKind.Education, "Você concluiu a escola primária com média " + final.ToString("0.0") + "! Ano que vem começa a escola secundária.", true);
                }
                else
                {
                    e.level = EducationLevel.Medio;
                    e.stage = "";
                    e.grade = 0;
                    p.attr.Add("reputation", 3);
                    sim.Log(LogKind.Education, "Formatura! Você concluiu a escola secundária com média " + final.ToString("0.0") + ". Universidade, curso técnico ou trabalho: a escolha é sua.", true);
                }
                p.needs.Add("happiness", 8);
                sim.relationships.FamilyReaction(4);
            }
            e.exams.Clear();
            e.yearSchoolDays = 0;
            e.yearAttended = 0;
            e.knowledge = 0;
            e.periodSchoolDays = 0;
            sim.youth.OnReportCard(final, passed);
        }

        public bool CanDropOut => sim.Player.education.InBasicSchool && sim.PlayerAge >= 15;

        public void DropOut()
        {
            if (!CanDropOut) return;
            var e = sim.Player.education;
            sim.Log(LogKind.Education, "Você abandonou a escola no " + e.grade + "º ano da " + StageName(e.stage) + ".", true);
            e.stage = "";
            e.grade = 0;
            e.exams.Clear();
            sim.relationships.FamilyReaction(-15);
        }

        // ------------------------------------------------------------------ courses

        /// <summary>Entrance exam score (0-10) from high-school grades and intelligence.</summary>
        public float EntranceScore(CharacterState c)
        {
            float sum = 0; int n = 0;
            foreach (var y in c.education.transcript) if (y.stage == "medio" && y.passed) { sum += y.finalGrade; n++; }
            float avg = n > 0 ? sum / n : 5f;
            // Academic finales of the school clubs leave a lasting bonus (the player's own score only).
            float bonus = c == sim.Player ? sim.youth.EntranceBonus : 0f;
            return MathUtil.Clamp(avg * 0.6f + c.attr.intelligence * 0.04f + bonus, 0, 10);
        }

        public bool CanEnroll(CourseDef course, out string reason)
        {
            reason = "";
            var p = sim.Player;
            if (p.education.InCourse) { reason = "Você já está em um curso"; return false; }
            if (p.education.completedCourses.Contains(course.id)) { reason = "Curso já concluído"; return false; }
            if (sim.PlayerAge < course.minAge) { reason = "Idade mínima: " + course.minAge + " anos"; return false; }
            if (p.education.level < course.RequiredLevel) { reason = "Exige " + LevelName(course.RequiredLevel); return false; }
            if (course.grants != "" && p.education.level >= (EducationLevel)Enum.Parse(typeof(EducationLevel), course.grants, true) && course.kind == "eja")
            { reason = "Você já tem essa escolaridade"; return false; }
            if (course.kind == "eja" && p.education.InBasicSchool) { reason = "Você já está na escola regular"; return false; }
            if (course.kind == "superior" && p.education.InBasicSchool) { reason = "Conclua a escola secundária primeiro"; return false; }
            return true;
        }

        /// <summary>Public entrance exam: free tuition if the score beats the cutoff. One attempt per course per year.</summary>
        public ActionResult TryPublic(CourseDef course)
        {
            if (!CanEnroll(course, out string reason)) return ActionResult.Fail(reason);
            string key = "vest:" + course.id;
            if (sim.state.meta.cooldowns.TryGetValue(key, out long until) && until > sim.Today)
                return ActionResult.Fail("Próximo exame de admissão em " + (until - sim.Today) + " dias.");
            sim.time.Advance(240);
            float score = MathUtil.Clamp(EntranceScore(sim.Player) + sim.Rng.Noise(0.5f), 0, 10);
            if (score >= course.cutoff)
            {
                Enroll(course, true);
                return ActionResult.Ok("Aprovado no exame de admissão com nota " + score.ToString("0.0") + " (corte " + course.cutoff.ToString("0.0") + "). Vaga gratuita garantida em " + course.name + "!");
            }
            sim.state.meta.cooldowns[key] = sim.Today + GameCalendar.DaysPerYear;
            sim.Player.needs.Add("happiness", -6);
            string msg = "Não passou no exame de admissão de " + course.name + ": nota " + score.ToString("0.0") + ", corte " + course.cutoff.ToString("0.0") + ".";
            sim.Log(LogKind.Education, msg);
            return ActionResult.Fail(msg);
        }

        public ActionResult EnrollPrivate(CourseDef course)
        {
            if (!CanEnroll(course, out string reason)) return ActionResult.Fail(reason);
            double tuition = sim.economy.Price(course.tuition);
            if (tuition > 0 && sim.PlayerMoney < tuition) return ActionResult.Fail("Você precisa de " + GameCalendar.Money(tuition) + " para a primeira semana do curso.");
            if (tuition > 0) sim.economy.PlayerPay(tuition, "faculdade", "Matrícula: " + course.name);
            Enroll(course, false);
            return ActionResult.Ok("Matrícula feita em " + course.name + ". Aulas de segunda a sexta, das 19h às 22h.");
        }

        void Enroll(CourseDef course, bool scholarship)
        {
            var e = sim.Player.education;
            e.courseId = course.id;
            e.scholarship = scholarship;
            e.courseMonthsDone = 0;
            e.courseLatePayments = 0;
            e.weekAttended = 0;
            e.weekSchoolDays = 0;
            sim.Log(LogKind.Education, "Você começou " + course.name + (scholarship ? " com vaga gratuita." : "."), true);
        }

        public bool CanAttendCourseNow(out string reason)
        {
            reason = "";
            var e = sim.Player.education;
            if (!e.InCourse) { reason = "Você não está em um curso"; return false; }
            if (!IsSchoolDay(sim.Today)) { reason = "Hoje não há aula"; return false; }
            if (e.courseAttendedToday) { reason = "Você já assistiu à aula de hoje"; return false; }
            int mod = GameCalendar.MinuteOfDay(sim.Now);
            if (mod < 12 * 60) { reason = "As aulas são à noite (19h)"; return false; }
            if (mod > 20 * 60) { reason = "Tarde demais para entrar na aula"; return false; }
            return true;
        }

        public ActionResult AttendCourseNow()
        {
            if (!CanAttendCourseNow(out string reason)) return ActionResult.Fail(reason);
            long dayStart = sim.Today * GameCalendar.MinutesPerDay;
            if (sim.Now < dayStart + CourseStart) sim.time.Advance((int)(dayStart + CourseStart - sim.Now), sim.content.activities["rest"]);
            CourseBlock((int)(dayStart + CourseEnd - sim.Now));
            return ActionResult.Ok("Aula do curso concluída.");
        }

        public void CourseBlock(int minutes)
        {
            if (minutes <= 0) return;
            var p = sim.Player;
            var e = p.education;
            if (!e.InCourse) return;
            var course = sim.content.courses[e.courseId];
            float share = minutes / 180f;
            sim.time.Advance(minutes, sim.content.activities["attend_class"]);
            if (!e.InCourse) return;
            p.AddSkill(course.skill, course.skillGain / (course.months * CourseDaysPerMonth) * share * 1.6f);
            p.attr.Add("intelligence", 0.03f * share * GameCalendar.LifePace);
            if (minutes >= 100) e.courseAttendedToday = true;
        }

        /// <summary>Once per season: the course advances three months (fewer with absences) and the weekly fee is paid.</summary>
        public void SeasonTick(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            var e = p.education;
            if (!e.InCourse) return;
            var course = sim.content.courses[e.courseId];
            if (e.weekSchoolDays > 0)
            {
                float ratio = e.weekAttended / (float)e.weekSchoolDays;
                e.courseMonthsDone += (ratio >= 0.75f ? 1f : ratio) * GameCalendar.MonthsPerSeason;
                if (ratio < 0.5f) sim.Log(LogKind.Education, "Você faltou a muitas aulas de " + course.name + " nesta semana; o curso vai demorar mais.");
                if (!e.scholarship && course.tuition > 0)
                {
                    double tuition = sim.economy.Price(course.tuition);
                    if (sim.economy.PlayerPay(tuition, "faculdade", "Curso: " + course.name)) e.courseLatePayments = 0;
                    else
                    {
                        e.courseLatePayments++;
                        if (e.courseLatePayments >= 2)
                        {
                            sim.Log(LogKind.Education, "Matrícula em " + course.name + " trancada por falta de pagamento.", true);
                            e.courseId = "";
                            return;
                        }
                        sim.Log(LogKind.Education, "Pagamento semanal de " + course.name + " atrasado (" + GameCalendar.Money(tuition) + "). Regularize ou a matrícula será trancada.", true);
                    }
                }
            }
            e.weekAttended = 0;
            e.weekSchoolDays = 0;
            if (e.courseMonthsDone >= course.months) Complete(course);
        }

        void Complete(CourseDef course)
        {
            var p = sim.Player;
            var e = p.education;
            e.completedCourses.Add(course.id);
            e.courseId = "";
            if (course.grants != "")
            {
                var granted = (EducationLevel)Enum.Parse(typeof(EducationLevel), course.grants, true);
                if (granted > e.level) e.level = granted;
            }
            p.AddSkill(course.skill, course.skillGain * 0.25f);
            p.attr.Add("reputation", course.kind == "superior" ? 6 : 2);
            p.needs.Add("happiness", 15);
            sim.Log(LogKind.Education, "Você concluiu " + course.name + "!", true);
        }

        public void LeaveCourse()
        {
            var e = sim.Player.education;
            if (!e.InCourse) return;
            sim.Log(LogKind.Education, "Você trancou " + sim.content.courses[e.courseId].name + ".", true);
            e.courseId = "";
        }
    }
}
