using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>An athlete the player represents.</summary>
    public class ClientState
    {
        public string id = "";             // the athlete: a person of the city
        public string teamId = "";         // the club where he plays
        public float trust = 60;           // how well served he feels, 0..100: below the limit he leaves
        public long since, lastContact, lastDeal = -1, cool = -1, lastTransfer = -1000;
        public float pay;                  // professional contract, per season at wage index 1 (0 = none), paid by the club
        public int deals;
    }

    public class AgentState
    {
        public bool started;
        public float reputation;           // in the trade, 0..100
        public List<ClientState> clients = new List<ClientState>();
        public Dictionary<string, long> refused = new Dictionary<string, long>();   // athlete -> the day he may be asked again
        public int contracts, transfers, failures;
        public long lastScoutDay = -1;
        public string prospect = "";       // a young talent that appeared (an opportunity)
        public long prospectUntil;
        public string request = "";        // a club that looks for a reinforcement
        public long requestUntil;
    }

    /// <summary>
    /// The agent of athletes: a portfolio of players of the squads, contracts paid by their clubs (the agent keeps a
    /// commission), transfers between squads (the buying club pays the selling one), and a standing in the trade that
    /// grows with what is closed and falls with what is botched.
    /// </summary>
    public partial class SportsSystem
    {
        AgentState Agency => S.agency;
        AgentConfig AG => sim.content.careers.agent;

        static readonly float[] StageFloors = { 0f, 15f, 35f, 55f, 75f };
        static readonly string[] StageNames = { "Olheiro de bairro", "Agente iniciante", "Agente de confiança", "Empresário respeitado", "Empresário de nome" };

        public static int Stage(float reputation)
        {
            int s = 0;
            for (int i = 0; i < StageFloors.Length; i++) if (reputation >= StageFloors[i]) s = i;
            return s;
        }

        public string AgentStageName => StageNames[Stage(Agency.reputation)];
        public int ClientCap => Math.Min(AG.maxClients, AG.baseClients + (int)(Agency.reputation / AG.repPerClient));
        public float CommissionRate => AG.commissionBase + Agency.reputation / 100f * AG.commissionRep;

        public ClientState ClientOf(string id)
        {
            foreach (var c in Agency.clients) if (c.id == id) return c;
            return null;
        }

        public TeamState TeamOfAthlete(string id)
        {
            foreach (var t in S.teams) if (t.squad.Contains(id)) return t;
            return null;
        }

        float AverageTrust()
        {
            if (Agency.clients.Count == 0) return 0f;
            float sum = 0;
            foreach (var c in Agency.clients) sum += c.trust;
            return sum / Agency.clients.Count;
        }

        static string Pct(float p) => Math.Round(p * 100) + "%";

        void GainReputation(float v)
        {
            Agency.reputation = MathUtil.Clamp100(Agency.reputation + v);
            if (Agency.reputation >= StageFloors[4]) sim.events.SetMark("s_empresario_nome");
        }

        // ------------------------------------------------------------------ looking at athletes

        public bool CanScout(TeamState t, out string reason)
        {
            reason = "";
            var def = Def(t?.id);
            if (def == null) { reason = "Time desconhecido"; return false; }
            if (sim.PlayerAge < 18) { reason = "Representar atletas é coisa de gente de 18 anos para cima"; return false; }
            if (PlayerTown != def.town) { reason = "O time é de " + sim.travel.DistrictName(def.town); return false; }
            if (Agency.lastScoutDay == sim.Today) { reason = "Você já observou treinos hoje"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 7 || hour >= 21) { reason = "Os treinos são das 7h às 21h"; return false; }
            if (P.needs.energy < 20) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>An afternoon at the training of a team with a notebook: the first rung of the trade (the neighbourhood scout).</summary>
        public ActionResult Scout(TeamState t)
        {
            if (!CanScout(t, out string reason)) return ActionResult.Fail(reason);
            var snap = Snapshot.Take(sim);
            sim.activities.Perform(sim.content.activities["assistir_partida"], 90, Def(t.id).home, true);
            Agency.lastScoutDay = sim.Today;
            Agency.started = true;
            GainReputation(AG.scoutRep * (1f - Agency.reputation / 100f));
            P.AddSkill("negociacao", 0.2f);
            var squad = Squad(t);
            for (int i = 0; i < Math.Min(2, squad.Count); i++) sim.relationships.Adjust("npc", squad[(int)((sim.Today + i) % squad.Count)].id, 0.6f);
            var r = ActionResult.Ok("Você observou o treino do " + TeamName(t.id) + " e anotou quem se destaca.");
            r.deltas = snap.Diff(sim);
            return r;
        }

        // ------------------------------------------------------------------ signing clients

        public bool CanSign(CharacterState a, out string reason)
        {
            reason = "";
            var t = a != null ? TeamOfAthlete(a.id) : null;
            if (a == null || t == null) { reason = "Esse atleta não está em nenhum time"; return false; }
            var def = Def(t.id);
            if (sim.PlayerAge < 18) { reason = "Representar atletas é coisa de gente de 18 anos para cima"; return false; }
            if (ClientOf(a.id) != null) { reason = "Já é seu cliente"; return false; }
            if (Agency.clients.Count >= ClientCap) { reason = "Você já tem " + Agency.clients.Count + " clientes: é o que a sua reputação sustenta (" + ClientCap + ")"; return false; }
            if (Agency.refused.TryGetValue(a.id, out long until) && until > sim.Today) { reason = "Ele disse não: tente de novo em " + (until - sim.Today) + " dias"; return false; }
            if (CoachTeam == t) { reason = "Você trabalha na comissão técnica deste time: não pode representar quem joga nele"; return false; }
            if (PlayerTown != def.town) { reason = "O time é de " + sim.travel.DistrictName(def.town); return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>How likely an athlete is to accept the player as agent: who the player is in the trade, how well they know each other, how happy the others are.</summary>
        public float SignOdds(CharacterState a)
        {
            var t = TeamOfAthlete(a.id);
            var sport = Sport(Def(t?.id)?.sport);
            if (t == null || sport == null) return 0f;
            var rel = P.GetRelationship(a.id);
            float affinity = rel != null ? rel.affinity : 25f;
            float level = MemberLevel(a, t, sport);
            float odds = AG.signBase + Agency.reputation / 100f * AG.signRep + P.Skill("negociacao") / 100f * AG.signNegotiation
                       + affinity / 100f * AG.signAffinity - Math.Max(0f, level - 45f) / 100f * AG.signLevel;
            if (Agency.clients.Count >= 2 && AverageTrust() >= 65f) odds += AG.signTrusted;
            if (Agency.prospect == a.id && Agency.prospectUntil >= sim.Today) odds += AG.prospectBonus;
            return MathUtil.Clamp(odds, 0.03f, 0.92f);
        }

        /// <summary>A talk of an hour. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult Sign(CharacterState a, float? roll = null)
        {
            if (!CanSign(a, out string reason)) return ActionResult.Fail(reason);
            var t = TeamOfAthlete(a.id);
            float odds = SignOdds(a);
            sim.time.Advance(AG.negotiateMinutes);
            Agency.started = true;
            if ((roll ?? sim.Rng.Value()) < odds)
            {
                Agency.clients.Add(new ClientState { id = a.id, teamId = t.id, trust = 60, since = sim.Today, lastContact = sim.Today });
                if (Agency.prospect == a.id) Agency.prospect = "";
                GainReputation(AG.signGainRep);
                sim.relationships.Adjust("npc", a.id, 4f);
                sim.events.SetMark("s_empresario");
                string msg = a.FullName + " aceitou ser representado por você (" + TeamName(t.id) + ").";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            Agency.refused[a.id] = sim.Today + AG.refuseDays;
            sim.relationships.Adjust("npc", a.id, -1f);
            return ActionResult.Fail(a.firstName + " agradeceu a conversa, mas prefere continuar sem empresário por enquanto.");
        }

        public ActionResult Release(string clientId)
        {
            var cl = ClientOf(clientId);
            if (cl == null) return ActionResult.Fail("Ele não é seu cliente");
            Agency.clients.Remove(cl);
            var a = sim.GetCharacter(clientId);
            string msg = "Você encerrou a parceria com " + (a != null ? a.FullName : "o atleta") + (cl.pay > 0 ? ": o contrato negociado por você deixa de ser pago pelo clube." : ".");
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        public bool CanVisit(ClientState cl, out string reason)
        {
            reason = "";
            var t = TeamOfAthlete(cl.id);
            if (t == null) { reason = "Ele não está em nenhum time"; return false; }
            if (PlayerTown != Def(t.id).town) { reason = "O time é de " + sim.travel.DistrictName(Def(t.id).town); return false; }
            if (cl.lastContact == sim.Today) { reason = "Vocês já se falaram hoje"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>A visit to a client at the ground: the best way to keep somebody feeling looked after.</summary>
        public ActionResult Visit(string clientId)
        {
            var cl = ClientOf(clientId);
            if (cl == null) return ActionResult.Fail("Ele não é seu cliente");
            if (!CanVisit(cl, out string reason)) return ActionResult.Fail(reason);
            sim.time.Advance(AG.negotiateMinutes);
            cl.lastContact = sim.Today;
            cl.trust = MathUtil.Clamp100(cl.trust + AG.contactTrust);
            sim.relationships.Adjust("npc", cl.id, 1.5f);
            var a = sim.GetCharacter(cl.id);
            return ActionResult.Ok("Você passou um tempo com " + (a != null ? a.firstName : "o atleta") + ": ele se sente bem atendido.");
        }

        // ------------------------------------------------------------------ contracts

        public double ClubCash(TeamState t) => sim.GetAccount(t.accountId)?.balance ?? 0;

        /// <summary>The pay a club would offer a client, per season at wage index 1.</summary>
        public float ContractPay(ClientState cl, bool ask)
        {
            var a = sim.GetCharacter(cl.id);
            var t = TeamOfAthlete(cl.id);
            var sport = Sport(Def(t?.id)?.sport);
            if (a == null || t == null || sport == null) return 0f;
            float level = MemberLevel(a, t, sport);
            float pay = sport.proPay * (0.7f + t.rating / 200f + MathUtil.Clamp((level - 45f) / 100f, -0.1f, 0.3f));
            if (cl.pay > 0) pay = Math.Max(pay, cl.pay * 1.1f);
            if (ask) pay *= 1f + AG.askRaise;
            return (float)Math.Round(pay);
        }

        public float ContractOdds(ClientState cl, bool ask, out string note)
        {
            note = "";
            var a = sim.GetCharacter(cl.id);
            var t = TeamOfAthlete(cl.id);
            var sport = Sport(Def(t?.id)?.sport);
            if (a == null || t == null || sport == null) { note = "O atleta não está mais num time"; return 0f; }
            double gross = Math.Round(sim.economy.Wage(ContractPay(cl, ask)));
            double cash = ClubCash(t);
            if (cash < gross * 3) { note = "O clube não tem caixa para esse salário"; return 0f; }
            float level = MemberLevel(a, t, sport);
            float odds = AG.contractBase + P.Skill("negociacao") / 100f * AG.contractNegotiation + Agency.reputation / 100f * AG.contractRep
                       + (cl.trust - 50f) / 100f * AG.contractTrust + (level - SquadAbility(t)) / 100f * AG.contractLevel
                       - (t.rating - 50f) / 100f * AG.clubRichPenalty;
            if (ask) odds -= AG.askPenalty;
            if (cl.pay > 0) odds -= 0.1f;
            if (cash < gross * AG.cashSeasons) odds -= 0.15f;
            return MathUtil.Clamp(odds, 0.03f, 0.9f);
        }

        public bool CanNegotiate(ClientState cl, out string reason)
        {
            reason = "";
            if (TeamOfAthlete(cl.id) == null) { reason = "O atleta não está mais num time"; return false; }
            if (cl.cool >= sim.Today) { reason = "Os clubes já ouviram você sobre ele: tente de novo em " + (cl.cool - sim.Today + 1) + " dias"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>Negotiates a professional contract (or a raise, when there is one) with the client's club. <paramref name="ask"/>: asks for more, at higher risk.</summary>
        public ActionResult NegotiateContract(string clientId, bool ask, float? roll = null)
        {
            var cl = ClientOf(clientId);
            if (cl == null) return ActionResult.Fail("Ele não é seu cliente");
            if (!CanNegotiate(cl, out string reason)) return ActionResult.Fail(reason);
            float odds = ContractOdds(cl, ask, out string note);
            if (odds <= 0f) return ActionResult.Fail(note);
            var t = TeamOfAthlete(cl.id);
            var a = sim.GetCharacter(cl.id);
            float pay = ContractPay(cl, ask);
            sim.time.Advance(AG.negotiateMinutes);
            cl.lastContact = sim.Today;
            if ((roll ?? sim.Rng.Value()) < odds)
            {
                bool raise = cl.pay > 0;
                cl.pay = pay;
                cl.teamId = t.id;
                cl.deals++; cl.lastDeal = sim.Today;
                cl.trust = MathUtil.Clamp100(cl.trust + 6f);
                Agency.contracts++;
                GainReputation(AG.contractGainRep);
                string msg = (raise ? "Novo salário para " : "Contrato assinado para ") + a.FullName + " no " + TeamName(t.id) + ": " + GameCalendar.Money(sim.economy.Wage(pay)) + " por estação; a sua comissão é de " + Pct(CommissionRate) + ".";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            cl.trust = MathUtil.Clamp100(cl.trust - AG.contractFailTrust);
            cl.cool = sim.Today + AG.negotiateCooldown;
            Agency.failures++;
            GainReputation(-AG.failRep);
            string fail = "O " + TeamName(t.id) + " recusou os termos para " + a.firstName + ". Ele ficou desanimado com a negociação.";
            sim.Log(LogKind.Career, fail, true);
            return ActionResult.Fail(fail);
        }

        // ------------------------------------------------------------------ transfers

        public double TransferFee(ClientState cl)
        {
            var a = sim.GetCharacter(cl.id);
            var from = TeamOfAthlete(cl.id);
            var sport = Sport(Def(from?.id)?.sport);
            if (a == null || from == null || sport == null) return 0;
            return Math.Round(sim.economy.Wage(sport.proPay * AG.feeSeasons * (0.5f + MemberLevel(a, from, sport) / 100f)));
        }

        public List<TeamState> Destinations(ClientState cl)
        {
            var list = new List<TeamState>();
            var from = TeamOfAthlete(cl.id);
            var sport = Def(from?.id)?.sport;
            if (from == null) return list;
            foreach (var t in S.teams) if (t != from && Def(t.id)?.sport == sport && CoachTeam != t) list.Add(t);
            return list;
        }

        public float TransferOdds(ClientState cl, TeamState to, out string note)
        {
            note = "";
            var a = sim.GetCharacter(cl.id);
            var from = TeamOfAthlete(cl.id);
            var sport = Sport(Def(from?.id)?.sport);
            if (a == null || from == null || sport == null || to == null) { note = "O atleta não está mais num time"; return 0f; }
            double fee = TransferFee(cl);
            if (ClubCash(to) < fee * (1 + AG.transferCommission)) { note = "O " + TeamName(to.id) + " não tem caixa para a taxa de " + GameCalendar.Money(fee); return 0f; }
            if (to.squad.Count >= sport.squad && !HasReleasable(to)) { note = "O elenco do " + TeamName(to.id) + " só tem clientes seus"; return 0f; }
            float level = MemberLevel(a, from, sport);
            float odds = AG.transferBase + P.Skill("negociacao") / 100f * AG.transferNegotiation + Agency.reputation / 100f * AG.transferRep
                       + (cl.trust - 50f) / 100f * AG.transferTrust + (level - SquadAbility(to)) / 100f * AG.transferFit;
            if (Agency.request == to.id && Agency.requestUntil >= sim.Today) odds += AG.requestBonus;
            return MathUtil.Clamp(odds, 0.03f, 0.9f);
        }

        bool HasReleasable(TeamState t)
        {
            foreach (var id in t.squad) if (ClientOf(id) == null) return true;
            return false;
        }

        public bool CanTransfer(ClientState cl, out string reason)
        {
            reason = "";
            if (!CanNegotiate(cl, out reason)) return false;
            if (sim.Today - cl.lastTransfer < AG.transferCooldown) { reason = "Ele acabou de mudar de time: só daqui a " + (AG.transferCooldown - (sim.Today - cl.lastTransfer)) + " dias"; return false; }
            return true;
        }

        /// <summary>Moves a client to another team of the same sport. The buying club pays the selling one; the agent is paid a commission on the fee.</summary>
        public ActionResult NegotiateTransfer(string clientId, string toId, float? roll = null)
        {
            var cl = ClientOf(clientId);
            var to = Team(toId);
            if (cl == null || to == null) return ActionResult.Fail("Negócio desconhecido");
            if (!CanTransfer(cl, out string reason)) return ActionResult.Fail(reason);
            var from = TeamOfAthlete(cl.id);
            var a = sim.GetCharacter(cl.id);
            if (from == null || a == null || from == to || Def(from.id).sport != Def(to.id).sport || CoachTeam == to) return ActionResult.Fail("Esse negócio não existe");
            float odds = TransferOdds(cl, to, out string note);
            if (odds <= 0f) return ActionResult.Fail(note);
            var sport = Sport(Def(from.id).sport);
            sim.time.Advance(AG.negotiateMinutes);
            cl.lastContact = sim.Today;
            if ((roll ?? sim.Rng.Value()) >= odds)
            {
                cl.trust = MathUtil.Clamp100(cl.trust - AG.transferFailTrust);
                cl.cool = sim.Today + AG.negotiateCooldown;
                Agency.failures++;
                GainReputation(-AG.failRep);
                string fail = "O " + TeamName(to.id) + " não quis fechar a transferência de " + a.firstName + ". Ele esperava mais de você.";
                sim.Log(LogKind.Career, fail, true);
                return ActionResult.Fail(fail);
            }
            double fee = TransferFee(cl);
            bool wanted = Agency.request == to.id && Agency.requestUntil >= sim.Today;
            double commission = Math.Round(fee * AG.transferCommission * (wanted ? 1.5 : 1.0));
            if (!sim.economy.Transfer(to.accountId, from.accountId, fee, "Transferência: " + a.FullName)) return ActionResult.Fail("O " + TeamName(to.id) + " não tem caixa para a taxa");
            // The commission is the agent's income, taxed like any other; the buying club pays it on top of the fee.
            double tax = sim.economy.IncomeTax(commission);
            double paid = sim.economy.TransferUpTo(to.accountId, P.accountId, commission - tax, "Comissão de transferência: " + a.FullName);
            if (paid >= commission - tax - 0.5) sim.economy.TransferUpTo(to.accountId, Eco.treasuryAccountId, tax, "Imposto sobre a renda");
            if (paid > 0) sim.economy.NoteEarned(paid);
            // The squads change: the player leaves the selling squad, and the buying one lets its weakest non-client go if it is full.
            from.squad.Remove(cl.id);
            if (to.squad.Count >= sport.squad)
            {
                CharacterState weakest = null;
                float low = float.MaxValue;
                foreach (var id in to.squad)
                {
                    if (ClientOf(id) != null) continue;
                    var m = sim.GetCharacter(id);
                    if (m == null) continue;
                    float l = MemberLevel(m, to, sport);
                    if (l < low || (l == low && string.CompareOrdinal(m.id, weakest.id) < 0)) { low = l; weakest = m; }
                }
                if (weakest != null) to.squad.Remove(weakest.id);
            }
            to.squad.Add(cl.id);
            if (TownOf(a) != Def(to.id).town) { if (!S.transferred.Contains(cl.id)) S.transferred.Add(cl.id); while (S.transferred.Count > 40) S.transferred.RemoveAt(0); }
            cl.teamId = to.id;
            if (cl.pay > 0) cl.pay = Math.Max(cl.pay * 1.1f, ContractPayAt(cl, to));
            cl.deals++; cl.lastDeal = sim.Today; cl.lastTransfer = sim.Today;
            cl.trust = MathUtil.Clamp100(cl.trust + 8f);
            Agency.transfers++;
            GainReputation(AG.transferGainRep + (wanted ? 2f : 0f));
            if (wanted) { Agency.request = ""; }
            sim.events.SetMark("s_grande_negocio");
            FillSquad(from, sim.Today);
            foreach (var m in Squad(to)) sim.relationships.Ensure(m);
            string msg = a.FullName + " foi do " + TeamName(from.id) + " para o " + TeamName(to.id) + ". O clube comprador pagou " + GameCalendar.Money(fee) + " ao vendedor e " + GameCalendar.Money(commission) + " a você de comissão.";
            sim.Log(LogKind.Career, msg, true);
            sim.Notify(msg);
            return ActionResult.Ok(msg);
        }

        float ContractPayAt(ClientState cl, TeamState t)
        {
            var a = sim.GetCharacter(cl.id);
            var sport = Sport(Def(t.id)?.sport);
            if (a == null || sport == null) return cl.pay;
            float level = MemberLevel(a, t, sport);
            return (float)Math.Round(sport.proPay * (0.7f + t.rating / 200f + MathUtil.Clamp((level - 45f) / 100f, -0.1f, 0.3f)));
        }

        // ------------------------------------------------------------------ the clock

        void AgentWeek(long day)
        {
            var a = Agency;
            // Old refusals are forgotten (the list never grows past the athletes of the town).
            List<string> forgotten = null;
            foreach (var kv in a.refused) if (kv.Value < day) (forgotten ?? (forgotten = new List<string>())).Add(kv.Key);
            if (forgotten != null) foreach (var id in forgotten) MathUtil.Drop(ref a.refused, id);
            if (Agency.prospect != "" && Agency.prospectUntil < day) Agency.prospect = "";
            if (Agency.request != "" && Agency.requestUntil < day) Agency.request = "";
            for (int i = a.clients.Count - 1; i >= 0; i--)
            {
                var cl = a.clients[i];
                var who = sim.GetCharacter(cl.id);
                var team = TeamOfAthlete(cl.id);
                if (who == null || !who.alive || team == null)
                {
                    a.clients.RemoveAt(i);
                    if (who != null && who.alive) sim.Log(LogKind.Career, who.FullName + " deixou os times e a sua carteira.", true);
                    continue;
                }
                cl.teamId = team.id;
                if (day - cl.lastContact > AG.neglectDays) cl.trust = MathUtil.Clamp100(cl.trust - AG.neglectDrift);
                else if (cl.pay > 0) cl.trust = MathUtil.Clamp100(cl.trust + 0.5f);
                if (cl.trust < AG.leaveTrust)
                {
                    a.clients.RemoveAt(i);
                    GainReputation(-2f);
                    string msg = who.FullName + " deixou você: ele não se sentiu bem atendido.";
                    sim.Log(LogKind.Career, msg, true);
                    sim.Notify(msg);
                }
            }
        }

        void AgentOwed(Dictionary<string, double> owed)
        {
            foreach (var cl in Agency.clients)
            {
                var team = TeamOfAthlete(cl.id);
                if (cl.pay <= 0 || team == null) continue;
                owed[team.id] = (owed.TryGetValue(team.id, out double o) ? o : 0) + Math.Round(sim.economy.Wage(cl.pay));
            }
        }

        /// <summary>Every season the club pays each client with a contract (tax included) and the agent the commission, from the club's till.</summary>
        void PayAgency(long day)
        {
            double commissionTotal = 0;
            foreach (var cl in Agency.clients)
            {
                var team = TeamOfAthlete(cl.id);
                var who = sim.GetCharacter(cl.id);
                if (cl.pay <= 0 || team == null || who == null) continue;
                var acc = sim.AccountOf(who);
                double gross = Math.Round(sim.economy.Wage(cl.pay));
                double commission = Math.Round(gross * CommissionRate);
                double athleteGross = gross - commission;
                double athleteTax = sim.economy.IncomeTax(athleteGross);
                double commissionTax = sim.economy.IncomeTax(commission);
                double paid = acc != null ? sim.economy.TransferUpTo(team.accountId, acc.id, athleteGross - athleteTax, "Salário de atleta: " + TeamName(team.id)) : 0;
                if (paid >= athleteGross - athleteTax - 0.5) sim.economy.TransferUpTo(team.accountId, Eco.treasuryAccountId, athleteTax, "Imposto sobre a renda");
                double got = sim.economy.TransferUpTo(team.accountId, P.accountId, commission - commissionTax, "Comissão: " + who.FullName);
                if (got >= commission - commissionTax - 0.5) sim.economy.TransferUpTo(team.accountId, Eco.treasuryAccountId, commissionTax, "Imposto sobre a renda");
                if (got > 0) { sim.economy.NoteEarned(got); commissionTotal += got; }
                if (paid < athleteGross - athleteTax - 1)
                {
                    cl.trust = MathUtil.Clamp100(cl.trust - 3f);   // late pay is the agent's problem too
                    sim.Log(LogKind.Money, "O " + TeamName(team.id) + " atrasou parte do salário de " + who.firstName + ".", true);
                }
            }
            if (commissionTotal > 0) sim.Log(LogKind.Money, "Comissões recebidas dos seus atletas: " + GameCalendar.Money(commissionTotal) + ".");
        }

        /// <summary>The year ended: clients whose athletes left the squads go, and the standing in the trade is stated.</summary>
        void CloseAgentSeason(long today)
        {
            for (int i = Agency.clients.Count - 1; i >= 0; i--)
                if (TeamOfAthlete(Agency.clients[i].id) == null) Agency.clients.RemoveAt(i);
            if (Agency.started && Agency.clients.Count > 0)
                sim.Log(LogKind.Career, "Fim do ano na agência: " + Agency.clients.Count + " clientes, " + Agency.contracts + " contratos e " + Agency.transfers + " transferências na carreira. Você é " + AgentStageName.ToLowerInvariant() + ".", false);
        }

        // ------------------------------------------------------------------ opportunities

        void ApplyAgentEffect(EffectDef e, float v)
        {
            switch (e.key)
            {
                case "reputation": Agency.started = true; GainReputation(v); break;
                case "trust": foreach (var cl in Agency.clients) cl.trust = MathUtil.Clamp100(cl.trust + v); break;
                case "prospect":
                {
                    CharacterState best = null;
                    float bestLevel = -1;
                    foreach (var t in S.teams)
                    {
                        var def = Def(t.id);
                        var sport = Sport(def?.sport);
                        if (def == null || sport == null || def.town != PlayerTown) continue;
                        foreach (var c in Squad(t))
                        {
                            if (c.AgeYears(sim.Today) > 22 || ClientOf(c.id) != null || CoachTeam == t) continue;
                            float l = MemberLevel(c, t, sport);
                            if (l > bestLevel || (l == bestLevel && string.CompareOrdinal(c.id, best.id) < 0)) { bestLevel = l; best = c; }
                        }
                    }
                    if (best == null) { sim.Log(LogKind.Career, "Nenhum jovem talento apareceu nas peneiras desta vez.", true); break; }
                    Agency.prospect = best.id;
                    Agency.prospectUntil = sim.Today + 28;
                    sim.Log(LogKind.Career, "Um talento jovem: " + best.FullName + ", " + best.AgeYears(sim.Today) + " anos, do " + TeamName(TeamOfAthlete(best.id).id) + ". Vale uma conversa antes que outro empresário chegue.", true);
                    break;
                }
                case "request":
                {
                    TeamState pick = null;
                    float need = float.MaxValue;
                    foreach (var cl in Agency.clients)
                    {
                        var from = TeamOfAthlete(cl.id);
                        if (from == null) continue;
                        foreach (var t in S.teams)
                        {
                            if (t == from || Def(t.id)?.sport != Def(from.id).sport || CoachTeam == t) continue;
                            float ability = SquadAbility(t);
                            if (ability < need || (ability == need && string.CompareOrdinal(t.id, pick.id) < 0)) { need = ability; pick = t; }
                        }
                    }
                    if (pick == null) break;
                    Agency.request = pick.id;
                    Agency.requestUntil = sim.Today + 28;
                    sim.Log(LogKind.Career, "O " + TeamName(pick.id) + " procura um reforço e ouviria uma boa proposta de transferência.", true);
                    break;
                }
            }
        }
    }
}
