using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Public life of the four cities: three parties, offices from town councillor to president, elections in which
    /// every adult votes for the candidate that fits them best, and what governments decide (taxes, public spending,
    /// police, schools), which the rest of the simulation then lives under.
    /// This file is the world side: voters, candidates, elections, who holds what, and the levers of policy.
    /// The player's own way through it (party, campaign, mandate) is in PoliticsPlayer.cs.
    /// </summary>
    public partial class PoliticsSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public PoliticsSystem(Simulation sim) { this.sim = sim; }

        PoliticsState S => sim.state.politics;
        CharacterState P => sim.Player;
        EconomyState Eco => sim.state.economy;

        /// <summary>Marks this system gives by itself.</summary>
        public static readonly string[] CodeMarks = { "p_eleito", "p_derrotado", "p_escandalo", "p_cassado", "p_palavra", "p_promessa_quebrada", "p_estadista" };

        public const string Country = "country";
        public const int TermYears = 4;
        public const int VotingAge = 18;
        public const int RegistrationLastDay = 13;     // day of the election year, counted from 0
        public const int ElectionDayOfYear = 20, RunoffDayOfYear = 27;
        public static readonly int[] DebateDays = { 15, 18 };
        public const float TaxLimit = 0.3f, SpendingLimit = 0.2f, TownLimit = 1f;
        /// <summary>People are, on average, a little kinder than they are ambitious: taken out, so that the three parties start level.</summary>
        public const float LeanCentre = 0.12f;

        // ------------------------------------------------------------------ calendar

        public static int YearIndex(long day) => (int)(day / GameCalendar.DaysPerYear);
        public static long YearStart(long day) => day - GameCalendar.DayOfYear(day);

        /// <summary>What is voted in a year: towns in one, the country two years later, and so on.</summary>
        public static string LevelOfYear(int year)
        {
            int m = ((year % TermYears) + TermYears) % TermYears;
            return m == 1 ? "town" : m == 3 ? Country : "";
        }

        /// <summary>First day of the year in which an office is next voted, from a given day on.</summary>
        public long NextElectionYearStart(string level, long day)
        {
            int year = YearIndex(day);
            for (int i = 0; i <= TermYears; i++)
                if (LevelOfYear(year + i) == level && (i > 0 || GameCalendar.DayOfYear(day) <= ElectionDayOfYear)) return (long)(year + i) * GameCalendar.DaysPerYear;
            return (long)(year + TermYears) * GameCalendar.DaysPerYear;
        }

        public long NextElectionDay(string level, long day) => NextElectionYearStart(level, day) + ElectionDayOfYear;

        // ------------------------------------------------------------------ places and people

        public List<string> Towns()
        {
            var list = new List<string>();
            foreach (var d in sim.content.world.districts) list.Add(d.id);
            return list;
        }

        public string TownOf(CharacterState c) => c != null ? sim.world.DistrictOf(c.homePlaceId) : null;
        public string PlayerTown => TownOf(P) ?? sim.content.world.startDistrict;

        public string Neighbourhood(CharacterState c) => c != null && sim.content.places.TryGetValue(c.homePlaceId ?? "", out var p) ? p.district : "";

        Dictionary<string, string> townOfSector;
        public string TownOfSector(string sector)
        {
            if (townOfSector == null)
            {
                townOfSector = new Dictionary<string, string>();
                foreach (var d in sim.content.world.districts)
                    foreach (var s in d.sectors) townOfSector[s.id] = d.id;
            }
            return sector != null && townOfSector.TryGetValue(sector, out var t) ? t : null;
        }

        public string ScopeName(string scope) => scope == Country ? "o país" : sim.travel.DistrictName(scope);

        public PartyDef Party(string id) => id != null && sim.content.parties.TryGetValue(id, out var p) ? p : null;
        public OfficeDef Office(string id) => id != null && sim.content.offices.TryGetValue(id, out var o) ? o : null;

        float Roll(string key, long n) => Rng.Hash01(n * 2654435761L + S.salt, Rng.StableHash(key));

        /// <summary>Where somebody stands, -1 (less tax, less State) to 1 (more public services): their nature, their work, and a little of their own.</summary>
        public float Lean(CharacterState c)
        {
            float lean = (c.personality.kindness - c.personality.ambition) * 1.7f + (Roll("lean" + c.id, 1) - 0.5f) * 1.0f - LeanCentre;
            if (c.job != null && c.job.businessId != "")
            {
                var biz = sim.GetBusiness(c.job.businessId);
                var type = biz != null ? sim.content.TypeOf(biz.placeId) : null;
                if (type != null && type.publicFunded) lean += 0.2f;
                if (biz != null && biz.ownerId == c.id) lean -= 0.3f;
            }
            return MathUtil.Clamp(lean, -1f, 1f);
        }

        public PartyDef ClosestParty(float lean)
        {
            PartyDef best = null;
            foreach (var p in sim.content.partyList)
                if (best == null || Math.Abs(p.axis - lean) < Math.Abs(best.axis - lean)) best = p;
            return best;
        }

        /// <summary>Everybody who votes in a town, or in the country.</summary>
        public List<CharacterState> Voters(string scope)
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P || c.AgeYears(sim.Today) < VotingAge) continue;
                string town = TownOf(c);
                if (town == null || (scope != Country && town != scope)) continue;
                list.Add(c);
            }
            return list;
        }

        // ------------------------------------------------------------------ who holds what

        public ChamberState Chamber(string office, string scope)
        {
            foreach (var c in S.chambers) if (c.office == office && c.scope == scope) return c;
            return null;
        }

        ChamberState EnsureChamber(string office, string scope)
        {
            var c = Chamber(office, scope);
            if (c == null) { c = new ChamberState { office = office, scope = scope }; S.chambers.Add(c); }
            return c;
        }

        public List<string> Scopes(OfficeDef office) => office.level == Country ? new List<string> { Country } : Towns();

        public CharacterState Holder(string office, string scope)
        {
            var ch = Chamber(office, scope);
            return ch != null && ch.holderId != "" ? sim.GetCharacter(ch.holderId) : null;
        }

        public int Seats(ChamberState ch, string party) => ch != null && ch.seats.TryGetValue(party, out int n) ? n : 0;

        /// <summary>The party of whoever governs the country ("" while the seat is empty).</summary>
        public string GoverningParty
        {
            get { var ch = Chamber("president", Country); return ch != null && ch.holderId != "" ? ch.holderParty : ""; }
        }

        // ------------------------------------------------------------------ policy

        public float IncomeTaxFactor => 1f + S.policy.incomeTax;
        public float BusinessTaxFactor => 1f + S.policy.businessTax;
        public float SpendingFactor => 1f + S.policy.spending;
        public float Police(string town) => town != null && S.policy.police.TryGetValue(town, out float v) ? v : 0f;
        public float Schools(string town) => town != null && S.policy.schools.TryGetValue(town, out float v) ? v : 0f;
        public float PoliceOfSector(string sector) => Police(TownOfSector(sector));

        public static bool IsTownLever(string lever) => lever == "police" || lever == "schools";

        public float Lever(string lever, string scope)
        {
            switch (lever)
            {
                case "incomeTax": return S.policy.incomeTax;
                case "businessTax": return S.policy.businessTax;
                case "spending": return S.policy.spending;
                case "police": return Police(scope);
                case "schools": return Schools(scope);
            }
            return 0f;
        }

        public static string LeverName(string lever)
        {
            switch (lever)
            {
                case "incomeTax": return "Imposto de renda";
                case "businessTax": return "Imposto das empresas";
                case "spending": return "Gasto público";
                case "police": return "Policiamento";
                case "schools": return "Verba das escolas";
            }
            return "";
        }

        /// <summary>Moves a lever by a step, inside its limits. Returns what it really moved.</summary>
        public float MoveLever(string lever, string scope, float delta)
        {
            float before = Lever(lever, scope);
            float limit = lever == "spending" ? SpendingLimit : IsTownLever(lever) ? TownLimit : TaxLimit;
            float after = (float)Math.Round(MathUtil.Clamp(before + delta, -limit, limit), 2);
            switch (lever)
            {
                case "incomeTax": S.policy.incomeTax = after; break;
                case "businessTax": S.policy.businessTax = after; break;
                case "spending": S.policy.spending = after; break;
                case "police": if (scope != null && scope != Country) S.policy.police[scope] = after; break;
                case "schools": if (scope != null && scope != Country) S.policy.schools[scope] = after; break;
            }
            return after - before;
        }

        /// <summary>How far the public accounts are from balance: what is spent above the usual, less what is taxed above the usual.</summary>
        public float Deficit => S.policy.spending - (S.policy.incomeTax + S.policy.businessTax) * 0.35f;

        // ------------------------------------------------------------------ founding and the yearly round

        /// <summary>Makes sure the governments exist (also on saves from before politics) and that this year's election is on the calendar.</summary>
        public void Ensure(long day)
        {
            if (sim.content.officeList.Count == 0 || sim.content.partyList.Count == 0) return;
            if (S.salt == 0) S.salt = Rng.StableHash("politics" + P.FullName) ^ (P.birthDay * 6151L) ^ (sim.state.characters.Count * 15485863L) | 1L;
            if (!S.founded) Found(day);
            int year = YearIndex(day);
            string level = LevelOfYear(year);
            long start = YearStart(day);
            if (level != "" && (S.election == null || S.election.day != start + ElectionDayOfYear) && GameCalendar.DayOfYear(day) <= ElectionDayOfYear)
                Call(level, start);
        }

        /// <summary>The governments in office when the story begins: as if the last elections had been held without the player.</summary>
        void Found(long day)
        {
            S.founded = true;
            int year = YearIndex(day);
            var used = new HashSet<string>();   // nobody holds two offices
            // The highest offices choose first.
            var order = new List<OfficeDef>(sim.content.officeList);
            order.Sort((a, b) => a.minAge != b.minAge ? b.minAge.CompareTo(a.minAge) : string.CompareOrdinal(a.id, b.id));
            foreach (var office in order)
            {
                if (office.appointed) continue;
                // The year of the last election of this level, and the term that came out of it.
                int last = year - 1;
                while (LevelOfYear(last) != office.level) last--;
                long termStart = (long)(last + 1) * GameCalendar.DaysPerYear, termEnd = termStart + (long)TermYears * GameCalendar.DaysPerYear;
                foreach (var scope in Scopes(office))
                {
                    var race = new RaceState { office = office.id, scope = scope };
                    race.candidates = NpcCandidates(office, scope, used);
                    if (race.candidates.Count == 0) { EnsureChamber(office.id, scope); continue; }
                    Count(race, false, termStart);
                    if (office.executive && race.candidates.Count > 2 && !Majority(race)) { KeepTopTwo(race); race.round = 2; Count(race, false, termStart); }
                    Install(race, termStart, termEnd, true);
                }
            }
        }

        void Call(string level, long yearStart)
        {
            var e = new ElectionState { level = level, day = yearStart + ElectionDayOfYear, runoffDay = yearStart + RunoffDayOfYear };
            var used = new HashSet<string>();
            // Whoever governs at the other level stays where they are.
            foreach (var ch in S.chambers) if (ch.holderId != "" && Office(ch.office) != null && Office(ch.office).level != level) used.Add(ch.holderId);
            var order = new List<OfficeDef>(sim.content.officeList);
            order.Sort((a, b) => a.minAge != b.minAge ? b.minAge.CompareTo(a.minAge) : string.CompareOrdinal(a.id, b.id));
            foreach (var office in order)
            {
                if (office.appointed || office.level != level) continue;
                foreach (var scope in Scopes(office))
                {
                    var race = new RaceState { office = office.id, scope = scope };
                    race.candidates = NpcCandidates(office, scope, used);
                    if (race.candidates.Count > 0) e.races.Add(race);
                }
            }
            S.election = e;
            S.primaryTried = "";
            if (level == Country) sim.macro.ElectionAhead();   // nobody knows who will govern: money waits
            if (level == "town" || sim.PlayerAge >= VotingAge)
                sim.phone.AddNews("Ano de eleição", (level == Country ? "O país escolhe deputados, senadores e presidente" : "As cidades escolhem conselheiros e prefeitos") + " em " + GameCalendar.FormatDay(e.day) + ".");
        }

        public RaceState Race(string office, string scope)
        {
            if (S.election == null) return null;
            foreach (var r in S.election.races) if (r.office == office && r.scope == scope) return r;
            return null;
        }

        public int CandidatesPerParty(OfficeDef office) => office.executive ? 1 : (int)Math.Ceiling(office.seats * 4 / 3.0 / Math.Max(1, sim.content.partyList.Count));

        /// <summary>The names each party puts up: people of the place with a name and the will, each in the party closest to what they think.</summary>
        List<CandidateState> NpcCandidates(OfficeDef office, string scope, HashSet<string> used)
        {
            var result = new List<CandidateState>();
            var chamber = Chamber(office.id, scope);
            var pool = new List<CharacterState>();
            foreach (var c in Voters(scope))
            {
                if (c.AgeYears(sim.Today) < office.minAge || c.AgeYears(sim.Today) > 78) continue;
                if (used != null && used.Contains(c.id)) continue;
                pool.Add(c);
            }
            var weight = new Dictionary<string, float>();
            foreach (var c in pool)
                weight[c.id] = c.attr.reputation + c.personality.ambition * 30f + (chamber != null && chamber.holderId == c.id ? 25f : 0f);
            pool.Sort((a, b) => weight[a.id] != weight[b.id] ? weight[b.id].CompareTo(weight[a.id]) : string.CompareOrdinal(a.id, b.id));
            int per = CandidatesPerParty(office);
            var taken = new HashSet<string>();
            foreach (var party in sim.content.partyList)
            {
                int n = 0;
                foreach (var c in pool)
                {
                    if (n >= per) break;
                    if (taken.Contains(c.id) || ClosestParty(Lean(c)).id != party.id) continue;
                    taken.Add(c.id);
                    result.Add(NewCandidate(c, party.id, chamber, scope, office));
                    n++;
                }
                // A party short of names of its own looks for whoever is left.
                foreach (var c in pool)
                {
                    if (n >= per) break;
                    if (taken.Contains(c.id)) continue;
                    taken.Add(c.id);
                    result.Add(NewCandidate(c, party.id, chamber, scope, office));
                    n++;
                }
            }
            if (used != null) foreach (var id in taken) used.Add(id);
            return result;
        }

        /// <summary>What the office itself adds to the names that dispute it: nobody runs for the top without being somebody.</summary>
        static float Stature(string office)
        {
            switch (office)
            {
                case "mayor": case "deputy": return 8f;
                case "senator": return 12f;
                case "president": return 18f;
            }
            return 0f;
        }

        CandidateState NewCandidate(CharacterState c, string party, ChamberState chamber, string scope, OfficeDef office)
        {
            // A life behind the name, as the player's deeds are: years lived, a team led, a business, the chair itself.
            float record = Math.Min(12f, Math.Max(0, c.AgeYears(sim.Today) - 30) * 0.5f) + (c.job != null && sim.career.IsManager(c) ? 6f : 0f)
                         + (sim.business.OwnedBy(c.id).Count > 0 ? 8f : 0f) + (chamber != null && chamber.holderId == c.id ? 10f : 0f) + Stature(office.id);
            // The machine of a party where it already has seats or the chair.
            float machine = 0f;
            if (chamber != null)
            {
                int total = 0;
                foreach (var kv in chamber.seats) total += kv.Value;
                if (total > 0) machine = Seats(chamber, party) * 30f / total;
                else if (chamber.holderParty == party) machine = 15f;
            }
            return new CandidateState
            {
                id = c.id, party = party, incumbent = chamber != null && chamber.holderId == c.id,
                recognition = MathUtil.Clamp100(15f + c.attr.reputation * 0.4f + c.personality.ambition * 15f + record),
                reach = 20f + machine + Roll("reach" + c.id + scope, 3) * 10f
            };
        }

        // ------------------------------------------------------------------ the vote

        /// <summary>How much a voter likes a candidate. <paramref name="seed"/> tells one count from another (a poll, the real thing).</summary>
        float Score(CharacterState v, CandidateState c, RaceState race, long seed)
        {
            var party = Party(c.party);
            float lean = Lean(v);
            // For one chair, the person weighs more than the flag; for a seat among many, the flag weighs more.
            bool chair = race.candidates.Count <= sim.content.partyList.Count;
            float s = -Math.Abs(lean - (party != null ? party.axis : 0f)) * (chair ? 11f : 18f) + c.recognition * 0.22f + Swing(c.party, race) * (chair ? 1.4f : 1f);
            bool player = c.id == P.id;
            if (player)
            {
                // The name comes first: reputation and deeds, cached for the count. A campaign is believed as far as they go.
                s += nameScore - c.recognition * 0.22f + PlayerReach(v, race) * 0.22f * (0.35f + 0.65f * credibility);
                var r = P.GetRelationship(v.id);
                if (r != null) s += (r.affinity - 40f) * 0.45f;
                s += PromiseAppeal(lean);
                if (c.incumbent && S.mandate != null) s += (S.mandate.approval - 50f) * 0.25f;
            }
            else
            {
                s += c.reach * 0.30f;
                if (c.incumbent) s += (Roll("approval" + c.id, race.office.Length) - 0.5f) * 8f;
            }
            return s + (Roll(v.id + "|" + c.id, seed) - 0.5f) * 24f;
        }

        /// <summary>The wind of each election: some years a party is in fashion, others it is not (the same in a poll and at the count).</summary>
        public float Swing(string party, RaceState race)
        {
            long cycle = S.election != null && S.election.races.Contains(race) ? S.election.day : -1;
            return (Roll("swing" + party + race.scope, cycle) - 0.5f) * 22f;
        }

        /// <summary>Counts a race. A real count stores the votes; a poll only returns them.</summary>
        float nameScore, credibility;   // the player's, worked out once for each count

        public int[] Count(RaceState race, bool poll, long seed)
        {
            var votes = new int[race.candidates.Count];
            if (votes.Length == 0) return votes;
            if (race.candidates.Exists(c => c.id == P.id))
            {
                nameScore = P.attr.reputation * 0.10f + Record() * 0.16f;
                credibility = Credibility();
            }
            var voters = Voters(race.scope);
            foreach (var v in voters)
            {
                int best = 0;
                float bestScore = float.MinValue;
                for (int i = 0; i < race.candidates.Count; i++)
                {
                    if (race.candidates[i].id == v.id) { best = i; break; }   // a candidate votes for themselves
                    float s = Score(v, race.candidates[i], race, seed);
                    if (s > bestScore) { bestScore = s; best = i; }
                }
                votes[best]++;
            }
            // The player's own ballot.
            if (!poll && S.election != null && S.election.races.Contains(race))
            {
                int mine = race.candidates.FindIndex(c => c.id == P.id);
                if (mine < 0 && S.election.ballot.TryGetValue(race.office + ":" + race.scope, out var pick)) mine = race.candidates.FindIndex(c => c.id == pick);
                if (mine >= 0 && sim.PlayerAge >= VotingAge && (race.scope == Country || race.scope == PlayerTown)) votes[mine]++;
            }
            if (!poll)
            {
                race.turnout = 0;
                for (int i = 0; i < votes.Length; i++) { race.candidates[i].votes = votes[i]; race.turnout += votes[i]; }
            }
            return votes;
        }

        bool Majority(RaceState race)
        {
            int total = 0, top = 0;
            foreach (var c in race.candidates) { total += c.votes; top = Math.Max(top, c.votes); }
            return total > 0 && top * 2 > total;
        }

        void KeepTopTwo(RaceState race)
        {
            race.candidates.Sort((a, b) => a.votes != b.votes ? b.votes.CompareTo(a.votes) : string.CompareOrdinal(a.id, b.id));
            while (race.candidates.Count > 2) race.candidates.RemoveAt(race.candidates.Count - 1);
        }

        /// <summary>What a poll taken today would say: the share of each candidate, in the order of the race.</summary>
        public float[] Poll(RaceState race)
        {
            var votes = Count(race, true, sim.Today * 31L + 7);
            int total = 0;
            foreach (int v in votes) total += v;
            var shares = new float[votes.Length];
            for (int i = 0; i < votes.Length; i++) shares[i] = total > 0 ? votes[i] / (float)total : 0f;
            return shares;
        }

        public string CandidateName(CandidateState c) => c.id == P.id ? P.FullName : sim.GetCharacter(c.id)?.FullName ?? "—";

        /// <summary>Election day (round 1) and, a week later, the second round of what was left open.</summary>
        void Hold(int round)
        {
            var e = S.election;
            if (e == null || e.closed) return;
            bool open = false;
            long termStart = e.day - ElectionDayOfYear + GameCalendar.DaysPerYear, termEnd = termStart + (long)TermYears * GameCalendar.DaysPerYear;
            foreach (var race in e.races)
            {
                if (race.decided) continue;
                var office = Office(race.office);
                if (round == 2 && race.round != 2) continue;
                Count(race, false, e.day + round);
                if (round == 1 && office.executive && race.candidates.Count > 2 && !Majority(race))
                {
                    KeepTopTwo(race);
                    race.round = 2;
                    open = true;
                    bool mine = race.candidates.Exists(c => c.id == P.id);
                    string text = "Segundo turno para " + office.name.ToLowerInvariant() + " de " + ScopeName(race.scope) + ": " + CandidateName(race.candidates[0]) + " e " + CandidateName(race.candidates[1]) + ".";
                    sim.phone.AddNews("Segundo turno", text);
                    if (mine) sim.Log(LogKind.Career, text + " Você continua na disputa.", true);
                    else if (S.campaign != null && S.campaign.office == race.office && S.campaign.scope == race.scope) Lost(race, office);
                    continue;
                }
                Install(race, termStart, termEnd, false);
            }
            e.held = true;
            if (!open) e.closed = true;
        }

        /// <summary>Seats and chairs change hands according to a count.</summary>
        void Install(RaceState race, long termStart, long termEnd, bool founding)
        {
            var office = Office(race.office);
            var ch = EnsureChamber(race.office, race.scope);
            race.candidates.Sort((a, b) => a.votes != b.votes ? b.votes.CompareTo(a.votes) : string.CompareOrdinal(a.id, b.id));
            int total = Math.Max(1, race.turnout);
            ch.termStart = termStart; ch.termEnd = termEnd;
            if (office.executive)
            {
                var w = race.candidates[0];
                w.elected = true;
                ch.holderId = w.id; ch.holderParty = w.party; ch.share = w.votes / (float)total;
                ch.seats = new Dictionary<string, int>();
            }
            else
            {
                ch.seats = new Dictionary<string, int>();
                for (int i = 0; i < race.candidates.Count && i < office.seats; i++)
                {
                    var w = race.candidates[i];
                    w.elected = true;
                    ch.seats[w.party] = Seats(ch, w.party) + 1;
                }
                ch.holderId = ""; ch.holderParty = "";
            }
            race.decided = true;
            if (founding) return;

            var player = race.candidates.Find(c => c.id == P.id);
            var first = race.candidates[0];
            S.history.Add(new ElectionRecord
            {
                year = GameCalendar.YearOf(sim.Today), office = race.office, scope = race.scope, winner = office.executive ? CandidateName(first) : "",
                party = office.executive ? first.party : LargestParty(ch), share = office.executive ? ch.share : 0f, player = player != null && player.elected
            });
            while (S.history.Count > 80) S.history.RemoveAt(0);
            if (office.executive && race.scope == Country) sim.macro.ElectionDecided();   // whoever won, the doubt is over
            if (office.executive)
                sim.phone.AddNews(office.name + " de " + ScopeName(race.scope), CandidateName(first) + " (" + Party(first.party)?.name + ") foi eleito com " + Math.Round(ch.share * 100) + "% dos votos.");
            else if (race.scope == Country || race.scope == PlayerTown)
                sim.phone.AddNews(SeatsTitle(office) + " de " + ScopeName(race.scope), SeatsLine(ch) + ".");

            // The player: in, out, or neither.
            bool ran = player != null;
            bool sat = S.mandate != null && S.mandate.office == race.office && S.mandate.scope == race.scope;
            if (ran && player.elected) Won(race, office, player, termEnd);
            else
            {
                if (ran) Lost(race, office);
                if (sat) EndMandate("O seu mandato de " + office.name.ToLowerInvariant() + " terminou.");
            }
        }

        public string LargestParty(ChamberState ch)
        {
            string best = "";
            foreach (var p in sim.content.partyList) if (best == "" || Seats(ch, p.id) > Seats(ch, best)) best = p.id;
            return best;
        }

        public static string SeatsTitle(OfficeDef office) => office.id == "council" ? "Conselho municipal" : office.id == "deputy" ? "Assembleia" : office.id == "senator" ? "Senado" : office.name;

        public string SeatsLine(ChamberState ch)
        {
            var parts = new List<string>();
            foreach (var p in sim.content.partyList) parts.Add(p.name + " " + Seats(ch, p.id));
            return string.Join(", ", parts);
        }

        // ------------------------------------------------------------------ clock

        public void DayStart(long day)
        {
            Ensure(day);
            if (P == null || !P.alive) return;
            PlayerDay(day);
        }

        /// <summary>End of a day: the polls close on election days.</summary>
        public void DayEnd(long day)
        {
            var e = S.election;
            if (e == null || e.closed) { DebateMissed(day); return; }
            DebateMissed(day);
            if (day >= e.day && !e.held) Hold(1);
            else if (e.held && day >= e.runoffDay) { Hold(2); e.closed = true; }
        }

        public void SeasonTick(long day)
        {
            if (!S.founded) return;
            // A chair whose holder died stays empty until the next election.
            foreach (var ch in S.chambers)
                if (ch.holderId != "" && ch.holderId != P.id) { var h = sim.GetCharacter(ch.holderId); if (h == null || !h.alive) ch.holderId = ""; }
            PlayerSeason(day);
        }

        /// <summary>The story passed to somebody else of the family: the governments stay, the career in public life was the other's.</summary>
        public static void OnNewPlayer(PoliticsState st, CharacterState old)
        {
            foreach (var ch in st.chambers) if (ch.holderId == old.id) ch.holderId = "";
            if (st.election != null) { foreach (var r in st.election.races) r.candidates.RemoveAll(c => c.id == old.id); st.election.ballot = new Dictionary<string, string>(); }
            st.partyId = ""; st.member = false; st.standing = 0; st.joinedDay = st.lastPartyDay = st.lastMeetingDay = st.lastLeafletDay = st.lastEventDay = -1;
            st.givenSeason = 0; st.ticket = ""; st.primaryTried = ""; st.campaign = null; st.mandate = null;
            st.held = new List<string>(); st.exposure = 0; st.barredUntil = -1; st.autoVote = true; st.wins = st.losses = st.scandals = 0;
        }
    }
}
