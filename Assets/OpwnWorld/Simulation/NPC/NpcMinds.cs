using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Inner life of the neighbours: mood and health, illness, the goal that steers their monthly decisions, what they
    /// remember about the player and how they react when the player comes near.
    /// </summary>
    public partial class NpcSystem
    {
        const int MaxMemories = 8;
        const string GoodMemory = "um bom momento com você", BadMemory = "um desentendimento com você";

        NpcMind EnsureMind(CharacterState c, long day)
        {
            if (c.mind != null) return c.mind;
            var m = c.mind = new NpcMind { goalSince = day };
            float seed = Rng.Hash01(Rng.StableHash(c.id), 4242);
            c.needs.happiness = MathUtil.Clamp100(50 + (c.personality.kindness - 0.5f) * 10 + (c.personality.extroversion - 0.5f) * 8 + seed * 16);
            string dream = GoalFromDream(c, c.AgeYears(day));
            if (dream != "") SetGoal(c, m, dream, day);
            return m;
        }

        /// <summary>The dream written in the population data ("fazer faculdade", "virar gerente"...) becomes the first goal.</summary>
        string GoalFromDream(CharacterState c, int age)
        {
            if (age < 18 || string.IsNullOrEmpty(c.goal)) return "";
            string t = c.goal.ToLowerInvariant();
            if (t.Contains("emprego")) return c.job == null ? NpcGoals.Job : "";
            if (t.Contains("aposentar")) return NpcGoals.Retire;
            if (t.Contains("faculdade") || (age < 30 && t.StartsWith("ser "))) return c.education.level < EducationLevel.Superior ? NpcGoals.Study : "";
            if (t.Contains("gerente") || t.Contains("diretor")) return c.job != null ? NpcGoals.Career : "";
            if (t.Contains("comprar") || t.Contains("abrir") || t.Contains("férias") || t.Contains("conhecer")) return NpcGoals.Save;
            return "";
        }

        // ------------------------------------------------------------------ goals

        void SetGoal(CharacterState c, NpcMind mind, string goal, long day)
        {
            if (mind.goal != "") mind.lastGoal = mind.goal;
            mind.goal = goal;
            mind.goalSince = day;
            mind.goalItem = "";
            mind.goalMark = goal == NpcGoals.Career && c.job != null ? c.job.level : goal == NpcGoals.Family ? FamilyStage(c) : 0;
            if (goal == NpcGoals.Save)
            {
                var item = PickSavingsItem(c);
                if (item != null) mind.goalItem = item.id;
            }
        }

        /// <summary>Something for the home the household does not have yet (cheaper things are wished for first).</summary>
        ItemDef PickSavingsItem(CharacterState c)
        {
            var h = sim.HouseholdOf(c);
            if (h == null || h.accountId == PlayerAccountId || PlayerLivesIn(h)) return null;   // improving the player's home is the player's game
            ItemDef pick = null;
            float best = 0;
            foreach (var item in sim.content.itemList)
            {
                if (!item.homeUpgrade || item.price <= 0 || h.upgrades.Contains(item.id)) continue;
                float w = (0.5f + Rng.Hash01(Rng.StableHash(c.id), Rng.StableHash(item.id))) / item.price;
                if (w > best) { best = w; pick = item; }
            }
            return pick;
        }

        bool HeadsHousehold(CharacterState c, long day)
        {
            var h = sim.HouseholdOf(c);
            if (h == null || h.accountId == PlayerAccountId) return false;
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m == null || !m.alive || m == c || m.AgeYears(day) < 18) continue;
                if (string.CompareOrdinal(m.id, c.id) < 0 && m.id != c.partnerId) return false;   // an older resident runs the house
            }
            return true;
        }

        bool GoalMakesSense(CharacterState c, NpcMind mind, int age, long day)
        {
            switch (mind.goal)
            {
                case "": return false;
                case NpcGoals.School: return age < 18;
                case NpcGoals.Job: return age >= 18 && !c.retired && age < 65;
                case NpcGoals.Study: return age >= 18 && age < 60;
                case NpcGoals.Career: return c.job != null && !c.retired;
                case NpcGoals.Family: return age >= 18 && age <= 45;
                case NpcGoals.Save:
                {
                    var h = sim.HouseholdOf(c);
                    return h != null && h.accountId != PlayerAccountId && !PlayerLivesIn(h) && mind.goalItem != ""
                        && sim.content.items.ContainsKey(mind.goalItem) && !h.upgrades.Contains(mind.goalItem);
                }
                case NpcGoals.Move: return !IsOnMap(c.homePlaceId) && day - mind.goalSince < 3 * GameCalendar.DaysPerYear;
                case NpcGoals.Retire: return !c.retired && c.job != null;
                case NpcGoals.Enjoy: return c.retired || age >= 68;
            }
            return false;
        }

        void ChooseGoal(CharacterState c, NpcMind mind, int age, long day)
        {
            var rng = sim.Rng;
            var per = c.personality;
            string avoid = mind.goal != "" ? mind.goal : mind.lastGoal;
            string goal;
            if (age < 18) goal = NpcGoals.School;
            else if (c.retired || age >= 68) goal = NpcGoals.Enjoy;
            else if (c.job == null)
            {
                bool needsSchooling = c.education.level < EducationLevel.Medio && rng.Chance(0.35f);
                bool aimsHigher = age < 30 && c.education.level < EducationLevel.Superior && per.ambition + per.diligence > DegreeDrive && rng.Chance(0.8f);
                bool wantsCourse = age < 30 && c.education.completedCourses.Count == 0 && rng.Chance(0.3f);
                goal = avoid != NpcGoals.Study && (needsSchooling || aimsHigher || wantsCourse) ? NpcGoals.Study : NpcGoals.Job;
            }
            else
            {
                var prof = sim.career.Prof(c);
                bool selfEmployed = prof != null && prof.selfEmployed;
                int stage = FamilyStage(c);
                float wStudy = c.education.level < EducationLevel.Superior && age < 38 ? per.ambition * per.diligence * 2.2f + (c.education.level < EducationLevel.Medio ? 0.6f : 0f) : 0f;
                float wCareer = !selfEmployed && prof != null && c.job.level < prof.levels.Count - 1 ? 0.4f + per.ambition * 1.2f : 0f;
                float wFamily = age <= 40 && stage < 4 ? 0.5f + per.kindness * 0.8f : 0f;
                float wSave = PickSavingsItem(c) != null ? 0.3f + per.diligence * 0.7f : 0f;
                float wMove = !IsOnMap(c.homePlaceId) && HeadsHousehold(c, day) && EmptyHome() != null ? 0.8f : 0f;
                float wRetire = age >= 55 && !selfEmployed ? 1.5f + (age - 55) * 0.3f : 0f;
                float wEnjoy = 0.15f;
                if (avoid == NpcGoals.Study) wStudy = 0;
                if (avoid == NpcGoals.Career) wCareer *= 0.4f;
                if (avoid == NpcGoals.Family) wFamily *= 0.5f;
                if (avoid == NpcGoals.Save) wSave *= 0.5f;
                if (avoid == NpcGoals.Move) wMove = 0;
                float total = wStudy + wCareer + wFamily + wSave + wMove + wRetire + wEnjoy;
                float r = rng.Value() * total;
                if ((r -= wStudy) < 0) goal = NpcGoals.Study;
                else if ((r -= wCareer) < 0) goal = NpcGoals.Career;
                else if ((r -= wFamily) < 0) goal = NpcGoals.Family;
                else if ((r -= wSave) < 0) goal = NpcGoals.Save;
                else if ((r -= wMove) < 0) goal = NpcGoals.Move;
                else if ((r -= wRetire) < 0) goal = NpcGoals.Retire;
                else goal = wCareer > 0 ? NpcGoals.Career : NpcGoals.Save;
                if (goal == NpcGoals.Save && wSave <= 0) goal = wCareer > 0 ? NpcGoals.Career : age <= 45 ? NpcGoals.Family : NpcGoals.Retire;
            }
            SetGoal(c, mind, goal, day);
        }

        void Achieve(CharacterState c, NpcMind mind, int age, long day)
        {
            mind.achieved++;
            mind.moodPending += 10;
            ChooseGoal(c, mind, age, day);
        }

        /// <summary>Monthly: keeps the goal valid, acts on it and notices when it has been reached.</summary>
        void PursueGoal(CharacterState c, NpcMind mind, int age, long day)
        {
            if (!GoalMakesSense(c, mind, age, day)) ChooseGoal(c, mind, age, day);
            switch (mind.goal)
            {
                case NpcGoals.Job:
                    if (c.job != null) Achieve(c, mind, age, day);
                    break;
                case NpcGoals.Study:
                    if (!c.education.InCourse && !Enrol(c, mind, age, day)) ChooseGoal(c, mind, age, day);   // nothing to study right now
                    break;
                case NpcGoals.Career:
                    if (c.job != null && c.job.level > mind.goalMark) Achieve(c, mind, age, day);
                    break;
                case NpcGoals.Family:
                    if (FamilyStage(c) > mind.goalMark) Achieve(c, mind, age, day);
                    break;
            }
            // A goal that goes nowhere for years is quietly dropped.
            if (mind.goal != NpcGoals.School && mind.goal != NpcGoals.Enjoy && !(mind.goal == NpcGoals.Study && c.education.InCourse)
                && day - mind.goalSince > 6 * GameCalendar.DaysPerYear)
            {
                mind.moodPending -= 4;
                ChooseGoal(c, mind, age, day);
            }
        }

        /// <summary>Extra effort at work and an eye on better-paid openings.</summary>
        void PushCareer(CharacterState c, NpcMind mind, ProfessionDef prof, int age, long day)
        {
            c.job.performance = Math.Min(95f, c.job.performance + 0.8f + c.personality.diligence);
            c.AddSkill(prof.mainSkill, 0.4f);
            var level = sim.career.Level(c);
            if (level != null && sim.Rng.Chance(0.04f) && SeekJob(c, level.salary * c.job.raise * 1.15f)) Achieve(c, mind, age, day);
        }

        // ------------------------------------------------------------------ courses

        /// <summary>Whoever has the drive for it goes after a degree; the others settle for a short course.</summary>
        bool WantsDegree(CharacterState c, int age)
        {
            return c.education.level >= EducationLevel.Medio && c.education.level < EducationLevel.Superior && age < 38
                && c.personality.ambition + c.personality.diligence > DegreeDrive;
        }

        /// <summary>
        /// Picks something to study. Returns false when there is nothing to study right now. Adult education comes
        /// first; those with the drive sit the college entrance exam for the degree they dream of (see
        /// <see cref="EntranceExam"/>); the others take a short course the household can pay for.
        /// </summary>
        bool Enrol(CharacterState c, NpcMind mind, int age, long day)
        {
            var e = c.education;
            var rng = sim.Rng;
            if (age <= 18 && e.level < EducationLevel.Medio) return true;   // still finishing school
            if (day < mind.examDay) return true;                            // a year of cramming before the next exam
            double wealth = HouseholdWealth(c);
            CourseDef pick = null;
            bool free = false;
            if (WantsDegree(c, age))
            {
                pick = EntranceExam(c, mind, day, wealth, out free, out bool tryAgain);
                if (tryAgain) return true;
            }
            if (pick == null)
            {
                float best = 0;
                foreach (var course in sim.content.courseList)
                {
                    if (course.kind == "superior" || e.completedCourses.Contains(course.id) || age < course.minAge || e.level < course.RequiredLevel) continue;
                    if (course.grants != "" && (EducationLevel)Enum.Parse(typeof(EducationLevel), course.grants, true) <= e.level) continue;
                    if (course.tuition > 0 && wealth < sim.economy.Price(course.tuition) * ShortCourseFees) continue;
                    float want = (course.grants != "" ? 3f : 1f) * (0.5f + rng.Value());
                    if (want > best) { best = want; pick = course; free = course.tuition <= 0; }
                }
            }
            if (pick == null) return false;
            e.courseId = pick.id;
            e.scholarship = free;
            e.courseMonthsDone = 0;
            e.courseLatePayments = 0;
            mind.examTries = 0;
            Notable(c, pick.kind == "superior" ? "passou no exame de admissão de " + pick.name : "se matriculou em " + pick.name);
            return true;
        }

        /// <summary>
        /// The college entrance exam. Each NPC has a degree they dream of (stable per person); a good enough score gets
        /// a free place, a family with the means pays for a private one, and whoever fails crams for a year and tries
        /// again. After <see cref="MaxExamTries"/> failures they take any degree within reach.
        /// </summary>
        CourseDef EntranceExam(CharacterState c, NpcMind mind, long day, double wealth, out bool free, out bool tryAgain)
        {
            free = false; tryAgain = false;
            var e = c.education;
            int age = c.AgeYears(day);
            examOptions.Clear();
            foreach (var course in sim.content.courseList)
                if (course.kind == "superior" && !e.completedCourses.Contains(course.id) && age >= course.minAge && e.level >= course.RequiredLevel) examOptions.Add(course);
            if (examOptions.Count == 0) return null;
            var rng = sim.Rng;
            float score = ExamBase + c.attr.intelligence * 0.035f + c.personality.diligence * 1.5f + mind.examTries * 0.5f + rng.Noise(1.5f);
            if (mind.examTries < MaxExamTries)
            {
                var dream = examOptions[Math.Min(examOptions.Count - 1, (int)(Rng.Hash01(Rng.StableHash(c.id), 77) * examOptions.Count))];
                if (dream.cutoff >= 0 && score >= dream.cutoff) { free = true; return dream; }
                if (wealth >= sim.economy.Price(dream.tuition) * PaidDegreeFees) return dream;
                mind.examTries++;
                mind.examDay = day + GameCalendar.DaysPerYear;
                mind.moodPending -= 5;
                tryAgain = true;
                Notable(c, "não passou no exame de admissão de " + dream.name + " e vai tentar de novo");
                return null;
            }
            CourseDef pick = null;
            float best = 0;
            foreach (var course in examOptions)
            {
                bool passed = course.cutoff >= 0 && score >= course.cutoff;
                if (!passed && wealth < sim.economy.Price(course.tuition) * PaidDegreeFees) continue;
                float want = 0.5f + rng.Value();
                if (want > best) { best = want; pick = course; free = passed; }
            }
            return pick;
        }

        readonly List<CourseDef> examOptions = new List<CourseDef>();

        /// <summary>Ambition + diligence above which a neighbour goes after a degree.</summary>
        const float DegreeDrive = 1.05f;
        /// <summary>Base of the entrance exam score (0–10 scale, like the cutoffs of courses.json).</summary>
        const float ExamBase = 5.7f;
        const int MaxExamTries = 3;
        /// <summary>
        /// A family only pays for a private degree when it holds this many weekly fees (formerly ten monthly fees: savings
        /// are a twelfth and fees a quarter of what they were, hence a third as many fees).
        /// </summary>
        const float PaidDegreeFees = 10f / GameCalendar.MonthsPerSeason;
        /// <summary>Weekly fees a family must hold to pay for a short course (formerly four monthly fees).</summary>
        const float ShortCourseFees = 4f / GameCalendar.MonthsPerSeason;

        /// <summary>
        /// Monthly progress of a neighbour's course. The weekly fee is a real payment to the college, made once per season
        /// (on <paramref name="payDay"/>); a season that is not paid does not count.
        /// </summary>
        void Study(CharacterState c, NpcMind mind, int age, long day, bool payDay)
        {
            var e = c.education;
            if (!e.InCourse) return;
            if (!sim.content.courses.TryGetValue(e.courseId, out var course)) { e.courseId = ""; return; }
            if (unpaidThisSeason.Contains(c.id)) return;
            if (payDay && !e.scholarship && course.tuition > 0)
            {
                if (PayFromHousehold(c, sim.economy.Price(course.tuition), Places.college, "Curso: " + course.name)) e.courseLatePayments = 0;
                else
                {
                    unpaidThisSeason.Add(c.id);
                    if (++e.courseLatePayments < 2) return;   // the season does not count until it is paid
                    e.courseId = "";
                    e.courseLatePayments = 0;
                    Notable(c, "trancou " + course.name + " por falta de dinheiro");
                    mind.moodPending -= 8;
                    if (mind.goal == NpcGoals.Study) ChooseGoal(c, mind, age, day);
                    return;
                }
            }
            e.courseMonthsDone += 0.9f + 0.2f * c.personality.diligence;
            if (e.courseMonthsDone < course.months) return;
            e.completedCourses.Add(course.id);
            e.courseId = "";
            e.courseMonthsDone = 0;
            if (course.grants != "")
            {
                var granted = (EducationLevel)Enum.Parse(typeof(EducationLevel), course.grants, true);
                if (granted > e.level) e.level = granted;
            }
            c.AddSkill(course.skill, course.skillGain * 0.25f);
            c.attr.Add("reputation", course.kind == "superior" ? 6 : 2);
            Notable(c, course.kind == "superior" ? "se formou em " + course.name : "concluiu " + course.name);
            // A new diploma is the moment to look for the job it opens.
            var level = sim.career.Level(c);
            var prof = sim.career.Prof(c);
            if (age < 65 && !c.retired && (prof == null || !prof.selfEmployed)) SeekJob(c, level != null ? level.salary * c.job.raise : 0);
            if (mind.goal == NpcGoals.Study) Achieve(c, mind, age, day);
            else mind.moodPending += 8;
        }

        // ------------------------------------------------------------------ mood, health, illness

        /// <summary>Monthly drift of mood and health towards what the NPC's situation justifies.</summary>
        void Wellbeing(CharacterState c, NpcMind mind, int age, long day)
        {
            var rng = sim.Rng;
            var h = sim.HouseholdOf(c);
            float target = 52f + (c.personality.kindness - 0.5f) * 8f + (c.personality.extroversion - 0.5f) * 4f;
            if (age >= 18 && age < 65 && !c.retired) target += c.job != null ? 6f : -10f;
            if (h != null) target += h.debt > 0 ? -10f : h.pocket > sim.economy.Price(15) ? 4f : 0f;
            int friends = 0, rivals = 0;
            foreach (var r in c.relationships)
            {
                if (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) friends++;
                else if (r.kind == RelationKind.Rival) rivals++;
            }
            target += Math.Min(3, friends) * 3f - Math.Min(2, rivals) * 3f;
            if (c.partnerId != "") target += 6f;
            else if (mind.goal == NpcGoals.Family) target -= 4f;
            target += (c.needs.health - 70f) * 0.15f;
            target += sim.state.economy.phase == 2 ? -4f : sim.state.economy.phase == 0 ? 2f : 0f;
            c.needs.happiness = MathUtil.Clamp100(MathUtil.Lerp(c.needs.happiness, target, 0.25f) + rng.Noise(5f));

            float healthTarget = 92f - Math.Max(0, age - 45) * 0.9f - (c.needs.happiness < SadMood ? 5f : 0f);
            c.needs.health = MathUtil.Clamp100(MathUtil.Lerp(c.needs.health, healthTarget, 0.2f) + rng.Noise(3f));
        }

        /// <summary>
        /// Once per season (a week): a few days in bed now and then, more often for small children, elders and in Inverno.
        /// Illness is part of daily life, so the share of sick days stays what it was: the former monthly chance, per week.
        /// </summary>
        void Illnesses(long day)
        {
            var rng = sim.Rng;
            bool winter = GameCalendar.SeasonOf(day) == GameCalendar.SeasonsPerYear;
            foreach (var c in sim.state.characters)
            {
                if (IsPlayer(c) || !c.alive || c.mind == null) continue;
                var mind = c.mind;
                int age = c.AgeYears(day);
                float pSick = 0.05f + (100f - c.needs.health) / 300f + (age < 10 ? 0.04f : 0f) + (winter ? 0.04f : 0f);
                if (day > mind.sickUntil && rng.Chance(pSick * GameCalendar.DaysPerSeason / 28f))
                {
                    mind.sickFrom = day + rng.Range(0, GameCalendar.DaysPerSeason - 2);
                    mind.sickUntil = mind.sickFrom + rng.Range(1, age >= 65 ? 7 : 4);
                }
            }
        }

        /// <summary>Those who were close to someone who died carry it for a while.</summary>
        void Grieve(CharacterState dead, long day)
        {
            foreach (var o in sim.state.characters)
            {
                if (o == dead || !o.alive || IsPlayer(o)) continue;
                var r = o.GetRelationship(dead.id);
                if (r == null) continue;
                bool close = RelationshipSystem.IsFamily(r.kind) || r.kind == RelationKind.Partner || r.kind == RelationKind.Spouse;
                if (close) EnsureMind(o, day).moodPending -= 22;
                else if (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) EnsureMind(o, day).moodPending -= 10;
            }
        }

        // ------------------------------------------------------------------ labels for the interface

        public float MoodOf(CharacterState c) => c == null ? 0f : c.needs.happiness;

        /// <summary>Something good (or bad, when negative) happened to this NPC today: it shows in their mood.</summary>
        public void Cheer(CharacterState c, float amount)
        {
            if (c == null || !c.alive || IsPlayer(c)) return;
            c.needs.happiness = MathUtil.Clamp100(c.needs.happiness + amount);
        }

        public string MoodLabel(CharacterState c)
        {
            if (c == null || !c.alive) return "";
            if (IsSick(c, sim.Today)) return "Doente";
            float m = c.needs.happiness;
            return m >= 75 ? "Radiante" : m >= 60 ? "Bem" : m >= 45 ? "Tranquilo(a)" : m >= SadMood ? "Desanimado(a)" : "Triste";
        }

        public string GoalOf(CharacterState c) => c?.mind != null ? c.mind.goal : "";

        /// <summary>The NPC's current goal in plain words, or "" when there is none.</summary>
        public string GoalLabel(CharacterState c)
        {
            if (c == null || c.mind == null) return "";
            switch (c.mind.goal)
            {
                case NpcGoals.School: return "Crescer e terminar a escola";
                case NpcGoals.Job: return "Arrumar um emprego";
                case NpcGoals.Study:
                    return c.education.InCourse && sim.content.courses.TryGetValue(c.education.courseId, out var course) ? "Concluir " + course.name : "Voltar a estudar";
                case NpcGoals.Career: return "Crescer na carreira";
                case NpcGoals.Family:
                {
                    int stage = FamilyStage(c);
                    return stage == 0 ? "Encontrar alguém" : stage == 1 ? "Casar" : "Aumentar a família";
                }
                case NpcGoals.Save:
                    return sim.content.items.TryGetValue(c.mind.goalItem, out var item) ? "Juntar dinheiro: " + item.name : "Juntar dinheiro";
                case NpcGoals.Move: return "Mudar para o bairro";
                case NpcGoals.Retire: return "Aposentar com tranquilidade";
                case NpcGoals.Enjoy: return "Aproveitar a vida";
            }
            return "";
        }

        // ------------------------------------------------------------------ the player in their lives

        /// <summary>
        /// Called whenever the player's actions change the bond with an NPC. Kind or hurtful gestures are remembered
        /// and move the NPC's mood (from the next morning on, so today's plan does not change halfway).
        /// </summary>
        public void OnPlayerInteraction(CharacterState npc, float delta, string memory)
        {
            if (npc == null || !npc.alive || IsPlayer(npc)) return;
            var mind = EnsureMind(npc, sim.Today);
            mind.moodPending = MathUtil.Clamp(mind.moodPending + MathUtil.Clamp(delta, -8f, 8f) * 0.4f, -30f, 30f);
            if (delta >= 5f || delta <= -2.5f) Remember(npc, memory ?? (delta > 0 ? GoodMemory : BadMemory), delta);
        }

        /// <summary>Stores a notable interaction with the player in the NPC's memory (the list is short: old trivia fades).</summary>
        public void Remember(CharacterState npc, string text, float impact)
        {
            if (npc == null || string.IsNullOrEmpty(text)) return;
            var mind = EnsureMind(npc, sim.Today);
            if (impact < 0) sim.bonds.Hurt(npc, -impact, text == BadMemory ? "" : text);
            var list = mind.memories;
            if (list.Count > 0)
            {
                var last = list[list.Count - 1];
                bool generic = last.text == GoodMemory || last.text == BadMemory;
                // The same thing again shortly after, or the precise version of what was just noted: update instead of repeating.
                if ((last.text == text && sim.Today - last.day <= 28) || (generic && last.day == sim.Today && Math.Sign(last.impact) == Math.Sign(impact)))
                {
                    last.text = text;
                    last.day = sim.Today;
                    last.impact = Math.Abs(impact) > Math.Abs(last.impact) ? impact : last.impact;
                    return;
                }
            }
            list.Add(new NpcMemory { day = sim.Today, text = text, impact = impact });
            if (list.Count > MaxMemories)
            {
                // Forget the least striking of the older memories.
                int weakest = 0;
                for (int i = 1; i < list.Count - 1; i++) if (Math.Abs(list[i].impact) < Math.Abs(list[weakest].impact)) weakest = i;
                list.RemoveAt(weakest);
            }
        }

        /// <summary>What the NPC remembers about the player, oldest first.</summary>
        public IReadOnlyList<NpcMemory> MemoriesOf(CharacterState npc) => npc?.mind != null ? npc.mind.memories : (IReadOnlyList<NpcMemory>)Array.Empty<NpcMemory>();

        /// <summary>Sum of what the NPC remembers, recent memories weighing more (positive = fond, negative = resentful).</summary>
        public float MemoryBalance(CharacterState npc)
        {
            if (npc?.mind == null) return 0;
            float sum = 0;
            foreach (var m in npc.mind.memories)
            {
                float age = (sim.Today - m.day) / (float)GameCalendar.DaysPerYear;
                sum += m.impact / (1f + Math.Max(0f, age));
            }
            return sum;
        }

        /// <summary>How the NPC feels about the player: their side of the bond, coloured by memories and by their mood.</summary>
        public NpcAttitude AttitudeToPlayer(CharacterState npc)
        {
            if (npc == null || !npc.alive || sim.Player == null) return NpcAttitude.Neutral;
            var back = npc.GetRelationship(sim.Player.id);
            if (back == null) return NpcAttitude.Neutral;
            float a = back.affinity + MathUtil.Clamp(MemoryBalance(npc) * 0.5f, -10f, 10f);
            var attitude = back.kind == RelationKind.Rival || a < 10 ? NpcAttitude.Hostile
                         : a < 24 ? NpcAttitude.Cold : a < 45 ? NpcAttitude.Neutral : a < 70 ? NpcAttitude.Warm : NpcAttitude.Close;
            bool bonded = RelationshipSystem.IsFamily(back.kind) || back.kind == RelationKind.Partner || back.kind == RelationKind.Spouse;
            if (bonded && attitude < NpcAttitude.Warm && a >= 30) attitude = NpcAttitude.Warm;
            if (attitude > NpcAttitude.Neutral && npc.needs.happiness < SadMood) attitude--;   // too down to be effusive
            // A grudge speaks louder than the bond: hurt people are cold, deeply hurt ones turn away.
            if (sim.bonds.HoldsDeep(npc)) attitude = NpcAttitude.Hostile;
            else if (sim.bonds.Holds(npc) && attitude > NpcAttitude.Cold) attitude = NpcAttitude.Cold;
            return attitude;
        }

        /// <summary>What the NPC does when the player walks up: come over, greet, pretend not to see, or walk away.</summary>
        public NpcReaction ReactionToPlayer(CharacterState npc, long clock)
        {
            if (npc == null || !npc.alive) return NpcReaction.Ignore;
            var kind = ActivityKindAt(npc, clock);
            if (kind == NpcActivity.Sleep || kind == NpcActivity.Sick) return NpcReaction.Ignore;
            bool busy = kind == NpcActivity.Work || kind == NpcActivity.School || kind == NpcActivity.Course || kind == NpcActivity.OddJob;
            switch (AttitudeToPlayer(npc))
            {
                case NpcAttitude.Hostile: return busy ? NpcReaction.Ignore : NpcReaction.Avoid;
                case NpcAttitude.Warm: return NpcReaction.Greet;
                case NpcAttitude.Close: return busy ? NpcReaction.Greet : NpcReaction.Approach;
            }
            return NpcReaction.Ignore;
        }

        /// <summary>A line of greeting that reflects the attitude, the hour and, sometimes, a memory.</summary>
        public string GreetingFor(CharacterState npc, long clock)
        {
            if (npc == null || !npc.alive || sim.Player == null) return "";
            int hour = GameCalendar.MinuteOfDay(clock) / 60;
            string hello = hour < 12 ? "Bom dia" : hour < 18 ? "Boa tarde" : "Boa noite";
            string name = sim.Player.firstName;
            NpcMemory vivid = null;
            if (npc.mind != null)
                foreach (var m in npc.mind.memories)
                    if (vivid == null || Math.Abs(m.impact) >= Math.Abs(vivid.impact)) vivid = m;
            bool sad = npc.needs.happiness < SadMood;
            switch (AttitudeToPlayer(npc))
            {
                case NpcAttitude.Hostile:
                    return vivid != null && vivid.impact < 0 ? "\"Não esqueci: " + vivid.text + ".\"" : "\"O que você quer?\"";
                case NpcAttitude.Cold: return "\"Ah. Oi.\"";
                case NpcAttitude.Warm:
                    if (sad) return "\"Oi, " + name + ". Hoje não estou muito bem…\"";
                    return "\"" + hello + ", " + name + "! Tudo bem?\"";
                case NpcAttitude.Close:
                    if (vivid != null && vivid.impact > 0 && Rng.Hash01(Rng.StableHash(npc.id), GameCalendar.DayIndex(clock)) < 0.5f)
                        return "\"" + name + "! Não esqueço: " + vivid.text + ".\"";
                    return "\"" + name + "! Que bom te ver!\"";
            }
            return sad ? "\"" + hello + "…\"" : "\"" + hello + ".\"";
        }

        /// <summary>NPCs the given one calls a friend (other NPCs only).</summary>
        public List<CharacterState> FriendsOf(CharacterState npc) => TiesOf(npc, true);

        /// <summary>NPCs the given one cannot stand (other NPCs only).</summary>
        public List<CharacterState> RivalsOf(CharacterState npc) => TiesOf(npc, false);

        List<CharacterState> TiesOf(CharacterState npc, bool friends)
        {
            var list = new List<CharacterState>();
            if (npc == null) return list;
            foreach (var r in npc.relationships)
            {
                bool match = friends ? r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend : r.kind == RelationKind.Rival;
                if (!match) continue;
                var o = sim.GetCharacter(r.otherId);
                if (o != null && o.alive && !IsPlayer(o)) list.Add(o);
            }
            return list;
        }

        // ------------------------------------------------------------------ hooks for events (events.json)

        /// <summary>
        /// Event roles answered by the NPCs' inner state. <paramref name="rel"/> is the player's bond with the NPC (may be null).
        /// "inviter": likes the player and feels like going out; "birthday": likes the player and has a birthday within
        /// three days; "needy": likes the player and is in a tight spot; "sad_friend": a friend who is feeling down;
        /// "rival": cannot stand the player.
        /// </summary>
        public bool MatchesRole(string role, CharacterState npc, Relationship rel)
        {
            if (rel == null || npc == null || !npc.alive || IsPlayer(npc)) return false;
            long day = sim.Today;
            int age = npc.AgeYears(day), playerAge = sim.PlayerAge;
            bool family = RelationshipSystem.IsFamily(rel.kind);
            bool peers = family || (age >= 18 && playerAge >= 18) || Math.Abs(age - playerAge) <= 4;
            switch (role)
            {
                case "rival":
                    return age >= 8 && peers && !family && (rel.kind == RelationKind.Rival || rel.affinity < 12);
                case "inviter":
                    return age >= 6 && peers && rel.affinity >= 50 && npc.householdId != sim.Player.householdId
                        && npc.needs.happiness >= 40 && !IsSick(npc, day) && npc.personality.extroversion >= 0.3f && Places.plaza != null;
                case "birthday":
                {
                    if (rel.affinity < 35 || age < 5 || npc.householdId == sim.Player.householdId) return false;
                    long until = GameCalendar.DaysPerYear - (day - npc.birthDay) % GameCalendar.DaysPerYear;
                    return until <= 3 || until == GameCalendar.DaysPerYear;
                }
                case "needy":
                {
                    if (age < 18 || rel.affinity < 45 || npc.householdId == sim.Player.householdId) return false;
                    var h = sim.HouseholdOf(npc);
                    return (h != null && h.debt > 0) || (npc.job == null && !npc.retired && age < 65 && npc.needs.happiness < 45);
                }
                case "sad_friend":
                    return peers && rel.affinity >= 55 && age >= 8 && npc.needs.happiness < 38;
            }
            return false;
        }

        /// <summary>
        /// Effects of an event choice that concern the NPC of the event, beyond the shared vocabulary of Effects:
        /// "npcMood" (value), "npcMemory" (text + value as impact) and "npcMoney" (negative: the player pays the NPC's
        /// household; positive: the NPC's household pays the player). Amounts are at price index 1.
        /// </summary>
        public void OnEventChoice(ChoiceDef choice, string npcId) => OnEventEffects(choice?.effects, npcId);

        public void OnEventEffects(List<EffectDef> effects, string npcId)
        {
            if (effects == null) return;
            var npc = sim.GetCharacter(npcId);
            if (npc == null || !npc.alive || IsPlayer(npc)) return;
            foreach (var e in effects)
            {
                switch (e.type)
                {
                    case "npcMood": EnsureMind(npc, sim.Today).moodPending += e.value; break;
                    case "npcMemory": Remember(npc, e.text, e.value); break;
                    case "npcMoney":
                    {
                        if (npc.accountId == sim.Player.accountId) break;
                        double amount = sim.economy.Price(Math.Abs(e.value));
                        if (e.value < 0) sim.economy.TransferUpTo(sim.Player.accountId, npc.accountId, amount, "Ajuda para " + npc.firstName);
                        else sim.economy.TransferUpTo(npc.accountId, sim.Player.accountId, amount, "Recebido de " + npc.firstName);
                        break;
                    }
                }
            }
        }
    }
}
