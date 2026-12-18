using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// What happens when things go wrong in the street: an exchange of fire, decided round by round, and a getaway,
    /// decided stretch by stretch. Both are game rules (odds shown before every choice) and both end the same few ways:
    /// away, caught, hurt. A robbery under way uses them; so can anything else that ends with the police at the door.
    /// </summary>
    public partial class CrimeSystem
    {
        public const float DownAt = 15f;              // health under which nobody keeps running
        const float HealthFloor = 3f;                 // a wound alone never takes the last of it: that is decided by the rules below

        /// <summary>A wound. Returns the words for it.</summary>
        string Wound(float damage)
        {
            damage = (float)Math.Round(damage);
            P.needs.health = Math.Max(HealthFloor, P.needs.health - damage);
            P.needs.Add("stress", 8);
            return " Você foi atingido (saúde -" + damage.ToString("0") + ").";
        }

        // ------------------------------------------------------------------------------------------ exchange of fire

        public void StartFight(string foe, float pressure, string line)
        {
            var f = new FightState { foe = foe, pressure = Math.Max(10f, pressure), cover = 50f, clock = sim.Now };
            S.fight = f;
            if (S.heist != null) S.heist.shots = true;
            Tell(f.log, line);
        }

        static void Tell(List<string> log, string line) { log.Add(line); while (log.Count > 4) log.RemoveAt(0); }

        float Backup => S.heist != null ? CrewLevel(S.heist.crew, "cobertura") : 0f;

        public float ShootOdds()
        {
            var f = S.fight;
            return f == null ? 0 : MathUtil.Clamp(0.30f + P.Skill("seguranca") / 160f + Backup / 400f + (f.cover - 50f) / 400f, 0.12f, 0.88f);
        }

        /// <summary>Odds of being hit this round (behind cover, a fraction of it).</summary>
        public float HitRisk(float factor = 1f)
        {
            var f = S.fight;
            return f == null ? 0 : MathUtil.Clamp((0.16f + f.pressure / 320f - f.cover / 500f) * factor, 0.03f, 0.7f);
        }

        public float RunOdds()
        {
            var f = S.fight;
            return f == null ? 0 : MathUtil.Clamp(0.75f - f.pressure / 160f + P.attr.fitness / 400f, 0.08f, 0.9f);
        }

        public ActionResult FightShoot()
        {
            var f = S.fight;
            if (f == null) return ActionResult.Fail("Agora não");
            if (!P.HasItem("arma")) return ActionResult.Fail("Você não tem arma");
            string text;
            if (sim.Rng.Chance(ShootOdds()))
            {
                f.pressure -= sim.Rng.Range(18f, 30f) + Backup / 12f;
                f.hits++;
                P.AddSkill("seguranca", 1.2f);
                text = "Você acertou. Eles recuam para trás das viaturas.";
            }
            else text = "Seus tiros não acertaram ninguém.";
            f.cover = Math.Max(10f, f.cover - 12f);   // whoever fires shows themselves
            if (f.pressure <= 0) { Tell(f.log, text); return FightOver("open"); }
            return Round(f, 1f, text);
        }

        public ActionResult FightCover()
        {
            var f = S.fight;
            if (f == null) return ActionResult.Fail("Agora não");
            f.cover = Math.Min(90f, f.cover + 25f);
            return Round(f, 0.4f, "Você se abaixa atrás do que há por perto.");
        }

        public ActionResult FightRun()
        {
            var f = S.fight;
            if (f == null) return ActionResult.Fail("Agora não");
            if (sim.Rng.Chance(RunOdds())) { Tell(f.log, "Você corre abaixado e alcança a rua de trás."); return FightOver("run"); }
            return Round(f, 1.2f, "Fogo cruzado: não deu para sair de onde está.");
        }

        public ActionResult FightSurrender()
        {
            if (S.fight == null) return ActionResult.Fail("Agora não");
            return FightOver("surrender");
        }

        /// <summary>The other side answers, and more of them arrive.</summary>
        ActionResult Round(FightState f, float riskFactor, string text)
        {
            f.round++;
            if (sim.Rng.Chance(HitRisk(riskFactor)))
            {
                if (f.critical)
                {
                    Tell(f.log, text + " Você foi atingido de novo.");
                    return FightOver(sim.Rng.Chance(0.6f) ? "dead" : "down");
                }
                text += Wound(sim.Rng.Range(12f, 26f));
                if (P.needs.health <= DownAt) { f.critical = true; text += " Você está gravemente ferido."; }
            }
            f.pressure += 5f + f.round * 2f;
            Tell(f.log, text);
            return ActionResult.Ok(text);
        }

        ActionResult FightOver(string how)
        {
            var f = S.fight;
            S.fight = null;
            if (S.heist != null) { S.heist.hits += f.hits; S.heist.shots = true; }
            else streetHits = f.hits;
            if (how == "open") { StartChase(65f, "O caminho abriu. Você corre para sair dali."); return ActionResult.Ok("O caminho abriu."); }
            if (how == "run") { StartChase(45f - f.pressure / 4f, "Você saiu do cerco, mas eles vêm atrás."); return ActionResult.Ok("Você saiu do cerco."); }
            if (how == "dead")
            {
                S.heist = null; S.chase = null;
                LastOperation = "Você não resistiu aos ferimentos.";
                sim.state.emergency = new Emergency { source = "tiroteio", pending = true, report = LastOperation };
                sim.EndGame("Morreu numa troca de tiros com " + f.foe + ".");
                return ActionResult.Ok(LastOperation);
            }
            return S.heist != null ? EndHeist(how) : EndStreet(how);
        }

        // ------------------------------------------------------------------------------------------ getaway

        int streetHits;

        public ChaseSegmentDef Segment(string id) { foreach (var s in Hx.segments) if (s.id == id) return s; return null; }

        public void StartChase(float lead, string line)
        {
            var c = new ChaseState { lead = MathUtil.Clamp(lead, 5f, 95f), clock = sim.Now, press = S.heist != null ? HeistDef(S.heist.targetId).pursuit : 1f };
            var v = sim.vehicles.Active;
            var def = sim.vehicles.Def(v);
            bool driver = S.heist != null && CrewLevel(S.heist.crew, "motorista") > 0;
            if (S.hotCar > 0) { c.ride = "hot"; c.rideName = "o carro roubado"; c.power = 55f; }
            else if (def != null && def.kind != "bike")
            {
                c.ride = "own"; c.vehicleId = v.id; c.rideName = def.name;
                c.power = (def.tier == "luxo" ? 80f : def.tier == "medio" ? 62f : 46f) * (0.6f + 0.4f * v.condition / 100f);
            }
            else if (driver) { c.ride = "crew"; c.rideName = "o carro do motorista"; c.power = 55f; }
            else if (def != null) { c.ride = "bike"; c.vehicleId = v.id; c.rideName = def.name; c.power = 28f; }
            else { c.ride = "foot"; c.rideName = "a pé"; c.power = 15f; }
            S.chase = c;
            Tell(c.log, line);
            NextStretch(c);
        }

        void NextStretch(ChaseState c)
        {
            var s = sim.Rng.Pick(Hx.segments);
            c.segment = s.id;
            Tell(c.log, s.name + ". " + s.text);
        }

        public bool OnWheels(ChaseState c) => c.ride == "hot" || c.ride == "own" || c.ride == "crew";

        /// <summary>What counts at the wheel (or in the legs): the player's own driving, or the driver's when there is one.</summary>
        float Wheel(ChaseState c)
        {
            if (c.ride == "foot") return P.attr.fitness;
            if (c.ride == "bike") return P.attr.fitness * 0.6f + P.Skill("direcao") * 0.2f;
            return Math.Max(P.Skill("direcao"), S.heist != null ? CrewLevel(S.heist.crew, "motorista") : 0f);
        }

        public float FastOdds()
        {
            var c = S.chase; var s = c != null ? Segment(c.segment) : null;
            return s == null ? 0 : MathUtil.Clamp(0.35f + Wheel(c) / 180f + (c.power - 50f) / 120f + s.speed, 0.06f, 0.92f);
        }

        public float CutOdds()
        {
            var c = S.chase; var s = c != null ? Segment(c.segment) : null;
            return s == null ? 0 : MathUtil.Clamp(0.42f + P.attr.intelligence / 300f + Wheel(c) / 400f + s.cut + (OnWheels(c) ? 0f : 0.08f), 0.06f, 0.92f);
        }

        public const float VanishFrom = 60f;

        public float VanishOdds()
        {
            var c = S.chase; var s = c != null ? Segment(c.segment) : null;
            return s == null ? 0 : MathUtil.Clamp(0.35f + P.Skill("furtividade") / 200f + (c.lead - VanishFrom) / 100f + s.hide + (c.ride == "foot" ? 0.1f : 0f), 0.06f, 0.92f);
        }

        public ActionResult ChaseFast()
        {
            var c = S.chase;
            if (c == null) return ActionResult.Fail("Agora não");
            var s = Segment(c.segment);
            string text;
            if (sim.Rng.Chance(FastOdds())) { c.lead += 20f + c.power / 8f; text = OnWheels(c) ? "Pé no fundo: as sirenes ficam para trás." : "Você dispara e abre distância."; }
            else { c.lead -= 12f; c.damage += 20f + s.crash * 100f; text = OnWheels(c) ? "Você raspou num carro parado e perdeu velocidade." : "Você tropeçou e perdeu o fôlego."; }
            return Stretch(c, text);
        }

        public ActionResult ChaseCut()
        {
            var c = S.chase;
            if (c == null) return ActionResult.Fail("Agora não");
            string text;
            if (sim.Rng.Chance(CutOdds())) { c.lead += 14f; text = "Você corta por dentro e sai na frente."; }
            else { c.lead -= 8f; c.damage += 8f; text = "O atalho estava fechado: tempo perdido."; }
            return Stretch(c, text);
        }

        public ActionResult ChaseVanish()
        {
            var c = S.chase;
            if (c == null) return ActionResult.Fail("Agora não");
            if (c.lead < VanishFrom) return ActionResult.Fail("Eles estão perto demais para isso");
            if (sim.Rng.Chance(VanishOdds()))
            {
                if (c.ride == "hot") S.hotCar = 0;
                Tell(c.log, OnWheels(c) ? "Você larga o carro numa rua lateral e some a pé no meio das pessoas." : "Você entra no meio das pessoas e some.");
                return ChaseOver("escaped");
            }
            c.lead -= 20f;
            return Stretch(c, "Alguém apontou para onde você foi.");
        }

        public ActionResult ChaseGiveUp()
        {
            if (S.chase == null) return ActionResult.Fail("Agora não");
            return ChaseOver("surrender");
        }

        /// <summary>The stretch is over: more cars join, and the next one comes.</summary>
        ActionResult Stretch(ChaseState c, string text)
        {
            c.round++;
            c.lead -= (4f + c.round * 2f) * c.press;
            Tell(c.log, text);
            if (c.damage >= 100f) return ChaseOver(OnWheels(c) || c.ride == "bike" ? "crash" : "caught");
            if (c.lead >= 100f) return ChaseOver("escaped");
            if (c.lead <= 0f) return ChaseOver("caught");
            NextStretch(c);
            return ActionResult.Ok(text);
        }

        ActionResult ChaseOver(string how)
        {
            var c = S.chase;
            if (OnWheels(c)) P.AddSkill("direcao", 2f);
            var r = S.heist != null ? EndHeist(how) : EndStreet(how);
            return r;
        }

        /// <summary>The car did not survive the getaway, and neither did the driver unharmed.</summary>
        void Wreck(ChaseState c)
        {
            Wound(20f);
            var v = c != null && c.ride == "own" ? sim.vehicles.Find(c.vehicleId) : null;
            if (v == null) return;
            v.condition = MathUtil.Clamp100(v.condition - 45f);
            if (v.condition <= 20f) v.broken = true;
        }

        // ------------------------------------------------------------------------------------------ outside a robbery

        /// <summary>The same endings when no robbery was under way: away with nothing more than the police's attention, or arrested.</summary>
        ActionResult EndStreet(string how)
        {
            var chase = S.chase;
            int hits = streetHits;
            streetHits = 0;
            S.fight = null; S.chase = null;
            sim.time.Advance(20);
            bool stake = chase != null && chase.caseId != "";
            if (how == "escaped")
            {
                if (stake) OpenCase(chase.caseId, chase.caseTitle, false, chase.caseSeverity, 12f);
                AddHeat(12f);
                P.needs.Add("stress", 10);
                LastOperation = "Você despistou a polícia.";
                sim.Log(LogKind.Life, LastOperation);
                return ActionResult.Ok(LastOperation);
            }
            if (hits > 0) { var t = OpenCase("troca_tiros", "Troca de tiros", false, 4, 0); t.evidence = Math.Max(t.evidence, 90f); }
            if (stake) { var k = OpenCase(chase.caseId, chase.caseTitle, false, chase.caseSeverity, 0); k.evidence = Math.Max(k.evidence, 90f); }
            var worst = WorstCase();
            if (worst != null) worst.evidence = Math.Max(worst.evidence, 80f);
            Seize();
            if (how == "crash") Wreck(chase);
            if (how == "surrender") S.surrendered = true;
            LastOperation = how == "crash" ? "A fuga acabou numa batida. Você foi tirado do carro e algemado."
                          : how == "down" ? "Ferido, você não conseguiu mais correr. Foi socorrido sob escolta."
                          : how == "surrender" ? "Você parou e levantou as mãos." : "A polícia alcançou você.";
            Arrest("Você foi preso depois de fugir da polícia.");
            return ActionResult.Ok(LastOperation);
        }
    }
}
