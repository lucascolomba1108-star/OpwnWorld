using System;
using System.Collections.Generic;
using System.IO;
using OpwnWorld.Sim;

/// <summary>
/// Plays a whole life without Unity, using only the routine and a simple policy (apply for jobs, enrol in a course,
/// answer decisions with the first option). Useful to balance content and to prove the simulation is engine-independent.
/// Each seed gives the player a vocation (a profession of the catalogue): the policy studies for it and applies to it,
/// taking the best-paid job available in the meantime, so different seeds exercise different careers.
/// </summary>
static class Program
{
    static string FindContent()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            string c = Path.Combine(dir.FullName, "Assets", "OpwnWorld", "Resources", "Content");
            if (Directory.Exists(c)) return c;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Content folder not found");
    }

    static int Main(string[] args)
    {
        long seed = args.Length > 0 ? long.Parse(args[0]) : 2026;
        int untilAge = args.Length > 1 ? int.Parse(args[1]) : 30;
        bool verbose = args.Length > 2;
        string root = FindContent();
        var content = ContentDatabase.Load(n => File.ReadAllText(Path.Combine(root, n + ".json")));
        var sim = Simulation.NewGame(content, new NewGameOptions { seed = seed, firstName = "Lucas" });
        double total0 = sim.economy.TotalMoney();
        sim.OnLog += e => { if (e.important || verbose) Console.WriteLine("   " + GameCalendar.FormatDay(GameCalendar.DayIndex(e.minute)) + "  " + e.text); };

        vocation = Vocation(sim, seed);
        Console.WriteLine("== " + sim.Player.FullName + ", semente " + seed + ", vocação: " + vocation.name + " ==");
        int lastAge = -1;
        var held = new SortedSet<string>();       // professions some neighbour worked in at any point
        var playerJobs = new List<string>();      // professions of the player, in order
        while (sim.PlayerAge < untilAge && !sim.state.meta.gameOver)
        {
            if (sim.PlayerAge != lastAge)
            {
                lastAge = sim.PlayerAge;
                var p = sim.Player;
                var hh = sim.HouseholdOf(p);
                Console.WriteLine();
                Console.WriteLine("-- " + lastAge + " anos | " + sim.education.Describe(p) + " | " + sim.career.Title(p)
                    + " | saldo " + GameCalendar.Money(sim.PlayerMoney) + " + poupança " + GameCalendar.Money(sim.AccountOf(p).savings)
                    + " | família " + GameCalendar.Money(sim.GetAccount(hh.accountId).balance) + (hh.debt > 0 ? " (dívida " + GameCalendar.Money(hh.debt) + ")" : ""));
                Console.WriteLine("   necessidades: saúde " + p.needs.health.ToString("0") + " energia " + p.needs.energy.ToString("0") + " comida " + p.needs.satiety.ToString("0")
                    + " bem-estar " + p.needs.happiness.ToString("0") + " estresse " + p.needs.stress.ToString("0")
                    + " | int " + p.attr.intelligence.ToString("0") + " com " + p.attr.communication.ToString("0") + " car " + p.attr.charisma.ToString("0")
                    + " disc " + p.attr.discipline.ToString("0") + " fit " + p.attr.fitness.ToString("0") + " rep " + p.attr.reputation.ToString("0")
                    + " | economia: " + EconomySystem.PhaseName(sim.state.economy.phase) + " preços x" + sim.state.economy.priceIndex.ToString("0.00"));
            }
            sim.routine.RunUntil((sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60);
            while (sim.events.HasPending)
            {
                var v = sim.events.GetPending();
                int choice = 0;
                for (int i = 0; i < v.choices.Count; i++) if (v.choices[i].enabled) { choice = i; break; }
                sim.events.Resolve(choice);
            }
            Policy(sim);
            if (GameCalendar.DayOfMonth(sim.Today) == 3)
            {
                foreach (var c in sim.state.characters)
                    if (c.alive && c != sim.Player && c.job != null) held.Add(c.job.professionId);
                var pj = sim.Player.job;
                if (pj != null && (playerJobs.Count == 0 || playerJobs[playerJobs.Count - 1] != pj.professionId)) playerJobs.Add(pj.professionId);
            }
        }
        double total1 = sim.economy.TotalMoney();
        Console.WriteLine();
        Console.WriteLine("Dinheiro total na economia: " + GameCalendar.Money(total0) + " -> " + GameCalendar.Money(total1) + " (diferença " + (total1 - total0).ToString("0.00") + ")");
        int alive = 0, employed = 0;
        foreach (var c in sim.state.characters) { if (c.alive) alive++; if (c.alive && c.job != null) employed++; }
        Console.WriteLine("População: " + alive + " vivos de " + sim.state.characters.Count + ", " + employed + " empregados. Relações do jogador: " + sim.Player.relationships.Count);
        foreach (var b in sim.state.businesses)
            Console.WriteLine("   " + b.name.PadRight(28) + " caixa " + GameCalendar.MoneyShort(sim.GetAccount(b.accountId).balance).PadLeft(14) + "  receita " + GameCalendar.MoneyShort(b.lastRevenue).PadLeft(12) + "  lucro " + GameCalendar.MoneyShort(b.lastProfit).PadLeft(12) + "  func " + b.employeeIds.Count);

        // Careers: who works as what now, which professions were ever exercised, and the player's own path.
        var now = new SortedDictionary<string, int>();
        foreach (var c in sim.state.characters)
            if (c.alive && c != sim.Player && c.job != null) now[c.job.professionId] = (now.TryGetValue(c.job.professionId, out int n) ? n : 0) + 1;
        var parts = new List<string>();
        foreach (var kv in now) parts.Add(kv.Key + " " + kv.Value);
        Console.WriteLine("Vizinhos empregados hoje: " + string.Join(", ", parts));
        Console.WriteLine("Profissões exercidas por vizinhos ao longo da vida: " + held.Count + " de " + sim.content.professionList.Count + " (" + string.Join(", ", held) + ")");
        parts.Clear();
        foreach (var id in playerJobs) parts.Add(id + " " + (sim.Player.experience.TryGetValue(id, out float months) ? months : 0).ToString("0") + "m");
        Console.WriteLine("Carreira do jogador: " + (parts.Count == 0 ? "nunca trabalhou" : string.Join(" -> ", parts)) + " | cargo final: " + sim.career.Title(sim.Player));
        return 0;
    }

    static ProfessionDef vocation;

    /// <summary>The profession this seed's player aims for (anything with an employer or with clients).</summary>
    static ProfessionDef Vocation(Simulation sim, long seed)
    {
        var list = new List<ProfessionDef>();
        foreach (var prof in sim.content.professionList)
            if (!prof.selfEmployed || CareerSystem.IsFreelance(prof)) list.Add(prof);
        return list[(int)(Math.Abs(seed) % list.Count)];
    }

    static void Policy(Simulation sim)
    {
        var p = sim.Player;
        if (GameCalendar.DayOfMonth(sim.Today) != 2) return;
        var edu = p.education;

        // Study for the vocation first: public entrance exam when there is one, otherwise pay if the money covers a few months.
        if (vocation.requiredCourse != "" && !edu.InCourse && !sim.career.CheckRequirements(p, vocation, out _, out _))
        {
            var course = sim.content.courses[vocation.requiredCourse];
            if (sim.education.CanEnroll(course, out _)
                && !(course.cutoff >= 0 && sim.education.TryPublic(course).success)
                && sim.PlayerMoney >= sim.economy.Price(course.tuition) * 3)
                sim.education.EnrollPrivate(course);
        }

        if (!p.retired && sim.PlayerAge >= 14)
        {
            var openings = sim.career.GetOpenings(p);
            // A vocation that asks for experience in the field is reached through its closest related profession.
            string goal = vocation.id;
            if (vocation.requiredExperience > 0 && sim.career.EffectiveExperience(p, vocation) < vocation.requiredExperience)
            {
                float share = 0f;
                foreach (var kv in vocation.related)
                    if (kv.Value > share) { share = kv.Value; goal = kv.Key; }
            }
            bool inGoal = p.job != null && p.job.professionId == goal;
            JobOpening best = null;
            foreach (var o in openings)
            {
                if (!o.eligible || o.shiftId != "") continue;
                if (o.professionId == goal) { best = o; break; }
                if (p.job == null && (best == null || o.salary > best.salary)) best = o;
            }
            if (best != null && !inGoal && (p.job == null || best.professionId == goal)) sim.career.Apply(best);
        }

        if (sim.PlayerAge >= 18 && !edu.InBasicSchool && !edu.InCourse && edu.level == EducationLevel.Medio && vocation.RequiredLevel < EducationLevel.Superior)
            return;
        if (sim.PlayerAge >= 18 && !edu.InBasicSchool && !edu.InCourse && edu.level == EducationLevel.Medio)
            foreach (var c in sim.content.courseList)
                if (c.kind == "superior" && c.cutoff >= 0 && sim.education.CanEnroll(c, out _) && sim.education.TryPublic(c).success) break;
    }
}
