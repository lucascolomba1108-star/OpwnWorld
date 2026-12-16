using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Robberies that are planned: the place is studied, a group is put together, and inside every moment is a choice
    /// between taking more and leaving while there is time. The alarm is the clock; when it runs out there is the
    /// police to deal with (see CrimeAction for the exchange of fire and the getaway). Nothing changes hands before the
    /// player is actually away: what is in the bag of somebody who gets caught never left the place.
    /// </summary>
    public partial class CrimeSystem
    {
        public const float CleanExitBelow = 55f;      // alarm under which the player simply walks out
        public const int StudyMinutes = 60;
        public const float InsiderIntel = 60f;        // what somebody who works there already knows
        public const int CrewOffers = 3;
        const float MaxCrewCut = 0.6f;

        HeistFile Hx => sim.content.heists;

        /// <summary>A robbery, an exchange of fire or a getaway is under way: nothing else can be done until it ends.</summary>
        public bool Busy => S.heist != null || S.fight != null || S.chase != null;
        public HeistState Heist => S.heist;
        public FightState Fight => S.fight;
        public ChaseState Chase => S.chase;
        /// <summary>How the last robbery, exchange of fire or getaway ended, for the screen that closes it.</summary>
        public string LastOperation { get; private set; } = "";

        public HeistDef HeistDef(string id) { foreach (var h in Hx.heists) if (h.id == id) return h; return null; }

        public HeistDef HeistAt(string placeId)
        {
            string type = TypeId(placeId);
            if (type == "") return null;
            foreach (var h in Hx.heists) if (h.places.Contains(type)) return h;
            return null;
        }

        public CrewRoleDef Role(string id) { foreach (var r in Hx.roles) if (r.id == id) return r; return null; }

        static readonly HeistPlan NoPlan = new HeistPlan();

        /// <summary>The plan for a place. Reading never creates one.</summary>
        public HeistPlan PlanOf(string placeId, bool create = false)
        {
            if (S.plans.TryGetValue(placeId ?? "", out var p)) return p;
            if (!create) { NoPlan.intel = 0; NoPlan.crew.Clear(); NoPlan.lastDay = -1000; NoPlan.done = 0; return NoPlan; }
            return S.plans[placeId] = new HeistPlan();
        }

        /// <summary>Somebody who works in the place knows it from the inside.</summary>
        public bool Insider(string placeId)
        {
            var biz = sim.BusinessAt(placeId);
            return biz != null && P.job != null && P.job.businessId == biz.id;
        }

        public float Intel(string placeId) => Math.Max(PlanOf(placeId).intel, Insider(placeId) ? InsiderIntel : 0f);

        public int CooldownLeft(HeistDef h, string placeId) => (int)Math.Max(0, PlanOf(placeId).lastDay + h.cooldownDays - sim.Today);

        // ------------------------------------------------------------------------------------------ studying the place

        public bool CanStudy(HeistDef h, string placeId, out string why)
        {
            why = "";
            if (!Available) { why = "A partir dos " + Cfg.minAge + " anos"; return false; }
            if (S.warrant || S.jailPending || S.serving) { why = "A polícia já está com você"; return false; }
            if (CooldownLeft(h, placeId) > 0) { why = "O lugar ainda está cheio de polícia: " + GameCalendar.FormatDays(CooldownLeft(h, placeId)); return false; }
            if (!sim.interactions.IsOpen(placeId)) { why = "Está fechado: só dá para observar com o lugar funcionando"; return false; }
            if (Intel(placeId) >= 100f) { why = "Você já conhece cada canto"; return false; }
            return true;
        }

        /// <summary>An hour watching who comes and goes. Every visit teaches less to the one who does not know what to look for.</summary>
        public ActionResult Study(HeistDef h, string placeId)
        {
            if (!CanStudy(h, placeId, out string why)) return ActionResult.Fail(why);
            var plan = PlanOf(placeId, true);
            float before = Intel(placeId);
            sim.time.Advance(StudyMinutes);
            float gain = 16f + P.attr.intelligence / 8f + P.Skill("furtividade") / 8f;
            plan.intel = MathUtil.Clamp100(Math.Max(plan.intel, before) + gain);
            P.AddSkill("furtividade", 0.6f);
            string text = "Você passou uma hora observando. " + Learned(h, before, plan.intel);
            if (S.heat > 50f) { AddHeat(3f); text += " Um segurança reparou em você: seu rosto já é conhecido."; }
            return ActionResult.Ok(text);
        }

        string Learned(HeistDef h, float before, float after)
        {
            var parts = new List<string>();
            if (before < 30 && after >= 30) parts.Add(h.guards == 1 ? "Há um segurança." : "São " + h.guards + " seguranças.");
            if (before < 50 && after >= 50) parts.Add("O cofre é " + VaultLabel(h) + ".");
            if (before < 70 && after >= 70) parts.Add("Dá para ter uma ideia do que guardam ali.");
            if (after >= 100 && before < 100) parts.Add("Agora você conhece cada canto.");
            return parts.Count == 0 ? "Nada de novo, mas os horários ficam mais claros." : string.Join(" ", parts.ToArray());
        }

        public static string VaultLabel(HeistDef h) => h.vault < 50 ? "simples" : h.vault < 90 ? "reforçado" : "dos mais difíceis que existem";

        // ------------------------------------------------------------------------------------------ the group

        float CrewLevel(List<CrewMember> crew, string role)
        {
            foreach (var m in crew) if (m.role == role) return m.level;
            return 0f;
        }

        /// <summary>Street name it takes for somebody of this level to follow the player.</summary>
        public static float RepFor(float level) => Math.Max(0f, level * 0.5f - 10f);

        /// <summary>People who would take a job in the group this season: real inhabitants, with what they ask for.</summary>
        public List<CrewMember> Candidates(string placeId, CrewRoleDef role)
        {
            var plan = PlanOf(placeId);
            long salt = Rng.StableHash("crew:" + role.id) + sim.Today / GameCalendar.DaysPerSeason;
            var best = new List<CharacterState>();
            var rolls = new List<float>();
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P || c.householdId == P.householdId || string.IsNullOrEmpty(c.accountId)) continue;
                int age = c.AgeYears(sim.Today);
                if (age < 18 || age > 58) continue;
                if (plan.crew.Exists(m => m.npcId == c.id)) continue;
                float roll = Rng.Hash01(Rng.StableHash(c.id), salt);
                int at = rolls.Count;
                while (at > 0 && rolls[at - 1] > roll) at--;
                if (at >= CrewOffers) continue;
                rolls.Insert(at, roll); best.Insert(at, c);
                if (best.Count > CrewOffers) { best.RemoveAt(CrewOffers); rolls.RemoveAt(CrewOffers); }
            }
            var list = new List<CrewMember>();
            foreach (var c in best)
            {
                float level = 25f + Rng.Hash01(Rng.StableHash(c.id), salt + 7) * 65f;
                if (role.skill != "") level = Math.Max(level, c.Skill(role.skill));
                level = (float)Math.Round(level);
                list.Add(new CrewMember { npcId = c.id, name = c.FullName, role = role.id, level = level, share = (float)Math.Round(role.share * (0.6f + level / 125f), 3) });
            }
            return list;
        }

        public bool CanHire(HeistDef h, string placeId, CrewMember m, out string why)
        {
            why = "";
            var plan = PlanOf(placeId);
            if (Busy) { why = "Agora não"; return false; }
            if (plan.crew.Count >= h.crewMax) { why = "O grupo já está completo"; return false; }
            if (plan.crew.Exists(x => x.role == m.role)) { why = "Esse lugar no grupo já tem dono"; return false; }
            if (S.rep < RepFor(m.level)) { why = "Não conhece o seu nome (nome na rua " + S.rep.ToString("0") + " de " + RepFor(m.level).ToString("0") + ")"; return false; }
            return true;
        }

        public ActionResult Hire(HeistDef h, string placeId, CrewMember m)
        {
            if (!CanHire(h, placeId, m, out string why)) return ActionResult.Fail(why);
            PlanOf(placeId, true).crew.Add(m);
            return ActionResult.Ok(m.name + " topou. Fica com " + Pct(m.share) + " do que sair de lá.");
        }

        public ActionResult Dismiss(string placeId, string npcId)
        {
            var plan = PlanOf(placeId);
            int at = plan.crew.FindIndex(m => m.npcId == npcId);
            if (at < 0) return ActionResult.Fail("Não está no grupo");
            string name = plan.crew[at].name;
            plan.crew.RemoveAt(at);
            return ActionResult.Ok(name + " está fora.");
        }

        // ------------------------------------------------------------------------------------------ going in

        public bool CanStart(HeistDef h, string placeId, string approach, out string why)
        {
            why = "";
            var plan = PlanOf(placeId);
            if (!Available) { why = "A partir dos " + Cfg.minAge + " anos"; return false; }
            if (Busy) { why = "Agora não"; return false; }
            if (S.warrant || S.jailPending || S.serving) { why = "A polícia já está com você"; return false; }
            if (CooldownLeft(h, placeId) > 0) { why = "O lugar ainda está cheio de polícia: " + GameCalendar.FormatDays(CooldownLeft(h, placeId)); return false; }
            if (S.rep < h.minRep) { why = "Ninguém leva você a sério para isso (nome na rua " + S.rep.ToString("0") + " de " + h.minRep.ToString("0") + ")"; return false; }
            if (Intel(placeId) < h.intelNeeded) { why = "Você conhece pouco o lugar (" + Intel(placeId).ToString("0") + "% de " + h.intelNeeded.ToString("0") + "%)"; return false; }
            if (plan.crew.Count < h.crewMin) { why = "Sozinho não dá: o grupo precisa de " + h.crewMin + (h.crewMin == 1 ? " pessoa" : " pessoas"); return false; }
            if (approach == "quiet")
            {
                if (!h.quiet) { why = "Aqui não há como entrar sem ser visto"; return false; }
                if (!IsNight) { why = "Só de madrugada, das 22h às 5h"; return false; }
                if (!P.HasItem("kit_arrombamento")) { why = "Requer kit de arrombamento"; return false; }
            }
            else
            {
                if (!h.armed) { why = "Aqui isso não funciona"; return false; }
                if (!sim.interactions.IsOpen(placeId)) { why = "Só com o lugar aberto"; return false; }
                if (!P.HasItem("arma")) { why = "Requer uma arma"; return false; }
            }
            return true;
        }

        /// <summary>Goes in. From here on every choice is made on the robbery's own screen.</summary>
        public ActionResult Start(HeistDef h, string placeId, string approach)
        {
            if (!CanStart(h, placeId, approach, out string why)) return ActionResult.Fail(why);
            var plan = PlanOf(placeId, true);
            float intel = Intel(placeId);
            float presence = Presence(SectorOfPlace(placeId));
            sim.time.Advance(15);

            double haul = sim.economy.Price(sim.Rng.Range(h.lootMin, h.lootMax));
            if (h.loot == "cash" && h.victim == "business")
                haul = Math.Min(haul, Math.Max(0, sim.GetAccount(AccountAt(placeId))?.balance ?? 0) * h.share);
            float lookout = CrewLevel(plan.crew, "olheiro");
            var op = new HeistState
            {
                targetId = h.id, placeId = placeId, approach = approach, phase = "entry",
                haul = MathUtil.Round2(haul), vaultLeft = h.vault, intel = intel, clock = sim.Now,
                rate = h.response * (approach == "quiet" ? 0.75f : 1f) * (1f - intel / 300f) * (0.8f + presence * 0.4f) * (lookout > 0 ? 1f - lookout / 400f : 1f),
                crew = new List<CrewMember>(plan.crew)
            };
            S.heist = op;
            S.crimes++;
            S.lastCrimeDay = sim.Today;
            LastOperation = "";
            Say(op, approach == "quiet" ? "Madrugada. A rua está vazia e a porta dos fundos, à sua frente." : "Você atravessa a rua com a arma por baixo do casaco.");
            return ActionResult.Ok("");
        }

        static void Say(HeistState op, string line) { op.log.Add(line); while (op.log.Count > 4) op.log.RemoveAt(0); }

        // ------------------------------------------------------------------------------------------ the way in

        /// <summary>Odds of the two ways of getting in (0 and 1), as shown before choosing.</summary>
        public float EntryOdds(int choice)
        {
            var op = S.heist;
            if (op == null) return 0;
            float p;
            if (op.approach == "quiet")
                p = choice == 0 ? 0.53f + P.Skill("furtividade") / 160f + op.intel / 400f
                                : 0.25f + Math.Max(P.Skill("eletrica"), CrewLevel(op.crew, "tecnico")) / 140f + op.intel / 500f;
            else
                p = choice == 0 ? 0.5f + P.attr.charisma / 300f + P.attr.fitness / 400f + CrewLevel(op.crew, "cobertura") / 300f + op.crew.Count * 0.04f
                                : 0.35f + Math.Max(P.Skill("seguranca"), CrewLevel(op.crew, "cobertura")) / 150f + op.intel / 500f;
            return MathUtil.Clamp(p, 0.08f, 0.95f);
        }

        public static string EntryLabel(string approach, int choice) =>
            approach == "quiet" ? (choice == 0 ? "Forçar a porta dos fundos" : "Cuidar do alarme antes de entrar")
                                : (choice == 0 ? "Anunciar o assalto" : "Render os seguranças primeiro");

        public static string EntryDetail(string approach, int choice) =>
            approach == "quiet" ? (choice == 0 ? "Rápido. Se a trava fizer barulho, o alarme já começa alto" : "Demora mais. Dando certo, o alarme anda bem mais devagar")
                                : (choice == 0 ? "Todo mundo no chão. Os seguranças continuam lá" : "Mais arriscado. Dando certo, ninguém reage lá dentro");

        public ActionResult Enter(int choice)
        {
            var op = S.heist;
            if (op == null || op.phase != "entry") return ActionResult.Fail("Agora não");
            bool ok = sim.Rng.Chance(EntryOdds(choice));
            string text;
            if (op.approach == "quiet")
            {
                if (choice == 0)
                {
                    op.alarm += ok ? 4f : 30f;
                    op.guardsDown = ok;
                    text = ok ? "A trava cedeu sem um estalo. Você está dentro." : "A trava cedeu com um estalo que se ouviu na rua inteira.";
                }
                else
                {
                    op.wired = ok;
                    op.guardsDown = true;
                    op.alarm += ok ? 8f : 22f;
                    text = ok ? "O painel do alarme apagou. Agora há tempo." : "O painel piscou vermelho antes de apagar: alguém foi avisado.";
                }
            }
            else if (choice == 0)
            {
                op.alarm += ok ? 10f : 35f;
                text = ok ? "Todo mundo no chão, ninguém se mexe." : "Alguém alcançou o botão de pânico antes de deitar.";
            }
            else
            {
                op.guardsDown = ok;
                op.alarm += ok ? 6f : 28f;
                text = ok ? "Os seguranças entregaram as armas sem discutir." : "Um segurança reagiu e atirou.";
                if (!ok) { op.shots = true; text += Wound(sim.Rng.Range(8f, 20f)); }
            }
            op.phase = "inside";
            Say(op, text);
            if (!P.alive) return ActionResult.Ok(text);
            if (P.needs.health <= DownAt) { EndHeist("down"); return ActionResult.Ok(text); }
            if (op.alarm >= 100f) Sirens(op);
            return ActionResult.Ok(text);
        }

        // ------------------------------------------------------------------------------------------ inside

        public float GrabCap(HeistState op)
        {
            var h = HeistDef(op.targetId);
            return op.vaultOpen ? 1f : h.counter;
        }

        public float AlarmStep(HeistState op) => op.rate * (op.wired ? 0.55f : 1f);

        /// <summary>Fills the bag with what is within reach.</summary>
        public ActionResult Grab()
        {
            var op = S.heist;
            if (op == null || op.phase != "inside") return ActionResult.Fail("Agora não");
            float cap = GrabCap(op);
            if (op.bagged >= cap - 0.001f) return ActionResult.Fail(op.vaultOpen ? "Não sobrou nada" : "O que estava à mão já foi: o resto está no cofre");
            float before = op.bagged;
            op.bagged = Math.Min(cap, op.bagged + 0.12f + op.crew.Count * 0.04f + P.attr.fitness / 1000f);
            string text = "Mais " + GameCalendar.Money(Math.Round(op.haul * (op.bagged - before))) + " na sacola.";
            Say(op, text);
            Tick(op);
            return ActionResult.Ok(text);
        }

        /// <summary>Work on the vault: it takes several moments, and each one feeds the alarm.</summary>
        public ActionResult Vault()
        {
            var op = S.heist;
            if (op == null || op.phase != "inside") return ActionResult.Fail("Agora não");
            if (op.vaultOpen) return ActionResult.Fail("O cofre já está aberto");
            float hand = Math.Max(Math.Max(P.Skill("eletrica"), P.Skill("furtividade") * 0.6f), CrewLevel(op.crew, "tecnico"));
            op.vaultLeft -= 12f + hand / 3f + op.intel / 12f + (P.HasItem("kit_arrombamento") ? 4f : 0f);
            string text;
            if (op.vaultLeft <= 0) { op.vaultOpen = true; text = "O cofre abriu."; P.AddSkill("furtividade", 1.5f); }
            else text = "O cofre resiste. Falta " + (op.vaultLeft > HeistDef(op.targetId).vault * 0.5f ? "bastante" : "pouco") + ".";
            Say(op, text);
            Tick(op);
            return ActionResult.Ok(text);
        }

        /// <summary>A moment went by: the alarm climbs, and a guard who was not dealt with may react.</summary>
        void Tick(HeistState op)
        {
            var h = HeistDef(op.targetId);
            op.turns++;
            op.alarm += AlarmStep(op) * sim.Rng.Range(0.8f, 1.2f);
            if (op.approach == "armed" && !op.guardsDown && sim.Rng.Chance(0.07f * h.guards))
            {
                op.alarm += 10f;
                op.shots = true;
                string text = "Um segurança sacou a arma.";
                if (sim.Rng.Chance(0.4f)) text += Wound(sim.Rng.Range(6f, 16f)); else text += " O tiro passou longe.";
                Say(op, text);
                if (!P.alive) return;
                if (P.needs.health <= DownAt) { EndHeist("down"); return; }
            }
            if (op.alarm >= 100f) Sirens(op);
        }

        void Sirens(HeistState op)
        {
            op.alarm = 100f;
            op.phase = "police";
            Say(op, "Sirenes. A polícia está na porta.");
        }

        /// <summary>Walks out with what is in the bag. Early enough, nobody is waiting outside.</summary>
        public ActionResult WalkOut()
        {
            var op = S.heist;
            if (op == null || op.phase != "inside") return ActionResult.Fail("Agora não");
            if (op.alarm < CleanExitBelow) return EndHeist("clean");
            StartChase(30f + (100f - op.alarm) * 0.9f, "Você sai e já há uma viatura virando a esquina.");
            return ActionResult.Ok("A polícia já está na rua.");
        }

        /// <summary>The police is at the door: fire, run or give up.</summary>
        public ActionResult Corner(string choice)
        {
            var op = S.heist;
            if (op == null || op.phase != "police") return ActionResult.Fail("Agora não");
            var h = HeistDef(op.targetId);
            if (choice == "fight")
            {
                if (!P.HasItem("arma")) return ActionResult.Fail("Você não tem arma");
                StartFight("a polícia", 40f + Presence(SectorOfPlace(op.placeId)) * 25f + (op.guardsDown ? 0f : h.guards * 8f), "Você atira primeiro para abrir caminho.");
                return ActionResult.Ok("");
            }
            if (choice == "run")
            {
                StartChase(22f, "Você sai pela porta lateral com a polícia a poucos metros.");
                return ActionResult.Ok("");
            }
            return EndHeist("surrender");
        }

        // ------------------------------------------------------------------------------------------ how it ends

        /// <summary>Closes the robbery. clean | escaped: the player is away with the bag. caught | crash | down | surrender: arrested, and nothing left the place.</summary>
        ActionResult EndHeist(string how)
        {
            var op = S.heist;
            if (op == null) return ActionResult.Fail("Agora não");
            var h = HeistDef(op.targetId);
            var plan = PlanOf(op.placeId, true);
            var chase = S.chase;
            bool ownCar = chase != null && chase.ride == "own";
            bool shots = op.shots;
            int hits = op.hits;
            string place = sim.content.PlaceName(op.placeId);
            S.heist = null; S.fight = null; S.chase = null;
            plan.lastDay = sim.Today;
            plan.intel = 0;
            plan.crew = new List<CrewMember>();
            sim.time.Advance(30);

            string text;
            if (how == "clean" || how == "escaped")
            {
                double amount = MathUtil.Round2(op.haul * op.bagged);
                float cut = 0;
                foreach (var m in op.crew) cut += m.share;
                float scale = cut > MaxCrewCut ? MaxCrewCut / cut : 1f;
                cut = Math.Min(cut, MaxCrewCut);
                string got;
                if (amount < 1) got = "Mas você saiu de mãos vazias.";
                else if (h.loot == "goods")
                {
                    double mine = MathUtil.Round2(amount * (1f - cut));
                    S.goods = MathUtil.Round2(S.goods + mine);
                    got = "Sua parte: peças que valem " + GameCalendar.Money(mine) + ". Falta achar quem compre.";
                }
                else
                {
                    string from = h.victim == "treasury" ? Treasury : AccountAt(op.placeId);
                    double total = 0;
                    foreach (var m in op.crew)
                    {
                        var npc = sim.GetCharacter(m.npcId);
                        if (npc != null && npc.alive && !string.IsNullOrEmpty(npc.accountId))
                            total += sim.economy.TransferUpTo(from, npc.accountId, MathUtil.Round2(amount * m.share * scale), "Parte no serviço");
                    }
                    double mine = sim.economy.TransferUpTo(from, Stash.id, MathUtil.Round2(amount * (1f - cut)), h.name);
                    total += mine;
                    var biz = h.victim == "business" ? sim.BusinessAt(op.placeId) : null;
                    if (biz != null) biz.weekCosts += total;
                    got = "Sua parte: " + GameCalendar.Money(mine) + " em dinheiro que não dá para explicar.";
                }
                bool clean = how == "clean";
                AddHeat(h.heat * (clean ? 0.6f : 1f));
                var k = OpenCase("assalto_" + h.id, h.name, false, h.severity,
                    h.evidence * (clean ? 0.5f : 1f) * (1f - op.intel / 250f) * sim.Rng.Range(0.6f, 1.1f) + (ownCar ? 12f : 0f));
                if (shots) OpenCase("troca_tiros", "Troca de tiros", false, 4, 30f + hits * 10f);
                string loose = "";
                foreach (var m in op.crew)
                    if (m.level < 50f && sim.Rng.Chance(0.15f)) { k.evidence = MathUtil.Clamp100(k.evidence + 12f); loose = " Dias depois, alguém do grupo falou demais num bar."; }
                AddRep(amount >= 1 ? h.rep : h.rep * 0.25f);
                plan.done++;
                P.AddSkill("furtividade", 3f);
                P.needs.Add("stress", 12);
                text = (clean ? "Você saiu andando antes de qualquer sirene. " : "Você despistou a polícia. ") + got + (ownCar ? " A placa do seu carro foi anotada." : "") + loose;
                sim.phone.AddNews(h.name + " em " + place, clean ? "Quando a polícia chegou, não havia mais ninguém. Ninguém foi preso." : "Houve perseguição pelas ruas e o grupo escapou. Ninguém foi preso.");
                sim.Log(LogKind.Life, h.name + ": " + text, true);
                LastOperation = text;
                return ActionResult.Ok(text);
            }

            var c = OpenCase("assalto_" + h.id, h.name, false, h.severity, 0);
            c.evidence = Math.Max(c.evidence, 95f);
            if (shots) { var t = OpenCase("troca_tiros", "Troca de tiros", false, 4, 0); t.evidence = Math.Max(t.evidence, 90f); }
            Seize();
            if (how == "crash") Wreck(chase);
            if (how == "surrender") S.surrendered = true;
            AddHeat(h.heat);
            P.needs.Add("stress", 25);
            text = how == "crash" ? "A fuga acabou numa batida. Você foi tirado do carro e algemado."
                 : how == "down" ? "Ferido, você não conseguiu mais correr. Foi socorrido sob escolta."
                 : how == "surrender" ? "Você largou tudo e levantou as mãos."
                 : "A polícia alcançou você.";
            text += " Nada saiu de lá.";
            sim.phone.AddNews(h.name + " em " + place + " termina em prisão", "A polícia chegou a tempo e recuperou tudo o que havia sido separado para levar.");
            LastOperation = text;
            Arrest("Você foi preso em flagrante: " + h.name.ToLowerInvariant() + ".");
            return ActionResult.Ok(text);
        }

        /// <summary>Caught with a gun: it is taken, and it is one more thing to answer for.</summary>
        void Seize()
        {
            if (P.HasItem("arma"))
            {
                P.items.Remove("arma");
                var g = OpenCase("porte_arma", "Porte de arma sem registro", false, 2, 0);
                g.evidence = Math.Max(g.evidence, 90f);
            }
            S.hotCar = 0;
        }

        /// <summary>Time moved while something was under way: the player walked away from it. Whatever was in the bag stays behind.</summary>
        void WalkedAway()
        {
            if (!Busy) return;
            long clock = S.heist != null ? S.heist.clock : S.chase != null ? S.chase.clock : S.fight.clock;
            if (sim.Now == clock) return;
            var op = S.heist;
            S.heist = null; S.fight = null; S.chase = null;
            if (op != null)
            {
                var h = HeistDef(op.targetId);
                var plan = PlanOf(op.placeId, true);
                plan.lastDay = sim.Today; plan.intel = 0; plan.crew = new List<CrewMember>();
                AddHeat(h.heat);
                OpenCase("assalto_" + h.id, h.name, false, h.severity, h.evidence * 1.5f + 10f);
                LastOperation = "Você largou tudo pela metade e sumiu. Nada saiu de lá, e o seu rosto ficou nas câmeras.";
            }
            else
            {
                AddHeat(10f);
                LastOperation = "Você sumiu no meio da confusão.";
            }
            sim.Log(LogKind.Life, LastOperation, true);
        }
    }
}
