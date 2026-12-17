using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ------------------------------------------------------------------ content (sports.json)

    public class SportDef
    {
        public string id, name;
        public string kind = "goals";          // goals (draws exist) | points (high scores) | sets (best of five)
        public float average = 1.3f;           // goals or points an average side makes against an equal one
        public int squad = 6;                  // people of the city each team keeps on its books
        public List<int> weekdays = new List<int>();   // the two days of the week it is played on (0 = Monday)
        public int hour = 19, minutes = 100;
        public string unit = "ponto", units = "pontos";   // what the player's own scoring is called
        public Dictionary<string, float> attrs = new Dictionary<string, float>();   // attribute weights of an athlete
        public float proPay = 400;             // pay of a professional per season, at wage index 1, in an average team
        public float ticket = 8;               // price of a seat at price index 1
        public float prize = 4000;             // what the champion's club receives, at wage index 1
        public string youthClub = "";          // school club (clubs.json) of the same sport
        public int minAge = 16, maxAge = 38;
    }

    public class TeamDef
    {
        public string id, sport, name;
        public string tag = "";                // three letters for tables
        public string town = "";               // city (world.json district) it belongs to
        public string home = "";               // place where it trains and plays
        public float rating = 50;              // where it starts: 35 weak .. 85 strong
    }

    public class SportsFile
    {
        public List<SportDef> sports = new List<SportDef>();
        public List<TeamDef> teams = new List<TeamDef>();
    }

    // ------------------------------------------------------------------ state

    public class TeamState
    {
        public string id = "";
        public List<string> squad = new List<string>();   // characters of the city, never the player
        public string coachId = "";
        public float rating = 50, morale = 50;
        public int played, wins, draws, losses, scored, conceded, points;
        public int titles;
        public string accountId = "";
        public long vacantSince = -1;      // the day its coach left (-1: it has one); see SportsCoaching
        public int expectedPos;            // where the board expects the side to end the year, by strength
    }

    public class FixtureState
    {
        public string sport = "", stage = "liga";   // liga | semi | final
        public string home = "", away = "", winner = "";
        public int slot;
        public long day;
        public int homeScore, awayScore;
        public bool played, shootout, overtime;
    }

    /// <summary>The match the player is in the middle of: what the moments decided so far.</summary>
    public class MatchPlay
    {
        public int fixture = -1;
        public int moments, asked;
        public int timedMoments;
        public float points;
        public int units, injuryDays;
        public List<string> used = new List<string>();
    }

    public class AthleteState
    {
        public string teamId = "";
        public long since;
        public float standing = 45;        // what the coach thinks, 0..100: below 45 the player starts on the bench
        public float form = 50;            // match sharpness, 0..100: training raises it, idleness and late nights lower it
        public int matches, units, titles;
        public float bestRating;
        public int seasonMatches, seasonUnits;
        public float seasonRating;         // sum of the season's ratings
        public int trainedWeek, absences;
        public long lastTrainDay = -1, playedDay = -1, injuredUntil = -1;
        public bool pro;
        public float pay;                  // per season at wage index 1
        public float offerPay;             // a professional contract on the table
        public string invite = "";         // a stronger team of the city that wants the player
        public MatchPlay match;
    }

    public class TitleRecord
    {
        public int year;
        public string sport = "", team = "";
    }

    public class SportsState
    {
        public long yearStart = -1;        // first day of the season the fixtures belong to
        public long salt;                  // makes the luck of this city its own
        public List<TeamState> teams = new List<TeamState>();
        public List<FixtureState> fixtures = new List<FixtureState>();
        public AthleteState me = new AthleteState();
        public Dictionary<string, string> fan = new Dictionary<string, string>();   // sport -> team the player supports
        public List<TitleRecord> titles = new List<TitleRecord>();
        public bool auto = true;           // goes to the team's matches by itself when the player does not take them by hand
        public CoachState coaching = new CoachState();   // the player on a technical staff (SportsCoaching)
        public AgentState agency = new AgentState();     // the player as an agent of athletes (SportsAgency)
        public List<string> transferred = new List<string>();   // athletes sold to a team of another town: they stay in it
    }

    /// <summary>
    /// Team sports of the cities: a league for each sport, with clubs of every town, squads made of people who live
    /// there, a table, semifinals and a final every year. The player can try out for a team, train, play the matches
    /// (deciding the moments that fall to them), earn a place, a contract and a title, or just support a side.
    /// Matches nobody watches are settled without touching the random stream of the game.
    /// </summary>
    public partial class SportsSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public SportsSystem(Simulation sim) { this.sim = sim; }

        SportsState S => sim.state.sports;
        AthleteState Me => S.me;
        CharacterState P => sim.Player;
        EconomyState Eco => sim.state.economy;

        /// <summary>Marks this system gives by itself.</summary>
        public static readonly string[] CodeMarks = { "s_campeao", "s_craque", "s_veterano", "s_auxiliar", "s_treinador", "s_treinador_campeao", "s_demitido", "s_empresario", "s_empresario_nome", "s_grande_negocio" };

        public const int LeagueRounds = 5;            // six teams, everybody against everybody once
        public const int SemiSlot = 5, FinalSlot = 6;
        public const float StarterStanding = 45f;
        public const int TryoutCooldown = 14;
        public const int TrainMinutes = 90;
        public const int ArriveBefore = 120, ArriveAfter = 30;   // minutes around kick-off in which a player can still get in
        public const int AwayTripMinutes = 90;
        public const int MaxAbsences = 3;
        public const float OfferRating = 6.8f, OfferStanding = 60f;
        public const float HomeAdvantage = 3f;
        public const float ClubCushion = 12000f;

        // ------------------------------------------------------------------ lookups

        public SportDef Sport(string id) => id != null && sim.content.sports.TryGetValue(id, out var s) ? s : null;
        public TeamDef Def(string teamId) => teamId != null && sim.content.teams.TryGetValue(teamId, out var t) ? t : null;

        public TeamState Team(string teamId)
        {
            foreach (var t in S.teams) if (t.id == teamId) return t;
            return null;
        }

        public string TeamName(string teamId) => Def(teamId)?.name ?? "";
        public TeamState MyTeam => Me.teamId != "" ? Team(Me.teamId) : null;
        public SportDef MySport => Me.teamId != "" ? Sport(Def(Me.teamId)?.sport) : null;
        public bool InTeam => MyTeam != null;
        public bool Injured => Me.injuredUntil >= sim.Today;
        public bool IsStarter => Me.standing >= StarterStanding;

        public bool IsTeammate(CharacterState npc)
        {
            var t = MyTeam;
            if (t != null && npc != null && (t.squad.Contains(npc.id) || t.coachId == npc.id)) return true;
            var staff = CoachTeam;   // the people one works with on a technical staff are one's team too
            return staff != null && npc != null && (staff.squad.Contains(npc.id) || staff.coachId == npc.id);
        }

        public CharacterState Coach(TeamState t) { var c = t != null ? sim.GetCharacter(t.coachId) : null; return c != null && c.alive ? c : null; }

        public List<CharacterState> Squad(TeamState t)
        {
            var list = new List<CharacterState>();
            if (t == null) return list;
            foreach (var id in t.squad) { var c = sim.GetCharacter(id); if (c != null && c.alive) list.Add(c); }
            return list;
        }

        string PlayerTown
        {
            get
            {
                string d = sim.state.meta.districtId;
                return string.IsNullOrEmpty(d) ? sim.content.world.startDistrict : d;
            }
        }

        string TownOf(CharacterState c) => sim.world.DistrictOf(c.homePlaceId);

        /// <summary>How good somebody is at a sport, 0..100: the body and the head it asks for, and the practice.</summary>
        public float Ability(CharacterState c, SportDef sport)
        {
            if (c == null || sport == null) return 0;
            float sum = 0, weights = 0;
            foreach (var kv in sport.attrs) { sum += c.attr.Get(kv.Key) * kv.Value; weights += kv.Value; }
            float body = weights > 0 ? sum / weights : c.attr.Get("fitness");
            return MathUtil.Clamp100(body * 0.55f + c.Skill("esporte") * 0.45f);
        }

        /// <summary>The craft a club gives to whoever trains there week after week: better clubs train better.</summary>
        public float Training(TeamState t) => 30f + (t.rating - 35f) * 0.8f;

        /// <summary>How good a member of a squad is: their own body and head, and the practice of the club (or their own, if greater).</summary>
        public float MemberLevel(CharacterState c, TeamState t, SportDef sport)
        {
            if (c == null || t == null || sport == null) return 0;
            float sum = 0, weights = 0;
            foreach (var kv in sport.attrs) { sum += c.attr.Get(kv.Key) * kv.Value; weights += kv.Value; }
            float body = weights > 0 ? sum / weights : c.attr.Get("fitness");
            return MathUtil.Clamp100(body * 0.55f + Math.Max(c.Skill("esporte"), Training(t)) * 0.45f);
        }

        public float SquadAbility(TeamState t)
        {
            var sport = Sport(Def(t.id)?.sport);
            var squad = Squad(t);
            if (squad.Count == 0) return t.rating * 0.6f;
            // The side the player picks (who starts, who sits out, who is hurt) is the one that plays; every other team plays its whole squad.
            var use = IsPlayerCoached(t) ? Starters(t, squad, sport) : squad;
            float sum = 0;
            foreach (var c in use) sum += MemberLevel(c, t, sport);
            return sum / use.Count;
        }

        /// <summary>What a side brings to a match before luck: its history, its people, its mood and who leads it.</summary>
        public float Strength(TeamState t)
        {
            var coach = Coach(t);
            // Who leads: the player's own craft, a person of the town, or (while the post is empty) the staff holding it up.
            float lead = IsPlayerCoached(t) ? PlayerCoachLead() : coach != null ? coach.personality.diligence * 4f : t.coachId == "" && t.vacantSince >= 0 ? InterimLead : 0f;
            return t.rating * 0.6f + SquadAbility(t) * 0.4f + (t.morale - 50f) * 0.08f + lead + CoachingBonus(t);
        }

        /// <summary>The table of a sport, leader first.</summary>
        public List<TeamState> Table(string sportId)
        {
            var list = new List<TeamState>();
            foreach (var t in S.teams) if (Def(t.id)?.sport == sportId) list.Add(t);
            list.Sort((a, b) =>
            {
                if (a.points != b.points) return b.points.CompareTo(a.points);
                if (a.wins != b.wins) return b.wins.CompareTo(a.wins);
                int da = a.scored - a.conceded, db = b.scored - b.conceded;
                if (da != db) return db.CompareTo(da);
                if (a.scored != b.scored) return b.scored.CompareTo(a.scored);
                return string.CompareOrdinal(a.id, b.id);
            });
            return list;
        }

        public int Position(TeamState t) => Table(Def(t.id).sport).IndexOf(t) + 1;

        public List<FixtureState> FixturesOf(string sportId)
        {
            var list = new List<FixtureState>();
            foreach (var f in S.fixtures) if (f.sport == sportId) list.Add(f);
            return list;
        }

        /// <summary>The match a team has on a given day, if any.</summary>
        public FixtureState FixtureOn(string teamId, long day)
        {
            foreach (var f in S.fixtures) if (f.day == day && (f.home == teamId || f.away == teamId)) return f;
            return null;
        }

        public FixtureState NextFixture(string teamId)
        {
            FixtureState best = null;
            foreach (var f in S.fixtures)
                if (!f.played && (f.home == teamId || f.away == teamId) && (best == null || f.day < best.day)) best = f;
            return best;
        }

        public static string StageName(string stage) => stage == "final" ? "Final" : stage == "semi" ? "Semifinal" : "Liga";

        public string ScoreLine(FixtureState f)
        {
            string line = TeamName(f.home) + " " + f.homeScore + " × " + f.awayScore + " " + TeamName(f.away);
            if (f.shootout) line += " (" + TeamName(f.winner) + " no desempate)";
            return line;
        }

        public static string Hour(int hour) => hour + "h";

        // ------------------------------------------------------------------ the league

        /// <summary>Makes sure the teams exist and the fixtures are those of the current year (also on saves from before sports).</summary>
        public void Ensure(long day)
        {
            if (sim.content.teamList.Count == 0) return;
            if (S.salt == 0) S.salt = Rng.StableHash(P.FullName) ^ (P.birthDay * 7919L) ^ (sim.state.characters.Count * 104729L) | 1L;
            if (S.teams.Count != sim.content.teamList.Count)
                foreach (var def in sim.content.teamList)
                    if (Team(def.id) == null) S.teams.Add(new TeamState { id = def.id, rating = def.rating });
            foreach (var t in S.teams) EnsureAccount(t);
            long start = day - GameCalendar.DayOfYear(day);
            if (S.yearStart != start) NewSeason(start, day);
        }

        void EnsureAccount(TeamState t)
        {
            if (t.accountId != "" && sim.GetAccount(t.accountId) != null) return;
            // A fixed id: the club's account must not move the ids of whoever is born later.
            t.accountId = "acc_team_" + t.id;
            if (sim.GetAccount(t.accountId) == null)
                sim.Register(new AccountState { id = t.accountId, ownerKind = "team", ownerId = t.id, name = TeamName(t.id), balance = 0 });
        }

        void NewSeason(long start, long today)
        {
            bool first = S.yearStart < 0;
            if (!first) { ResolveUntil(today - 1, true); CloseAthleteSeason(); CloseCoachSeason(today); SackCoaches(today); CloseAgentSeason(today); }
            S.yearStart = start;
            foreach (var t in S.teams)
            {
                var def = Def(t.id);
                if (def == null) continue;
                t.played = t.wins = t.draws = t.losses = t.scored = t.conceded = t.points = 0;
                // A new year levels the field: what a side won last year is only part of what it is this year.
                if (!first) { t.rating = MathUtil.Clamp(t.rating * 0.6f + def.rating * 0.4f, 35f, 85f); t.morale = MathUtil.Lerp(t.morale, 50f, 0.6f); }
            }
            RenewSquads(today, first);
            S.fixtures = new List<FixtureState>();
            foreach (var sport in sim.content.sportList) Schedule(sport, start);
            SetExpectations();
            // A league that starts in the middle of a year (an older save) is brought up to date without fuss.
            ResolveUntil(today - 1, true);
        }

        long SlotDay(SportDef sport, long start, int slot) => start + (slot / 2) * GameCalendar.DaysPerWeek + sport.weekdays[slot % 2];

        void Schedule(SportDef sport, long start)
        {
            var ids = new List<string>();
            foreach (var def in sim.content.teamList) if (def.sport == sport.id) ids.Add(def.id);
            int n = ids.Count;
            if (n < 4 || n % 2 != 0) return;
            // Circle method: the first stays, the others turn. Whoever has played less at home so far hosts.
            var hosted = new Dictionary<string, int>();
            foreach (var id in ids) hosted[id] = 0;
            for (int round = 0; round < n - 1; round++)
            {
                for (int i = 0; i < n / 2; i++)
                {
                    string a = ids[i], b = ids[n - 1 - i];
                    bool flip = hosted[a] != hosted[b] ? hosted[b] < hosted[a] : (round + i) % 2 == 1;
                    hosted[flip ? b : a]++;
                    S.fixtures.Add(new FixtureState { sport = sport.id, stage = "liga", slot = round, day = SlotDay(sport, start, round), home = flip ? b : a, away = flip ? a : b });
                }
                string last = ids[n - 1];
                ids.RemoveAt(n - 1);
                ids.Insert(1, last);
            }
        }

        bool AllPlayed(string sportId, string stage)
        {
            bool any = false;
            foreach (var f in S.fixtures)
                if (f.sport == sportId && f.stage == stage) { any = true; if (!f.played) return false; }
            return any;
        }

        bool Has(string sportId, string stage)
        {
            foreach (var f in S.fixtures) if (f.sport == sportId && f.stage == stage) return true;
            return false;
        }

        /// <summary>After a match: the next stage is drawn as soon as the one before is complete.</summary>
        void Advance(SportDef sport)
        {
            if (!Has(sport.id, "semi") && AllPlayed(sport.id, "liga"))
            {
                var table = Table(sport.id);
                if (table.Count < 4) return;
                long day = SlotDay(sport, S.yearStart, SemiSlot);
                S.fixtures.Add(new FixtureState { sport = sport.id, stage = "semi", slot = SemiSlot, day = day, home = table[0].id, away = table[3].id });
                S.fixtures.Add(new FixtureState { sport = sport.id, stage = "semi", slot = SemiSlot, day = day, home = table[1].id, away = table[2].id });
            }
            else if (!Has(sport.id, "final") && AllPlayed(sport.id, "semi"))
            {
                var winners = new List<TeamState>();
                foreach (var f in S.fixtures) if (f.sport == sport.id && f.stage == "semi") winners.Add(Team(f.winner));
                if (winners.Count != 2 || winners[0] == null || winners[1] == null) return;
                var table = Table(sport.id);
                bool firstHosts = table.IndexOf(winners[0]) < table.IndexOf(winners[1]);
                S.fixtures.Add(new FixtureState
                {
                    sport = sport.id, stage = "final", slot = FinalSlot, day = SlotDay(sport, S.yearStart, FinalSlot),
                    home = (firstHosts ? winners[0] : winners[1]).id, away = (firstHosts ? winners[1] : winners[0]).id
                });
            }
        }

        void ResolveUntil(long day, bool quiet)
        {
            // New fixtures appear while older ones are settled, so the list is walked by index and again until nothing is left.
            bool again = true;
            int guard = 0;
            while (again && guard++ < 8)
            {
                again = false;
                for (int i = 0; i < S.fixtures.Count; i++)
                {
                    var f = S.fixtures[i];
                    if (f.played || f.day > day) continue;
                    Resolve(f, quiet, 0f, 0);
                    again = true;
                }
            }
        }

        // ------------------------------------------------------------------ a match

        /// <summary>Luck that belongs to the match itself: the same fixture always rolls the same, and the game's own dice stay untouched.</summary>
        float Roll(FixtureState f, int n) => Rng.Hash01(f.day * 131L + n + S.salt, Rng.StableHash(f.home + "|" + f.away + "|" + f.stage));

        static int Poisson(float mean, float u)
        {
            double p = Math.Exp(-mean), c = p;
            int k = 0;
            while (u > c && k < 9) { k++; p *= mean / k; c += p; }
            return k;
        }

        /// <summary>
        /// Plays a fixture. <paramref name="playerEdge"/> is what the player added to (or took from) their own side, and
        /// <paramref name="playerUnits"/> what they scored themselves in a sport of goals.
        /// </summary>
        void Resolve(FixtureState f, bool quiet, float playerEdge, int playerUnits, float coachEdge = 0f)
        {
            if (f.played) return;
            var sport = Sport(f.sport);
            TeamState home = Team(f.home), away = Team(f.away);
            if (sport == null || home == null || away == null) { f.played = true; return; }
            float sh = Strength(home) + HomeAdvantage, sa = Strength(away);
            float baseDiff = sh - sa;   // what the board expected, before anybody's decisions
            bool coachHome = IsPlayerCoached(home), coachAway = IsPlayerCoached(away);
            if (coachEdge != 0f) { if (coachHome) sh += coachEdge; else if (coachAway) sa += coachEdge; }
            bool mine = Me.teamId != "" && (f.home == Me.teamId || f.away == Me.teamId);
            if (mine) { if (f.home == Me.teamId) sh += playerEdge; else sa += playerEdge; }
            float diff = sh - sa;
            bool knockout = f.stage != "liga";

            if (sport.kind == "goals")
            {
                f.homeScore = Poisson(sport.average * (float)Math.Exp(diff / 40f), Roll(f, 1));
                f.awayScore = Poisson(sport.average * (float)Math.Exp(-diff / 40f), Roll(f, 2));
                if (mine && playerUnits > 0)
                {
                    if (f.home == Me.teamId) f.homeScore = Math.Max(f.homeScore, playerUnits);
                    else f.awayScore = Math.Max(f.awayScore, playerUnits);
                }
                if (f.homeScore == f.awayScore && knockout)
                {
                    f.shootout = true;
                    f.winner = Roll(f, 3) < MathUtil.Clamp(0.5f + diff / 200f, 0.3f, 0.7f) ? f.home : f.away;
                }
            }
            else if (sport.kind == "points")
            {
                float noiseH = (Roll(f, 1) + Roll(f, 2) + Roll(f, 3) - 1.5f) * 14f, noiseA = (Roll(f, 4) + Roll(f, 5) + Roll(f, 6) - 1.5f) * 14f;
                f.homeScore = Math.Max(30, (int)Math.Round(sport.average + diff * 0.25f + noiseH));
                f.awayScore = Math.Max(30, (int)Math.Round(sport.average - diff * 0.25f + noiseA));
                if (f.homeScore == f.awayScore)
                {
                    // Overtime.
                    f.overtime = true;
                    int extra = 2 + (int)(Roll(f, 7) * 7);
                    if (Roll(f, 8) < MathUtil.Clamp(0.5f + diff / 100f, 0.25f, 0.75f)) f.homeScore += extra; else f.awayScore += extra;
                }
            }
            else
            {
                float p = 1f / (1f + (float)Math.Exp(-diff / 25f));
                int h = 0, a = 0, n = 1;
                while (h < 3 && a < 3) { if (Roll(f, n++) < p) h++; else a++; }
                f.homeScore = h; f.awayScore = a;
            }
            if (f.winner == "") f.winner = f.homeScore > f.awayScore ? f.home : f.awayScore > f.homeScore ? f.away : "";
            f.played = true;

            // The table (league only), the mood and the name of each side.
            if (f.stage == "liga")
            {
                home.played++; away.played++;
                home.scored += f.homeScore; home.conceded += f.awayScore;
                away.scored += f.awayScore; away.conceded += f.homeScore;
                if (f.winner == "") { home.draws++; away.draws++; home.points++; away.points++; }
                else
                {
                    TeamState won = f.winner == f.home ? home : away, lost = won == home ? away : home;
                    won.wins++; lost.losses++;
                    bool tight = sport.kind == "sets" && Math.Min(f.homeScore, f.awayScore) == 2;
                    won.points += tight ? 2 : 3;
                    if (tight) lost.points++;
                }
            }
            if (f.winner != "")
            {
                TeamState won = f.winner == f.home ? home : away, lost = won == home ? away : home;
                float weight = knockout ? 1.5f : 1f;
                won.morale = MathUtil.Clamp(won.morale + 4f * weight, 20f, 80f);
                lost.morale = MathUtil.Clamp(lost.morale - 4f * weight, 20f, 80f);
                won.rating = MathUtil.Clamp(won.rating + 0.3f * weight, 35f, 85f);
                lost.rating = MathUtil.Clamp(lost.rating - 0.3f * weight, 35f, 85f);
            }

            if (coachHome || coachAway) CoachResult(f, coachHome, baseDiff, quiet);

            // The gate: the crowd of the town pays the home club (people spend out of their pay, as in any shop).
            float crowd = Crowd(home) * (f.stage == "final" ? 2f : 1f);
            double gate = Math.Round(sim.economy.Wage(sport.ticket) * crowd);
            if (gate > 0) sim.economy.Transfer(Eco.worldAccountId, home.accountId, gate, "Bilheteria");
            // A stadium has bars and stalls of its own: what the crowd spends there is the house's, not the club's.
            var ground = HasStadium(home) ? sim.BusinessAt(Def(home.id).home) : null;
            if (ground != null)
            {
                double spent = Math.Round(sim.economy.Wage(StadiumSpend) * crowd);
                if (spent > 0 && sim.economy.Transfer(Eco.worldAccountId, ground.accountId, spent, "Consumo no estádio")) ground.weekRevenue += spent;
            }

            if (!quiet) Report(f, sport);
            if (f.stage == "final") Crown(f, sport, quiet);
            else Advance(sport);
        }

        void Report(FixtureState f, SportDef sport)
        {
            bool mine = Me.teamId != "" && (f.home == Me.teamId || f.away == Me.teamId);
            string fanOf = S.fan.TryGetValue(sport.id, out var fan) ? fan : "";
            bool theirs = fanOf != "" && (f.home == fanOf || f.away == fanOf);
            if (!mine && !theirs) return;
            string line = sport.name + " — " + (f.stage == "liga" ? "" : StageName(f.stage) + ": ") + ScoreLine(f) + ".";
            if (mine) return;   // whoever was in it is told by the match itself
            sim.Log(LogKind.Info, line, f.stage != "liga");
            if (f.winner == fanOf) P.needs.Add("happiness", f.stage == "liga" ? 1f : 3f);
            else if (f.winner != "") P.needs.Add("happiness", f.stage == "liga" ? -0.5f : -2f);
        }

        void Crown(FixtureState f, SportDef sport, bool quiet)
        {
            var champion = Team(f.winner);
            if (champion == null) return;
            champion.titles++;
            champion.rating = MathUtil.Clamp(champion.rating + 1f, 35f, 85f);
            int year = GameCalendar.YearOf(f.day);
            S.titles.Add(new TitleRecord { year = year, sport = sport.id, team = champion.id });
            while (S.titles.Count > 60) S.titles.RemoveAt(0);
            double prize = Math.Round(sim.economy.Wage(sport.prize));
            sim.economy.Transfer(Eco.worldAccountId, champion.accountId, prize, "Prêmio do campeonato");
            if (quiet) return;
            if (IsPlayerCoached(champion)) CoachTitle(champion, prize);
            string text = TeamName(champion.id) + " é campeão de " + sport.name.ToLowerInvariant() + " de " + year + ".";
            sim.phone.AddNews("Campeão de " + sport.name.ToLowerInvariant(), text + " A final terminou " + ScoreLine(f) + ".");
            if (Me.teamId == champion.id)
            {
                Me.titles++;
                sim.events.SetMark("s_campeao");
                P.needs.Add("happiness", 15);
                P.attr.Add("reputation", 3);
                foreach (var c in Squad(champion)) sim.relationships.Adjust("npc", c.id, 3);
                if (Me.pro)
                {
                    double bonus = sim.economy.TransferUpTo(champion.accountId, P.accountId, Math.Round(prize * 0.1), "Prêmio pelo título");
                    if (bonus > 0) sim.economy.NoteEarned(bonus);
                }
                if (Me.seasonMatches >= 3 && Me.seasonRating / Me.seasonMatches >= 7.5f) sim.events.SetMark("s_craque");
                sim.Log(LogKind.Life, "Campeão! " + text, true);
            }
            else if (S.fan.TryGetValue(sport.id, out var fan) && fan == champion.id)
            {
                P.needs.Add("happiness", 8);
                sim.Log(LogKind.Life, "O seu time é campeão! " + text, true);
            }
        }

        // ------------------------------------------------------------------ squads

        bool InAnySquad(string id)
        {
            foreach (var t in S.teams) if (t.squad.Contains(id) || t.coachId == id) return true;
            return false;
        }

        /// <summary>The best candidate among the people of a town to lead a team, and what the club makes of them (0..2.5).</summary>
        CharacterState BestResidentCoach(TeamDef def, long day, out float bestScore)
        {
            CharacterState best = null;
            bestScore = -1;
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P) continue;
                int age = c.AgeYears(day);
                if (age < 36 || age > 64 || TownOf(c) != def.town || InAnySquad(c.id)) continue;
                float score = c.personality.diligence + c.personality.ambition * 0.5f + (c.job != null && c.job.professionId == "treinador_esportivo" ? 1f : 0f);
                if (score > bestScore || (score == bestScore && string.CompareOrdinal(c.id, best.id) < 0)) { best = c; bestScore = score; }
            }
            return best;
        }

        /// <summary>The best young people of the town (17 to 32, not in any squad) fill the empty places of a squad.</summary>
        void FillSquad(TeamState t, long day)
        {
            var def = Def(t.id);
            var sport = Sport(def?.sport);
            if (def == null || sport == null || t.squad.Count >= sport.squad) return;
            var pool = new List<CharacterState>();
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P) continue;
                int age = c.AgeYears(day);
                if (age < 17 || age > 32 || TownOf(c) != def.town || InAnySquad(c.id)) continue;
                pool.Add(c);
            }
            pool.Sort((a, b) =>
            {
                float x = Ability(a, sport), y = Ability(b, sport);
                return x != y ? y.CompareTo(x) : string.CompareOrdinal(a.id, b.id);
            });
            for (int i = 0; i < pool.Count && t.squad.Count < sport.squad; i++) t.squad.Add(pool[i].id);
        }

        /// <summary>Once a year: who died, aged out or moved away leaves, and the best young people of the town come in.</summary>
        void RenewSquads(long day, bool first)
        {
            foreach (var t in S.teams)
            {
                var def = Def(t.id);
                var sport = Sport(def?.sport);
                if (def == null || sport == null) continue;
                t.squad.RemoveAll(id =>
                {
                    var c = sim.GetCharacter(id);
                    return c == null || !c.alive || c == P || c.AgeYears(day) > sport.maxAge || (TownOf(c) != def.town && !S.transferred.Contains(id));
                });
                var coach = sim.GetCharacter(t.coachId);
                if (t.coachId != "" && (coach == null || !coach.alive || coach == P || coach.AgeYears(day) >= 70 || TownOf(coach) != def.town)) { t.coachId = ""; if (t.vacantSince < 0) t.vacantSince = day; }
            }
            S.transferred.RemoveAll(id => { var c = sim.GetCharacter(id); return c == null || !c.alive; });
            foreach (var t in S.teams)
            {
                var def = Def(t.id);
                var sport = Sport(def?.sport);
                if (def == null || sport == null) continue;
                FillSquad(t, day);
                // A post that falls empty is filled at once, as it always was, unless the player has the résumé for it: then the
                // club takes the week to choose (see FillVacancy) and the player may apply.
                if (t.coachId == "" && !IsPlayerCoached(t) && (first || !PlayerCouldTake(t)))
                {
                    var best = BestResidentCoach(def, day, out float bestScore);
                    if (best != null) { t.coachId = best.id; t.vacantSince = -1; }
                }
            }
        }

        // ------------------------------------------------------------------ joining, training, leaving

        public float TryoutBonus(SportDef sport)
        {
            float bonus = 0;
            if (sim.events.HasMark("y_atleta")) bonus += 4;
            if (sim.events.HasMark("y_campeao")) bonus += 4;
            if (Me.matches >= 10) bonus += 4;   // somebody who has played before
            return bonus;
        }

        /// <summary>What a team asks of a newcomer: about the level of the people it already has.</summary>
        public float TryoutLine(TeamState t) => SquadAbility(t) * 0.9f + (t.rating - 50f) * 0.3f;

        public float TryoutOdds(TeamState t)
        {
            var sport = Sport(Def(t.id)?.sport);
            if (sport == null) return 0;
            return MathUtil.Clamp01(0.5f + (Ability(P, sport) + TryoutBonus(sport) - TryoutLine(t)) / 30f);
        }

        public bool CanTryout(TeamState t, out string reason)
        {
            reason = "";
            var def = Def(t?.id);
            var sport = Sport(def?.sport);
            if (def == null || sport == null) { reason = "Time desconhecido"; return false; }
            int age = sim.PlayerAge;
            if (age < sport.minAge) { reason = "Os times adultos aceitam a partir dos " + sport.minAge + " anos. Até lá, jogue pelo time da escola."; return false; }
            if (age > sport.maxAge) { reason = "Os times não aceitam mais jogadores depois dos " + sport.maxAge + " anos"; return false; }
            if (Me.teamId == t.id) { reason = "Você já joga aqui"; return false; }
            if (!CanPlayFor(t, out reason)) return false;
            if (InTeam) { reason = "Você joga no " + TeamName(Me.teamId) + ": saia de lá primeiro"; return false; }
            if (Injured) { reason = "Você está em recuperação até " + GameCalendar.FormatDay(Me.injuredUntil); return false; }
            if (PlayerTown != def.town) { reason = "O time é de " + sim.travel.DistrictName(def.town); return false; }
            if (TownOf(P) != def.town) { reason = "É preciso morar em " + sim.travel.DistrictName(def.town); return false; }
            if (sim.state.meta.cooldowns.TryGetValue("tryout:" + t.id, out long until) && until > sim.Today)
            { reason = "Tente de novo em " + (until - sim.Today) + " dias"; return false; }
            if (P.needs.energy < 25) { reason = "Você está cansado demais para uma peneira"; return false; }
            return true;
        }

        /// <summary>An afternoon showing what one can do. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult Tryout(TeamState t, float? roll = null)
        {
            if (!CanTryout(t, out string reason)) return ActionResult.Fail(reason);
            var def = Def(t.id);
            float odds = TryoutOdds(t);
            sim.activities.Perform(sim.content.activities["treino_time"], TrainMinutes, def.home, true);
            if ((roll ?? sim.Rng.Value()) < odds)
            {
                Join(t);
                string msg = "Aprovado na peneira: você agora joga no " + def.name + ".";
                sim.Log(LogKind.Life, msg, true);
                return ActionResult.Ok(msg);
            }
            sim.state.meta.cooldowns["tryout:" + t.id] = sim.Today + TryoutCooldown;
            P.needs.Add("happiness", -4);
            return ActionResult.Fail("Não foi desta vez: o treinador agradeceu e disse para você voltar mais preparado.");
        }

        void Join(TeamState t)
        {
            float standing = 45f, form = Me.form;
            int matches = Me.matches, units = Me.units, titles = Me.titles;
            float best = Me.bestRating;
            long injured = Me.injuredUntil;
            S.me = new AthleteState { teamId = t.id, since = sim.Today, standing = standing, form = form, matches = matches, units = units, titles = titles, bestRating = best, injuredUntil = injured };
            foreach (var c in Squad(t)) sim.relationships.Ensure(c);
            var coach = Coach(t);
            if (coach != null) sim.relationships.Ensure(coach);
            P.needs.Add("happiness", 8);
        }

        /// <summary>Leaves the team (by choice, by the club's decision or by age). The career numbers stay.</summary>
        public ActionResult Leave(string why = "")
        {
            var t = MyTeam;
            if (t == null) return ActionResult.Fail("Você não joga em nenhum time");
            string name = TeamName(t.id);
            int matches = Me.matches;
            var coach = Coach(t);
            if (why == "" && coach != null) sim.npcs.Remember(coach, "deixou o time", -2f);
            int units = Me.units, titles = Me.titles;
            float best = Me.bestRating, form = Me.form;
            long injured = Me.injuredUntil;
            S.me = new AthleteState { matches = matches, units = units, titles = titles, bestRating = best, form = form, injuredUntil = injured };
            string msg = why != "" ? why : "Você deixou o " + name + ".";
            sim.Log(LogKind.Life, msg, true);
            return ActionResult.Ok(msg);
        }

        public bool CanTrain(out string reason)
        {
            reason = "";
            var t = MyTeam;
            if (t == null) { reason = "Você não joga em nenhum time"; return false; }
            if (Injured) { reason = "Em recuperação até " + GameCalendar.FormatDay(Me.injuredUntil); return false; }
            if (Me.lastTrainDay == sim.Today) { reason = "Você já treinou hoje"; return false; }
            if (Me.playedDay == sim.Today) { reason = "Hoje foi dia de jogo"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 7 || hour >= 21) { reason = "Os treinos são das 7h às 21h"; return false; }
            if (P.needs.energy < 20) { reason = "Você está cansado demais para treinar"; return false; }
            return true;
        }

        /// <summary>A session with the team: the body, the craft, the coach's opinion and the understanding with the others.</summary>
        public ActionResult Train()
        {
            if (!CanTrain(out string reason)) return ActionResult.Fail(reason);
            var t = MyTeam;
            var snap = Snapshot.Take(sim);
            sim.activities.Perform(sim.content.activities["treino_time"], TrainMinutes, Def(t.id).home, true);
            Me.lastTrainDay = sim.Today;
            Me.trainedWeek++;
            var coach = Coach(t);
            string style = sim.work.StyleOf(coach);
            // A demanding coach notices effort more (and its absence too, in the weekly account).
            Me.standing = MathUtil.Clamp100(Me.standing + (style == "exigente" ? 3f : style == "ausente" ? 1f : 2f));
            Me.form = MathUtil.Clamp100(Me.form + 4f);
            var squad = Squad(t);
            if (squad.Count > 0)
            {
                // Two companions a session, in turn.
                int first = (int)(sim.Today % squad.Count);
                sim.relationships.Adjust("npc", squad[first].id, 0.8f);
                if (squad.Count > 1) sim.relationships.Adjust("npc", squad[(first + 1) % squad.Count].id, 0.8f);
            }
            var r = ActionResult.Ok("Treino concluído.");
            r.deltas = snap.Diff(sim);
            return r;
        }

        /// <summary>How well the player gets on with the people of the squad, as an edge on the pitch (-1..3).</summary>
        public float Chemistry()
        {
            var squad = Squad(MyTeam);
            if (squad.Count == 0) return 0;
            float sum = 0;
            foreach (var c in squad) { var r = P.GetRelationship(c.id); sum += r != null ? r.affinity : 25f; }
            return MathUtil.Clamp((sum / squad.Count - 40f) / 15f, -1f, 3f);
        }

        public void Injure(int days)
        {
            if (days <= 0) return;
            Me.injuredUntil = Math.Max(Me.injuredUntil, sim.Today + days);
            Me.form = MathUtil.Clamp100(Me.form - days * 0.8f);
            sim.Log(LogKind.Health, "Lesão: você fica fora dos treinos e dos jogos até " + GameCalendar.FormatDay(Me.injuredUntil) + ".", true);
        }

        // ------------------------------------------------------------------ playing

        long StartMinute(FixtureState f) => f.day * GameCalendar.MinutesPerDay + Sport(f.sport).hour * 60;

        public bool CanPlay(out string reason)
        {
            reason = "";
            var t = MyTeam;
            if (t == null) { reason = "Você não joga em nenhum time"; return false; }
            var f = FixtureOn(t.id, sim.Today);
            if (f == null) { reason = "O time não joga hoje"; return false; }
            if (f.played) { reason = "A partida de hoje já foi"; return false; }
            if (Injured) { reason = "Em recuperação até " + GameCalendar.FormatDay(Me.injuredUntil); return false; }
            if (PlayerTown != Def(t.id).town) { reason = "O time sai de " + sim.travel.DistrictName(Def(t.id).town); return false; }
            long start = StartMinute(f);
            if (sim.Now < start - ArriveBefore) { reason = "A concentração começa às " + Hour(Sport(f.sport).hour - ArriveBefore / 60); return false; }
            if (sim.Now > start + ArriveAfter) { reason = "A partida já começou sem você"; return false; }
            if (P.needs.energy < 12) { reason = "Você está exausto"; return false; }
            return true;
        }

        /// <summary>
        /// Goes to the match. The time of the game passes, and what fell to the player comes as decisions (events of
        /// context "match"); the score is known when the last one is answered.
        /// </summary>
        public ActionResult PlayMatch()
        {
            if (!CanPlay(out string reason)) return ActionResult.Fail(reason);
            var t = MyTeam;
            var f = FixtureOn(t.id, sim.Today);
            var sport = Sport(f.sport);
            long start = StartMinute(f);
            if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), sim.content.activities["rest"]);
            bool away = f.away == t.id && Def(f.home).town != Def(f.away).town;
            Me.playedDay = sim.Today;
            // Starters decide two moments; from the bench one comes on half of the time, for one.
            int moments = IsStarter ? 2 : (Roll(f, 40) < 0.5f ? 1 : 0);
            Me.match = new MatchPlay { fixture = S.fixtures.IndexOf(f), moments = moments };
            sim.activities.Perform(sim.content.activities["partida_oficial"], moments > 0 ? sport.minutes : sport.minutes / 3, Def(f.home).home, true);
            if (away) sim.time.Advance(AwayTripMinutes, sim.content.activities["rest"]);
            if (!P.alive || Me.match == null) return ActionResult.Ok("A partida terminou.");
            if (moments > 0 && AskNext()) return ActionResult.Ok("Bola rolando: " + TeamName(f.home) + " × " + TeamName(f.away) + ".");
            return ActionResult.Ok(Conclude(false));
        }

        // Optional manual timing is part of the pending decision. Never award
        // the same bonus twice, even if the player saves before picking a tactic.
        public ActionResult TimePlay(float position)
        {
            var mp=Me.match;
            if(mp==null || mp.asked>=mp.moments || mp.timedMoments>mp.asked ||
               !sim.events.HasPending || !sim.content.events.TryGetValue(sim.state.events.pending.eventId,out var ev) ||
               ev.context!="match" || !(position>=0 && position<=1))
                return ActionResult.Fail("Lance indisponível.");
            mp.timedMoments=mp.asked+1;
            float bonus=Math.Abs(position-.5f)<=.12f ? 1f : 0f;
            mp.points=MathUtil.Clamp(mp.points+bonus,-5f,5f);
            return ActionResult.Ok(bonus>0?"No tempo certo · melhor desempenho":"Fora do alvo · sem bônus");
        }

        bool AskNext()
        {
            var mp = Me.match;
            var sport = MySport;
            if (mp == null || sport == null || sim.events.HasPending) return false;
            var pool = new List<EventDef>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != "match" || mp.used.Contains(ev.id) || ev.choices.Count < 2) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                pool.Add(ev);
                total += Math.Max(0.01f, ev.weight);
            }
            if (pool.Count == 0) return false;
            float r = sim.Rng.Value() * total;
            EventDef pick = pool[pool.Count - 1];
            foreach (var ev in pool) { r -= Math.Max(0.01f, ev.weight); if (r <= 0) { pick = ev; break; } }
            mp.used.Add(pick.id);
            sim.events.Ask(pick, MyTeam.coachId);
            return true;
        }

        /// <summary>A moment of the match was decided: the next comes, or the final whistle. Returns what to tell the player.</summary>
        public string AfterMoment()
        {
            var mp = Me.match;
            if (mp == null) return "";
            mp.asked++;
            if (mp.asked < mp.moments && !sim.state.meta.gameOver && AskNext()) return "";
            return Conclude(false);
        }

        /// <summary>The player's own note for a match, 2 to 10.</summary>
        float Rate(MatchPlay mp, FixtureState f, SportDef sport, bool auto)
        {
            float rating = 5.5f + (Ability(P, sport) - 50f) / 25f + (Me.form - 50f) / 40f + (Roll(f, 30) - 0.5f) * 1.4f;
            if (P.needs.energy < 20) rating -= 1f;
            if (auto) rating -= 0.3f;                       // present, without taking the game in hand
            else rating += mp.points * 0.6f + (sport.kind == "goals" ? mp.units * 0.5f : mp.units * 0.15f);
            return MathUtil.Clamp(rating, 2f, 10f);
        }

        /// <summary>Final whistle of a match the player took part in.</summary>
        string Conclude(bool auto)
        {
            var mp = Me.match;
            Me.match = null;
            var t = MyTeam;
            if (mp == null || t == null || mp.fixture < 0 || mp.fixture >= S.fixtures.Count) return "";
            var f = S.fixtures[mp.fixture];
            var sport = Sport(f.sport);
            if (f.played || sport == null) return "";
            bool played = auto ? IsStarter : mp.moments > 0;
            if (!played)
            {
                // On the bench the whole game.
                Resolve(f, false, 0f, 0);
                Me.standing = MathUtil.Clamp100(Me.standing + 1f);
                string benched = ScoreLine(f) + ". Você ficou no banco: treine para ganhar a vaga.";
                sim.Log(LogKind.Life, benched, f.stage != "liga");
                return benched;
            }
            float rating = Rate(mp, f, sport, auto);
            float edge = (rating - 6f) * 1.5f + Chemistry();
            int goals = sport.kind == "goals" ? mp.units : 0;
            Resolve(f, false, edge, goals);

            // What the player's own numbers were: in sports of many points, a share that follows the note.
            int units = sport.kind == "goals" ? mp.units
                      : sport.kind == "points" ? Math.Max(0, (int)Math.Round((rating - 3f) * 2.5f)) + mp.units
                      : mp.units + Math.Max(0, (int)Math.Round(rating - 5f));
            bool won = f.winner == t.id, lost = f.winner != "" && !won;
            Me.matches++; Me.seasonMatches++;
            Me.units += units; Me.seasonUnits += units;
            Me.seasonRating += rating;
            Me.bestRating = Math.Max(Me.bestRating, rating);
            Me.standing = MathUtil.Clamp100(Me.standing + (rating - 6f) * 2.5f + (won ? 1.5f : 0f));
            Me.form = MathUtil.Clamp100(Me.form + (rating - 6f) * 3f);
            float weight = f.stage == "liga" ? 1f : 2f;
            P.needs.Add("happiness", (won ? 6f : lost ? -4f : 1f) * weight);
            if (rating >= 8f) P.attr.Add("reputation", 0.5f * weight);
            if (won) foreach (var c in Squad(t)) sim.relationships.Adjust("npc", c.id, 0.6f);
            if (auto) P.needs.Add("energy", -12);

            // The body pays for playing tired; a moment may already have decided it.
            int days = mp.injuryDays;
            if (days == 0 && Roll(f, 31) < 0.03f + (P.needs.energy < 25 ? 0.07f : 0f)) days = 5 + (int)(Roll(f, 32) * 12);
            string text = ScoreLine(f) + ". " + (units > 0 ? "Você fez " + units + " " + (units == 1 ? sport.unit : sport.units) + ". " : "") + "Sua nota: " + rating.ToString("0.0") + ".";
            sim.Log(LogKind.Life, (f.stage == "liga" ? "" : StageName(f.stage) + ": ") + text, true);
            if (days > 0) { Injure(days); P.needs.Add("health", -6); }
            MaybeOffer(t, sport);
            return text;
        }

        void MaybeOffer(TeamState t, SportDef sport)
        {
            if (!InTeam || Me.pro || Me.offerPay > 0 || Me.seasonMatches < 3) return;
            if (Me.seasonRating / Me.seasonMatches < OfferRating || Me.standing < OfferStanding) return;
            Me.offerPay = (float)Math.Round(sport.proPay * (0.8f + t.rating / 100f));
            string text = "O " + TeamName(t.id) + " quer assinar com você: " + GameCalendar.Money(sim.economy.Wage(Me.offerPay)) + " por estação. O contrato está no aplicativo Esportes.";
            sim.Log(LogKind.Career, text, true);
            sim.Notify(text);
        }

        public ActionResult SignContract()
        {
            if (!InTeam || Me.offerPay <= 0) return ActionResult.Fail("Não há contrato na mesa");
            Me.pro = true;
            Me.pay = Me.offerPay;
            Me.offerPay = 0;
            P.needs.Add("happiness", 10);
            P.attr.Add("reputation", 1);
            string msg = "Contrato assinado: você é atleta profissional do " + TeamName(Me.teamId) + ", por " + GameCalendar.Money(sim.economy.Wage(Me.pay)) + " por estação.";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        public ActionResult AcceptInvite()
        {
            var to = Team(Me.invite);
            var from = MyTeam;
            if (to == null || from == null) { Me.invite = ""; return ActionResult.Fail("O convite não está mais de pé"); }
            var coach = Coach(from);
            if (coach != null) sim.npcs.Remember(coach, "trocou o time por um rival", -3f);
            Me.teamId = to.id;
            Me.since = sim.Today;
            Me.standing = 55;
            Me.absences = 0;
            Me.invite = "";
            Me.match = null;
            if (Me.pro) Me.pay = (float)Math.Round(Me.pay * 1.15f);
            foreach (var c in Squad(to)) sim.relationships.Ensure(c);
            if (Coach(to) != null) sim.relationships.Ensure(Coach(to));
            string msg = "Você agora joga no " + TeamName(to.id) + ".";
            sim.Log(LogKind.Life, msg, true);
            return ActionResult.Ok(msg);
        }

        // ------------------------------------------------------------------ watching and supporting

        public string FanOf(string sportId) => S.fan.TryGetValue(sportId, out var t) ? t : "";

        public ActionResult Support(string teamId)
        {
            var def = Def(teamId);
            if (def == null) return ActionResult.Fail("Time desconhecido");
            if (FanOf(def.sport) == teamId)
            {
                MathUtil.Drop(ref S.fan, def.sport);
                return ActionResult.Ok("Você deixou de torcer pelo " + def.name + ".");
            }
            S.fan[def.sport] = teamId;
            return ActionResult.Ok("Você agora torce pelo " + def.name + ".");
        }

        public double TicketPrice(SportDef sport) => Math.Round(sim.economy.Price(sport.ticket));

        public bool CanWatch(FixtureState f, out string reason)
        {
            reason = "";
            var sport = Sport(f?.sport);
            if (f == null || sport == null) { reason = "Não há partida"; return false; }
            if (f.played) { reason = "A partida já terminou"; return false; }
            if (f.day != sim.Today) { reason = "A partida é em " + GameCalendar.FormatDay(f.day); return false; }
            if (PlayerTown != Def(f.home).town) { reason = "O jogo é em " + sim.travel.DistrictName(Def(f.home).town); return false; }
            long start = StartMinute(f);
            if (sim.Now < start - 60) { reason = "Os portões abrem às " + Hour(sport.hour - 1); return false; }
            if (sim.Now > start + ArriveAfter) { reason = "A partida já começou"; return false; }
            if (sim.PlayerMoney < TicketPrice(sport)) { reason = "O ingresso custa " + GameCalendar.Money(TicketPrice(sport)); return false; }
            return true;
        }

        /// <summary>A seat in the stands: the ticket goes to the home club, and the match is played in front of the player.</summary>
        public const float StadiumCrowd = 1.8f;      // a stadium holds that many more people than a neighbourhood ground
        public const float StadiumSpend = 1.5f;      // what each one leaves at its bars, at wage index 1

        /// <summary>The club plays in a stadium (a ground with stands and people working there), not on a neighbourhood court.</summary>
        public bool HasStadium(TeamState t) => t != null && sim.content.TypeOf(Def(t.id)?.home)?.id == "stadium";

        /// <summary>People in the stands of a home game: the club's standing, its mood, its titles, and how many the ground holds.</summary>
        public float Crowd(TeamState home) => (60f + home.rating + (home.morale - 50f) + home.titles * 5f) * (HasStadium(home) ? StadiumCrowd : 1f);

        public ActionResult Watch(FixtureState f)
        {
            if (!CanWatch(f, out string reason)) return ActionResult.Fail(reason);
            var sport = Sport(f.sport);
            var home = Team(f.home);
            long start = StartMinute(f);
            if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), sim.content.activities["rest"]);
            sim.economy.Transfer(P.accountId, home.accountId, TicketPrice(sport), "Ingresso: " + TeamName(f.home));
            sim.activities.Perform(sim.content.activities["assistir_partida"], sport.minutes, Def(f.home).home, true);
            bool mine = Me.teamId != "" && (f.home == Me.teamId || f.away == Me.teamId);
            if (mine) { Absent(f); Me.playedDay = sim.Today; }   // in the stands while the team played
            else Resolve(f, true, 0f, 0);
            string fan = FanOf(sport.id);
            if (fan != "" && f.winner == fan) P.needs.Add("happiness", 6);
            else if (fan != "" && f.winner != "" && (f.home == fan || f.away == fan)) P.needs.Add("happiness", -3);
            string text = ScoreLine(f) + ".";
            sim.Log(LogKind.Social, "Você assistiu: " + text, false);
            return ActionResult.Ok(text);
        }

        // ------------------------------------------------------------------ effects and conditions of content

        /// <summary>Effect "match": key "" note of the match, "goal" the player's own scoring, "injury" days out, "standing" and "form".</summary>
        public void ApplyEffect(EffectDef e, float v)
        {
            var mp = Me.match;
            switch (e.key)
            {
                case "standing": if (InTeam) Me.standing = MathUtil.Clamp100(Me.standing + v); break;
                case "form": Me.form = MathUtil.Clamp100(Me.form + v); break;
                case "injury":
                    if (mp != null) mp.injuryDays = Math.Max(mp.injuryDays, (int)Math.Round(v));
                    else if (InTeam) Injure((int)Math.Round(v));
                    break;
                case "goal": if (mp != null) mp.units += Math.Max(0, (int)Math.Round(v)); break;
                default: if (mp != null) mp.points = MathUtil.Clamp(mp.points + v, -5f, 5f); break;
            }
        }

        /// <summary>Conditions "inTeam", "proAthlete", "fan" (value 1 or 0) and "sport" (key: the sport the player plays).</summary>
        public bool Check(ConditionDef c)
        {
            switch (c.type)
            {
                case "inTeam": return InTeam == (c.value != 0);
                case "proAthlete": return (InTeam && Me.pro) == (c.value != 0);
                case "fan": return (S.fan.Count > 0) == (c.value != 0);
                case "sport": return SportCondition(c.key) == (c.value != 0);
                case "coach": return CoachCondition(c.key) == (c.value != 0);
                case "agent": return Agency.started == (c.value != 0);
                case "agentRep": return Agency.reputation >= c.value;
                case "clients": return Agency.clients.Count >= c.value;
            }
            return false;
        }

        // ------------------------------------------------------------------ clock

        public void DayStart(long day)
        {
            Ensure(day);
            if (P == null || !P.alive) return;
            if (GameCalendar.Weekday(day) == 0) { WeekTick(); CoachWeek(day); AgentWeek(day); }
            CoachDayStart(day);
            var t = MyTeam;
            if (t == null) return;
            var sport = MySport;
            if (sim.PlayerAge > sport.maxAge)
            {
                if (Me.matches >= 20) sim.events.SetMark("s_veterano");
                Leave("Aos " + sim.PlayerAge + " anos, você se despediu do " + TeamName(t.id) + " depois de " + Me.matches + " partidas.");
                return;
            }
            if (TownOf(P) != Def(t.id).town) { Leave("Você se mudou e deixou o " + TeamName(t.id) + "."); return; }
            var f = FixtureOn(t.id, day);
            if (f != null && !f.played)
                sim.phone.notices.Add("esporte", "Hoje tem jogo", (f.stage == "liga" ? "" : StageName(f.stage) + ": ") + TeamName(f.home) + " × " + TeamName(f.away) + ", às " + Hour(sport.hour) + ".");
        }

        void WeekTick()
        {
            if (!InTeam) { Me.form = MathUtil.Lerp(Me.form, 40f, 0.05f); return; }
            var coach = Coach(MyTeam);
            string style = sim.work.StyleOf(coach);
            if (Me.trainedWeek == 0 && !Injured)
            {
                // A week without showing up at training.
                Me.standing = MathUtil.Clamp100(Me.standing - (style == "exigente" ? 6f : style == "ausente" ? 2f : 4f));
                Me.form = MathUtil.Clamp100(Me.form - 5f);
            }
            else Me.form = MathUtil.Clamp100(Me.form - 1.5f);
            Me.trainedWeek = 0;
        }

        /// <summary>End of a day: every match of the day that nobody took by hand is settled.</summary>
        public void DayEnd(long day)
        {
            if (S.yearStart < 0) return;
            CoachDayEnd(day);
            var t = MyTeam;
            if (t != null)
            {
                var f = FixtureOn(t.id, day);
                if (f != null && !f.played)
                {
                    if (Me.match != null) Conclude(false);            // a decision was left unanswered: the game ended all the same
                    else if (CanAutoAttend(t)) { Me.match = new MatchPlay { fixture = S.fixtures.IndexOf(f) }; Me.playedDay = day; Conclude(true); }
                    else Absent(f);
                }
            }
            ResolveUntil(day, false);
        }

        bool CanAutoAttend(TeamState t) => S.auto && P.alive && !Injured && PlayerTown == Def(t.id).town && P.needs.health > 25 && !sim.state.meta.gameOver;

        /// <summary>The team played without the player.</summary>
        void Absent(FixtureState f)
        {
            Resolve(f, false, 0f, 0);
            sim.Log(LogKind.Life, ScoreLine(f) + ". O time jogou sem você.", f.stage != "liga");
            if (Injured) return;   // nobody blames the injured
            Me.absences++;
            Me.standing = MathUtil.Clamp100(Me.standing - (Me.pro ? 12f : 8f));
            var coach = Coach(MyTeam);
            if (coach != null) sim.npcs.Remember(coach, "faltou a um jogo do time", -3f);
            if (Me.absences >= MaxAbsences) Leave("Depois de " + Me.absences + " faltas, o " + TeamName(Me.teamId) + " dispensou você.");
        }

        /// <summary>Start of a season of the year (a week): the professional's pay, and clubs that keep only what they need.</summary>
        public void SeasonTick(long day)
        {
            if (S.yearStart < 0) return;
            var t = MyTeam;
            if (t != null && Me.pro && Me.pay > 0)
            {
                double gross = Math.Round(sim.economy.Wage(Me.pay));
                double tax = sim.economy.IncomeTax(gross);
                double paid = sim.economy.TransferUpTo(t.accountId, P.accountId, gross - tax, "Salário de atleta: " + TeamName(t.id));
                if (paid >= gross - tax - 0.5) sim.economy.TransferUpTo(t.accountId, Eco.treasuryAccountId, tax, "Imposto sobre a renda");
                if (paid > 0)
                {
                    sim.economy.NoteEarned(paid);
                    sim.Log(LogKind.Money, "Salário de atleta recebido: " + GameCalendar.Money(paid) + " (" + TeamName(t.id) + ").");
                }
                if (paid < gross - tax - 1) sim.Log(LogKind.Money, "O " + TeamName(t.id) + " está sem caixa e atrasou parte do seu salário.", true);
            }
            CareerSeasonTick(day);
            double cushion = Math.Round(sim.economy.Wage(ClubCushion));
            foreach (var team in S.teams)
            {
                var acc = sim.GetAccount(team.accountId);
                if (acc != null && acc.balance > cushion) sim.economy.Transfer(acc.id, Eco.worldAccountId, acc.balance - cushion, "Investimentos do clube");
            }
        }

        /// <summary>The year of the league ended: what the season says about the player's place in the team.</summary>
        void CloseAthleteSeason()
        {
            var t = MyTeam;
            if (t != null)
            {
                var sport = MySport;
                float average = Me.seasonMatches > 0 ? Me.seasonRating / Me.seasonMatches : 0f;
                if (Me.pro && Me.seasonMatches >= 3 && average < 5f)
                {
                    Me.pro = false; Me.pay = 0;
                    sim.Log(LogKind.Career, "O " + TeamName(t.id) + " não renovou o seu contrato profissional: a temporada ficou abaixo do esperado.", true);
                }
                else if (Me.pro && Me.seasonMatches >= 3 && average >= 7f)
                {
                    Me.pay = (float)Math.Min(sport.proPay * 2.5f, Math.Round(Me.pay * 1.1f));
                    sim.Log(LogKind.Career, "Depois de uma boa temporada, o " + TeamName(t.id) + " aumentou o seu salário de atleta para " + GameCalendar.Money(sim.economy.Wage(Me.pay)) + " por estação.", true);
                }
                if (Me.invite == "" && Me.seasonMatches >= 3 && average >= 7.3f)
                {
                    // A stronger side of the same town comes knocking.
                    TeamState best = null;
                    foreach (var o in S.teams)
                    {
                        var d = Def(o.id);
                        if (o == t || d == null || d.sport != sport.id || d.town != Def(t.id).town || o.rating < t.rating + 2f) continue;
                        if (best == null || o.rating > best.rating) best = o;
                    }
                    if (best != null)
                    {
                        Me.invite = best.id;
                        string text = "O " + TeamName(best.id) + " convidou você para jogar lá na próxima temporada. A resposta fica no aplicativo Esportes.";
                        sim.Log(LogKind.Career, text, true);
                        sim.Notify(text);
                    }
                }
            }
            Me.seasonMatches = 0; Me.seasonUnits = 0; Me.seasonRating = 0; Me.absences = 0;
        }

        /// <summary>The story passed to somebody else of the family: their own place in sport, if they had one.</summary>
        public static void OnNewPlayer(SportsState st, CharacterState heir, long day)
        {
            st.me = new AthleteState();
            st.fan = new Dictionary<string, string>();
            // What the parent built on the technical side stays with the parent: the club looks for another coach and the clients go.
            foreach (var t in st.teams) if (st.coaching.role == "treinador" && st.coaching.teamId == t.id) { t.coachId = ""; t.vacantSince = day; }
            st.coaching = new CoachState();
            st.agency = new AgentState();
            foreach (var t in st.teams)
            {
                if (t.coachId == heir.id) { t.coachId = ""; t.vacantSince = day; }
                if (t.squad.Remove(heir.id)) { st.me.teamId = t.id; st.me.since = day; st.me.standing = 55; }
            }
        }
    }
}
