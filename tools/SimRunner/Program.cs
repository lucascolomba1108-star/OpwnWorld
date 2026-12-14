using System;
using System.IO;
using OpwnWorld.Sim;

/// <summary>
/// Plays a whole life without Unity, using only the routine and a simple policy (apply for jobs, enrol in a course,
/// answer decisions with the first option). Useful to balance content and to prove the simulation is engine-independent.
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

        Console.WriteLine("== " + sim.Player.FullName + ", semente " + seed + " ==");
        int lastAge = -1;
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
        }
        double total1 = sim.economy.TotalMoney();
        Console.WriteLine();
        Console.WriteLine("Dinheiro total na economia: " + GameCalendar.Money(total0) + " -> " + GameCalendar.Money(total1) + " (diferença " + (total1 - total0).ToString("0.00") + ")");
        int alive = 0, employed = 0;
        foreach (var c in sim.state.characters) { if (c.alive) alive++; if (c.alive && c.job != null) employed++; }
        Console.WriteLine("População: " + alive + " vivos de " + sim.state.characters.Count + ", " + employed + " empregados. Relações do jogador: " + sim.Player.relationships.Count);
        foreach (var b in sim.state.businesses)
            Console.WriteLine("   " + b.name.PadRight(28) + " caixa " + GameCalendar.MoneyShort(sim.GetAccount(b.accountId).balance).PadLeft(14) + "  receita " + GameCalendar.MoneyShort(b.lastRevenue).PadLeft(12) + "  lucro " + GameCalendar.MoneyShort(b.lastProfit).PadLeft(12) + "  func " + b.employeeIds.Count);
        return 0;
    }

    static void Policy(Simulation sim)
    {
        var p = sim.Player;
        if (GameCalendar.DayOfMonth(sim.Today) != 2) return;
        if (p.job == null && !p.retired && sim.PlayerAge >= 14)
            foreach (var o in sim.career.GetOpenings(p))
                if (o.eligible) { sim.career.Apply(o); if (p.job != null) break; }
        if (sim.PlayerAge >= 18 && !p.education.InBasicSchool && !p.education.InCourse && p.education.level == EducationLevel.Medio)
            foreach (var c in sim.content.courseList)
                if (c.kind == "superior" && c.cutoff >= 0 && sim.education.CanEnroll(c, out _) && sim.education.TryPublic(c).success) break;
    }
}
