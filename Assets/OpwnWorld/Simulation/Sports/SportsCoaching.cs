using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ------------------------------------------------------------------ content (sports_careers.json)

    /// <summary>The numbers of the coach's career. Everything is tuned in sports_careers.json; these are only the fallbacks.</summary>
    public class CoachConfig
    {
        public float headPayBase = 220, headPayPerRating = 3, assistantShare = 0.4f, titlePayRaise = 0.08f;
        public float startTrust = 60;
        public int minAge = 21;
        public float barBase = 18, barPerRating = 0.5f, insiderBonus = 6;
        public float rivalBase = 12, rivalPerScore = 14, rivalPerRating = 0.3f, chanceSlope = 30;
        public int vacancyDays = 7, barredDays = 56, applyMinutes = 60, sessionMinutes = 90, sessionsMax = 3;
        public float sessionTrust = 0.5f;
        public float focusGain = 2f, conditionWeight = 0.3f, tacticsWeight = 0.35f, conditionDecay = 0.8f, tacticsDecay = 0.85f, statCap = 10, hurtPenalty = 1.2f;
        public float injuryBase = 0.05f, riskPhysical = 1.6f, riskRest = 0.3f, restMorale = 4, physicalMorale = -1.5f, baseRating = 0.25f;
        public float resultK = 18, knockoutK = 26, titleTrust = 25, positionTrust = 3, absenceTrust = 5, absenceKnockoutTrust = 8;
        public float edgePerPoint = 1.5f, edgeMax = 7;
        public float offerTrust = 65;
        public int sackGap = 3, maxBench = 2, assistantFireWeeks = 3;
        public float sackChance = 0.6f;
    }

    /// <summary>The numbers of the agent's career.</summary>
    public class AgentConfig
    {
        public int baseClients = 2, maxClients = 10;
        public float repPerClient = 12;
        public float signBase = 0.12f, signRep = 0.3f, signNegotiation = 0.25f, signAffinity = 0.2f, signTrusted = 0.08f, signLevel = 0.45f, prospectBonus = 0.25f;
        public int refuseDays = 14;
        public float contractBase = 0.28f, contractNegotiation = 0.25f, contractRep = 0.2f, contractTrust = 0.1f, contractLevel = 0.6f, askPenalty = 0.18f, askRaise = 0.15f, clubRichPenalty = 0.2f;
        public float cashSeasons = 6;
        public float transferBase = 0.2f, transferNegotiation = 0.25f, transferRep = 0.25f, transferTrust = 0.1f, transferFit = 0.7f, requestBonus = 0.2f;
        public float commissionBase = 0.08f, commissionRep = 0.06f, transferCommission = 0.1f, feeSeasons = 2.5f;
        public float contractFailTrust = 8, transferFailTrust = 10, failRep = 1, leaveTrust = 15;
        public int neglectDays = 14;
        public float neglectDrift = 1.5f, contactTrust = 4;
        public float signGainRep = 1f, scoutRep = 0.4f, contractGainRep = 1.5f, transferGainRep = 3;
        public int negotiateCooldown = 7, transferCooldown = 28, negotiateMinutes = 60;
    }

    public class SportsCareerFile
    {
        public float sponsorShare = 0.6f;     // of what a club owes in pay for the people the player brought or leads, the town's sponsors cover this part
        public CoachConfig coach = new CoachConfig();
        public AgentConfig agent = new AgentConfig();
    }

    // ------------------------------------------------------------------ state

    /// <summary>The coach decisions of a match day in progress.</summary>
    public class CoachPlay
    {
        public int fixture = -1, moments, asked;
        public float edge;
        public List<string> used = new List<string>();
    }

    /// <summary>The player on a technical staff: assistant, then head coach, answering to a board.</summary>
    public class CoachState
    {
        public string role = "";            // "" | auxiliar | treinador
        public string teamId = "";
        public long since;
        public float trust = 60;            // board confidence, 0..100 (head coach)
        public float merit = 50;            // what the head coach thinks of an assistant, 0..100
        public float pay;                   // per season at wage index 1
        public string focus = "tatico";     // fisico | tatico | descanso | base
        public List<string> bench = new List<string>();                       // squad members left out of the starting side
        public Dictionary<string, long> hurt = new Dictionary<string, long>(); // squad member -> the day back
        public float condition, tactics;    // what the training built, 0..10 each, wearing off week by week
        public int sessions, weeksWithout;  // sessions this week; weeks in a row an assistant did not show up
        public int matches, wins, draws, losses, titles, fired, absences, seasonAbsences;
        public int assistantWeeks;          // weeks served on a staff (it counts in the résumé)
        public long lastSessionDay = -1;
        public string applied = "";         // the vacancy the player applied for
        public string offerTeam = "";       // a bigger club of the town asked for the player
        public Dictionary<string, long> barred = new Dictionary<string, long>();   // clubs that will not hire the player again before this day
        public CoachPlay match;
    }

    /// <summary>
    /// Coaching: from assistant to head coach of a team of the town. The post of a head coach opens when the one who held it
    /// leaves (age, death, the board's decision) and the club chooses among the people of the town; the player competes with
    /// a mark made of what they prepared. The work is the weekly focus of the training, who starts, and the decisions of
    /// match day; the board's confidence follows the results against what the strength of the team promised.
    /// </summary>
    public partial class SportsSystem
    {
        CoachState Coaching => S.coaching;
        CoachConfig CC => sim.content.careers.coach;

        public const float InterimLead = 2f;      // what a club's staff gives while the post of coach is empty

        /// <summary>Luck of the world of sports that is not a fixture: the same key and day always roll the same, and the game's own dice stay untouched.</summary>
        float Luck(string key, long n) => Rng.Hash01(n * 131L + S.salt, Rng.StableHash(key));

        public bool IsPlayerCoached(TeamState t) => t != null && Coaching.role == "treinador" && Coaching.teamId == t.id;
        public TeamState CoachTeam => Coaching.role != "" ? Team(Coaching.teamId) : null;
        public bool IsHeadCoach => Coaching.role == "treinador" && CoachTeam != null;
        public bool IsAssistant => Coaching.role == "auxiliar" && CoachTeam != null;
        public static string RoleName(string role) => role == "treinador" ? "Treinador" : role == "auxiliar" ? "Auxiliar técnico" : "";

        bool CoachCondition(string key)
        {
            if (key == "head") return IsHeadCoach;
            if (key == "assistant") return IsAssistant;
            return IsHeadCoach || IsAssistant;
        }

        bool SportCondition(string key)
        {
            // In the middle of a match the player coaches, the sport is that of the team on the bench.
            if (Coaching.match != null && CoachTeam != null) return Def(CoachTeam.id)?.sport == key;
            return InTeam && Def(Me.teamId)?.sport == key;
        }

        /// <summary>Whether the player may play for a team while on a staff: not the one they work for, and not in the sport they coach.</summary>
        bool CanPlayFor(TeamState t, out string reason)
        {
            reason = "";
            var staff = CoachTeam;
            if (staff == null) return true;
            if (staff.id == t.id) { reason = "Você trabalha na comissão técnica deste time"; return false; }
            if (Def(staff.id)?.sport == Def(t.id)?.sport) { reason = "Você trabalha como " + RoleName(Coaching.role).ToLowerInvariant() + " no mesmo esporte"; return false; }
            return true;
        }

        // ------------------------------------------------------------------ the résumé

        /// <summary>What the player has prepared for the bench, point by point (it adds up to the mark clubs read, 0..100).</summary>
        public List<KeyValuePair<string, float>> CoachNotaParts()
        {
            var c = Coaching;
            var list = new List<KeyValuePair<string, float>>();
            void Add(string label, float v) { list.Add(new KeyValuePair<string, float>(label, v)); }
            Add("Partidas como atleta", Math.Min(25f, Me.matches * 0.5f));
            Add("Carreira completa e títulos como atleta", (sim.events.HasMark("s_veterano") ? 8f : 0f) + Math.Min(12f, Me.titles * 4f));
            Add("Educação Física", P.education.completedCourses.Contains("educacao_fisica") ? 15f : 0f);
            Add("Habilidade em esporte", P.Skill("esporte") * 0.25f);
            Add("Habilidade em gestão", P.Skill("gestao") * 0.12f);
            Add("Reputação", P.attr.Get("reputation") * 0.1f);
            Add("Tempo em comissões técnicas", Math.Min(10f, c.assistantWeeks * 0.5f));
            Add("Títulos como treinador", Math.Min(15f, c.titles * 5f));
            return list;
        }

        public float CoachNota()
        {
            float sum = 0;
            foreach (var kv in CoachNotaParts()) sum += kv.Value;
            return MathUtil.Clamp100(sum);
        }

        /// <summary>The mark a club asks of whoever would lead it: weak clubs take a promising name, strong ones want a record.</summary>
        public float CoachBar(TeamState t) => CC.barBase + (t.rating - 35f) * CC.barPerRating;

        /// <summary>What an assistant of the club has on top of their mark: they were there, the board saw the work.</summary>
        float Insider(TeamState t) => Coaching.role != "" && Coaching.teamId == t.id ? CC.insiderBonus + Coaching.merit / 100f * 6f : 0f;

        public float HeadPay(TeamState t) => (float)Math.Round(CC.headPayBase + t.rating * CC.headPayPerRating);

        /// <summary>How well the player leads when there is a team to lead: the craft, the head for management and the discipline.</summary>
        float PlayerCoachLead() => P.personality.diligence * 2f + P.Skill("esporte") / 100f * 1.5f + P.Skill("gestao") / 100f * 0.5f;

        // ------------------------------------------------------------------ vacancies and getting the job

        public bool VacancyOpen(TeamState t) => t != null && !IsPlayerCoached(t) && t.coachId == "" && t.vacantSince >= 0;

        /// <summary>Opens the post of a team: its coach left. Whoever could fill it is told.</summary>
        void OpenVacancy(TeamState t, long day, string why)
        {
            t.coachId = "";
            t.vacantSince = day;
            var def = Def(t.id);
            if (def == null || P == null || !P.alive || PlayerTown != def.town || sim.PlayerAge < CC.minAge) return;
            if (CoachNota() >= CoachBar(t) - Insider(t))
                sim.phone.notices.Add("esporte", "Vaga de treinador: " + def.name, why + " A candidatura fica no aplicativo Esportes.");
        }

        public bool CanApply(TeamState t, out string reason)
        {
            reason = "";
            var def = Def(t?.id);
            var sport = Sport(def?.sport);
            if (def == null || sport == null) { reason = "Time desconhecido"; return false; }
            if (Coaching.role == "treinador") { reason = "Você já treina o " + TeamName(Coaching.teamId); return false; }
            if (!VacancyOpen(t)) { reason = "O cargo de treinador não está vago"; return false; }
            if (sim.PlayerAge < CC.minAge) { reason = "Os clubes contratam treinadores a partir dos " + CC.minAge + " anos"; return false; }
            if (Coaching.barred.TryGetValue(t.id, out long until) && until > sim.Today) { reason = "O clube não quer ouvir falar de você por mais " + (until - sim.Today) + " dias"; return false; }
            bool insider = Coaching.role == "auxiliar" && Coaching.teamId == t.id;
            if (!insider && !CanPlayFor(t, out reason)) return false;
            if (InTeam && (Me.teamId == t.id || Def(Me.teamId)?.sport == sport.id)) { reason = "Você joga " + sport.name.ToLowerInvariant() + ": treinar e jogar no mesmo esporte não dá"; return false; }
            if (PlayerTown != def.town || TownOf(P) != def.town) { reason = "O clube é de " + sim.travel.DistrictName(def.town); return false; }
            float need = CoachBar(t) - Insider(t);
            if (CoachNota() < need) { reason = "O clube pede mais currículo (a sua nota é " + Math.Round(CoachNota()) + " e ele pede " + Math.Round(need) + ")"; return false; }
            return true;
        }

        /// <summary>The best of the town against the player, and how often the club prefers the player.</summary>
        public float WinChance(TeamState t, out float rivalNota)
        {
            var def = Def(t.id);
            var best = BestResidentCoach(def, sim.Today, out float score);
            rivalNota = best != null ? CC.rivalBase + score * CC.rivalPerScore + (t.rating - 35f) * CC.rivalPerRating : 0f;
            float d = CoachNota() + Insider(t) - rivalNota;
            return MathUtil.Clamp(0.5f + d / CC.chanceSlope, 0.02f, 0.97f);
        }

        public float WinChance(TeamState t) => WinChance(t, out _);

        /// <summary>The club's own roll for a vacancy on a given day (the player wins the post when it is below <see cref="WinChance(TeamState)"/>).</summary>
        public float VacancyLuck(TeamState t, long day) => Luck("vac:" + t.id, day);

        /// <summary>Sends the résumé. The club answers at the end of the week (see <see cref="FillVacancy"/>).</summary>
        public ActionResult Apply(TeamState t)
        {
            if (!CanApply(t, out string reason)) return ActionResult.Fail(reason);
            sim.time.Advance(CC.applyMinutes);
            Coaching.applied = t.id;
            string msg = "Você se candidatou a treinador do " + TeamName(t.id) + ". A diretoria responde até o fim da semana.";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>Every week: posts left empty by death or age are noticed, and every vacancy that stood long enough gets its coach.</summary>
        void TickVacancies(long day)
        {
            foreach (var t in S.teams)
            {
                if (IsPlayerCoached(t)) continue;
                if (t.coachId != "" && Coach(t) == null) OpenVacancy(t, day, "O treinador deixou o clube.");
                if (t.coachId != "" || t.vacantSince < 0) continue;
                if (day - t.vacantSince >= CC.vacancyDays) FillVacancy(t, day);
            }
        }

        /// <summary>The club chooses: the best of the town, or the player when they are in the race and come out ahead.</summary>
        void FillVacancy(TeamState t, long day)
        {
            var def = Def(t.id);
            if (def == null) return;
            bool inRace = Coaching.applied == t.id || (Coaching.role == "auxiliar" && Coaching.teamId == t.id);
            var best = BestResidentCoach(def, day, out float score);
            if (inRace)
            {
                bool eligible = CanApplyIgnoringVacancy(t);
                if (eligible)
                {
                    float chance = WinChance(t);
                    if (best == null || Luck("vac:" + t.id, day) < chance)
                    {
                        Coaching.applied = "";
                        HireHead(t);
                        return;
                    }
                }
                Coaching.applied = "";
                sim.Log(LogKind.Career, "O " + def.name + " escolheu outra pessoa para treinar o time.", true);
                sim.Notify("O " + def.name + " escolheu outra pessoa para treinar o time.");
            }
            if (best != null)
            {
                t.coachId = best.id;
                t.vacantSince = -1;
                sim.relationships.Ensure(best);
            }
        }

        /// <summary>Whether the player has what the club asks of a coach (so the club lets the post stand open for a week).</summary>
        bool PlayerCouldTake(TeamState t) => P != null && P.alive && !sim.state.meta.gameOver && CanApplyIgnoringVacancy(t);

        bool CanApplyIgnoringVacancy(TeamState t)
        {
            var def = Def(t.id);
            var sport = Sport(def?.sport);
            if (def == null || sport == null || sim.PlayerAge < CC.minAge) return false;
            if (Coaching.barred.TryGetValue(t.id, out long until) && until > sim.Today) return false;
            if (InTeam && (Me.teamId == t.id || Def(Me.teamId)?.sport == sport.id)) return false;
            if (!CanPlayFor(t, out _) && !(Coaching.role == "auxiliar" && Coaching.teamId == t.id)) return false;
            if (TownOf(P) != def.town) return false;
            return CoachNota() >= CoachBar(t) - Insider(t);
        }

        void HireHead(TeamState t)
        {
            bool promoted = Coaching.role == "auxiliar" && Coaching.teamId == t.id;
            var c = Coaching;
            c.role = "treinador"; c.teamId = t.id; c.since = sim.Today;
            c.trust = CC.startTrust + (promoted ? 5f : 0f);
            c.pay = HeadPay(t);
            c.focus = "tatico";
            c.bench = new List<string>();
            c.hurt = new Dictionary<string, long>();
            c.condition = c.tactics = 0;
            c.sessions = 0; c.weeksWithout = 0; c.seasonAbsences = 0; c.applied = ""; c.offerTeam = ""; c.match = null;
            t.coachId = ""; t.vacantSince = -1;
            foreach (var m in Squad(t)) sim.relationships.Ensure(m);
            sim.events.SetMark("s_treinador");
            P.needs.Add("happiness", 12);
            P.attr.Add("reputation", 1);
            string msg = "Você é o novo treinador do " + TeamName(t.id) + ", por " + GameCalendar.Money(sim.economy.Wage(c.pay)) + " por estação. A comissão técnica está no aplicativo Esportes.";
            sim.Log(LogKind.Career, msg, true);
            sim.Notify(msg);
        }

        /// <summary>The weakest team of the player's town that the player may join as an assistant (the first rung of the ladder).</summary>
        public TeamState AssistantPostFor()
        {
            TeamState best = null;
            foreach (var t in S.teams)
            {
                var def = Def(t.id);
                if (def == null || def.town != PlayerTown || !CanPlayFor(t, out _)) continue;
                if (InTeam && Def(Me.teamId)?.sport == def.sport) continue;
                if (best == null || t.rating < best.rating || (t.rating == best.rating && string.CompareOrdinal(t.id, best.id) < 0)) best = t;
            }
            return best;
        }

        /// <summary>The door of the opportunities (or an invitation): a place on the staff of the weakest club of the town.</summary>
        void TakeAssistantPost()
        {
            if (Coaching.role != "") return;
            var t = AssistantPostFor();
            if (t == null) { sim.Log(LogKind.Career, "Não há comissão técnica com vaga na cidade agora.", true); return; }
            var c = Coaching;
            c.role = "auxiliar"; c.teamId = t.id; c.since = sim.Today; c.merit = 50;
            c.pay = (float)Math.Round(HeadPay(t) * CC.assistantShare);
            c.sessions = 0; c.weeksWithout = 0; c.match = null; c.applied = "";
            foreach (var m in Squad(t)) sim.relationships.Ensure(m);
            var head = Coach(t);
            if (head != null) sim.relationships.Ensure(head);
            sim.events.SetMark("s_auxiliar");
            P.needs.Add("happiness", 6);
            string msg = "Você é auxiliar técnico do " + TeamName(t.id) + ", por " + GameCalendar.Money(sim.economy.Wage(c.pay)) + " por estação.";
            sim.Log(LogKind.Career, msg, true);
            sim.Notify(msg);
        }

        /// <summary>Leaves the staff (by choice, by the board's decision or by moving). The career numbers stay.</summary>
        public ActionResult LeavePost(string why = "", bool fired = false)
        {
            var old = Coaching;
            if (old.role == "") return ActionResult.Fail("Você não trabalha numa comissão técnica");
            var t = Team(old.teamId);
            bool head = old.role == "treinador";
            string name = TeamName(old.teamId);
            var barred = old.barred;
            if (fired && t != null) barred[t.id] = sim.Today + CC.barredDays;
            S.coaching = new CoachState
            {
                matches = old.matches, wins = old.wins, draws = old.draws, losses = old.losses, titles = old.titles, fired = old.fired + (fired ? 1 : 0),
                absences = old.absences, assistantWeeks = old.assistantWeeks, barred = barred, trust = CC.startTrust
            };
            if (head && t != null) OpenVacancy(t, sim.Today, "O treinador deixou o clube.");
            if (fired)
            {
                sim.events.SetMark("s_demitido");
                P.attr.Add("reputation", -2);
                P.needs.Add("happiness", -8);
            }
            string msg = why != "" ? why : "Você deixou a comissão técnica do " + name + ".";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        // ------------------------------------------------------------------ the week of the staff

        public bool CanSession(out string reason)
        {
            reason = "";
            var t = CoachTeam;
            if (t == null) { reason = "Você não trabalha numa comissão técnica"; return false; }
            var def = Def(t.id);
            if (PlayerTown != def.town) { reason = "O time é de " + sim.travel.DistrictName(def.town); return false; }
            if (Coaching.lastSessionDay == sim.Today) { reason = "Você já trabalhou com o elenco hoje"; return false; }
            var f = FixtureOn(t.id, sim.Today);
            if (f != null) { reason = "Hoje é dia de jogo"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 7 || hour >= 21) { reason = "Os treinos são das 7h às 21h"; return false; }
            if (P.needs.energy < 20) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>A session with the squad: the head coach runs it (and it counts more in the week's effects), the assistant learns the craft and earns the head coach's trust.</summary>
        public ActionResult CoachSession()
        {
            if (!CanSession(out string reason)) return ActionResult.Fail(reason);
            var t = CoachTeam;
            var snap = Snapshot.Take(sim);
            sim.activities.Perform(sim.content.activities["treino_time"], CC.sessionMinutes, Def(t.id).home, true);
            Coaching.lastSessionDay = sim.Today;
            Coaching.sessions++;
            P.AddSkill("esporte", 0.3f);
            P.AddSkill("gestao", Coaching.role == "treinador" ? 0.4f : 0.25f);
            if (Coaching.role == "treinador") Coaching.trust = MathUtil.Clamp100(Coaching.trust + CC.sessionTrust);
            else Coaching.merit = MathUtil.Clamp100(Coaching.merit + 3f);
            var squad = Squad(t);
            if (squad.Count > 0) sim.relationships.Adjust("npc", squad[(int)(sim.Today % squad.Count)].id, 0.8f);
            var r = ActionResult.Ok(Coaching.role == "treinador" ? "Treino dirigido." : "Você ajudou no treino.");
            r.deltas = snap.Diff(sim);
            return r;
        }

        public static string FocusName(string focus) => focus == "fisico" ? "Preparo físico" : focus == "descanso" ? "Descanso" : focus == "base" ? "Trabalho com a base" : "Tática";

        public static string FocusDetail(string focus) =>
            focus == "fisico" ? "Sobe a condição do time; cansa o grupo e pesa nos músculos (mais lesões)" :
            focus == "descanso" ? "Sobe a moral e quase não há lesões; a condição esfria" :
            focus == "base" ? "Cresce o nome do time aos poucos e ensina um pouco de tática; a moral sofre um pouco" :
            "Sobe o entrosamento tático; sem custo para a moral";

        public ActionResult SetFocus(string focus)
        {
            if (!IsHeadCoach) return ActionResult.Fail("Só o treinador define o foco do treino");
            if (focus != "fisico" && focus != "tatico" && focus != "descanso" && focus != "base") return ActionResult.Fail("Foco desconhecido");
            Coaching.focus = focus;
            return ActionResult.Ok("Foco da semana: " + FocusName(focus).ToLowerInvariant() + ".");
        }

        public int MaxBench => CC.maxBench;

        /// <summary>The side that starts: everybody, minus who the coach left out and who is hurt (the best of the bench step in when too few remain).</summary>
        public List<CharacterState> Starters(TeamState t, List<CharacterState> squad, SportDef sport)
        {
            var list = new List<CharacterState>();
            var rest = new List<CharacterState>();
            foreach (var c in squad)
            {
                if (Coaching.hurt.ContainsKey(c.id)) continue;
                if (Coaching.bench.Contains(c.id)) rest.Add(c); else list.Add(c);
            }
            int min = Math.Max(1, squad.Count - CC.maxBench);
            if (list.Count < min)
            {
                rest.Sort((a, b) => { float x = MemberLevel(a, t, sport), y = MemberLevel(b, t, sport); return x != y ? y.CompareTo(x) : string.CompareOrdinal(a.id, b.id); });
                for (int i = 0; i < rest.Count && list.Count < min; i++) list.Add(rest[i]);
            }
            return list.Count > 0 ? list : squad;
        }

        public ActionResult ToggleBench(string id)
        {
            var t = CoachTeam;
            if (!IsHeadCoach || t == null || !t.squad.Contains(id)) return ActionResult.Fail("Só o treinador escala o time");
            var c = sim.GetCharacter(id);
            if (Coaching.bench.Remove(id)) return ActionResult.Ok(c.firstName + " volta ao time titular.");
            if (Coaching.bench.Count >= CC.maxBench) return ActionResult.Fail("O banco comporta " + CC.maxBench + " nomes: tire um antes");
            Coaching.bench.Add(id);
            return ActionResult.Ok(c.firstName + " fica no banco.");
        }

        /// <summary>What the training and the choice of side add to the strength of a team the player leads (zero for every other team).</summary>
        float CoachingBonus(TeamState t)
        {
            if (!IsPlayerCoached(t)) return 0f;
            return Coaching.condition * CC.conditionWeight + Coaching.tactics * CC.tacticsWeight - Coaching.hurt.Count * CC.hurtPenalty;
        }

        void CoachWeek(long day)
        {
            var c = Coaching;
            TickVacancies(day);
            List<string> expired = null;
            foreach (var kv in c.barred) if (kv.Value < day) (expired ?? (expired = new List<string>())).Add(kv.Key);
            if (expired != null) foreach (var id in expired) MathUtil.Drop(ref c.barred, id);
            if (c.role == "") return;
            var t = Team(c.teamId);
            var def = Def(c.teamId);
            if (t == null || def == null) { S.coaching = new CoachState(); return; }
            if (TownOf(P) != def.town) { LeavePost("Você se mudou e deixou a comissão técnica do " + def.name + "."); return; }
            if (c.role == "auxiliar")
            {
                c.assistantWeeks++;
                if (c.sessions == 0) c.weeksWithout++;
                else { c.weeksWithout = 0; c.merit = MathUtil.Clamp100(c.merit + c.sessions * 4f); }
                c.sessions = 0;
                if (c.weeksWithout >= CC.assistantFireWeeks) LeavePost("A comissão técnica do " + def.name + " dispensou você: " + c.weeksWithout + " semanas sem aparecer nos treinos.", true);
                return;
            }
            // Head coach: the week's focus works on the squad, as much as the coach was there for.
            float scale = 0.6f + 0.2f * Math.Min(CC.sessionsMax, c.sessions);
            c.assistantWeeks++;
            c.condition = MathUtil.Clamp(c.condition * CC.conditionDecay, 0f, CC.statCap);
            c.tactics = MathUtil.Clamp(c.tactics * CC.tacticsDecay, 0f, CC.statCap);
            float risk = 1f;
            switch (c.focus)
            {
                case "fisico": c.condition = MathUtil.Clamp(c.condition + CC.focusGain * scale, 0f, CC.statCap); t.morale = MathUtil.Clamp(t.morale + CC.physicalMorale * scale, 20f, 80f); risk = CC.riskPhysical; break;
                case "descanso": t.morale = MathUtil.Clamp(t.morale + CC.restMorale * scale, 20f, 80f); risk = CC.riskRest; break;
                case "base": t.rating = MathUtil.Clamp(t.rating + CC.baseRating * scale, 35f, 85f); c.tactics = MathUtil.Clamp(c.tactics + CC.focusGain * 0.25f * scale, 0f, CC.statCap); t.morale = MathUtil.Clamp(t.morale - 0.5f * scale, 20f, 80f); break;
                default: c.tactics = MathUtil.Clamp(c.tactics + CC.focusGain * scale, 0f, CC.statCap); break;
            }
            // Who is hurt comes back with time (sooner with rest); who is worn out may fall.
            var back = new List<string>();
            foreach (var kv in c.hurt) if (kv.Value - (c.focus == "descanso" ? 3 : 0) <= day || !t.squad.Contains(kv.Key)) back.Add(kv.Key);
            foreach (var id in back) MathUtil.Drop(ref c.hurt, id);
            foreach (var id in t.squad)
            {
                if (c.hurt.ContainsKey(id) || Luck("hurt:" + id, day) >= CC.injuryBase * risk) continue;
                c.hurt[id] = day + 7 + (int)(Luck("hurtdays:" + id, day) * 8);
                var who = sim.GetCharacter(id);
                if (who != null) sim.Log(LogKind.Info, who.firstName + " se machucou e desfalca o " + def.name + ".", false);
            }
            c.sessions = 0;
            if (c.trust <= 0) FireCoach();
        }

        void CoachDayStart(long day)
        {
            if (!IsHeadCoach && !IsAssistant) return;
            var t = CoachTeam;
            var sport = Sport(Def(t.id).sport);
            var f = FixtureOn(t.id, day);
            if (IsHeadCoach && f != null && !f.played)
                sim.phone.notices.Add("esporte", "Hoje tem jogo do seu time", (f.stage == "liga" ? "" : StageName(f.stage) + ": ") + TeamName(f.home) + " × " + TeamName(f.away) + ", às " + Hour(sport.hour) + ".");
        }

        // ------------------------------------------------------------------ a match from the bench

        public bool CanCoachMatch(out string reason)
        {
            reason = "";
            var t = IsHeadCoach ? CoachTeam : null;
            if (t == null) { reason = "Você não treina nenhum time"; return false; }
            var f = FixtureOn(t.id, sim.Today);
            if (f == null) { reason = "O time não joga hoje"; return false; }
            if (f.played) { reason = "A partida de hoje já foi"; return false; }
            if (PlayerTown != Def(t.id).town) { reason = "O time sai de " + sim.travel.DistrictName(Def(t.id).town); return false; }
            long start = StartMinute(f);
            if (sim.Now < start - ArriveBefore) { reason = "A concentração começa às " + Hour(Sport(f.sport).hour - ArriveBefore / 60); return false; }
            if (sim.Now > start + ArriveAfter) { reason = "A partida já começou sem você"; return false; }
            if (P.needs.energy < 12) { reason = "Você está exausto"; return false; }
            return true;
        }

        /// <summary>Goes to the bench. The time of the game passes and one or two decisions come (events of context "coach").</summary>
        public ActionResult CoachMatch()
        {
            if (!CanCoachMatch(out string reason)) return ActionResult.Fail(reason);
            var t = CoachTeam;
            var f = FixtureOn(t.id, sim.Today);
            var sport = Sport(f.sport);
            long start = StartMinute(f);
            if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), sim.content.activities["rest"]);
            bool away = f.away == t.id && Def(f.home).town != Def(f.away).town;
            int moments = f.stage != "liga" || Roll(f, 41) < 0.5f ? 2 : 1;
            Coaching.match = new CoachPlay { fixture = S.fixtures.IndexOf(f), moments = moments };
            sim.activities.Perform(sim.content.activities["partida_oficial"], sport.minutes, Def(f.home).home, true);
            if (away) sim.time.Advance(AwayTripMinutes, sim.content.activities["rest"]);
            if (!P.alive || Coaching.match == null) return ActionResult.Ok("A partida terminou.");
            if (AskCoachNext()) return ActionResult.Ok("Bola rolando: " + TeamName(f.home) + " × " + TeamName(f.away) + ".");
            return ActionResult.Ok(ConcludeCoach());
        }

        bool AskCoachNext()
        {
            var cp = Coaching.match;
            var t = CoachTeam;
            if (cp == null || t == null || sim.events.HasPending) return false;
            var pool = new List<EventDef>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != "coach" || cp.used.Contains(ev.id) || ev.choices.Count < 2) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                pool.Add(ev);
                total += Math.Max(0.01f, ev.weight);
            }
            if (pool.Count == 0) return false;
            float r = sim.Rng.Value() * total;
            EventDef pick = pool[pool.Count - 1];
            foreach (var ev in pool) { r -= Math.Max(0.01f, ev.weight); if (r <= 0) { pick = ev; break; } }
            cp.used.Add(pick.id);
            // {npc} is the squad's best player: the captain who comes to the bench.
            string captain = "";
            float level = -1;
            var sport = Sport(Def(t.id).sport);
            foreach (var c in Squad(t)) { float l = MemberLevel(c, t, sport); if (l > level) { level = l; captain = c.id; } }
            sim.events.Ask(pick, captain);
            return true;
        }

        /// <summary>A decision of the match day was taken: the next comes, or the final whistle. Returns what to tell the player.</summary>
        public string AfterCoachMoment()
        {
            var cp = Coaching.match;
            if (cp == null) return "";
            cp.asked++;
            if (cp.asked < cp.moments && !sim.state.meta.gameOver && AskCoachNext()) return "";
            return ConcludeCoach();
        }

        string ConcludeCoach()
        {
            var cp = Coaching.match;
            Coaching.match = null;
            var t = CoachTeam;
            if (cp == null || t == null || cp.fixture < 0 || cp.fixture >= S.fixtures.Count) return "";
            var f = S.fixtures[cp.fixture];
            if (f.played) return "";
            float edge = MathUtil.Clamp(cp.edge * CC.edgePerPoint, -CC.edgeMax, CC.edgeMax);
            Resolve(f, false, 0f, 0, edge);
            if (!IsHeadCoach) return ScoreLine(f) + ".";   // the board did not wait for the final whistle
            bool won = f.winner == t.id, lost = f.winner != "" && !won;
            float weight = f.stage == "liga" ? 1f : 2f;
            P.needs.Add("happiness", (won ? 5f : lost ? -3f : 1f) * weight);
            if (won) foreach (var c in Squad(t)) sim.relationships.Adjust("npc", c.id, 0.5f);
            string text = ScoreLine(f) + ".";
            if (Math.Abs(edge) >= 0.5f) text += edge > 0 ? " As suas decisões ajudaram o time." : " As suas decisões custaram caro.";
            return text;
        }

        /// <summary>The board's reading of a match the team played (with the player on the bench or not): the result against what the strength promised.</summary>
        void CoachResult(FixtureState f, bool coachedHome, float baseDiff, bool quiet)
        {
            var c = Coaching;
            string teamId = c.teamId;
            bool head = c.role == "treinador";
            if (!head) return;
            float side = coachedHome ? baseDiff : -baseDiff;
            float expected = 1f / (1f + (float)Math.Exp(-side / 25f));
            float result = f.winner == "" ? 0.5f : f.winner == teamId ? 1f : 0f;
            float k = f.stage == "liga" ? CC.resultK : CC.knockoutK;
            float delta = (result - expected) * k;
            c.trust = MathUtil.Clamp100(c.trust + delta);
            c.matches++;
            if (result == 1f) c.wins++; else if (result == 0f) c.losses++; else c.draws++;
            if (!quiet) sim.Log(LogKind.Career, "Diretoria: confiança " + (delta >= 0 ? "+" : "") + delta.ToString("0.0") + " depois do jogo (" + Math.Round(c.trust) + " de 100).", false);
            if (c.trust <= 0) FireCoach();
        }

        void CoachDayEnd(long day)
        {
            if (!IsHeadCoach) return;
            var t = CoachTeam;
            var f = FixtureOn(t.id, day);
            if (f == null || f.played) return;
            if (Coaching.match != null) { ConcludeCoach(); return; }   // a decision was left unanswered: the game ended all the same
            if (S.auto && P.alive && PlayerTown == Def(t.id).town && P.needs.health > 25 && !sim.state.meta.gameOver)
            {
                // Present, following the game without taking it in hand: no decisions, no edge, no fault.
                P.needs.Add("energy", -8);
                Resolve(f, false, 0f, 0);
                sim.Log(LogKind.Career, ScoreLine(f) + ". Você acompanhou o jogo sem tomar decisões.", f.stage != "liga");
                return;
            }
            // Absent: the assistant takes the team (no edge) and the board notices.
            Resolve(f, false, 0f, 0);
            if (!IsHeadCoach) return;   // the result itself may have ended the job
            Coaching.absences++; Coaching.seasonAbsences++;
            float cost = f.stage == "liga" ? CC.absenceTrust : CC.absenceKnockoutTrust;
            Coaching.trust = MathUtil.Clamp100(Coaching.trust - cost);
            sim.Log(LogKind.Career, ScoreLine(f) + ". O auxiliar comandou o time sem você e a diretoria reparou (confiança -" + cost.ToString("0") + ").", true);
            if (Coaching.trust <= 0) FireCoach();
        }

        void FireCoach()
        {
            if (Coaching.role != "treinador") return;
            string name = TeamName(Coaching.teamId);
            LeavePost("A diretoria do " + name + " demitiu você: a confiança acabou.", true);
            sim.Notify("Você foi demitido do " + name + ".");
        }

        // ------------------------------------------------------------------ titles, the end of the year, pay

        void CoachTitle(TeamState champion, double prize)
        {
            var c = Coaching;
            c.titles++;
            c.trust = MathUtil.Clamp100(c.trust + CC.titleTrust);
            c.pay = (float)Math.Round(c.pay * (1f + CC.titlePayRaise));
            sim.events.SetMark("s_treinador_campeao");
            P.needs.Add("happiness", 14);
            P.attr.Add("reputation", 3);
            foreach (var m in Squad(champion)) sim.relationships.Adjust("npc", m.id, 3);
            double bonus = sim.economy.TransferUpTo(champion.accountId, P.accountId, Math.Round(prize * 0.1), "Prêmio pelo título");
            if (bonus > 0) sim.economy.NoteEarned(bonus);
            sim.Log(LogKind.Career, "Título como treinador! O " + TeamName(champion.id) + " paga um prêmio e a diretoria reajusta o seu salário.", true);
        }

        void SetExpectations()
        {
            foreach (var sport in sim.content.sportList)
            {
                var teams = new List<TeamState>();
                foreach (var t in S.teams) if (Def(t.id)?.sport == sport.id) teams.Add(t);
                teams.Sort((a, b) =>
                {
                    float x = Strength(a), y = Strength(b);
                    return x != y ? y.CompareTo(x) : string.CompareOrdinal(a.id, b.id);
                });
                for (int i = 0; i < teams.Count; i++) teams[i].expectedPos = i + 1;
            }
        }

        /// <summary>The year of the league ended: the board compares the final table with the expected one.</summary>
        void CloseCoachSeason(long today)
        {
            var c = Coaching;
            c.seasonAbsences = 0;
            if (!IsHeadCoach) return;
            var t = CoachTeam;
            int pos = Position(t);
            if (t.expectedPos > 0)
            {
                float delta = (t.expectedPos - pos) * CC.positionTrust;
                c.trust = MathUtil.Clamp100(c.trust + delta);
                sim.Log(LogKind.Career, "Fim da temporada: o " + TeamName(t.id) + " terminou em " + pos + "º lugar (a diretoria esperava " + t.expectedPos + "º). Confiança " + (delta >= 0 ? "+" : "") + delta.ToString("0") + ".", true);
            }
            if (c.trust <= 0) { FireCoach(); return; }
            // A bigger club of the town notices good work.
            if (c.offerTeam == "" && c.trust >= CC.offerTrust && pos <= Math.Max(1, t.expectedPos))
            {
                TeamState best = null;
                foreach (var o in S.teams)
                {
                    var d = Def(o.id);
                    if (o == t || d == null || d.sport != Def(t.id).sport || d.town != Def(t.id).town || o.rating < t.rating + 2f) continue;
                    if (CoachNota() < CoachBar(o)) continue;
                    if (best == null || o.rating > best.rating) best = o;
                }
                if (best != null)
                {
                    c.offerTeam = best.id;
                    string text = "O " + TeamName(best.id) + " convidou você para treinar o time na próxima temporada. A resposta fica no aplicativo Esportes.";
                    sim.Log(LogKind.Career, text, true);
                    sim.Notify(text);
                }
            }
        }

        public ActionResult AcceptCoachOffer()
        {
            var to = Team(Coaching.offerTeam);
            var from = CoachTeam;
            if (to == null || from == null || !IsHeadCoach) { Coaching.offerTeam = ""; return ActionResult.Fail("O convite não está mais de pé"); }
            var old = Coach(to);
            OpenVacancy(from, sim.Today, "O treinador deixou o clube.");
            to.coachId = ""; to.vacantSince = -1;
            var keep = Coaching;
            keep.teamId = to.id; keep.since = sim.Today; keep.pay = HeadPay(to);
            keep.trust = CC.startTrust + 5f;
            keep.condition = keep.tactics = 0; keep.bench = new List<string>(); keep.hurt = new Dictionary<string, long>();
            keep.offerTeam = ""; keep.match = null; keep.sessions = 0;
            foreach (var m in Squad(to)) sim.relationships.Ensure(m);
            string msg = "Você agora treina o " + TeamName(to.id) + (old != null ? ", no lugar de " + old.FullName : "") + ", por " + GameCalendar.Money(sim.economy.Wage(keep.pay)) + " por estação.";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>The boards of the other clubs: whoever ended far below what the strength of the team promised may lose the job (decided by the table and a roll of the town's own luck).</summary>
        void SackCoaches(long day)
        {
            foreach (var t in S.teams)
            {
                if (IsPlayerCoached(t) || t.coachId == "" || t.expectedPos <= 0) continue;
                int pos = Position(t);
                if (pos - t.expectedPos < CC.sackGap) continue;
                if (Luck("sack:" + t.id, day) >= CC.sackChance) continue;
                var coach = Coach(t);
                OpenVacancy(t, day, (coach != null ? coach.FullName : "O treinador") + " foi demitido depois de uma temporada abaixo do esperado.");
            }
        }

        /// <summary>Start of a season: the head coach's pay (taxed, from the club's till), what the town's sponsors add, and the staff's review.</summary>
        void CoachSeasonTick(long day, Dictionary<string, double> owed)
        {
            var c = Coaching;
            var t = CoachTeam;
            if (t == null || c.pay <= 0) return;
            double gross = Math.Round(sim.economy.Wage(c.pay));
            owed[t.id] = (owed.TryGetValue(t.id, out double o) ? o : 0) + gross;
        }

        void PayCoach(long day)
        {
            var c = Coaching;
            var t = CoachTeam;
            if (t == null || c.pay <= 0) return;
            double gross = Math.Round(sim.economy.Wage(c.pay));
            double tax = sim.economy.IncomeTax(gross);
            double paid = sim.economy.TransferUpTo(t.accountId, P.accountId, gross - tax, "Salário de " + RoleName(c.role).ToLowerInvariant() + ": " + TeamName(t.id));
            if (paid >= gross - tax - 0.5) sim.economy.TransferUpTo(t.accountId, Eco.treasuryAccountId, tax, "Imposto sobre a renda");
            if (paid > 0)
            {
                sim.economy.NoteEarned(paid);
                sim.Log(LogKind.Money, "Salário de " + RoleName(c.role).ToLowerInvariant() + " recebido: " + GameCalendar.Money(paid) + " (" + TeamName(t.id) + ").");
            }
            if (paid < gross - tax - 1) sim.Log(LogKind.Money, "O " + TeamName(t.id) + " está sem caixa e atrasou parte do seu salário.", true);
        }

        /// <summary>Everything the careers of the staff and of the agent pay each season, in one place: sponsors first, so a club can meet the payroll.</summary>
        void CareerSeasonTick(long day)
        {
            if (P == null || !P.alive) return;
            var owed = new Dictionary<string, double>();
            CoachSeasonTick(day, owed);
            AgentOwed(owed);
            if (owed.Count > 0)
            {
                foreach (var team in S.teams)
                {
                    if (!owed.TryGetValue(team.id, out double due) || due <= 0) continue;
                    sim.economy.Transfer(Eco.worldAccountId, team.accountId, Math.Round(due * sim.content.careers.sponsorShare), "Patrocínio");
                }
            }
            PayCoach(day);
            PayAgency(day);
        }

        // ------------------------------------------------------------------ effects of content

        /// <summary>Effects "coach" and "agent" of events and opportunities.</summary>
        public void ApplyCareerEffect(EffectDef e, float v)
        {
            if (e.type == "coach")
            {
                switch (e.key)
                {
                    case "edge": if (Coaching.match != null) Coaching.match.edge = MathUtil.Clamp(Coaching.match.edge + v, -6f, 6f); break;
                    case "trust": if (IsHeadCoach) { Coaching.trust = MathUtil.Clamp100(Coaching.trust + v); if (Coaching.trust <= 0) FireCoach(); } break;
                    case "morale": { var t = CoachTeam; if (t != null) t.morale = MathUtil.Clamp(t.morale + v, 20f, 80f); break; }
                    case "condition": if (IsHeadCoach) Coaching.condition = MathUtil.Clamp(Coaching.condition + v, 0f, CC.statCap); break;
                    case "tactics": if (IsHeadCoach) Coaching.tactics = MathUtil.Clamp(Coaching.tactics + v, 0f, CC.statCap); break;
                    case "merit": if (IsAssistant) Coaching.merit = MathUtil.Clamp100(Coaching.merit + v); break;
                    case "hurt": HurtBest((int)Math.Round(v)); break;
                    case "assistant": TakeAssistantPost(); break;
                }
            }
            else if (e.type == "agent") ApplyAgentEffect(e, v);
        }

        /// <summary>The best player of the team the player leads is hurt for some days (decisions that take a risk).</summary>
        void HurtBest(int days)
        {
            var t = CoachTeam;
            if (!IsHeadCoach || t == null || days <= 0) return;
            var sport = Sport(Def(t.id).sport);
            CharacterState best = null;
            float level = -1;
            foreach (var c in Squad(t))
            {
                if (Coaching.hurt.ContainsKey(c.id)) continue;
                float l = MemberLevel(c, t, sport);
                if (l > level) { level = l; best = c; }
            }
            if (best == null) return;
            Coaching.hurt[best.id] = sim.Today + days;
            sim.Log(LogKind.Info, best.firstName + " se machucou e desfalca o " + TeamName(t.id) + " por alguns dias.", false);
        }
    }
}
