using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The player's way through public life: turning up at a party, signing up, rising in it, being nominated,
    /// campaigning, and what is done with a mandate once it is won (votes, proposals, promises, and what can go wrong).
    /// </summary>
    public partial class PoliticsSystem
    {
        public const int MeetAge = 16;
        public const float JoinStanding = 12f, FrequenterCap = 20f;
        public const float JoinFee = 15f, EventCost = 60f;
        public const int ForgottenAfterDays = 28;
        public const float GiftStep = 25f, GiftCapPerSeason = 6f;
        public const float SeriousScandalApproval = 10f;
        public const int BarredYears = 8;
        public const int SessionMoments = 3;

        public static readonly string[] RankNames = { "Frequentador", "Filiado", "Militante", "Dirigente", "Liderança" };

        // ------------------------------------------------------------------ the party

        public bool InParty => S.partyId != "" && Party(S.partyId) != null;
        public PartyDef MyParty => Party(S.partyId);

        /// <summary>0 somebody who turns up, 1 member, 2 activist, 3 on the board, 4 a leader of the party.</summary>
        public int Rank => !InParty || !S.member ? 0 : S.standing >= 80 ? 4 : S.standing >= 55 ? 3 : S.standing >= 35 ? 2 : 1;
        public string RankName => RankNames[Rank];

        AccountState PartyAccount(string partyId)
        {
            string id = "acc_party_" + partyId;
            var acc = sim.GetAccount(id);
            if (acc == null) { acc = new AccountState { id = id, ownerKind = "party", ownerId = partyId, name = Party(partyId)?.name ?? partyId, balance = 0 }; sim.Register(acc); }
            return acc;
        }

        AccountState Fund()
        {
            var acc = sim.GetAccount("acc_campaign");
            if (acc == null) { acc = new AccountState { id = "acc_campaign", ownerKind = "campaign", ownerId = "player", name = "Caixa de campanha", balance = 0 }; sim.Register(acc); }
            return acc;
        }

        public double FundBalance => sim.GetAccount("acc_campaign")?.balance ?? 0;

        void AddStanding(float delta)
        {
            if (!InParty) return;
            float cap = S.member ? 100f : FrequenterCap;
            S.standing = MathUtil.Clamp(S.standing + delta, 0f, cap);
        }

        ActivityDef Act(string id) => sim.content.activities[id];

        public bool CanAttend(string partyId, out string reason)
        {
            reason = "";
            if (Party(partyId) == null) { reason = "Partido desconhecido"; return false; }
            if (sim.PlayerAge < MeetAge) { reason = "As reuniões são para quem tem " + MeetAge + " anos ou mais"; return false; }
            if (InParty && S.partyId != partyId) { reason = "Você frequenta " + MyParty.name + ": saia de lá primeiro"; return false; }
            if (S.lastMeetingDay == sim.Today) { reason = "Você já foi à reunião de hoje"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 9 || hour >= 22) { reason = "As reuniões são das 9h às 22h"; return false; }
            if (P.needs.energy < 12) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>A meeting of the party: how one starts, and how one is seen there.</summary>
        public ActionResult AttendMeeting(string partyId, string placeId = null)
        {
            if (!CanAttend(partyId, out string reason)) return ActionResult.Fail(reason);
            bool first = !InParty;
            if (first) { S.partyId = partyId; S.member = false; S.standing = 0; S.joinedDay = sim.Today; }
            sim.activities.Perform(Act("reuniao_partido"), 120, placeId, true);
            S.lastMeetingDay = S.lastPartyDay = sim.Today;
            AddStanding(3f + (P.Skill("politica") >= 30 ? 1f : 0f));
            string msg = first ? "Sua primeira reunião na " + MyParty.name + ". Volte mais vezes para ser conhecido." : "Reunião da " + MyParty.name + " concluída.";
            if (first) sim.Log(LogKind.Social, "Você começou a frequentar a " + MyParty.name + ".", true);
            return ActionResult.Ok(msg);
        }

        public bool CanJoin(out string reason)
        {
            reason = "";
            if (!InParty) { reason = "Frequente as reuniões de um partido primeiro"; return false; }
            if (S.member) { reason = "Você já é filiado"; return false; }
            if (S.standing < JoinStanding) { reason = "Ainda pouco conhecido no partido: vá a mais reuniões"; return false; }
            if (sim.PlayerMoney < sim.economy.Price(JoinFee)) { reason = "A taxa de filiação custa " + GameCalendar.Money(sim.economy.Price(JoinFee)); return false; }
            return true;
        }

        public ActionResult Join()
        {
            if (!CanJoin(out string reason)) return ActionResult.Fail(reason);
            sim.economy.Transfer(P.accountId, PartyAccount(S.partyId).id, sim.economy.Price(JoinFee), "Filiação: " + MyParty.name);
            S.member = true;
            S.lastPartyDay = sim.Today;
            string msg = "Você se filiou à " + MyParty.name + ".";
            sim.Log(LogKind.Social, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>Joins at the invitation of the party itself: no waiting at the door.</summary>
        void InvitedBy(string partyId)
        {
            if (Party(partyId) == null) return;
            if (S.partyId != partyId) { S.partyId = partyId; S.joinedDay = sim.Today; S.standing = 0; }
            S.member = true;
            S.standing = Math.Max(S.standing, 22f);
            S.lastPartyDay = sim.Today;
            sim.Log(LogKind.Social, "A convite da direção, você agora é filiado à " + MyParty.name + ".", true);
        }

        public bool CanLeaflet(out string reason)
        {
            reason = "";
            if (!InParty || !S.member) { reason = "Só para filiados"; return false; }
            if (S.lastLeafletDay == sim.Today) { reason = "Você já panfletou hoje"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 7 || hour >= 20) { reason = "Das 7h às 20h"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        public ActionResult Leaflet(string placeId = null)
        {
            if (!CanLeaflet(out string reason)) return ActionResult.Fail(reason);
            sim.activities.Perform(Act("panfletagem"), 120, placeId, true);
            S.lastLeafletDay = S.lastPartyDay = sim.Today;
            AddStanding(2f);
            P.attr.Add("reputation", 0.1f);
            return ActionResult.Ok("Duas horas de panfletagem pela " + MyParty.name + ".");
        }

        /// <summary>Money for the party: noticed, up to a point.</summary>
        public ActionResult Give(double amount)
        {
            if (!InParty || !S.member) return ActionResult.Fail("Só para filiados");
            amount = Math.Floor(amount);
            if (amount <= 0 || sim.PlayerMoney < amount) return ActionResult.Fail("Você não tem esse dinheiro");
            sim.economy.Transfer(P.accountId, PartyAccount(S.partyId).id, amount, "Contribuição: " + MyParty.name);
            float room = Math.Max(0f, GiftCapPerSeason - (float)(S.givenSeason / sim.economy.Price(GiftStep)));
            float gain = Math.Min(room, (float)(amount / sim.economy.Price(GiftStep)));
            S.givenSeason += amount;
            AddStanding(gain);
            S.lastPartyDay = sim.Today;
            return ActionResult.Ok(gain > 0 ? "A direção agradece a contribuição." : "A direção agradece, mas dinheiro não compra mais prestígio nesta estação.");
        }

        public bool CanOrganize(out string reason)
        {
            reason = "";
            if (Rank < 2) { reason = "Para militantes: é preciso mais prestígio no partido"; return false; }
            if (sim.Today - S.lastEventDay < 7) { reason = "Você organizou um evento há poucos dias"; return false; }
            if (sim.PlayerMoney < sim.economy.Price(EventCost)) { reason = "Custa " + GameCalendar.Money(sim.economy.Price(EventCost)); return false; }
            if (P.needs.energy < 25) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>An event of the party put together by the player: it can fill the room or not.</summary>
        public ActionResult Organize(float? roll = null)
        {
            if (!CanOrganize(out string reason)) return ActionResult.Fail(reason);
            sim.economy.Transfer(P.accountId, Eco.worldAccountId, sim.economy.Price(EventCost), "Evento do partido");
            sim.activities.Perform(Act("reuniao_partido"), 240, null, true);
            S.lastEventDay = S.lastPartyDay = sim.Today;
            float odds = MathUtil.Clamp01(0.35f + P.Skill("gestao") / 250f + P.Skill("politica") / 250f + P.attr.charisma / 300f);
            if ((roll ?? sim.Rng.Value()) < odds)
            {
                AddStanding(6f);
                S.organized++;
                P.attr.Add("reputation", 0.6f);
                return ActionResult.Ok("Casa cheia: o evento foi comentado no partido inteiro.");
            }
            AddStanding(1f);
            return ActionResult.Ok("Pouca gente apareceu, mas a direção viu o seu esforço.");
        }

        public ActionResult LeaveParty()
        {
            if (!InParty) return ActionResult.Fail("Você não está em nenhum partido");
            if (S.mandate != null) return ActionResult.Fail("Quem tem mandato não troca de partido no meio dele");
            string name = MyParty.name;
            if (Rank >= 2) P.attr.Add("reputation", -2);
            if (S.campaign != null) Withdraw();
            S.partyId = ""; S.member = false; S.standing = 0; S.ticket = ""; S.primaryTried = "";
            sim.Log(LogKind.Social, "Você deixou a " + name + ".", true);
            return ActionResult.Ok("Você deixou a " + name + ".");
        }

        // ------------------------------------------------------------------ the name

        public class Deed
        {
            public string text;
            public float points;
        }

        static float OfficeWeight(string office)
        {
            switch (office)
            {
                case "council": return 6f;
                case "mayor": return 12f;
                case "deputy": return 10f;
                case "senator": return 12f;
                case "minister": return 10f;
                case "president": return 20f;
            }
            return 4f;
        }

        /// <summary>
        /// What the player did in life that a voter can point at, for and against: offices held and elections won, laws
        /// passed, promises kept, people received, a business that employs, a career, a diploma, titles, voluntary work,
        /// and on the other side scandals, broken promises and convictions.
        /// </summary>
        public List<Deed> Deeds()
        {
            var list = new List<Deed>();
            void Add(string text, float points) { if (Math.Abs(points) >= 0.5f) list.Add(new Deed { text = text, points = (float)Math.Round(points, 1) }); }
            foreach (var id in S.held) { var o = Office(id); if (o != null) Add("Foi " + o.name.ToLowerInvariant(), OfficeWeight(id)); }
            if (S.wins > 0) Add(S.wins == 1 ? "Venceu uma eleição" : "Venceu " + S.wins + " eleições", Math.Min(12f, S.wins * 3f));
            if (S.lawsPassed > 0) Add("Projetos de sua autoria aprovados: " + S.lawsPassed, Math.Min(10f, S.lawsPassed * 2f));
            if (S.servedTotal > 0) Add("Atendeu os moradores " + S.servedTotal + (S.servedTotal == 1 ? " vez" : " vezes"), Math.Min(6f, S.servedTotal * 0.3f));
            if (S.organized > 0) Add("Eventos do partido que encheram a casa: " + S.organized, Math.Min(5f, S.organized));
            if (Rank >= 2) Add(RankName + " da " + MyParty.name, Rank >= 4 ? 8f : Rank == 3 ? 5f : 2f);
            var owned = sim.business.OwnedBy(P.id);
            if (owned.Count > 0)
            {
                int staff = 0;
                foreach (var b in owned) staff += b.employeeIds.Count;
                Add(owned.Count == 1 ? "Dono de um negócio que emprega " + staff : "Dono de " + owned.Count + " negócios que empregam " + staff, Math.Min(9f, owned.Count * 3f) + Math.Min(6f, staff * 0.5f));
            }
            if (P.job != null && sim.career.IsManager(P)) Add("Cargo de chefia: " + sim.career.Title(P), 6f);
            float years = P.TotalExperience() / 12f;
            if (years >= 2f) Add("Anos de trabalho: " + Math.Round(years), Math.Min(6f, years * 0.4f));
            if (P.education.level >= EducationLevel.Superior) Add("Formação superior", 5f);
            if (P.education.completedCourses.Contains("gestao_publica")) Add("Curso de Gestão Pública", 4f);
            float followers = sim.state.meta.Stat("followers");
            if (followers >= 750) Add("Seguidores: " + Math.Round(followers), Math.Min(8f, followers / 1500f));
            foreach (var d in sim.content.deedList) if (sim.events.HasMark(d.mark)) Add(d.text, d.points);
            int convictions = sim.state.crime.record.Count;
            if (convictions > 0) Add(convictions == 1 ? "Uma condenação na ficha" : convictions + " condenações na ficha", -Math.Min(36f, convictions * 12f));
            return list;
        }

        /// <summary>The deeds added up, 0..100.</summary>
        public float Record()
        {
            float sum = 0;
            foreach (var d in Deeds()) sum += d.points;
            return MathUtil.Clamp100(sum);
        }

        /// <summary>How much of what the player says is believed, 0..1: a name and something to show for it. A campaign only reaches as far as this lets it.</summary>
        public float Credibility() => MathUtil.Clamp01((P.attr.reputation * 0.5f + Record() * 0.5f) / 55f);

        /// <summary>How known and respected the player is, 0..100: reputation, deeds and an audience.</summary>
        public float Recognition() => MathUtil.Clamp100(P.attr.reputation * 0.5f + Record() * 0.5f + Math.Min(15f, sim.state.meta.Stat("followers") / 600f));

        // ------------------------------------------------------------------ nomination

        public static float NominationNeed(string office)
        {
            switch (office)
            {
                case "council": return 25f;
                case "mayor": return 45f;
                case "deputy": return 50f;
                case "senator": return 60f;
                case "president": return 75f;
            }
            return 100f;
        }

        public bool RegistrationOpen(OfficeDef office)
        {
            var e = S.election;
            return e != null && !e.held && e.level == office.level && GameCalendar.DayOfYear(sim.Today) <= RegistrationLastDay && YearStart(sim.Today) + ElectionDayOfYear == e.day;
        }

        /// <summary>What the office itself asks of a candidate, whatever the party thinks.</summary>
        public bool Qualifies(OfficeDef office, out string reason)
        {
            reason = "";
            if (office == null || office.appointed) { reason = "Este cargo não se disputa em eleição"; return false; }
            if (sim.PlayerAge < office.minAge) { reason = "Idade mínima: " + office.minAge + " anos"; return false; }
            if (S.barredUntil > sim.Today) { reason = "Você está impedido de se candidatar até " + GameCalendar.FormatDay(S.barredUntil); return false; }
            if (P.attr.reputation < office.minReputation) { reason = "Reputação mínima: " + office.minReputation + " (a sua é " + Math.Round(P.attr.reputation) + ")"; return false; }
            if (Record() < office.minRecord) { reason = "Faltam feitos para este cargo: " + Math.Round(Record()) + " de " + office.minRecord + " (veja o seu histórico)"; return false; }
            if (office.after.Count > 0 && P.attr.reputation < office.orReputation)
            {
                bool held = false;
                var names = new List<string>();
                foreach (var id in office.after) { if (S.held.Contains(id)) held = true; names.Add(Office(id).name.ToLowerInvariant()); }
                if (!held) { reason = "Antes é preciso ter sido " + string.Join(" ou ", names) + ", ou ter reputação de " + office.orReputation; return false; }
            }
            if (office.executive && S.mandate != null && S.mandate.office == office.id && S.mandate.terms >= 2) { reason = "Limite de dois mandatos seguidos"; return false; }
            return true;
        }

        public float NominationOdds(OfficeDef office)
        {
            float need = NominationNeed(office.id);
            if (S.standing < need - 10f) return 0f;
            return MathUtil.Clamp01(0.3f + (S.standing - need) / 30f + P.attr.reputation / 300f + Record() / 150f + P.Skill("politica") / 300f);
        }

        public bool CanSeekNomination(OfficeDef office, out string reason)
        {
            reason = "";
            if (!Qualifies(office, out reason)) return false;
            if (!InParty || !S.member) { reason = "É preciso ser filiado a um partido"; return false; }
            if (!RegistrationOpen(office)) { reason = "As candidaturas abrem no começo do ano da eleição (" + GameCalendar.FormatDay(NextElectionYearStart(office.level, sim.Today)) + ")"; return false; }
            if (S.campaign != null) { reason = "Você já é candidato"; return false; }
            if (S.ticket == office.id) { reason = "A indicação já é sua: registre a candidatura"; return false; }
            if (("," + S.primaryTried + ",").Contains("," + office.id + ",")) { reason = "O partido já escolheu outro nome para este cargo"; return false; }
            if (S.standing < NominationNeed(office.id) - 10f) { reason = "Prestígio no partido insuficiente: " + Math.Round(S.standing) + " de " + (NominationNeed(office.id) - 10f); return false; }
            return true;
        }

        /// <summary>Asks the party for its nomination. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult SeekNomination(OfficeDef office, float? roll = null)
        {
            if (!CanSeekNomination(office, out string reason)) return ActionResult.Fail(reason);
            float odds = NominationOdds(office);
            sim.time.Advance(60);
            if ((roll ?? sim.Rng.Value()) < odds)
            {
                S.ticket = office.id;
                string msg = "A " + MyParty.name + " indicou você para " + office.name.ToLowerInvariant() + ". Falta registrar a candidatura.";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            S.primaryTried = S.primaryTried == "" ? office.id : S.primaryTried + "," + office.id;
            AddStanding(-2f);
            return ActionResult.Fail("A direção preferiu outro nome para " + office.name.ToLowerInvariant() + ". Dá para tentar um cargo menor, ou voltar mais forte na próxima eleição.");
        }

        // ------------------------------------------------------------------ campaign

        public string RaceScope(OfficeDef office) => office.level == Country ? Country : PlayerTown;

        /// <summary>Where a campaign is counted: neighbourhoods in a town race, towns in a race of the country.</summary>
        public List<string> ReachKeys(string scope)
        {
            var list = new List<string>();
            if (scope == Country) return Towns();
            var town = sim.content.world.District(scope);
            if (town != null) foreach (var s in town.sectors) list.Add(s.id);
            return list;
        }

        public string ReachKeyName(string key)
        {
            foreach (var d in sim.content.world.districts)
            {
                if (d.id == key) return d.name;
                foreach (var s in d.sectors) if (s.id == key) return s.name;
            }
            return key;
        }

        float PlayerReach(CharacterState v, RaceState race)
        {
            var c = S.campaign;
            if (c == null || c.office != race.office || c.scope != race.scope) return S.standing / 4f;
            string key = race.scope == Country ? TownOf(v) : Neighbourhood(v);
            return key != null && c.reach.TryGetValue(key, out float r) ? r : 0f;
        }

        float PromiseAppeal(float lean)
        {
            var c = S.campaign;
            if (c == null) return 0f;
            float sum = 0;
            foreach (var id in c.promises)
                if (sim.content.promises.TryGetValue(id, out var p)) sum += (1f - Math.Abs(lean - p.axis)) * 4f;
            return sum;
        }

        void AddReach(string key, float delta)
        {
            var c = S.campaign;
            if (c == null) return;
            foreach (var k in ReachKeys(c.scope))
            {
                if (key != null && k != key) continue;
                float now = c.reach.TryGetValue(k, out float r) ? r : 0f;
                // The more people already heard, the harder it is to find somebody who did not.
                float gain = delta > 0 ? delta * Math.Max(0.15f, 1f - now / 120f) : delta;
                c.reach[k] = MathUtil.Clamp100(now + gain);
            }
        }

        public bool CanRegister(OfficeDef office, out string reason)
        {
            reason = "";
            if (!Qualifies(office, out reason)) return false;
            if (S.ticket != office.id) { reason = "O partido ainda não indicou você para este cargo"; return false; }
            if (!RegistrationOpen(office)) { reason = "O registro vai até o dia " + (RegistrationLastDay + 1) + " do ano da eleição"; return false; }
            if (S.campaign != null) { reason = "Você já é candidato"; return false; }
            if (Race(office.id, RaceScope(office)) == null) { reason = "Não há disputa para este cargo onde você mora"; return false; }
            if (sim.PlayerMoney < sim.economy.Price(office.fee)) { reason = "A taxa de registro custa " + GameCalendar.Money(sim.economy.Price(office.fee)); return false; }
            return true;
        }

        /// <summary>Registers the candidacy: the fee, a place on the ballot instead of one of the party's own names, and a campaign to run.</summary>
        public ActionResult Register(OfficeDef office)
        {
            if (!CanRegister(office, out string reason)) return ActionResult.Fail(reason);
            string scope = RaceScope(office);
            var race = Race(office.id, scope);
            sim.economy.Transfer(P.accountId, Eco.treasuryAccountId, sim.economy.Price(office.fee), "Registro de candidatura");
            // The player takes the place of the party's weakest name in this race.
            CandidateState weakest = null;
            foreach (var c in race.candidates)
                if (c.party == S.partyId && (weakest == null || c.recognition + c.reach < weakest.recognition + weakest.reach)) weakest = c;
            if (weakest != null) race.candidates.Remove(weakest);
            bool incumbent = S.mandate != null && S.mandate.office == office.id && S.mandate.scope == scope;
            race.candidates.Add(new CandidateState { id = P.id, party = S.partyId, incumbent = incumbent });
            var camp = new CampaignState { office = office.id, scope = scope };
            float start = S.standing / 5f + Recognition() / 8f;
            foreach (var k in ReachKeys(scope)) camp.reach[k] = MathUtil.Clamp100(start);
            S.campaign = camp;
            S.ticket = "";
            // The party puts something in the till of its candidate.
            var party = PartyAccount(S.partyId);
            double help = sim.economy.TransferUpTo(party.id, Fund().id, Math.Round(sim.economy.Price(100 + S.standing * 3)), "Apoio do partido");
            camp.raised += help;
            string msg = "Candidatura registrada: " + office.name.ToLowerInvariant() + " de " + ScopeName(scope) + ", pela " + MyParty.name + "." + (help > 0 ? " O partido entrou com " + GameCalendar.Money(help) + "." : "");
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>Gives the candidacy up: the party's own name goes back on the ballot.</summary>
        public ActionResult Withdraw()
        {
            var c = S.campaign;
            if (c == null) return ActionResult.Fail("Você não é candidato");
            var race = Race(c.office, c.scope);
            if (race != null) race.candidates.RemoveAll(x => x.id == P.id);
            S.campaign = null;
            AddStanding(-6f);
            sim.Log(LogKind.Career, "Você desistiu da candidatura.", true);
            return ActionResult.Ok("Candidatura retirada.");
        }

        public RaceState MyRace => S.campaign != null ? Race(S.campaign.office, S.campaign.scope) : null;
        public bool Campaigning => S.campaign != null && MyRace != null && !MyRace.decided;

        public bool CanPromise(PromiseDef promise, out string reason)
        {
            reason = "";
            var c = S.campaign;
            if (!Campaigning) { reason = "Só candidatos fazem promessas de campanha"; return false; }
            var office = Office(c.office);
            if (promise.level != office.level) { reason = "Não é assunto deste cargo"; return false; }
            if (c.promises.Contains(promise.id)) return true;
            if (c.promises.Count >= 2) { reason = "No máximo duas promessas"; return false; }
            return true;
        }

        /// <summary>Makes (or takes back, before the vote) a campaign promise.</summary>
        public ActionResult TogglePromise(PromiseDef promise)
        {
            if (!CanPromise(promise, out string reason)) return ActionResult.Fail(reason);
            var c = S.campaign;
            if (c.promises.Remove(promise.id)) return ActionResult.Ok("Promessa retirada do programa.");
            c.promises.Add(promise.id);
            return ActionResult.Ok("No programa: " + promise.name + ".");
        }

        public double RallyCost => Math.Round(sim.economy.Price(S.campaign != null && S.campaign.scope == Country ? 200 : 80));
        public double AdsCost => Math.Round(sim.economy.Price(S.campaign != null && S.campaign.scope == Country ? 400 : 150));

        bool Spend(double amount, string memo)
        {
            var fund = Fund();
            if (fund.balance < amount) return false;
            sim.economy.Transfer(fund.id, Eco.worldAccountId, amount, memo);
            S.campaign.spent += amount;
            return true;
        }

        public bool CanRally(string key, out string reason)
        {
            reason = "";
            if (!Campaigning) { reason = "Você não está em campanha"; return false; }
            if (!ReachKeys(S.campaign.scope).Contains(key)) { reason = "Fora da área desta eleição"; return false; }
            if (S.campaign.lastRallyDay == sim.Today) { reason = "Um comício por dia"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 9 || hour >= 20) { reason = "Das 9h às 20h"; return false; }
            if (FundBalance < RallyCost) { reason = "O caixa da campanha não cobre " + GameCalendar.Money(RallyCost); return false; }
            if (P.needs.energy < 20) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>A rally: a stage, a crowd, and what the candidate can do with a microphone.</summary>
        public ActionResult Rally(string key, string placeId = null)
        {
            if (!CanRally(key, out string reason)) return ActionResult.Fail(reason);
            Spend(RallyCost, "Comício");
            sim.activities.Perform(Act("comicio"), 180, placeId, true);
            S.campaign.lastRallyDay = sim.Today;
            AddReach(key, 14f + P.attr.communication * 0.1f + P.Skill("politica") * 0.1f);
            P.attr.Add("reputation", 0.3f);   // win or lose, a campaign leaves a name behind
            return ActionResult.Ok("Comício em " + ReachKeyName(key) + ": mais gente sabe quem você é.");
        }

        public bool CanCanvass(string key, out string reason)
        {
            reason = "";
            if (!Campaigning) { reason = "Você não está em campanha"; return false; }
            if (!ReachKeys(S.campaign.scope).Contains(key)) { reason = "Fora da área desta eleição"; return false; }
            if (S.campaign.lastCanvassDay == sim.Today) { reason = "Você já bateu de porta em porta hoje"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 8 || hour >= 20) { reason = "Das 8h às 20h"; return false; }
            if (P.needs.energy < 20) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>Door to door: costs nothing but shoes, and the people met remember the visit.</summary>
        public ActionResult Canvass(string key, string placeId = null)
        {
            if (!CanCanvass(key, out string reason)) return ActionResult.Fail(reason);
            sim.activities.Perform(Act("porta_a_porta"), 120, placeId, true);
            S.campaign.lastCanvassDay = sim.Today;
            AddReach(key, 6f + P.attr.charisma * 0.06f);
            P.attr.Add("reputation", 0.15f);
            // Two residents of the place, in turn.
            var residents = new List<CharacterState>();
            foreach (var v in Voters(S.campaign.scope))
                if ((S.campaign.scope == Country ? TownOf(v) : Neighbourhood(v)) == key) residents.Add(v);
            for (int i = 0; i < 2 && residents.Count > 0; i++)
            {
                var v = residents[(int)((sim.Today * 7 + i * 13) % residents.Count)];
                sim.relationships.Ensure(v);
                sim.relationships.Adjust("npc", v.id, 3f);
            }
            return ActionResult.Ok("Uma tarde de porta em porta em " + ReachKeyName(key) + ".");
        }

        public bool CanAdvertise(out string reason)
        {
            reason = "";
            if (!Campaigning) { reason = "Você não está em campanha"; return false; }
            if (S.campaign.lastAdsDay == sim.Today) { reason = "A propaganda de hoje já foi contratada"; return false; }
            if (FundBalance < AdsCost) { reason = "O caixa da campanha não cobre " + GameCalendar.Money(AdsCost); return false; }
            return true;
        }

        /// <summary>Paid publicity: reaches everywhere at once, thinly.</summary>
        public ActionResult Advertise()
        {
            if (!CanAdvertise(out string reason)) return ActionResult.Fail(reason);
            Spend(AdsCost, "Propaganda eleitoral");
            S.campaign.lastAdsDay = sim.Today;
            AddReach(null, 5f);
            return ActionResult.Ok("Propaganda no ar em toda a área da eleição.");
        }

        public bool CanFundraise(out string reason)
        {
            reason = "";
            if (!Campaigning) { reason = "Você não está em campanha"; return false; }
            if (S.campaign.lastFundDay == sim.Today) { reason = "Você já pediu doações hoje"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>An afternoon asking supporters for money: what comes depends on the name and on the party behind it.</summary>
        public ActionResult Fundraise()
        {
            if (!CanFundraise(out string reason)) return ActionResult.Fail(reason);
            sim.time.Advance(120);
            S.campaign.lastFundDay = sim.Today;
            double amount = Math.Round(sim.economy.Price(25 + S.standing + Recognition() * 1.5f) * (0.6 + 0.7 * Roll("fund" + S.campaign.office, sim.Today)));
            sim.economy.Transfer(Eco.worldAccountId, Fund().id, amount, "Doações de campanha");
            S.campaign.raised += amount;
            P.AddSkill("negociacao", 0.3f);
            return ActionResult.Ok("Os apoiadores doaram " + GameCalendar.Money(amount) + " para a campanha.");
        }

        /// <summary>The candidate's own money into the campaign.</summary>
        public ActionResult SelfFund(double amount)
        {
            if (!Campaigning) return ActionResult.Fail("Você não está em campanha");
            amount = Math.Floor(amount);
            if (amount <= 0 || sim.PlayerMoney < amount) return ActionResult.Fail("Você não tem esse dinheiro");
            sim.economy.Transfer(P.accountId, Fund().id, amount, "Dinheiro próprio na campanha");
            S.campaign.raised += amount;
            return ActionResult.Ok(GameCalendar.Money(amount) + " do seu bolso para o caixa da campanha.");
        }

        // ------------------------------------------------------------------ debates

        public bool DebateDay(long day)
        {
            if (!Campaigning || S.election == null) return false;
            int d = (int)(day - (S.election.day - ElectionDayOfYear));
            return Array.IndexOf(DebateDays, d) >= 0;
        }

        public bool CanDebate(out string reason)
        {
            reason = "";
            if (!DebateDay(sim.Today)) { reason = "Não há debate hoje"; return false; }
            if (S.campaign.lastDebateDay == sim.Today) { reason = "O debate de hoje já foi"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 17) { reason = "O debate começa às 19h"; return false; }
            if (hour >= 21) { reason = "O debate já começou sem você"; return false; }
            return true;
        }

        CandidateState Rival()
        {
            CandidateState best = null;
            var race = MyRace;
            if (race == null) return null;
            foreach (var c in race.candidates)
                if (c.id != P.id && (best == null || c.recognition + c.reach > best.recognition + best.reach)) best = c;
            return best;
        }

        /// <summary>Goes to the debate: three moments to decide, and the campaign gains or loses by them.</summary>
        public ActionResult Debate()
        {
            if (!CanDebate(out string reason)) return ActionResult.Fail(reason);
            long start = sim.Today * GameCalendar.MinutesPerDay + 19 * 60;
            if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), Act("rest"));
            var c = S.campaign;
            c.lastDebateDay = sim.Today;
            c.debateAsked = 0; c.debatePoints = 0; c.debateUsed = new List<string>();
            sim.activities.Perform(Act("debate_eleitoral"), 120, null, true);
            if (S.campaign == null) return ActionResult.Ok("O debate terminou.");
            if (AskDebate()) return ActionResult.Ok("O debate começou.");
            return ActionResult.Ok(ConcludeDebate());
        }

        bool AskDebate()
        {
            var c = S.campaign;
            if (c == null || c.debateAsked < 0 || sim.events.HasPending) return false;
            var pool = new List<EventDef>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != "debate" || c.debateUsed.Contains(ev.id) || ev.choices.Count < 2) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                pool.Add(ev);
                total += Math.Max(0.01f, ev.weight);
            }
            if (pool.Count == 0) return false;
            float r = sim.Rng.Value() * total;
            EventDef pick = pool[pool.Count - 1];
            foreach (var ev in pool) { r -= Math.Max(0.01f, ev.weight); if (r <= 0) { pick = ev; break; } }
            c.debateUsed.Add(pick.id);
            sim.events.Ask(pick, Rival()?.id);
            return true;
        }

        /// <summary>A moment of the debate was answered: the next comes, or the lights go off. Returns what to tell the player.</summary>
        public string AfterDebateMoment()
        {
            var c = S.campaign;
            if (c == null || c.debateAsked < 0) return "";
            c.debateAsked++;
            if (c.debateAsked < SessionMoments && !sim.state.meta.gameOver && AskDebate()) return "";
            return ConcludeDebate();
        }

        string ConcludeDebate()
        {
            var c = S.campaign;
            if (c == null || c.debateAsked < 0) return "";
            float swing = MathUtil.Clamp(c.debatePoints * 3f, -12f, 12f) + 2f;   // turning up is worth something by itself
            c.debateAsked = -1;
            c.debates++;
            AddReach(null, swing);
            string text = swing >= 6 ? "Você saiu do debate maior do que entrou." : swing >= 0 ? "Um debate sem grandes tropeços." : "O debate custou votos.";
            sim.Log(LogKind.Career, "Debate: " + text, true);
            return text;
        }

        void DebateMissed(long day)
        {
            var c = S.campaign;
            if (c == null) return;
            if (c.debateAsked >= 0) { ConcludeDebate(); return; }
            if (!DebateDay(day) || c.lastDebateDay == day) return;
            c.lastDebateDay = day;
            AddReach(null, -5f);
            sim.Log(LogKind.Career, "Sua cadeira ficou vazia no debate, e os adversários aproveitaram.", true);
        }

        // ------------------------------------------------------------------ the citizen's vote

        public bool CanVote(RaceState race, out string reason)
        {
            reason = "";
            var e = S.election;
            if (e == null || race == null || race.decided) { reason = "Não há votação aberta"; return false; }
            if (sim.PlayerAge < VotingAge) { reason = "Vota-se a partir dos " + VotingAge + " anos"; return false; }
            long day = race.round == 2 ? e.runoffDay : e.day;
            if (sim.Today != day) { reason = "A votação é em " + GameCalendar.FormatDay(day); return false; }
            if (race.scope != Country && race.scope != PlayerTown) { reason = "Você vota onde mora"; return false; }
            return true;
        }

        public ActionResult Vote(RaceState race, string candidateId)
        {
            if (!CanVote(race, out string reason)) return ActionResult.Fail(reason);
            var cand = race.candidates.Find(c => c.id == candidateId);
            if (cand == null) return ActionResult.Fail("Candidato desconhecido");
            string key = race.office + ":" + race.scope;
            if (!S.election.ballot.ContainsKey(key)) P.needs.Add("happiness", 1);
            S.election.ballot[key] = candidateId;
            return ActionResult.Ok("Voto registrado: " + CandidateName(cand) + ".");
        }

        // ------------------------------------------------------------------ winning, losing, holding

        void Won(RaceState race, OfficeDef office, CandidateState me, long termEnd)
        {
            bool again = S.mandate != null && S.mandate.office == office.id && S.mandate.scope == race.scope;
            int terms = again ? S.mandate.terms + 1 : 1;
            float approval = again ? MathUtil.Lerp(S.mandate.approval, 60f, 0.5f) : 58f;
            var promises = S.campaign != null ? new List<string>(S.campaign.promises) : new List<string>();
            if (S.mandate != null) EndMandate(again ? "" : "Você deixou o cargo de " + Office(S.mandate.office).name.ToLowerInvariant() + " para assumir o novo.");
            StartMandate(office, race.scope, termEnd, terms, approval, promises);
            S.campaign = null;
            S.wins++;
            AddStanding(10f);
            P.attr.Add("reputation", office.level == Country ? 4 : 2);
            P.needs.Add("happiness", 15);
            sim.events.SetMark("p_eleito");
            int total = Math.Max(1, race.turnout);
            sim.Log(LogKind.Career, "Eleito! Você é " + office.name.ToLowerInvariant() + " de " + ScopeName(race.scope) + ", com " + me.votes + " votos (" + Math.Round(me.votes * 100f / total) + "%).", true);
        }

        void Lost(RaceState race, OfficeDef office)
        {
            S.campaign = null;
            S.losses++;
            AddStanding(-4f);
            P.needs.Add("happiness", -8);
            sim.events.SetMark("p_derrotado");
            var me = race.candidates.Find(c => c.id == P.id);
            sim.Log(LogKind.Career, "Não foi desta vez: você não se elegeu " + office.name.ToLowerInvariant() + " de " + ScopeName(race.scope) + (me != null ? " (" + me.votes + " votos)" : "") + ".", true);
        }

        void StartMandate(OfficeDef office, string scope, long ends, int terms, float approval, List<string> promises)
        {
            var m = new MandateState { office = office.id, scope = scope, since = sim.Today, ends = ends, terms = terms, approval = approval };
            foreach (var id in promises)
                if (sim.content.promises.TryGetValue(id, out var p)) m.promises.Add(new PromiseTrack { id = id, baseline = Lever(p.lever, LeverScope(p.lever, scope)) });
            S.mandate = m;
            if (!S.held.Contains(office.id)) S.held.Add(office.id);
            if (office.id == "president") sim.events.SetMark("p_estadista");
            OpenSession();
        }

        /// <summary>Puts the player in an office until a given day (an appointment; also how tests seat somebody without an election).</summary>
        public void TakeOffice(OfficeDef office, string scope, long ends)
        {
            if (S.mandate != null) EndMandate("");
            StartMandate(office, scope, ends, 1, 55f, new List<string>());
            if (office.executive) { var ch = EnsureChamber(office.id, scope); ch.holderId = P.id; ch.holderParty = S.partyId; }
        }

        string LeverScope(string lever, string scope) => IsTownLever(lever) ? (scope == Country ? PlayerTown : scope) : Country;

        /// <summary>The mandate is over (its time came, another office was taken, or it was lost): the promises are counted.</summary>
        void EndMandate(string text)
        {
            var m = S.mandate;
            if (m == null) return;
            int kept = 0, broken = 0;
            foreach (var t in m.promises) { if (t.kept) kept++; else broken++; }
            if (broken > 0) { sim.events.SetMark("p_promessa_quebrada"); P.attr.Add("reputation", -1.5f * broken); }
            else if (kept > 0) sim.events.SetMark("p_palavra");
            S.mandate = null;
            if (text != "") sim.Log(LogKind.Career, text + (kept + broken > 0 ? " Promessas cumpridas: " + kept + " de " + (kept + broken) + "." : ""), true);
        }

        /// <summary>Walks away from the office before its time.</summary>
        public ActionResult Resign()
        {
            var m = S.mandate;
            if (m == null) return ActionResult.Fail("Você não exerce nenhum cargo");
            var office = Office(m.office);
            var ch = Chamber(m.office, m.scope);
            if (ch != null && ch.holderId == P.id) ch.holderId = "";
            AddStanding(-8f);
            EndMandate("Você renunciou ao cargo de " + office.name.ToLowerInvariant() + ".");
            return ActionResult.Ok("Renúncia entregue.");
        }

        public MandateState Mandate => S.mandate;
        public OfficeDef MyOffice => S.mandate != null ? Office(S.mandate.office) : null;
        public bool Proposes => MyOffice != null && (MyOffice.executive || MyOffice.appointed);

        ChamberState VotingChamber(MandateState m)
        {
            var office = Office(m.office);
            string id = office.executive ? office.chamber : office.appointed ? "deputy" : office.id;
            return Chamber(id, office.level == Country ? Country : m.scope);
        }

        /// <summary>Whether a party's seats vote for a bill: its side of the axis, or something nobody votes against (or everybody is glad to vote for).</summary>
        public bool PartyFor(BillDef bill, string partyId)
        {
            var party = Party(partyId);
            if (party == null) return false;
            if (bill.lever == "" && bill.appeal <= -2f) return true;    // what is good for the politicians themselves
            return Math.Abs(bill.axis - party.axis) < 0.75f || bill.appeal >= 2f;
        }

        /// <summary>How the street takes a bill in a place, positive when it is liked.</summary>
        public float StreetFor(BillDef bill, string scope)
        {
            var voters = Voters(scope == Country ? Country : scope);
            float mean = 0;
            foreach (var v in voters) mean += Lean(v);
            if (voters.Count > 0) mean /= voters.Count;
            return MathUtil.Clamp(bill.appeal * 1.2f - (Math.Abs(mean - bill.axis) - 0.7f) * 2f, -6f, 6f);
        }

        int YesSeats(BillDef bill, ChamberState ch, bool playerSits, bool playerYes, out int total)
        {
            total = 0;
            int yes = 0;
            if (ch == null) return 0;
            foreach (var kv in ch.seats)
            {
                total += kv.Value;
                if (PartyFor(bill, kv.Key)) yes += kv.Value;
            }
            if (playerSits && Seats(ch, S.partyId) > 0)
            {
                bool line = PartyFor(bill, S.partyId);
                if (line && !playerYes) yes--;
                else if (!line && playerYes) yes++;
            }
            return yes;
        }

        void Enact(BillDef bill, string scope)
        {
            if (bill.lever == "") return;
            float moved = MoveLever(bill.lever, LeverScope(bill.lever, scope), bill.delta);
            sim.macro.PolicyMoved(bill.lever, moved);   // taxes and public spending are read by the market the same day
        }

        bool Movable(BillDef bill, string scope)
        {
            if (bill.lever == "") return true;
            float limit = bill.lever == "spending" ? SpendingLimit : IsTownLever(bill.lever) ? TownLimit : TaxLimit;
            float after = Lever(bill.lever, LeverScope(bill.lever, scope)) + bill.delta;
            return after >= -limit - 0.001f && after <= limit + 0.001f;
        }

        /// <summary>Bills of the level of an office that could come up now, in an order of their own for each week.</summary>
        List<BillDef> Agenda(MandateState m, long day)
        {
            var office = Office(m.office);
            var list = new List<BillDef>();
            foreach (var b in sim.content.billList)
                if (b.level == office.level && !m.recent.Contains(b.id) && Movable(b, m.scope)) list.Add(b);
            if (list.Count == 0)
                foreach (var b in sim.content.billList) if (b.level == office.level && Movable(b, m.scope)) list.Add(b);
            list.Sort((a, b) =>
            {
                float x = Roll("bill" + a.id, day), y = Roll("bill" + b.id, day);
                return x != y ? x.CompareTo(y) : string.CompareOrdinal(a.id, b.id);
            });
            return list;
        }

        void OpenSession()
        {
            var m = S.mandate;
            if (m == null) return;
            var office = Office(m.office);
            var agenda = Agenda(m, sim.Today);
            m.bill = ""; m.sent = ""; m.vote = ""; m.proposal = ""; m.options = new List<string>();
            int i = 0;
            if (!office.appointed && i < agenda.Count)
            {
                if (office.executive) m.sent = agenda[i].id; else m.bill = agenda[i].id;
                Remember(m, agenda[i].id);
                i++;
            }
            if (office.executive || office.appointed)
                for (; i < agenda.Count && m.options.Count < 3; i++) m.options.Add(agenda[i].id);
            string title = m.bill != "" ? sim.content.bills[m.bill].title : m.sent != "" ? sim.content.bills[m.sent].title : "";
            if (title != "") sim.phone.notices.Add("politica", office.executive ? "Para sanção" : "Sessão da semana", title);
        }

        static void Remember(MandateState m, string billId)
        {
            m.recent.Add(billId);
            while (m.recent.Count > 8) m.recent.RemoveAt(0);
        }

        public bool CanCast(out string reason)
        {
            reason = "";
            var m = S.mandate;
            if (m == null) { reason = "Você não exerce nenhum cargo"; return false; }
            if (m.bill == "" && m.sent == "") { reason = "Nada em pauta esta semana"; return false; }
            return true;
        }

        /// <summary>The player's vote on what is on the table (legislators), or signature and veto (executives): yes | no | abstain.</summary>
        public ActionResult Cast(string vote)
        {
            if (!CanCast(out string reason)) return ActionResult.Fail(reason);
            var m = S.mandate;
            if (vote != "yes" && vote != "no" && !(vote == "abstain" && m.bill != "")) return ActionResult.Fail("Voto inválido");
            m.vote = vote;
            var bill = sim.content.bills[m.bill != "" ? m.bill : m.sent];
            string what = m.sent != "" ? (vote == "yes" ? "Você vai sancionar" : "Você vai vetar") : vote == "yes" ? "Seu voto: a favor" : vote == "no" ? "Seu voto: contra" : "Você vai se abster";
            return ActionResult.Ok(what + " — " + bill.title + ". A decisão vale no fim da semana.");
        }

        /// <summary>Executives and ministers: puts one of the week's options to the chamber.</summary>
        public ActionResult Propose(string billId)
        {
            var m = S.mandate;
            if (m == null || !Proposes) return ActionResult.Fail("Só quem governa propõe");
            if (!m.options.Contains(billId)) return ActionResult.Fail("Esse projeto não está entre os desta semana");
            m.proposal = billId;
            return ActionResult.Ok("Enviado à votação: " + sim.content.bills[billId].title + ".");
        }

        void Approve(float delta) { if (S.mandate != null) S.mandate.approval = MathUtil.Clamp100(S.mandate.approval + delta); }

        /// <summary>End of a week of mandate: what was on the table is decided, with the player's vote or without it.</summary>
        void CloseSession()
        {
            var m = S.mandate;
            if (m == null) return;
            var office = Office(m.office);
            var ch = VotingChamber(m);
            // 1. What the chamber voted (legislators) or sent for signature (executives).
            string id = m.bill != "" ? m.bill : m.sent;
            if (id != "" && sim.content.bills.TryGetValue(id, out var bill))
            {
                string vote = m.vote;
                bool auto = false;
                bool line = PartyFor(bill, S.partyId);
                if (vote == "")
                {
                    if (S.autoVote) { vote = line ? "yes" : "no"; auto = true; }
                    else { m.absences++; Approve(-1.5f); AddStanding(-1f); }
                }
                float street = StreetFor(bill, m.scope);
                bool passed;
                if (m.sent != "") passed = vote != "no";                // signed, or left to become law by itself
                else passed = YesSeats(bill, ch, true, vote == "yes", out int total) * 2 > total;
                if (vote == "yes" || vote == "no")
                {
                    m.votes++;
                    Approve((vote == "yes" ? street : -street) * (auto ? 0.5f : 1f));
                    if (!auto) AddStanding((vote == "yes") == line ? 1f : -3f);
                    if (vote == "yes" && passed) m.passed++;
                }
                else if (vote == "abstain") { Approve(-0.5f); AddStanding(-0.5f); }
                if (passed) Enact(bill, m.scope);
                sim.Log(LogKind.Career, (m.sent != "" ? (passed ? "Sancionado: " : "Vetado: ") : passed ? "Aprovado: " : "Rejeitado: ") + bill.title + ".", false);
            }
            // 2. What the player put to the chamber.
            if (m.proposal != "" && sim.content.bills.TryGetValue(m.proposal, out var own))
            {
                int yes = YesSeats(own, ch, false, false, out int total);
                // A good negotiator can bring a party round.
                if (yes * 2 <= total)
                    foreach (var kv in ch.seats)
                        if (!PartyFor(own, kv.Key) && Roll("deal" + own.id + kv.Key, sim.Today) < P.Skill("negociacao") / 200f + P.Skill("politica") / 250f) { yes += kv.Value; break; }
                bool passed = total > 0 && yes * 2 > total;
                float street = StreetFor(own, m.scope);
                if (passed) { Enact(own, m.scope); Approve(street); m.passed++; S.lawsPassed++; }
                else Approve(-1f);
                Remember(m, own.id);
                sim.Log(LogKind.Career, (passed ? "A câmara aprovou o seu projeto: " : "A câmara derrubou o seu projeto: ") + own.title + ".", true);
            }
        }

        public bool CanServe(out string reason)
        {
            reason = "";
            if (S.mandate == null) { reason = "Você não exerce nenhum cargo"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 8 || hour >= 18) { reason = "O gabinete atende das 8h às 18h"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>A couple of hours receiving residents: the kind of work that is seen.</summary>
        public ActionResult Serve(string placeId = null)
        {
            if (!CanServe(out string reason)) return ActionResult.Fail(reason);
            sim.activities.Perform(Act("atender_moradores"), 120, placeId, true);
            if (S.mandate == null) return ActionResult.Ok("Atendimento encerrado.");
            S.mandate.served++;
            S.servedTotal++;
            Approve(S.mandate.served <= 2 ? 1.5f : 0.3f);
            return ActionResult.Ok(S.mandate.served <= 2 ? "Moradores atendidos: isso é lembrado." : "Mais uma tarde de gabinete; o efeito já é pequeno nesta semana.");
        }

        // ------------------------------------------------------------------ scandal

        /// <summary>Something came out. 1 an embarrassment, 2 serious, 3 the end of a mandate.</summary>
        public void Scandal(int severity)
        {
            severity = Math.Max(1, Math.Min(3, severity));
            S.scandals++;
            sim.events.SetMark("p_escandalo");
            P.attr.Add("reputation", -2f * severity);
            AddStanding(-6f * severity);
            if (S.campaign != null) AddReach(null, -8f * severity);
            sim.phone.AddNews("Escândalo", P.FullName + " está no centro de uma denúncia que tomou conta da cidade.");
            var m = S.mandate;
            if (m == null) { sim.Log(LogKind.Career, "Um escândalo com o seu nome veio a público.", true); return; }
            Approve(-9f * severity);
            if (severity >= 3 || m.approval < SeriousScandalApproval)
            {
                var office = Office(m.office);
                var ch = Chamber(m.office, m.scope);
                if (ch != null && ch.holderId == P.id) ch.holderId = "";
                S.barredUntil = sim.Today + (long)BarredYears * GameCalendar.DaysPerYear;
                S.standing = Math.Min(S.standing, 10f);
                sim.events.SetMark("p_cassado");
                EndMandate("O escândalo custou o mandato: você foi afastado do cargo de " + office.name.ToLowerInvariant() + " e não pode se candidatar por " + BarredYears + " anos.");
            }
            else sim.Log(LogKind.Career, "Um escândalo com o seu nome veio a público e a sua aprovação despencou.", true);
        }

        void AppointMinister()
        {
            var office = Office("minister");
            var president = Chamber("president", Country);
            if (office == null || president == null || S.mandate != null) return;
            StartMandate(office, Country, president.termEnd, 1, 55f, new List<string>());
            P.attr.Add("reputation", 3);
            sim.Log(LogKind.Career, "Você foi nomeado ministro. O cargo dura enquanto durar o governo, e enquanto o governo quiser.", true);
        }

        // ------------------------------------------------------------------ effects and conditions of content

        /// <summary>Effect "politics": approval, standing, reach, exposure, debate, fund, scandal, invite, ticket:office, minister, endorse.</summary>
        public void ApplyEffect(EffectDef e, float v, string npcId)
        {
            string key = e.key ?? "";
            if (key.StartsWith("ticket:")) { if (InParty && S.member) { S.ticket = key.Substring(7); sim.Log(LogKind.Career, "O partido reservou para você a indicação a " + (Office(S.ticket)?.name.ToLowerInvariant() ?? S.ticket) + ".", true); } return; }
            switch (key)
            {
                case "approval": Approve(v); break;
                case "standing": AddStanding(v); break;
                case "reach": case "endorse": AddReach(null, v); break;
                case "exposure": S.exposure = MathUtil.Clamp100(S.exposure + v); break;
                case "debate": if (S.campaign != null && S.campaign.debateAsked >= 0) S.campaign.debatePoints += v; break;
                case "fund":
                    if (S.campaign != null && v > 0)
                    {
                        double amount = Math.Round(sim.economy.Price(v));
                        sim.economy.Transfer(Eco.worldAccountId, Fund().id, amount, "Doações de campanha");
                        S.campaign.raised += amount;
                    }
                    break;
                case "scandal": Scandal((int)Math.Round(v)); break;
                case "invite":
                    if (InParty) InvitedBy(S.partyId);
                    else InvitedBy(ClosestParty(Lean(P)).id);
                    break;
                case "minister": AppointMinister(); break;
            }
        }

        public bool Check(ConditionDef c)
        {
            bool want = c.value != 0;
            switch (c.type)
            {
                case "inParty": return InParty == want;
                case "party": return (InParty && S.partyId == c.key) == want;
                case "campaigning": return Campaigning == want;
                case "inOffice": return (S.mandate != null) == want;
                case "office": return (S.mandate != null && S.mandate.office == c.key) == want;
                case "executive": return (MyOffice != null && MyOffice.executive) == want;
                case "approvalAbove": return S.mandate != null && S.mandate.approval > c.value;
                case "approvalBelow": return S.mandate != null && S.mandate.approval < c.value;
                case "exposureAbove": return S.exposure > c.value;
                case "govParty": return (InParty && GoverningParty == S.partyId) == want;
            }
            return false;
        }

        // ------------------------------------------------------------------ the player's clock

        void PlayerDay(long day)
        {
            // Somebody who stopped turning up before signing is forgotten.
            if (InParty && !S.member && S.mandate == null && day - S.lastPartyDay > ForgottenAfterDays) { S.partyId = ""; S.standing = 0; }
            // A nomination not used in its election lapses.
            if (S.ticket != "" && S.campaign == null)
            {
                var office = Office(S.ticket);
                if (office == null || (S.election != null && S.election.level == office.level && GameCalendar.DayOfYear(day) > RegistrationLastDay && S.election.day == YearStart(day) + ElectionDayOfYear)) S.ticket = "";
            }
            var e = S.election;
            if (e != null && !e.closed)
            {
                if (Campaigning && DebateDay(day)) sim.phone.notices.Add("politica", "Debate hoje", "Às 19h, entre os candidatos a " + Office(S.campaign.office).name.ToLowerInvariant() + ".");
                if ((day == e.day || (day == e.runoffDay && e.held)) && sim.PlayerAge >= VotingAge) sim.phone.notices.Add("politica", "Dia de eleição", "As urnas ficam abertas até o fim do dia.");
            }
        }

        void PlayerSeason(long day)
        {
            S.givenSeason = 0;
            if (InParty && S.member && day - S.lastPartyDay > 14 && S.mandate == null) AddStanding(-2f);
            // Clubs of ideas keep only what they need.
            foreach (var p in sim.content.partyList)
            {
                var acc = sim.GetAccount("acc_party_" + p.id);
                double cushion = Math.Round(sim.economy.Price(3000));
                if (acc != null && acc.balance > cushion) sim.economy.Transfer(acc.id, Eco.worldAccountId, acc.balance - cushion, "Despesas do partido");
            }
            var m = S.mandate;
            if (m == null) { S.exposure *= 0.93f; ExposureRoll(day); return; }
            var office = Office(m.office);
            CloseSession();
            m = S.mandate;
            if (m == null) return;

            // Pay, from the public purse.
            double gross = Math.Round(sim.economy.Wage(office.salary)), tax = sim.economy.IncomeTax(gross);
            if (sim.economy.Transfer(Eco.treasuryAccountId, P.accountId, gross - tax, "Subsídio: " + office.name))
            {
                sim.economy.NoteEarned(gross - tax);
                sim.Log(LogKind.Money, "Subsídio de " + office.name.ToLowerInvariant() + " recebido: " + GameCalendar.Money(gross - tax) + ".");
            }

            // How the street sees the mandate.
            m.approval = MathUtil.Lerp(m.approval, 50f, 0.03f);
            if (office.executive && Eco.phase == 2) Approve(-1.5f);
            if ((office.id == "president" || office.id == "minister") && Deficit > 0.12f) Approve(-1f);
            m.served = 0;
            foreach (var t in m.promises)
            {
                if (t.kept || !sim.content.promises.TryGetValue(t.id, out var p)) continue;
                float moved = (Lever(p.lever, LeverScope(p.lever, m.scope)) - t.baseline) * p.direction;
                if (moved >= (IsTownLever(p.lever) ? 0.24f : 0.049f))
                {
                    t.kept = true;
                    Approve(4f);
                    sim.Log(LogKind.Career, "Promessa cumprida: " + p.name + ".", true);
                }
            }
            ExposureRoll(day);
            m = S.mandate;
            if (m == null) return;
            if (office.executive && m.approval < 12f)
            {
                var ch = VotingChamber(m);
                int total = 0;
                if (ch != null) foreach (var kv in ch.seats) total += kv.Value;
                if (ch == null || Seats(ch, S.partyId) * 2 <= total) { Scandal(3); return; }
            }
            // A minister serves while the government lasts and is of the same party.
            if (office.appointed && (day >= m.ends || GoverningParty != S.partyId || m.approval < 25f))
            { EndMandate(m.approval < 25f ? "O governo dispensou você do ministério." : "O governo mudou e o seu tempo de ministro acabou."); return; }
            if (!office.appointed && day >= m.ends + GameCalendar.DaysPerYear) { EndMandate("O seu mandato terminou."); return; }
            OpenSession();
        }

        void ExposureRoll(long day)
        {
            if (S.exposure < 5f) return;
            if (Roll("scandal", day) < S.exposure / 350f)
            {
                int severity = S.exposure < 30f ? 1 : S.exposure < 60f ? 2 : 3;
                S.exposure *= 0.5f;
                Scandal(severity);
            }
            else S.exposure *= 0.97f;
        }
    }
}
