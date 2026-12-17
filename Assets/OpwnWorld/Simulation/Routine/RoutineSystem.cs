using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class Obligation
    {
        public string kind;        // school | course | work
        public string label;
        public int startMin, endMin;
    }

    /// <summary>
    /// Weekly routine: 7 days x 4 periods. Obligations (school, work, course) take precedence in their periods; the rest
    /// follows what the player scheduled. The same executor runs a single afternoon or ten years of life,
    /// always respecting money, opening hours and physical needs.
    /// </summary>
    public class RoutineSystem
    {
        readonly Simulation sim;
        public RoutineSystem(Simulation sim) { this.sim = sim; }

        List<string> Slots => sim.state.routine.slots;

        public void ApplyDefaults()
        {
            int age = sim.PlayerAge;
            string fun = age < 13 ? "play_plaza" : "hangout";
            Slots.Clear();
            for (int d = 0; d < 7; d++)
            {
                bool weekend = d >= 5;
                Slots.Add(weekend ? (age < 13 ? fun : "rest") : "rest");                 // morning
                Slots.Add(weekend ? fun : (age < 18 ? fun : "rest"));                     // afternoon
                Slots.Add(!weekend && age >= 13 && age < 18 ? "study_home" : "rest");     // evening
                Slots.Add("sleep");                                                       // night
            }
        }

        /// <summary>Swaps activities the player has outgrown for the closest equivalent.</summary>
        public void OnBirthday(int age)
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                var a = sim.activities.Get(Slots[i]);
                if (a == null || age > a.maxAge || age < a.minAge) Slots[i] = a != null && a.special == "play" ? "hangout" : "rest";
            }
        }

        public string GetSlot(int weekday, DayPeriod period) => Slots[weekday * 4 + (int)period];

        public void SetSlot(int weekday, DayPeriod period, string activityId)
        {
            if (sim.activities.Get(activityId) != null) Slots[weekday * 4 + (int)period] = activityId;
        }

        public List<ActivityDef> Options()
        {
            var list = new List<ActivityDef>();
            int age = sim.PlayerAge;
            foreach (var a in sim.content.activityList)
                if (a.routine && age >= a.minAge && age <= a.maxAge) list.Add(a);
            return list;
        }

        public Obligation GetObligation(long day, DayPeriod period)
        {
            var p = sim.Player;
            if (period == DayPeriod.Morning && p.education.InBasicSchool && sim.education.IsSchoolDay(day))
                return new Obligation { kind = "school", label = "Escola", startMin = EducationSystem.ClassStart, endMin = EducationSystem.ClassEnd };
            if (period == DayPeriod.Evening && p.education.InCourse && sim.education.IsSchoolDay(day))
                return new Obligation { kind = "course", label = "Curso", startMin = EducationSystem.CourseStart, endMin = EducationSystem.CourseEnd };
            // Working hours come from the job (standard day, half day or a shift variant such as nights or weekends).
            if (sim.career.HasShiftJob(p) && sim.career.IsWorkday(p, day) && sim.career.ShiftBlock(p, period, out int workStart, out int workEnd))
                return new Obligation { kind = "work", label = "Trabalho", startMin = workStart, endMin = workEnd };
            return null;
        }

        /// <summary>Label of what will happen in a period (obligation or scheduled activity).</summary>
        public string Describe(long day, DayPeriod period)
        {
            var ob = GetObligation(day, period);
            if (ob != null) return ob.label;
            var a = sim.activities.Get(GetSlot(GameCalendar.Weekday(day), period));
            return a != null ? a.name : "—";
        }

        /// <summary>Lives the routine automatically until the target minute, a pending decision or the end of the game.</summary>
        /// <summary>True while the character lives by the agenda on their own (advance time, skips): nobody is choosing each action.</summary>
        public bool Running { get; private set; }

        public void RunUntil(long target)
        {
            int guard = 0;
            bool outer = !Running;
            Running = true;
            try
            {
                while (sim.Now < target && !sim.state.meta.gameOver && !sim.events.HasPending && guard++ < 200000)
                    RunBlock(Math.Min(GameCalendar.PeriodEnd(sim.Now), target));
            }
            finally { if (outer) Running = false; }
        }

        void RunBlock(long blockEnd)
        {
            if (sim.crime.ServingBlock(blockEnd)) return;   // behind bars the days belong to the prison
            var p = sim.Player;
            long day = sim.Today;
            long dayStart = day * GameCalendar.MinutesPerDay;
            var period = GameCalendar.PeriodOf(GameCalendar.MinuteOfDay(sim.Now));
            var rest = sim.activities.Get("rest");

            if (period != DayPeriod.Night) Maintenance(blockEnd);

            var ob = GetObligation(day, period);
            // Only a late shift reaches into the night, and only until midnight: after that the night follows the agenda.
            if (period == DayPeriod.Night && ob != null && (ob.kind != "work" || dayStart + ob.startMin >= blockEnd || sim.Now >= dayStart + ob.endMin)) ob = null;
            bool unfit = p.needs.energy < 8 || p.needs.health < 20;
            if (ob != null && !unfit)
            {
                long start = dayStart + ob.startMin, end = Math.Min(dayStart + ob.endMin, blockEnd);
                // School, college and work may be in another walkable district: getting there is a bus ride (fare and time).
                string where = PlaceOf(ob);
                bool walkable = sim.world.DistrictOf(where) != null;
                bool arrived = !walkable || sim.travel.Commute(where, end, ob.kind == "course", start);
                if (sim.Now < start && start < blockEnd) sim.time.Advance((int)(start - sim.Now), rest);
                if (sim.Now >= start && sim.Now < end)
                {
                    int minutes = (int)(end - sim.Now);
                    if (ob.kind == "school") sim.education.ClassBlock(minutes);
                    else if (ob.kind == "course") { if (walkable ? arrived : PayFare()) sim.education.CourseBlock(minutes); }
                    else if (ob.kind == "work")
                    {
                        // Commuting to a place that is off the map costs the round trip once a day (if broke, the worker walks).
                        var biz = sim.GetBusiness(p.job.businessId);
                        if (biz != null && p.job.minutesToday == 0 && sim.content.places.TryGetValue(biz.placeId, out var wp) && wp.offMap) PayFare();
                        sim.career.WorkBlock(minutes);
                    }
                }
                if (period != DayPeriod.Night)
                {
                    if (sim.Now < blockEnd && !sim.state.meta.gameOver) sim.time.Advance((int)(blockEnd - sim.Now), rest);
                    return;
                }
                if (sim.state.meta.gameOver) return;
                day = sim.Today;   // the shift ended at midnight: what is left of the night is slept as usual
            }

            // Free time is spent around home: coming back from another district is a bus ride too.
            sim.travel.Commute(sim.neighborhood.Lodging, blockEnd);
            // Chores first, as far as discipline and the time left allow (the night belongs to sleep).
            if (period != DayPeriod.Night) sim.household.Autopilot(blockEnd);
            int remaining = (int)(blockEnd - sim.Now);
            if (remaining <= 0) return;
            var act = sim.activities.Get(GetSlot(GameCalendar.Weekday(day), period)) ?? rest;
            // The body collects its debts: whatever the agenda says, a tired person sleeps at night.
            if (period == DayPeriod.Night && p.needs.energy < 40) act = sim.activities.Get("sleep") ?? rest;
            else if (unfit || (p.needs.energy < 14 && !act.restful)) act = period == DayPeriod.Night ? sim.activities.Get("sleep") : rest;
            else if (!Allowed(act)) act = rest;
            else if (p.needs.stress > 85 && !act.restful && act.special != "play" && act.special != "social")
            {
                // On the edge of burnout the plan gives way to rest (and the player is told to review the agenda).
                act = rest;
                var cd = sim.state.meta.cooldowns;
                if (!cd.TryGetValue("burnout", out long last) || sim.Today - last >= 14)
                {
                    cd["burnout"] = sim.Today;
                    sim.Log(LogKind.Health, "Esgotado, você largou o que tinha planejado e foi descansar. Vale rever a agenda: falta tempo livre.", true);
                }
            }
            if (!sim.activities.Perform(act, remaining) && sim.Now < blockEnd) sim.time.Advance((int)(blockEnd - sim.Now), rest);
        }

        /// <summary>Routine version of the requirement check: ignores opening hours, keeps age, items and money.</summary>
        bool Allowed(ActivityDef a)
        {
            int age = sim.PlayerAge;
            if (age < a.minAge || age > a.maxAge) return false;
            if (a.requiresItem != "" && !sim.Player.HasItem(a.requiresItem)) return false;
            if (!sim.vehicles.Meets(a.requiresVehicle)) return false;
            if (a.cost > 0 && sim.PlayerMoney < sim.economy.Price(a.cost) * 4) return false;
            return true;
        }

        void Maintenance(long blockEnd)
        {
            var p = sim.Player;
            if (p.needs.satiety < 70 && blockEnd - sim.Now >= 40)
            {
                if (!sim.activities.Meal(p, true))
                {
                    var cd = sim.state.meta.cooldowns;
                    // Last resort once a day: a plate at the community kitchen. Nobody starves, but it is no life.
                    if (p.needs.satiety < 30 && (!cd.TryGetValue("soup", out long soup) || soup != sim.Today))
                    {
                        cd["soup"] = sim.Today;
                        sim.time.Advance(30, sim.activities.Get("eat_home"));
                        p.needs.Add("satiety", 40);
                        p.needs.Add("happiness", -2);
                    }
                    if (!cd.TryGetValue("nofood", out long last) || sim.Today - last >= 7)
                    {
                        cd["nofood"] = sim.Today;
                        sim.Log(LogKind.Health, "Não há comida em casa nem dinheiro para comer fora. Você tem se virado com um prato por dia num refeitório comunitário.", true);
                    }
                }
            }
            if (p.needs.hygiene < 45 && blockEnd - sim.Now >= 20) sim.activities.Perform(sim.activities.Get("shower"), 15);
        }

        /// <summary>Place where an obligation happens: the school, the college or the workplace.</summary>
        string PlaceOf(Obligation ob)
        {
            if (ob.kind == "work") return sim.GetBusiness(sim.Player.job.businessId)?.placeId;
            if(ob.kind=="school" && sim.neighborhood.Campus!="") return sim.neighborhood.Campus;
            string type = ob.kind == "school" ? "school" : "college";
            foreach (var place in sim.content.placeList) if (place.type == type) return place.id;
            return null;
        }

        bool PayFare()
        {
            double fare = sim.economy.Price(sim.content.economy.busFare * 2);
            return sim.economy.Transfer(sim.Player.accountId, sim.state.economy.treasuryAccountId, fare, "Ônibus");
        }
    }
}
