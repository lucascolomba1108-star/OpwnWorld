using System;

namespace OpwnWorld.Sim
{
    // An episode belongs to the player, while grief and lasting injuries belong to people.
    public sealed class Emergency
    {
        public string source = "", report = "", vehicleId = "";
        public bool surgery, airbag, fire, pending, funeral;
        public int hours;
        public long recoveryUntil;
        public double coverage;

        public static void Treat(Simulation sim, Emergency e, float injury, float fatalRisk)
        {
            if (sim.state.meta.gameOver) return;
            var p = sim.Player;
            long priorRecovery = sim.state.emergency.recoveryUntil;
            sim.state.emergency = e;
            e.pending = true;
            p.needs.Add("health", -injury);
            bool critical = injury >= 38 || p.needs.health <= 8;
            if ((p.needs.health <= 0) || (fatalRisk > 0 && sim.Rng.Chance(fatalRisk)))
            {
                e.report = "O SAMU tentou a reanimação, mas os ferimentos foram fatais.";
                sim.EndGame(e.source == "assalto" ? "Morreu ao reagir a um assalto." : "Morreu em uma colisão de trânsito.");
                return;
            }
            e.surgery = critical;
            e.hours = critical ? 24 : injury >= 14 ? 6 : 0;
            e.recoveryUntil = Math.Max(priorRecovery, sim.Today + (critical ? 8 : e.hours > 0 ? 3 : 1));
            e.report = critical ? "Cirurgia de emergência e internação de 24 h." :
                e.hours > 0 ? "Observação no hospital por 6 h." : "Atendimento no local pelo SAMU.";
            if (e.hours > 0) sim.state.meta.AddStat("hospitalizations", 1);
            if (critical && sim.Rng.Chance(.22f))
            {
                p.mobilityLoss = true;
                e.report += " Uma lesão permanente reduziu sua mobilidade.";
            }
            if (e.hours > 0) p.needs.health = Math.Max(p.needs.health, 30);
            p.needs.health = Math.Min(p.needs.health, sim.needs.HealthCap(p));
            sim.Log(LogKind.Health, e.report, true);
        }

        public void Discharge(Simulation sim)
        {
            if (!pending || this != sim.state.emergency || sim.state.meta.gameOver) return;
            pending = false;
            if (hours == 0) return;
            // Consume the stay once, with meals and rest supplied by the hospital.
            int duration = hours;
            hours = 0;
            var n = sim.Player.needs;
            for (int i = 0; i < duration && !sim.state.meta.gameOver; i++)
            {
                n.satiety = Math.Max(70, n.satiety);
                n.energy = Math.Max(65, n.energy);
                n.hygiene = Math.Max(55, n.hygiene);
                sim.time.Advance(60);
            }
            if (!sim.state.meta.gameOver)
                sim.Log(LogKind.Health, "Alta hospitalar. Caminhe com cuidado durante a recuperação.", true);
        }

        public static void Bereavement(Simulation sim)
        {
            var dead = sim.Player;
            var e = sim.state.emergency;
            if (!e.pending) sim.state.emergency = e = new Emergency();
            e.funeral = true;
            sim.state.memorials.Add(dead.id);
            foreach (var r in dead.relationships)
            {
                bool friend = r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend;
                if (!friend && r.kind != RelationKind.Spouse && r.kind != RelationKind.Child &&
                    r.kind != RelationKind.Partner && r.kind != RelationKind.Sibling &&
                    r.kind != RelationKind.Mother && r.kind != RelationKind.Father) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c == null || !c.alive || c.mourningFor == dead.id) continue;
                c.mourningFor = dead.id;
                c.griefUntil = sim.Today + (friend ? 3 : 7);
                c.needs.Add("happiness", friend ? -10 : -22);
                c.needs.Add("stress", friend ? 6 : 12);
            }
        }

        public void Describe(Simulation sim, UiPage page)
        {
            var p = sim.Player;
            if (recoveryUntil > sim.Today)
                page.Row("Recuperação", (recoveryUntil-sim.Today)+" dia(s)", "Mobilidade e saúde máxima reduzidas");
            if (p.mobilityLoss) page.Text("Sequela permanente · mobilidade reduzida");
            if (p.griefUntil > sim.Today)
                page.Row("Luto", (p.griefUntil-sim.Today)+" dia(s)", sim.GetCharacter(p.mourningFor)?.FullName ?? "");
        }
    }
}
