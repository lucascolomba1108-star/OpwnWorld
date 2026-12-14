using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class JobOpening
    {
        public string businessId, professionId, title, placeName;
        public int level;
        public bool partTime, apprentice, eligible;
        public string reason = "";
        public double salary;
    }

    /// <summary>
    /// Generic professional engine. Every profession is data (requirements, levels, salaries, skill, attribute weights);
    /// hiring, shifts, monthly reviews, promotions, dismissals and payroll are the same code for all of them,
    /// and for NPCs and the player alike.
    /// </summary>
    public class CareerSystem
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
            return c.job.apprentice ? "Jovem Aprendiz (" + p.name + ")" : Level(c).title;
        }

        public bool IsManager(CharacterState c)
        {
            var l = Level(c);
            return l != null && (l.managerial || Prof(c).id == "empresario");
        }

        public double MonthlyGross(CharacterState c)
        {
            var p = Prof(c);
            if (p == null || p.selfEmployed) return 0;
            return Math.Round(sim.economy.Wage(Level(c).salary * c.job.raise) * (c.job.partTime ? 0.5 : 1.0));
        }

        public int ShiftStart(CharacterState c) => c.job != null && c.job.partTime ? PartStart : FullStart;
        public int ShiftMinutes(CharacterState c) => c.job != null && c.job.partTime ? 240 : 480;

        public bool HasShiftJob(CharacterState c)
        {
            var p = Prof(c);
            return p != null && !p.selfEmployed;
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
            if (age >= ForcedRetirementAge && !prof.selfEmployed) { reason = "Contratam até os " + (ForcedRetirementAge - 1) + " anos"; return false; }
            if (apprentice && !c.education.InBasicSchool) { reason = "Aprendiz precisa estar estudando"; return false; }
            if (c.education.level < prof.RequiredLevel && !apprentice)
            {
                reason = "Exige " + EducationSystem.LevelName(prof.RequiredLevel);
                return false;
            }
            if (prof.requiredCourse != "" && !c.education.completedCourses.Contains(prof.requiredCourse))
            {
                reason = "Exige " + sim.content.courses[prof.requiredCourse].name;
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
            long month = GameCalendar.MonthIndex(sim.Today);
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
                    bool free = CountInProfession(b, prof.id) < slot.slots;
                    float turnover = 0.55f - sim.state.economy.unemployment * 2.2f;
                    if (!free && Rng.Hash01(month, Rng.StableHash(b.id + prof.id)) > turnover) continue;
                    var o = new JobOpening { businessId = b.id, professionId = prof.id, placeName = b.name };
                    o.eligible = CheckRequirements(c, prof, out o.reason, out o.apprentice);
                    o.partTime = o.apprentice || c.education.InBasicSchool;
                    o.level = o.apprentice ? 0 : StartLevel(c, prof);
                    o.title = o.apprentice ? "Jovem Aprendiz (" + prof.name + ")" : prof.levels[o.level].title;
                    o.salary = Math.Round(sim.economy.Wage(prof.levels[o.level].salary) * (o.partTime ? 0.5 : 1.0));
                    if (o.eligible && sim.state.meta.cooldowns.TryGetValue(CooldownKey(o), out long until) && until > sim.Today)
                    {
                        o.eligible = false;
                        o.reason = "Tente novamente em " + (until - sim.Today) + " dias";
                    }
                    list.Add(o);
                }
            }
            return list;
        }

        static string CooldownKey(JobOpening o) => "apply:" + o.businessId + ":" + o.professionId;

        /// <summary>Experienced candidates may start above the entry level (never directly in a managerial role).</summary>
        int StartLevel(CharacterState c, ProfessionDef prof)
        {
            float exp = c.experience.TryGetValue(prof.id, out var e) ? e : 0;
            float skill = c.Skill(prof.mainSkill);
            int level = 0;
            for (int i = 1; i < prof.levels.Count; i++)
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
            + c.attr.discipline * 0.1f + WeightedAttributes(c, prof) * 0.2f - sim.state.economy.unemployment * 60f;

        /// <summary>The player applies: a one-hour interview whose outcome depends on attributes, skill and the job market.</summary>
        public ActionResult Apply(JobOpening o)
        {
            var p = sim.Player;
            var prof = sim.content.professions[o.professionId];
            if (!o.eligible) return ActionResult.Fail(o.reason);
            sim.time.Advance(60);
            float score = InterviewScore(p, prof) + sim.Rng.Noise(12);
            if (o.apprentice) score += 10;
            if (score >= prof.difficulty + 15)
            {
                Hire(p, sim.GetBusiness(o.businessId), prof, o.level, o.partTime, o.apprentice);
                p.needs.Add("happiness", 12);
                string msg = "Contratado! Você agora é " + o.title + " em " + o.placeName + " (" + GameCalendar.Money(o.salary) + "/mês).";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            sim.state.meta.cooldowns[CooldownKey(o)] = sim.Today + 28;
            p.needs.Add("happiness", -5);
            p.attr.Add("communication", 0.4f);
            string fail = "Não foi dessa vez: " + o.placeName + " escolheu outro candidato para " + o.title + ".";
            sim.Log(LogKind.Career, fail);
            return ActionResult.Fail(fail);
        }

        public void Hire(CharacterState c, BusinessState b, ProfessionDef prof, int level, bool partTime, bool apprentice)
        {
            if (c.job != null) Leave(c);
            c.job = new JobState { professionId = prof.id, level = level, businessId = b != null ? b.id : "", partTime = partTime, apprentice = apprentice, startDay = sim.Today, performance = 50 };
            c.retired = false;
            if (b != null && !b.employeeIds.Contains(c.id)) b.employeeIds.Add(c.id);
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
            if (c == sim.Player) sim.Log(LogKind.Career, "Você pediu demissão do cargo de " + title + ".", true);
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
                + ". A aposentadoria de " + GameCalendar.Money(sim.economy.Wage(sim.content.economy.pension)) + " cai todo mês.", true);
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
            }
        }

        public void BecomeOwner(BusinessState b)
        {
            var p = sim.Player;
            var prof = sim.content.professions.TryGetValue("empresario", out var e) ? e : null;
            if (prof == null) return;
            if (p.job == null || p.job.businessId == b.id)
            {
                Leave(p);
                p.job = new JobState { professionId = prof.id, businessId = b.id, startDay = sim.Today, performance = 60 };
            }
        }

        // ------------------------------------------------------------------ shifts

        public bool IsWorkday(long day) => GameCalendar.Weekday(day) < 5;

        public bool CanWorkNow(out string reason)
        {
            reason = "";
            var p = sim.Player;
            if (!HasShiftJob(p)) { reason = "Você não trabalha aqui"; return false; }
            if (!IsWorkday(sim.Today)) { reason = "Hoje não é dia de expediente"; return false; }
            if (p.job.workedToday) { reason = "Você já cumpriu o turno de hoje"; return false; }
            int mod = GameCalendar.MinuteOfDay(sim.Now);
            if (mod < 5 * 60) { reason = "Ainda é madrugada"; return false; }
            if (mod > ShiftEnd - ShiftMinutes(p) * 0.6f) { reason = "Tarde demais para começar o turno"; return false; }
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
            sim.time.Advance(minutes, act);
            float h = minutes / 60f;
            p.AddSkill(prof.mainSkill, (manual ? 0.02f : 0.013f) * h);
            p.attr.Add("discipline", 0.004f * h);
            if (p.job == null) return; // could have changed during time advance (month rollover)
            p.job.monthMinutesToday += minutes;
            if (p.job.monthMinutesToday >= ShiftMinutes(p) * 0.6f) p.job.workedToday = true;
        }

        /// <summary>Manual path: the player goes to work now and stays until the end of the shift. Triggers a work decision.</summary>
        public ActionResult WorkNow()
        {
            if (!CanWorkNow(out string reason)) return ActionResult.Fail(reason);
            var p = sim.Player;
            long dayStart = sim.Today * GameCalendar.MinutesPerDay;
            long start = dayStart + ShiftStart(p);
            if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), sim.content.activities["rest"]);
            long noon = dayStart + 12 * 60;
            if (sim.Now < noon)
            {
                WorkBlock((int)(noon - sim.Now), true);
                sim.activities.Meal(p, true);
                long one = dayStart + 13 * 60;
                if (sim.Now < one) sim.time.Advance((int)(one - sim.Now), sim.content.activities["rest"]);
            }
            long end = dayStart + ShiftEnd;
            if (sim.Now < end) WorkBlock((int)(end - sim.Now), true);
            if (p.job != null)
            {
                p.job.monthManual++;
                p.job.performance = MathUtil.Clamp100(p.job.performance + 0.6f);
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
            p.AddSkill("gestao", 0.5f);
            if (p.job != null) { p.job.monthManual++; p.job.mode = WorkMode.Managerial; }
            if (!sim.events.TriggerContext("manager")) return ActionResult.Ok("Reunião de gestão concluída sem novidades.");
            return ActionResult.Ok("Reunião de gestão concluída.");
        }

        public ActionResult AskRaise()
        {
            var p = sim.Player;
            if (!HasShiftJob(p)) return ActionResult.Fail("Você não tem um emprego");
            if (sim.state.meta.cooldowns.TryGetValue("raise", out long until) && until > sim.Today)
                return ActionResult.Fail("Você pediu aumento há pouco tempo. Aguarde " + (until - sim.Today) + " dias.");
            sim.time.Advance(15);
            sim.state.meta.cooldowns["raise"] = sim.Today + 168;
            float chance = (p.job.performance - 55) / 40f + (p.attr.communication - 50) / 200f;
            if (sim.Rng.Value() < chance)
            {
                p.job.raise *= 1.06f;
                string msg = "Aumento concedido! Seu salário passou para " + GameCalendar.Money(MonthlyGross(p)) + ".";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            p.needs.Add("stress", 4);
            return ActionResult.Fail("O gerente disse que ainda não é o momento. Melhore seu desempenho e tente de novo.");
        }

        public void DayEnd(long day)
        {
            var p = sim.Player;
            if (p?.job == null || !p.alive) return;
            if (HasShiftJob(p) && IsWorkday(day))
            {
                p.job.monthWorkdays++;
                if (p.job.workedToday) p.job.monthWorked++;
            }
            p.job.workedToday = false;
            p.job.monthMinutesToday = 0;
        }

        // ------------------------------------------------------------------ monthly

        public void MonthlyPayroll(long day)
        {
            PlayerRetirementCheck(day);
            var chars = sim.state.characters;
            for (int i = 0; i < chars.Count; i++)
            {
                var c = chars[i];
                if (!c.alive || c.job == null) continue;
                var prof = Prof(c);
                if (prof == null) { c.job = null; continue; }
                if (prof.selfEmployed) { SelfEmployedMonth(c, prof); continue; }
                bool isPlayer = c == sim.Player;
                var biz = sim.GetBusiness(c.job.businessId);
                float ratio = isPlayer ? (c.job.monthWorkdays > 0 ? c.job.monthWorked / (float)c.job.monthWorkdays : 1f) : 0.97f;
                double gross = Math.Round(MonthlyGross(c) * ratio);
                double paid = 0;
                if (biz != null && gross > 0)
                {
                    double tax = Math.Round(Math.Max(0, gross - sim.economy.Wage(sim.content.economy.taxFreeLimit)) * sim.content.economy.incomeTaxRate);
                    var bacc = sim.GetAccount(biz.accountId);
                    if (bacc.balance >= gross)
                    {
                        sim.economy.Transfer(biz.accountId, c.accountId, gross - tax, "Salário: " + biz.name);
                        sim.economy.Transfer(biz.accountId, sim.state.economy.treasuryAccountId, tax, "Imposto de renda");
                        paid = gross - tax;
                    }
                    else
                    {
                        paid = sim.economy.TransferUpTo(biz.accountId, c.accountId, gross - tax, "Salário parcial: " + biz.name);
                    }
                    biz.monthCosts += paid + (paid >= gross - tax ? tax : 0);
                    if (paid < gross - tax - 1)
                    {
                        // The employer cannot make payroll: it lets people go.
                        if (isPlayer) sim.Log(LogKind.Career, biz.name + " está em crise e atrasou parte do seu salário.", true);
                        if (!isPlayer || c.job.performance < 60) { Fire(c, "A empresa cortou custos."); continue; }
                    }
                }
                c.job.lastPay = paid;
                if (isPlayer) sim.economy.NoteEarned(paid);
                // Experience is counted in full-time months: a part-time or apprentice month is worth half.
                float months = ratio * (c.job.partTime ? 0.5f : 1f);
                c.experience[prof.id] = (c.experience.TryGetValue(prof.id, out var ex) ? ex : 0) + months;
                c.job.monthsInLevel += months;
                if (isPlayer)
                {
                    if (paid > 0) sim.Log(LogKind.Money, "Salário recebido: " + GameCalendar.Money(paid) + " (" + Title(c) + ").");
                    ReviewPlayer(c, prof, biz, ratio);
                }
                else ReviewNpc(c, prof);
                if (c.job != null) { c.job.monthWorked = 0; c.job.monthWorkdays = 0; c.job.monthManual = 0; }
            }
        }

        void ReviewPlayer(CharacterState c, ProfessionDef prof, BusinessState biz, float ratio)
        {
            var job = c.job;
            int age = c.AgeYears(sim.Today);
            // Contract changes as the worker grows up / leaves school.
            if (job.apprentice && age >= prof.minAge)
            {
                job.apprentice = false;
                sim.Log(LogKind.Career, "Seu contrato de aprendiz terminou e você foi efetivado como " + Level(c).title + ".", true);
            }
            if (job.partTime && !job.apprentice && !c.education.InBasicSchool)
            {
                job.partTime = false;
                sim.Log(LogKind.Career, "Você passou a trabalhar em período integral. Novo salário: " + GameCalendar.Money(MonthlyGross(c)) + ".", true);
            }

            float target = 22 + WeightedAttributes(c, prof) * 0.4f + c.Skill(prof.mainSkill) * 0.3f + (c.needs.energy - 50) * 0.1f
                           - c.needs.stress * 0.1f + Math.Min(15, job.monthManual * 3) + (ratio - 0.9f) * 60f;
            job.performance = MathUtil.Clamp100(MathUtil.Lerp(job.performance, target, 0.4f) + sim.Rng.Noise(4));

            if (job.monthWorkdays >= 5 && ratio < 0.6f)
            {
                job.warnings++;
                sim.Log(LogKind.Career, "Advertência por faltas no trabalho (" + job.warnings + "/2).", true);
            }
            else if (job.performance < 22)
            {
                job.warnings++;
                sim.Log(LogKind.Career, "Advertência por baixo desempenho (" + job.warnings + "/2).", true);
            }
            else if (job.performance > 55 && job.warnings > 0 && job.monthsInLevel > 3) job.warnings = 0;

            if (job.warnings >= 2) { Fire(c, "Advertências acumuladas."); return; }
            if (sim.state.economy.phase == 2 && job.performance < 45 && sim.Rng.Chance(sim.state.economy.unemployment * 0.35f))
            {
                Fire(c, "Corte de pessoal por causa da recessão.");
                return;
            }
            TryPromote(c, prof, biz, true);
        }

        void TryPromote(CharacterState c, ProfessionDef prof, BusinessState biz, bool isPlayer)
        {
            var job = c.job;
            if (job.apprentice || job.partTime || job.level >= prof.levels.Count - 1) return;
            var next = prof.levels[job.level + 1];
            float exp = c.experience.TryGetValue(prof.id, out var e) ? e : 0;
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
                    if (o != null && o != c && o.job != null && o.job.professionId == prof.id && o.job.level == job.level + 1) incumbent = o;
                }
                if (incumbent != null) chance *= 0.3f;
            }
            if (!sim.Rng.Chance(chance)) return;
            if (incumbent != null && incumbent.job.level < prof.levels.Count - 1) incumbent.job.level++; // moves up, freeing the seat
            job.level++;
            job.monthsInLevel = 0;
            if (isPlayer)
            {
                c.attr.Add("reputation", 3);
                c.needs.Add("happiness", 12);
                sim.Log(LogKind.Career, "Promoção! Você agora é " + next.title + ", com salário de " + GameCalendar.Money(MonthlyGross(c)) + ".", true);
            }
        }

        void ReviewNpc(CharacterState c, ProfessionDef prof)
        {
            var job = c.job;
            float target = 35 + WeightedAttributes(c, prof) * 0.35f + c.personality.diligence * 25f;
            job.performance = MathUtil.Clamp100(MathUtil.Lerp(job.performance, target, 0.3f) + sim.Rng.Noise(5));
            c.AddSkill(prof.mainSkill, 0.8f);
            if (job.level < prof.levels.Count - 1)
            {
                var next = prof.levels[job.level + 1];
                float exp = c.experience.TryGetValue(prof.id, out var e) ? e : 0;
                bool seatFree = !next.managerial || !SeatTaken(sim.GetBusiness(job.businessId), prof.id, job.level + 1, c);
                if (seatFree && exp >= next.minExperience && job.monthsInLevel >= (next.managerial ? 24 : 12) && job.performance > 55 && sim.Rng.Chance(0.03f + c.personality.ambition * 0.04f))
                {
                    job.level++;
                    job.monthsInLevel = 0;
                    sim.npcs.Notable(c, "foi promovido(a) a " + next.title);
                }
            }
        }

        /// <summary>True when someone else at the business already holds that level (or a higher one) of the profession.</summary>
        bool SeatTaken(BusinessState biz, string professionId, int level, CharacterState except)
        {
            if (biz == null) return false;
            foreach (var id in biz.employeeIds)
            {
                var o = sim.GetCharacter(id);
                if (o != null && o != except && o.job != null && o.job.professionId == professionId && o.job.level >= level) return true;
            }
            return false;
        }

        void SelfEmployedMonth(CharacterState c, ProfessionDef prof)
        {
            if (c != sim.Player) return;
            if (prof.id == "influenciador")
            {
                float followers = sim.state.meta.Stat("followers");
                int level = 0;
                for (int i = 0; i < prof.levels.Count; i++) if (followers >= prof.levels[i].minExperience * 1000f) level = i;
                c.job.level = level;
                double income = Math.Round(followers * 0.03 * sim.state.economy.priceIndex);
                if (income > 0 && sim.economy.Transfer(sim.state.economy.worldAccountId, c.accountId, income, "Publicidade"))
                {
                    sim.economy.NoteEarned(income);
                    sim.Log(LogKind.Money, "Receita de publicidade nas redes: " + GameCalendar.Money(income) + ".");
                }
                c.job.lastPay = income;
                c.experience[prof.id] = (c.experience.TryGetValue(prof.id, out var ex) ? ex : 0) + 1;
            }
            else if (prof.id == "empresario")
            {
                double worth = sim.economy.NetWorth(c);
                int level = 0;
                for (int i = 0; i < prof.levels.Count; i++) if (worth >= prof.levels[i].salary) level = i;
                c.job.level = level; // for owners, "salary" in data is the net-worth threshold of each title
                c.experience[prof.id] = (c.experience.TryGetValue(prof.id, out var ex) ? ex : 0) + 1;
                if (sim.business.OwnedBy(c.id).Count == 0) c.job = null;
            }
        }

        /// <summary>Called when the player's follower count changes: becoming an influencer is automatic and data-driven.</summary>
        public void UpdateInfluencer()
        {
            var p = sim.Player;
            if (p.job != null || !sim.content.professions.TryGetValue("influenciador", out var prof)) return;
            if (sim.state.meta.Stat("followers") >= prof.levels[0].minExperience * 1000f && prof.levels[0].minExperience > 0 || sim.state.meta.Stat("followers") >= 1000)
            {
                p.job = new JobState { professionId = prof.id, businessId = "", startDay = sim.Today, performance = 60 };
                sim.Log(LogKind.Career, "Seu perfil cresceu: você agora é considerado influenciador e começa a receber por publicidade.", true);
            }
        }
    }
}
