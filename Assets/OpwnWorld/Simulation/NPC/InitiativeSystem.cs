using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public static class InviteKind
    {
        public const string Outing = "outing";   // go out together (bar, café, square, cinema...)
        public const string Visit = "visit";     // the NPC comes to the player's home
        public const string Date = "date";       // a romantic outing
        public const string Help = "help";       // the NPC asks for a hand at their place
        public const string Dating = "dating";   // "will you be my boyfriend / girlfriend?"
    }

    public enum InviteStatus { Pending, Accepted, Declined, Done, Missed, Expired }

    /// <summary>Something an NPC proposed to the player: a place, a day and a time window, or a question.</summary>
    public class Invitation
    {
        public string id = "", npcId = "", kind = InviteKind.Outing, placeId = "", text = "";
        public long sentDay, day;
        public int start, end;                 // minutes of the day (a question has no window: it waits until the end of <see cref="day"/>)
        public InviteStatus status;
        public bool arrived;                   // the player was told that the NPC is there
        public bool byPlayer;                  // the player was the one who asked
        public bool sneaking;                  // agreed while grounded: the player slips out behind the parents' backs
    }

    public class InitiativeState
    {
        public List<Invitation> invites = new List<Invitation>();
        public Dictionary<string, long> lastAsk = new Dictionary<string, long>();   // npc -> day of the last proposal
        public Dictionary<string, int> dates = new Dictionary<string, int>();       // npc -> romantic outings that went well
        public Dictionary<string, int> favors = new Dictionary<string, int>();      // npc -> favours they owe the player
        public long lastSupportDay = -1000;
        public long greetDay = -1;
        public List<string> greeted = new List<string>();                           // who already came to say hello today
    }

    /// <summary>
    /// The NPCs' initiative towards the player. People who like the player do not wait to be tapped: they text an
    /// invitation to go out, ask to drop by, ask for a hand, ask for a date and, when it is going well, ask to date.
    /// An accepted invitation is a real appointment: the NPC is at the place during the window (their day plan is
    /// changed), waits, and remembers whether the player came. Favours come back: whoever was helped looks after the
    /// player on a bad week. While the routine runs by itself (time skips) appointments are kept automatically.
    /// </summary>
    public class InitiativeSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public InitiativeSystem(Simulation sim) { this.sim = sim; }

        public const int WindowMinutes = 120, MaxOpen = 2, AskCooldownDays = 4, AnswerDays = 3;
        public const float OutingAffinity = 35, VisitAffinity = 55, DateAffinity = 60, HelpAffinity = 40, DatingAffinity = 68;
        const float Snack = 6, Meal = 18, Ticket = 12;

        InitiativeState S => sim.state.initiative;
        /// <summary>During a time skip the character deals with invitations alone: they are not news that should stop it.</summary>
        bool Quiet => sim.skipper.Running;
        CharacterState P => sim.Player;

        public IList<Invitation> All => S.invites;

        /// <summary>Invitations still waiting for an answer or for the day to come.</summary>
        public List<Invitation> Open()
        {
            var list = new List<Invitation>();
            foreach (var i in S.invites) if (i.status == InviteStatus.Pending || i.status == InviteStatus.Accepted) list.Add(i);
            return list;
        }

        public int PendingCount
        {
            get { int n = 0; foreach (var i in S.invites) if (i.status == InviteStatus.Pending) n++; return n; }
        }

        public Invitation Find(string id)
        {
            foreach (var i in S.invites) if (i.id == id) return i;
            return null;
        }

        public int FavorsOwedBy(CharacterState npc) => npc != null && S.favors.TryGetValue(npc.id, out int n) ? n : 0;

        // ------------------------------------------------------------------ texts

        public string KindLabel(Invitation i)
        {
            switch (i.kind)
            {
                case InviteKind.Visit: return "Visita";
                case InviteKind.Date: return "Encontro";
                case InviteKind.Help: return "Pedido de ajuda";
                case InviteKind.Dating: return "Pedido de namoro";
                default: return "Convite";
            }
        }

        public string When(Invitation i)
        {
            long today = sim.Today;
            string day = i.day == today ? "hoje" : i.day == today + 1 ? "amanhã" : GameCalendar.FormatDay(i.day);
            if (i.kind == InviteKind.Dating) return "responder até " + day;
            return day + ", " + Clock(i.start) + "–" + Clock(i.end);
        }

        static string Clock(int minute) => (minute / 60) + "h" + (minute % 60 == 0 ? "" : (minute % 60).ToString("00"));

        string Describe(Invitation i)
        {
            var npc = sim.GetCharacter(i.npcId);
            string who = npc != null ? npc.firstName : "Alguém";
            if (i.kind == InviteKind.Dating) return who + " quer namorar com você";
            string place = sim.content.PlaceName(i.placeId);
            switch (i.kind)
            {
                case InviteKind.Visit: return who + " vem visitar você";
                case InviteKind.Help: return "Ajudar " + who + " (" + place + ")";
                case InviteKind.Date: return "Encontro com " + who + " (" + place + ")";
                default: return "Sair com " + who + " (" + place + ")";
            }
        }

        // ------------------------------------------------------------------ the daily roll

        /// <summary>Start of a day: old business is closed, friends look after the player, and maybe someone proposes something.</summary>
        public void DayStart(long day)
        {
            if (P == null || !P.alive) return;
            Tick();   // yesterday's business is closed first
            foreach (var i in Open())
            {
                // Whoever wakes up ill calls it off.
                var npc = sim.GetCharacter(i.npcId);
                if (i.day != day || i.kind == InviteKind.Dating || npc == null || !sim.npcs.IsSick(npc, day)) continue;
                i.status = InviteStatus.Declined;
                sim.phone.AddMessage(npc, "Acordei doente, não vou conseguir hoje. Vamos remarcar?");
                sim.Log(LogKind.Social, npc.firstName + " desmarcou: está doente.", Quiet ? false : true);
            }
            if (S.invites.Count > 30) S.invites.RemoveAll(i => i.status != InviteStatus.Pending && i.status != InviteStatus.Accepted && i.day < day - 14);
            if (S.greetDay != day) { S.greetDay = day; S.greeted.Clear(); }
            Support(day);
            Roll(day);
        }

        void Roll(long day)
        {
            if (Open().Count >= MaxOpen || sim.PlayerAge < 6) return;
            var candidates = new List<KeyValuePair<CharacterState, float>>();
            float total = 0;
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || r.affinity < OutingAffinity || r.kind == RelationKind.Rival) continue;
                if (sim.bonds.Holds(npc)) continue;   // hurt people do not call
                if (npc.AgeYears(day) < 6 || sim.npcs.IsSick(npc, day)) continue;
                if (S.lastAsk.TryGetValue(npc.id, out long last) && day - last < AskCooldownDays) continue;
                // Outgoing people who like the player and have not seen them for a while are the ones who call.
                float idle = Math.Min(14, Math.Max(1, day - r.lastDay)) / 7f;
                float w = (r.affinity - 25f) / 50f * (0.4f + npc.personality.extroversion) * (0.6f + idle) * sim.youth.InviteFactor(npc);
                if (npc.needs.happiness < NpcSystem.SadMood) w *= 0.4f;
                if (w <= 0) continue;
                candidates.Add(new KeyValuePair<CharacterState, float>(npc, w));
                total += w;
            }
            if (candidates.Count == 0) return;
            // With a few good friends, something comes up two or three times a week.
            float chance = Math.Min(0.45f, 0.08f + 0.07f * total);
            if (sim.Rng.Value() >= chance) return;
            float pick = sim.Rng.Value() * total;
            CharacterState chosen = candidates[candidates.Count - 1].Key;
            foreach (var kv in candidates) { pick -= kv.Value; if (pick <= 0) { chosen = kv.Key; break; } }
            Propose(chosen, day);
        }

        bool SameHome(CharacterState npc) => npc.householdId == P.householdId;

        public bool CanRomance(CharacterState npc)
        {
            var r = sim.relationships.Ensure(npc);
            int pa = sim.PlayerAge, na = npc.AgeYears(sim.Today);
            if (RelationshipSystem.IsFamily(r.kind) || pa < 16 || na < 16 || (pa < 18) != (na < 18)) return false;
            return Math.Abs(pa - na) <= 12;
        }

        bool IsCouple(CharacterState npc) => P.partnerId == npc.id;

        /// <summary>The NPC decides what to propose, from who they are to the player and how their own life is going.</summary>
        public Invitation Propose(CharacterState npc, long day, string forceKind = null)
        {
            if (npc == null || !npc.alive || npc == P) return null;
            var r = sim.relationships.Ensure(npc);
            int pa = sim.PlayerAge, na = npc.AgeYears(day);
            bool family = RelationshipSystem.IsFamily(r.kind);
            bool couple = IsCouple(npc);
            bool romance = couple || (CanRomance(npc) && P.partnerId == "" && npc.partnerId == "" && r.affinity >= DateAffinity);
            bool homeOnMap = sim.world.DistrictOf(sim.housing.PlayerHome) != null;
            bool npcHomeOnMap = sim.world.DistrictOf(npc.homePlaceId) != null;

            var kinds = new List<KeyValuePair<string, float>>();
            if (!SameHome(npc) || couple) kinds.Add(new KeyValuePair<string, float>(InviteKind.Outing, family ? 1.5f : 3f));
            if (romance && (!SameHome(npc) || couple)) kinds.Add(new KeyValuePair<string, float>(InviteKind.Date, couple ? 4f : 2.5f + npc.personality.extroversion));
            if (!SameHome(npc) && homeOnMap && r.affinity >= VisitAffinity) kinds.Add(new KeyValuePair<string, float>(InviteKind.Visit, family ? 3f : 1.5f));
            if (!SameHome(npc) && npcHomeOnMap && pa >= 14 && na >= 16 && r.affinity >= HelpAffinity)
                kinds.Add(new KeyValuePair<string, float>(InviteKind.Help, npc.needs.happiness < 45 ? 2f : 0.8f));
            if (forceKind != null) { kinds.Clear(); kinds.Add(new KeyValuePair<string, float>(forceKind, 1f)); }
            if (kinds.Count == 0) return null;
            float sum = 0;
            foreach (var k in kinds) sum += k.Value;
            float roll = sim.Rng.Value() * sum;
            string kind = kinds[kinds.Count - 1].Key;
            foreach (var k in kinds) { roll -= k.Value; if (roll <= 0) { kind = k.Key; break; } }

            long when = sim.Rng.Value() < 0.6f ? day : day + 1;
            int weekday = GameCalendar.Weekday(when);
            bool weekend = weekday >= 5;
            int youngest = Math.Min(pa, na);
            int start;
            if (youngest < 13) start = weekend && sim.Rng.Value() < 0.5f ? 10 * 60 : 15 * 60 + 30;
            else if (youngest < 18) start = weekend && sim.Rng.Value() < 0.4f ? 15 * 60 : 16 * 60 + 30;
            else start = weekend ? (sim.Rng.Value() < 0.35f ? 12 * 60 : sim.Rng.Value() < 0.5f ? 16 * 60 : 19 * 60 + 30) : 19 * 60;
            if (kind == InviteKind.Help && youngest >= 18 && !weekend) start = 18 * 60 + 30;
            int end = start + WindowMinutes;
            // Nobody proposes something in the middle of their own shift.
            if (sim.npcs.ShiftOn(npc, when, out _, out int shiftStart, out int shiftEnd) && start < shiftEnd && shiftStart < end)
            {
                start = Math.Max(start, shiftEnd + 30);
                end = start + WindowMinutes;
                if (end > 22 * 60 + 30) return null;
            }

            string place;
            if (kind == InviteKind.Visit) place = sim.housing.PlayerHome;
            else if (kind == InviteKind.Help) place = npc.homePlaceId;
            else place = PickPlace(kind, youngest, start, end, npc);
            if (string.IsNullOrEmpty(place)) return null;

            var inv = new Invitation { id = sim.NewId("inv"), npcId = npc.id, kind = kind, placeId = place, sentDay = day, day = when, start = start, end = end };
            inv.text = Line(inv, npc);
            S.invites.Add(inv);
            S.lastAsk[npc.id] = day;
            sim.phone.AddMessage(npc, inv.text);
            sim.Log(LogKind.Social, npc.firstName + " mandou mensagem: " + KindLabel(inv).ToLowerInvariant() + " para " + When(inv) + ". Responda no celular.", !Quiet);
            // Grounded: the invitation is turned down for the player, unless they choose to sneak out.
            if (sim.youth.Grounded && kind != InviteKind.Visit) sim.youth.InviteWhileGrounded(inv);
            return inv;
        }

        static readonly string[] KidPlaces = { "plaza", "park", "ice_cream", "sports_court" };
        static readonly string[] TeenPlaces = { "plaza", "park", "ice_cream", "cafe", "pizzeria", "cinema", "mall", "sports_court" };
        static readonly string[] AdultPlaces = { "bar", "cafe", "restaurant", "pizzeria", "cinema", "park", "plaza" };
        static readonly string[] DatePlaces = { "restaurant", "cafe", "cinema", "pizzeria", "park", "ice_cream" };

        string PickPlace(string kind, int youngest, int start, int end, CharacterState npc)
        {
            var types = kind == InviteKind.Date ? DatePlaces : youngest < 13 ? KidPlaces : youngest < 18 ? TeenPlaces : AdultPlaces;
            string homeDistrict = sim.world.SectorOf(sim.housing.PlayerHome) ?? sim.world.DistrictOf(sim.housing.PlayerHome);
            string homeCity = sim.world.DistrictOf(sim.housing.PlayerHome) ?? sim.world.DistrictId;
            var options = new List<string>();
            var near = new List<string>();
            foreach (var p in sim.content.placeList)
            {
                if (p.offMap || Array.IndexOf(types, p.type) < 0) continue;
                if (sim.world.DistrictOf(p.id) != homeCity) continue;   // people meet in the city the player lives in
                string district = sim.world.SectorOf(p.id) ?? sim.world.DistrictOf(p.id);
                var type = sim.content.TypeOf(p.id);
                if (type != null && (start < type.openFrom * 60 || end > type.openTo * 60)) continue;
                options.Add(p.id);
                if (district == homeDistrict) near.Add(p.id);
            }
            // Children stay in the neighbourhood; the others usually do.
            var pool = near.Count > 0 && (youngest < 13 || sim.Rng.Value() < 0.75f) ? near : youngest < 13 ? near : options;
            if (pool.Count == 0) return null;
            // People propose what they like, and hardly ever what they dislike.
            var loved = pool.FindAll(id => sim.bonds.PlaceFeeling(npc, sim.content.TypeOf(id)?.id, out _) > 0);
            if (loved.Count > 0 && sim.Rng.Value() < 0.7f) pool = loved;
            else
            {
                var fine = pool.FindAll(id => sim.bonds.PlaceFeeling(npc, sim.content.TypeOf(id)?.id, out _) >= 0);
                if (fine.Count > 0) pool = fine;
            }
            return pool[sim.Rng.Range(0, pool.Count)];
        }

        string Line(Invitation i, CharacterState npc)
        {
            string place = sim.content.PlaceName(i.placeId);
            string when = When(i);
            string name = P.firstName;
            bool kid = npc.AgeYears(sim.Today) < 13;
            switch (i.kind)
            {
                case InviteKind.Visit:
                    return kid ? "Posso ir brincar na sua casa " + when + "?" : "Oi, " + name + "! Posso passar aí na sua casa " + when + "? Faz tempo que a gente não conversa.";
                case InviteKind.Help:
                    return name + ", preciso de uma mão aqui em casa " + when + ". Você consegue vir? Fico te devendo essa.";
                case InviteKind.Date:
                    return IsCouple(npc) ? "Vamos sair só nós dois? " + place + ", " + when + "." : name + ", queria te ver. Topa ir comigo: " + place + ", " + when + "?";
                default:
                    return kid ? "Vamos brincar? " + place + ", " + when + "!" : "E aí, " + name + "! Bora? " + place + ", " + when + ".";
            }
        }

        // ------------------------------------------------------------------ the player asks someone out

        public const float InviteAffinity = 25;

        /// <summary>The next window in which this person could go out: today's late afternoon or evening, or tomorrow's.</summary>
        bool Slot(CharacterState npc, out long day, out int start, out int end)
        {
            int youngest = Math.Min(sim.PlayerAge, npc.AgeYears(sim.Today));
            int minute = GameCalendar.MinuteOfDay(sim.Now);
            for (int k = 0; k < 2; k++)
            {
                day = sim.Today + k;
                bool weekend = GameCalendar.IsWeekend(day);
                start = youngest < 13 ? 15 * 60 + 30 : youngest < 18 ? 16 * 60 + 30 : weekend ? 16 * 60 : 19 * 60;
                end = start + WindowMinutes;
                if (k == 0 && minute > start - 60) continue;          // too late to arrange for today
                if (sim.npcs.IsSick(npc, day)) continue;
                if (sim.npcs.ShiftOn(npc, day, out _, out int shiftStart, out int shiftEnd) && start < shiftEnd && shiftStart < end)
                {
                    start = Math.Max(start, shiftEnd + 30);
                    end = start + WindowMinutes;
                    if (end > 22 * 60 + 30) continue;
                }
                return true;
            }
            day = 0; start = end = 0;
            return false;
        }

        /// <summary>Why the player cannot ask this person out now ("" when they can).</summary>
        public string InviteBlock(CharacterState npc)
        {
            if (npc == null || !npc.alive) return "Não é possível";
            var r = sim.relationships.Ensure(npc);
            if (sim.bonds.Holds(npc)) return npc.firstName + " está magoado(a) com você";
            if (sim.youth.Grounded) return "Você está de castigo";
            if (r.kind == RelationKind.Rival) return npc.firstName + " não quer saber de você";
            if (r.affinity < InviteAffinity) return "Vocês ainda mal se conhecem";
            foreach (var o in Open()) if (o.npcId == npc.id) return "Vocês já têm algo combinado";
            if (sim.state.social.lastInvite.TryGetValue(npc.id, out long last) && last == sim.Today) return "Você já chamou hoje";
            if (!Slot(npc, out _, out _, out _)) return npc.firstName + " não tem horário livre hoje nem amanhã";
            return "";
        }

        /// <summary>Places the player can propose: one of each suitable kind, the nearest to home first, open at that time.</summary>
        public List<string> InviteOptions(CharacterState npc)
        {
            var result = new List<string>();
            if (!Slot(npc, out _, out int start, out int end)) return result;
            int youngest = Math.Min(sim.PlayerAge, npc.AgeYears(sim.Today));
            var types = IsCouple(npc) ? DatePlaces : youngest < 13 ? KidPlaces : youngest < 18 ? TeenPlaces : AdultPlaces;
            string homeDistrict = sim.world.SectorOf(sim.housing.PlayerHome) ?? sim.world.DistrictOf(sim.housing.PlayerHome);
            string homeCity = sim.world.DistrictOf(sim.housing.PlayerHome) ?? sim.world.DistrictId;
            foreach (string t in types)
            {
                string pick = null;
                foreach (var p in sim.content.placeList)
                {
                    if (p.offMap || p.type != t || sim.world.DistrictOf(p.id) != homeCity) continue;
                    var type = sim.content.TypeOf(p.id);
                    if (type != null && (start < type.openFrom * 60 || end > type.openTo * 60)) continue;
                    bool near = (sim.world.SectorOf(p.id) ?? sim.world.DistrictOf(p.id)) == homeDistrict;
                    if (pick == null || near) pick = p.id;
                    if (near) break;
                }
                if (pick != null) result.Add(pick);
            }
            return result;
        }

        /// <summary>The player proposes a place. The person answers at once: how close they are and whether they like the place decide.</summary>
        public ActionResult Invite(CharacterState npc, string placeId)
        {
            string block = InviteBlock(npc);
            if (block != "") return ActionResult.Fail(block + ".");
            if (!sim.content.places.ContainsKey(placeId ?? "") || !Slot(npc, out long day, out int start, out int end)) return ActionResult.Fail("Não foi possível combinar.");
            var r = sim.relationships.Ensure(npc);
            sim.state.social.lastInvite[npc.id] = sim.Today;
            string type = sim.content.TypeOf(placeId)?.id ?? "";
            string place = sim.content.PlaceName(placeId);
            bool couple = IsCouple(npc);
            int feeling = sim.bonds.PlaceFeeling(npc, type, out var taste);
            float chance = couple ? 0.9f : (r.affinity - 15f) / 60f + npc.personality.extroversion * 0.15f;
            chance += feeling * 0.2f;
            if (npc.needs.happiness < NpcSystem.SadMood) chance *= 0.7f;
            chance = MathUtil.Clamp(chance, 0.05f, 0.97f);
            if (sim.Rng.Value() >= chance)
            {
                string told = feeling < 0 ? sim.bonds.Reveal(npc, taste) : null;
                return ActionResult.Ok(feeling < 0
                    ? npc.firstName + ": \"" + place + "? Não é muito o meu tipo de lugar. Fica para outra.\"" + (told != null ? " " + told : "")
                    : npc.firstName + ": \"Dessa vez não vou conseguir. Fica para a próxima!\"");
            }
            var inv = new Invitation { id = sim.NewId("inv"), npcId = npc.id, kind = couple ? InviteKind.Date : InviteKind.Outing, placeId = placeId, sentDay = sim.Today, day = day, start = start, end = end, status = InviteStatus.Accepted, byPlayer = true };
            inv.text = "Combinado! " + place + ", " + When(inv) + ".";
            S.invites.Add(inv);
            S.lastAsk[npc.id] = sim.Today;
            sim.phone.AddMessage(npc, inv.text);
            sim.relationships.Converse(npc, feeling > 0 ? 2f : 1f);
            return ActionResult.Ok(npc.firstName + " topou" + (feeling > 0 ? " na hora" : "") + ": " + place + ", " + When(inv) + ". Está na sua agenda.");
        }

        /// <summary>"Ask out" for the menu of a person: opens the list of places to propose.</summary>
        public void CollectInvite(CharacterState npc, List<InteractionOption> into)
        {
            if (npc == null || !npc.alive || sim.PlayerAge < 6 || npc.AgeYears(sim.Today) < 6) return;
            if (SameHome(npc) && !IsCouple(npc)) return;
            string block = InviteBlock(npc);
            var opt = new InteractionOption { id = "invite", label = "Convidar para sair", enabled = block == "", detail = block };
            if (block == "")
            {
                Slot(npc, out long day, out int start, out int end);
                string when = (day == sim.Today ? "hoje" : "amanhã") + ", " + Clock(start) + "–" + Clock(end);
                opt.detail = when;
                opt.children = () =>
                {
                    var list = new List<InteractionOption>();
                    foreach (string placeId in InviteOptions(npc))
                    {
                        string id = placeId;
                        string type = sim.content.TypeOf(id)?.id ?? "";
                        int feeling = sim.bonds.PlaceFeeling(npc, type, out var taste);
                        bool known = taste != null && sim.bonds.Knows(npc, taste.id);
                        list.Add(new InteractionOption
                        {
                            id = "invite_" + id, label = sim.content.PlaceName(id), instant = true,
                            detail = when + (known ? feeling > 0 ? " · " + npc.firstName + " adora" : " · " + npc.firstName + " não gosta" : ""),
                            execute = () => Invite(npc, id)
                        });
                    }
                    if (list.Count == 0) list.Add(InteractionOption.Disabled("Nenhum lugar aberto nesse horário", ""));
                    return list;
                };
            }
            into.Add(opt);
        }

        // ------------------------------------------------------------------ answers

        public ActionResult Accept(Invitation i)
        {
            if (i == null || i.status != InviteStatus.Pending) return ActionResult.Fail("Esse convite não está mais de pé.");
            var npc = sim.GetCharacter(i.npcId);
            if (npc == null || !npc.alive) { i.status = InviteStatus.Expired; return ActionResult.Fail("Não foi possível responder."); }
            if (sim.youth.Grounded && !i.sneaking && i.kind != InviteKind.Visit && i.kind != InviteKind.Dating) return ActionResult.Fail("Você está de castigo: seus pais não deixam você sair.");
            if (i.kind == InviteKind.Dating)
            {
                i.status = InviteStatus.Done;
                if (P.partnerId != "" || npc.partnerId != "") return ActionResult.Fail("Agora já não dá: um de vocês está comprometido.");
                sim.relationships.StartDating(npc);
                return ActionResult.Ok("Você e " + npc.firstName + " agora namoram.");
            }
            i.status = InviteStatus.Accepted;
            sim.relationships.Converse(npc, 1f);
            return ActionResult.Ok("Combinado com " + npc.firstName + ": " + When(i) + ", " + sim.content.PlaceName(i.placeId) + ".");
        }

        /// <summary>Saying no in time costs little; cancelling what was agreed costs a bit more.</summary>
        public ActionResult Decline(Invitation i)
        {
            if (i == null || (i.status != InviteStatus.Pending && i.status != InviteStatus.Accepted)) return ActionResult.Fail("Esse convite não está mais de pé.");
            var npc = sim.GetCharacter(i.npcId);
            bool agreed = i.status == InviteStatus.Accepted;
            i.status = InviteStatus.Declined;
            if (npc == null) return ActionResult.Ok();
            if (i.kind == InviteKind.Dating)
            {
                sim.relationships.Converse(npc, -7f, "você recusou o pedido de namoro");
                S.dates[npc.id] = 0;
                return ActionResult.Ok(npc.firstName + " ficou sem graça, mas entendeu.");
            }
            sim.relationships.Converse(npc, agreed ? -2.5f : -0.8f);
            return ActionResult.Ok(agreed ? "Você desmarcou com " + npc.firstName + "." : "Você avisou " + npc.firstName + " que não vai dar.");
        }

        // ------------------------------------------------------------------ grounding

        /// <summary>The player was grounded: what was open outside the home is called off, without blaming anybody.</summary>
        public int CancelForGrounding()
        {
            int n = 0;
            foreach (var i in Open())
            {
                if (i.sneaking || i.kind == InviteKind.Visit || i.kind == InviteKind.Dating) continue;
                DeclineForGrounding(i);
                n++;
            }
            return n;
        }

        /// <summary>Turns an invitation down because of the grounding: the friend is told, and understands.</summary>
        public void DeclineForGrounding(Invitation i)
        {
            if (i == null || (i.status != InviteStatus.Pending && i.status != InviteStatus.Accepted)) return;
            i.status = InviteStatus.Declined;
            var npc = sim.GetCharacter(i.npcId);
            if (npc == null) return;
            sim.phone.AddMessage(npc, "Soube que você está de castigo. Fica para a próxima!");
            sim.Log(LogKind.Social, "Convite de " + npc.firstName + " recusado: você está de castigo.", !Quiet);
        }

        /// <summary>The player chose to sneak out and was not caught: the invitation is agreed, and kept at the player's own risk.</summary>
        public void AcceptSneaking(Invitation i)
        {
            if (i == null || i.status != InviteStatus.Pending) return;
            i.status = InviteStatus.Accepted;
            i.sneaking = true;
            var npc = sim.GetCharacter(i.npcId);
            if (npc != null) sim.relationships.Converse(npc, 1f);
        }

        void Expire(Invitation i)
        {
            i.status = InviteStatus.Expired;
            var npc = sim.GetCharacter(i.npcId);
            if (npc == null || !npc.alive) return;
            if (i.kind == InviteKind.Dating) S.dates[npc.id] = 0;     // they may try again after a few more dates
            sim.relationships.Converse(npc, i.kind == InviteKind.Dating ? -2f : -1.5f);
        }

        void Miss(Invitation i)
        {
            i.status = InviteStatus.Missed;
            var npc = sim.GetCharacter(i.npcId);
            if (npc == null || !npc.alive) return;
            sim.relationships.Converse(npc, -7f, "você marcou e não apareceu");
            sim.phone.AddMessage(npc, i.kind == InviteKind.Help ? "Precisei me virar sem você. Tudo bem..." : "Fiquei te esperando. Aconteceu alguma coisa?");
            sim.Log(LogKind.Social, "Você faltou ao combinado com " + npc.firstName + ".", !Quiet);
        }

        // ------------------------------------------------------------------ time

        /// <summary>Called whenever the clock moved: arrivals, appointments kept while the routine runs, no-shows.</summary>
        public void Tick()
        {
            if (S.invites.Count == 0 || P == null || !P.alive) return;
            long today = sim.Today;
            int minute = GameCalendar.MinuteOfDay(sim.Now);
            // The agenda is running by itself (advance time, skips): what was agreed is kept without the player walking there.
            bool auto = sim.routine.Running;
            for (int k = S.invites.Count - 1; k >= 0; k--)
            {
                var i = S.invites[k];
                if (i.status != InviteStatus.Pending && i.status != InviteStatus.Accepted) continue;
                if (i.day > today) continue;
                bool past = i.day < today;
                if (i.kind == InviteKind.Dating) { if (past) Expire(i); continue; }
                if (!past && minute < i.start) continue;
                if (i.status == InviteStatus.Pending)
                {
                    // Living by the agenda, the character answers like someone who values their friends.
                    if (auto && WouldGo(i)) i.status = InviteStatus.Accepted;
                    else { Expire(i); continue; }
                }
                if (auto)
                {
                    if (Fit) Resolve(i, true);
                    else Decline(i);            // too worn out: calls it off instead of standing them up
                    continue;
                }
                if (past || minute >= i.end) { Miss(i); continue; }
                if (!i.arrived)
                {
                    i.arrived = true;
                    var npc = sim.GetCharacter(i.npcId);
                    if (npc != null) sim.Notify(npc.firstName + (i.kind == InviteKind.Visit ? " chegou à sua casa." : i.kind == InviteKind.Help ? " está esperando sua ajuda." : " já está em " + sim.content.PlaceName(i.placeId) + ".") + " Até " + Clock(i.end) + ".");
                }
            }
        }

        bool Fit => P.needs.energy >= 15 && P.needs.health >= 25;

        bool WouldGo(Invitation i)
        {
            var npc = sim.GetCharacter(i.npcId);
            if (npc == null || !npc.alive) return false;
            if (sim.youth.Grounded && !i.sneaking && i.kind != InviteKind.Visit) return false;
            return Fit && sim.relationships.Ensure(npc).affinity >= 45;
        }

        /// <summary>The NPC's own day follows what was agreed: they are at the place, with the player, for the whole window.</summary>
        public void ApplyTo(CharacterState c, long day, DayPlan plan)
        {
            if (S.invites.Count == 0) return;
            foreach (var i in S.invites)
            {
                if (i.status != InviteStatus.Accepted || i.npcId != c.id || i.day != day || i.kind == InviteKind.Dating) continue;
                var activity = i.kind == InviteKind.Visit ? NpcActivity.Visit : i.kind == InviteKind.Help ? NpcActivity.Host : EatsThere(i.placeId) ? NpcActivity.EatOut : NpcActivity.Leisure;
                plan.Carve(Math.Max(0, i.start - 10), i.end, i.placeId, activity, sim.state.playerId);
            }
        }

        bool EatsThere(string placeId)
        {
            string type = sim.content.TypeOf(placeId)?.id ?? "";
            return type == "bar" || type == "cafe" || type == "restaurant" || type == "pizzeria" || type == "ice_cream";
        }

        // ------------------------------------------------------------------ the meeting itself

        public bool CanMeetNow(Invitation i, out string reason)
        {
            reason = "";
            if (i == null || i.status != InviteStatus.Accepted || i.kind == InviteKind.Dating) { reason = "Nada combinado"; return false; }
            if (sim.youth.Grounded && !i.sneaking && i.kind != InviteKind.Visit) { reason = "Você está de castigo"; return false; }
            int minute = GameCalendar.MinuteOfDay(sim.Now);
            if (i.day != sim.Today || minute < i.start - 10) { reason = "Combinado para " + When(i); return false; }
            if (minute >= i.end) { reason = "Já passou da hora"; return false; }
            if (sim.state.meta.locationPlaceId != i.placeId) { reason = "O combinado é em " + sim.content.PlaceName(i.placeId); return false; }
            return true;
        }

        /// <summary>The player showed up: the time together passes and both remember it.</summary>
        public ActionResult Meet(Invitation i)
        {
            if (!CanMeetNow(i, out string reason)) return ActionResult.Fail(reason + ".");
            return Resolve(i, false);
        }

        double Charge(string placeId, float basePrice, CharacterState npc, out bool treated)
        {
            treated = false;
            double price = sim.economy.Price(basePrice);
            if (sim.PlayerMoney >= price && sim.economy.PlayerPay(price, placeId, "Saída com " + npc.firstName)) return price;
            // Short of money: the friend picks up the bill when they can.
            var biz = sim.BusinessAt(placeId);
            string to = biz != null ? biz.accountId : sim.state.economy.worldAccountId;
            if (npc.accountId != P.accountId && sim.economy.Transfer(npc.accountId, to, price, "Conta paga para " + P.firstName))
            {
                if (biz != null) biz.weekRevenue += price;
                treated = true;
            }
            return 0;
        }

        ActionResult Resolve(Invitation i, bool auto)
        {
            var npc = sim.GetCharacter(i.npcId);
            i.status = InviteStatus.Done;
            if (npc == null || !npc.alive) return ActionResult.Fail("Não deu certo.");
            var snap = Snapshot.Take(sim);
            var r = sim.relationships.Ensure(npc);
            int minute = GameCalendar.MinuteOfDay(sim.Now);
            int minutes = Math.Max(30, Math.Min(90, i.end - minute));
            string place = sim.content.PlaceName(i.placeId);
            string type = sim.content.TypeOf(i.placeId)?.id ?? "";
            float charm = P.attr.charisma * 0.03f + sim.Rng.Noise(1.2f);
            string message;
            switch (i.kind)
            {
                case InviteKind.Visit:
                {
                    // A comfortable, tidy home makes a better host.
                    float comfort = sim.needs.HomeComfort(P);
                    var h = sim.HouseholdOf(P);
                    bool snack = h != null && h.foodStock >= 1;
                    if (snack) h.foodStock -= 1;
                    sim.relationships.Converse(npc, 5f + comfort * 5f + (snack ? 1.5f : 0f) + charm, comfort >= 0.55f ? "adorou visitar sua casa" : "visitou sua casa");
                    P.needs.Add("happiness", 8); P.needs.Add("stress", -7);
                    sim.npcs.Cheer(npc, 3f + comfort * 3f);
                    message = npc.firstName + " passou um tempo na sua casa" + (snack ? " e vocês lancharam juntos." : ".") + (comfort >= 0.55f ? " Elogiou como a casa está aconchegante." : "");
                    break;
                }
                case InviteKind.Help:
                {
                    sim.relationships.Converse(npc, 10f + sim.Rng.Noise(1.5f), "você ajudou quando precisei");
                    P.needs.Add("energy", -14); P.needs.Add("happiness", 3);
                    P.attr.Add("reputation", 0.5f); P.attr.Add("discipline", 0.1f);
                    S.favors[npc.id] = FavorsOwedBy(npc) + 1;
                    sim.npcs.Cheer(npc, 6f);
                    minutes = Math.Max(60, Math.Min(120, i.end - minute));
                    message = "Você ajudou " + npc.firstName + ". \"Fico te devendo essa!\"";
                    break;
                }
                default:
                {
                    bool date = i.kind == InviteKind.Date;
                    float cost = type == "restaurant" || type == "pizzeria" ? Meal : type == "cinema" ? Ticket : type == "bar" || type == "cafe" || type == "ice_cream" ? Snack : 0;
                    bool treated = false;
                    double paid = cost > 0 ? Charge(i.placeId, cost, npc, out treated) : 0;
                    bool ate = cost > 0 && type != "cinema" && (paid > 0 || treated);
                    // The place matters: somewhere they love makes the time better, somewhere they dislike spoils it a little.
                    int feeling = sim.bonds.PlaceFeeling(npc, type, out var taste);
                    string told = feeling != 0 ? sim.bonds.Reveal(npc, taste) : null;
                    sim.relationships.Converse(npc, (date ? 8.5f : 6.5f) + charm - (treated ? 1.5f : 0f) + (feeling > 0 ? 2.5f : feeling < 0 ? -2.5f : 0f),
                        feeling > 0 ? "foram a um lugar que eu adoro" : date ? "tiveram um encontro" : "saíram juntos");
                    P.needs.Add("happiness", date ? 12 : 9); P.needs.Add("stress", -9);
                    if (ate) P.needs.Add("satiety", type == "restaurant" || type == "pizzeria" ? 45 : 15);
                    P.attr.Add("charisma", 0.2f);
                    sim.npcs.Cheer(npc, date ? 6f : 4f);
                    if (date) S.dates[npc.id] = (S.dates.TryGetValue(npc.id, out int n) ? n : 0) + 1;
                    message = (date ? "O encontro com " : "A saída com ") + npc.firstName + (feeling < 0 ? " foi boa, apesar do lugar (" : " foi ótima (") + place + ")." + (treated ? " " + npc.firstName + " pagou a conta." : "");
                    if (told != null) message += " " + told;
                    break;
                }
            }
            r.lastDay = sim.Today;
            if (auto) sim.Log(LogKind.Social, Describe(i) + ": você foi.");
            else sim.time.Advance(minutes, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
            AfterDate(npc);
            var res = ActionResult.Ok(message);
            res.deltas = snap.Diff(sim, 5);
            return res;
        }

        /// <summary>After a couple of good dates, the NPC is the one who asks.</summary>
        void AfterDate(CharacterState npc)
        {
            if (!S.dates.TryGetValue(npc.id, out int n) || n < 2) return;
            if (P.partnerId != "" || npc.partnerId != "" || !CanRomance(npc)) return;
            if (sim.relationships.Ensure(npc).affinity < DatingAffinity) return;
            foreach (var o in S.invites) if (o.npcId == npc.id && o.kind == InviteKind.Dating && o.status == InviteStatus.Pending) return;
            var ask = new Invitation { id = sim.NewId("inv"), npcId = npc.id, kind = InviteKind.Dating, sentDay = sim.Today, day = sim.Today + AnswerDays };
            ask.text = P.firstName + ", eu gosto muito de você. Quer namorar comigo?";
            S.invites.Add(ask);
            S.dates[npc.id] = 0;
            sim.phone.AddMessage(npc, ask.text);
            sim.Log(LogKind.Social, npc.firstName + " pediu você em namoro. Responda no celular.", true);
        }

        // ------------------------------------------------------------------ looking after the player

        /// <summary>
        /// On a bad week, someone who owes the player a favour (or a very close friend) shows up: a message that lifts
        /// the mood, or groceries bought with their own money when the pantry is empty.
        /// </summary>
        void Support(long day)
        {
            if (day - S.lastSupportDay < 6) return;
            var h = sim.HouseholdOf(P);
            bool hungry = h != null && h.foodStock < 1 && P.needs.satiety < 45 && !sim.PlayerIsDependent;
            bool low = P.needs.happiness < 35 || P.needs.health < 40;
            if (!hungry && !low) return;
            CharacterState best = null;
            float bestScore = 0;
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || SameHome(npc) || npc.AgeYears(day) < 14) continue;
                int owed = FavorsOwedBy(npc);
                if (owed == 0 && r.affinity < 70) continue;
                float score = r.affinity + owed * 30 + npc.personality.kindness * 20;
                if (score > bestScore) { bestScore = score; best = npc; }
            }
            if (best == null) return;
            S.lastSupportDay = day;
            if (FavorsOwedBy(best) > 0) S.favors[best.id] = FavorsOwedBy(best) - 1;
            if (hungry)
            {
                double cost = sim.economy.Price(sim.content.economy.mealCost * 4);
                string market = "";
                foreach (var p in sim.content.placeList) if (p.type == "supermarket") { market = p.id; break; }
                var biz = sim.BusinessAt(market);
                string to = biz != null ? biz.accountId : sim.state.economy.worldAccountId;
                if (best.accountId != P.accountId && sim.economy.Transfer(best.accountId, to, cost, "Compras para " + P.firstName))
                {
                    if (biz != null) biz.weekRevenue += cost;
                    h.foodStock += 4;
                    sim.relationships.Converse(best, 3f);
                    sim.phone.AddMessage(best, "Passei no mercado e deixei umas coisas na sua porta. Você faria o mesmo por mim.");
                    sim.Log(LogKind.Social, best.firstName + " deixou compras na sua casa.", true);
                    return;
                }
            }
            P.needs.Add("happiness", 5); P.needs.Add("stress", -4);
            sim.relationships.Converse(best, 1.5f);
            sim.phone.AddMessage(best, P.needs.health < 40 ? "Soube que você não está bem. Se cuida, tá? Qualquer coisa me chama." : "Tô sabendo que a semana tá puxada. Conta comigo.");
            sim.Log(LogKind.Social, best.firstName + " mandou uma mensagem de apoio.");
        }

        // ------------------------------------------------------------------ coming over to say hello

        /// <summary>
        /// Someone at the same place who likes the player and has not said hello today (at most two people a day).
        /// The 3D layer makes them walk over; <see cref="Greet"/> records it.
        /// </summary>
        public bool WantsToGreet(CharacterState npc)
        {
            if (npc == null || !npc.alive || P == null || sim.PlayerAge < 6) return false;
            if (S.greetDay != sim.Today) { S.greetDay = sim.Today; S.greeted.Clear(); }
            if (S.greeted.Count >= 2 || S.greeted.Contains(npc.id) || SameHome(npc)) return false;
            Relationship rel = null;
            foreach (var r in P.relationships) if (r.otherId == npc.id) { rel = r; break; }
            if (rel == null || rel.affinity < 45 || npc.AgeYears(sim.Today) < 5) return false;
            if (sim.npcs.IsAsleep(npc, sim.Now)) return false;
            var kind = sim.npcs.ActivityKindAt(npc, sim.Now);
            if (kind == NpcActivity.Work || kind == NpcActivity.School || kind == NpcActivity.Course || kind == NpcActivity.Sick) return false;
            // Shy people wave from afar; outgoing ones cross the street.
            return Rng.Hash01(Rng.StableHash(npc.id), sim.Today) < 0.25f + 0.6f * npc.personality.extroversion;
        }

        /// <summary>The NPC reached the player: what they say. A pending invitation is brought up in person.</summary>
        public string Greet(CharacterState npc)
        {
            if (!WantsToGreet(npc)) return "";
            S.greeted.Add(npc.id);
            sim.relationships.Converse(npc, 1f);
            P.needs.Add("happiness", 1.5f);
            foreach (var i in S.invites)
                if (i.npcId == npc.id && i.status == InviteStatus.Pending && i.kind != InviteKind.Dating) return npc.firstName + ": \"Viu minha mensagem? " + When(i) + ", " + sim.content.PlaceName(i.placeId) + ". Você vem?\"";
            return npc.firstName + ": " + sim.npcs.GreetingFor(npc, sim.Now);
        }

        // ------------------------------------------------------------------ interactions and the phone

        public void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (S.invites.Count == 0 || t.kind == TargetKind.Object) return;
            foreach (var invite in Open())
            {
                var i = invite;
                var npc = sim.GetCharacter(i.npcId);
                if (npc == null) continue;
                bool here = t.kind == TargetKind.Npc ? t.npcId == i.npcId : t.placeId == i.placeId && i.kind != InviteKind.Dating;
                if (!here) continue;
                if (i.status == InviteStatus.Pending)
                {
                    if (t.kind != TargetKind.Npc) continue;
                    into.Add(new InteractionOption { id = "invite_yes", label = "Aceitar: " + Describe(i), detail = When(i), instant = true, execute = () => Accept(i) });
                    into.Add(new InteractionOption { id = "invite_no", label = "Recusar o convite", detail = "Avisar que não vai dar", instant = true, execute = () => Decline(i) });
                    continue;
                }
                if (i.day != sim.Today) continue;
                bool can = CanMeetNow(i, out string why);
                int minute = GameCalendar.MinuteOfDay(sim.Now);
                if (!can && (minute >= i.end || (t.kind == TargetKind.Place && minute < i.start - 10))) continue;
                string label = i.kind == InviteKind.Help ? "Ajudar " + npc.firstName + " (combinado)" : i.kind == InviteKind.Visit ? "Receber " + npc.firstName + " (combinado)"
                    : (i.kind == InviteKind.Date ? "Encontro com " : "Ficar com ") + npc.firstName + " (combinado)";
                into.Insert(0, new InteractionOption
                {
                    id = "meet", label = label, detail = can ? "até " + Clock(i.end) : why, enabled = can,
                    progressVerb = i.kind == InviteKind.Help ? "Ajudando" : "Aproveitando a companhia", execute = () => Meet(i),
                });
            }
        }

        void Say(ActionResult r) { if (r != null && r.message != "") sim.Notify(r.message); }

        /// <summary>Rows for the messages app: what is waiting for an answer and what is agreed.</summary>
        public void AddTo(UiPage page)
        {
            var open = Open();
            if (open.Count == 0) return;
            page.Header("Convites e combinados");
            foreach (var invite in open)
            {
                var i = invite;
                var npc = sim.GetCharacter(i.npcId);
                if (npc == null) continue;
                if (i.status == InviteStatus.Pending)
                {
                    page.Row(npc.firstName + " · " + KindLabel(i), When(i), i.text);
                    page.Button("Aceitar", Describe(i), () => { Say(Accept(i)); return null; });
                    page.Button("Recusar", "Avisar " + npc.firstName + " que não vai dar", () => { Say(Decline(i)); return null; });
                }
                else
                {
                    page.Row("Combinado: " + Describe(i), When(i), "Esteja lá no horário: " + npc.firstName + " vai esperar por você.");
                    page.Button("Desmarcar", "Avisar com antecedência custa menos do que faltar", () => { Say(Decline(i)); return null; });
                }
            }
        }

        /// <summary>Rows for the agenda: what the player agreed to.</summary>
        public void AddToAgenda(UiPage page)
        {
            foreach (var i in S.invites)
                if (i.status == InviteStatus.Accepted && i.kind != InviteKind.Dating) page.Row(Describe(i), When(i));
        }
    }
}
