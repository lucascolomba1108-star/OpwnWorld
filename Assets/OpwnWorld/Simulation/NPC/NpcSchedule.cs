using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Daily life of the neighbours as a pure function of (state, day): nobody is simulated minute by minute.
    /// A day plan is rebuilt on demand from the NPC's situation (age, job, school, mood, illness, friends,
    /// household money) and from hashes of (npc, day), so it is identical on every call during that day and costs
    /// nothing for people nobody is looking at. Everything a plan reads only changes at midnight ticks.
    /// </summary>
    public partial class NpcSystem
    {
        /// <summary>Below this mood an NPC keeps to themselves: no strolls, no visits, straight home after work.</summary>
        public const float SadMood = 30f;

        const int DayMinutes = GameCalendar.MinutesPerDay;
        const int SlotMorning = 1, SlotAfternoon = 2, SlotEvening = 4;
        const int MorningStart = 9 * 60 + 45, MorningEnd = 11 * 60 + 30;
        const int AfternoonStart = 15 * 60, AfternoonEnd = 17 * 60 + 30;
        const int EveningStart = 18 * 60 + 45, EveningEnd = 21 * 60 + 15;

        /// <summary>Younger children never pay for anything themselves: their plans are free by construction.</summary>
        const int PayingAge = 13;

        // Prices at price index 1 (the "prato feito" and the snack of items.json, used when present).
        const float BaseMeal = 18, BaseSnack = 6, BaseMarketExtra = 12, BaseShopTrip = 30;

        // ------------------------------------------------------------------ places by type (static content)

        sealed class PlaceMeta
        {
            public bool onMap, servesMeals, earlyShift;
            public int open, close;   // minutes of the day
        }

        sealed class PlaceIndex
        {
            public readonly Dictionary<string, PlaceMeta> meta = new Dictionary<string, PlaceMeta>();
            public readonly Dictionary<string, List<string>> onMap = new Dictionary<string, List<string>>();
            public readonly Dictionary<string, List<string>> offMap = new Dictionary<string, List<string>>();
            public readonly List<string> hiringOnMap = new List<string>(), hiringOffMap = new List<string>();
            /// <summary>City of each walkable place, and the walkable places of each city by type (key "city|type").</summary>
            public readonly Dictionary<string, string> city = new Dictionary<string, string>();
            public readonly Dictionary<string, List<string>> inCity = new Dictionary<string, List<string>>();
            public string plaza, school, college, oddJobs;
            public float meal = BaseMeal, snack = BaseSnack;
        }

        PlaceIndex placeIndex;

        PlaceIndex Places
        {
            get
            {
                if (placeIndex != null) return placeIndex;
                var idx = new PlaceIndex();
                foreach (var p in sim.content.placeList)
                {
                    var map = p.offMap ? idx.offMap : idx.onMap;
                    if (!map.TryGetValue(p.type, out var list)) map[p.type] = list = new List<string>();
                    list.Add(p.id);
                    string city = p.offMap ? null : sim.world.DistrictOf(p.id);
                    if (city != null)
                    {
                        idx.city[p.id] = city;
                        if (!idx.inCity.TryGetValue(city + "|" + p.type, out var local)) idx.inCity[city + "|" + p.type] = local = new List<string>();
                        local.Add(p.id);
                    }
                    var meta = new PlaceMeta { onMap = !p.offMap, open = 0, close = DayMinutes };
                    if (sim.content.placeTypes.TryGetValue(p.type, out var type))
                    {
                        meta.open = type.openFrom * 60;
                        meta.close = type.openTo * 60;
                        meta.servesMeals = type.sells.Contains("refeicao");
                        meta.earlyShift = type.openFrom <= 6 && type.openTo <= 18;   // opens and closes early, like the school
                        if (type.jobs.Count > 0 && type.openFrom <= 9)
                        {
                            (p.offMap ? idx.hiringOffMap : idx.hiringOnMap).Add(p.id);
                            if (city != null)
                            {
                                if (!idx.inCity.TryGetValue(city + "|hiring", out var hiring)) idx.inCity[city + "|hiring"] = hiring = new List<string>();
                                hiring.Add(p.id);
                            }
                        }
                    }
                    idx.meta[p.id] = meta;
                }
                idx.plaza = First(idx.onMap, "plaza");
                idx.school = First(idx.onMap, "school") ?? First(idx.offMap, "school");
                idx.college = First(idx.onMap, "college") ?? First(idx.offMap, "college");
                idx.oddJobs = First(idx.offMap, "residential") ?? First(idx.onMap, "residential");
                if (sim.content.items.TryGetValue("pf", out var pf) && pf.price > 0) idx.meal = pf.price;
                if (sim.content.items.TryGetValue("lanche", out var snack) && snack.price > 0) idx.snack = snack.price;
                placeIndex = idx;
                return idx;
            }
        }

        static string First(Dictionary<string, List<string>> map, string type) => map.TryGetValue(type, out var l) && l.Count > 0 ? l[0] : null;

        PlaceMeta Meta(string placeId) => placeId != null && Places.meta.TryGetValue(placeId, out var m) ? m : null;

        bool IsOnMap(string placeId) => placeId != null && (Places.meta.TryGetValue(placeId, out var m) ? m.onMap : sim.world.DistrictOf(placeId)!=null);

        /// <summary>City (map id) of a walkable place, or null for places that are on no map.</summary>
        string CityOf(string placeId) => placeId != null && Places.city.TryGetValue(placeId, out var c) ? c : sim.world.DistrictOf(placeId);

        /// <summary>The walkable places of a type (or "hiring") in the city of <paramref name="near"/>, or null.</summary>
        List<string> InCityOf(string near, string type)
        {
            string city = CityOf(near);
            return city != null && Places.inCity.TryGetValue(city + "|" + type, out var list) && list.Count > 0 ? list : null;
        }

        /// <summary>The square people of a home go to: the first one of their own city.</summary>
        string PlazaNear(string home) => InCityOf(home, "plaza")?[0] ?? Places.plaza;

        /// <summary>
        /// A place of a given type, on the preferred side of the map when there is one there. With <paramref name="near"/>
        /// (usually the home) a walkable choice stays in that place's city: nobody crosses to another town for lunch.
        /// </summary>
        string PickPlace(string type, bool preferOnMap, float hash, bool strict = false, string near = null)
        {
            var idx = Places;
            bool walkable = preferOnMap;
            if (!(preferOnMap ? idx.onMap : idx.offMap).TryGetValue(type, out var list) || list.Count == 0)
            {
                if (strict) return null;
                walkable = !preferOnMap;
                if (!(preferOnMap ? idx.offMap : idx.onMap).TryGetValue(type, out list) || list.Count == 0) return null;
            }
            if (walkable && CityOf(near) != null)
            {
                var local = InCityOf(near, type);
                if (local != null) list = local;
                else if (strict) return null;
            }
            return list[Math.Min(list.Count - 1, (int)(hash * list.Count))];
        }

        bool OpenDuring(string placeId, int start, int end)
        {
            var m = Meta(placeId);
            return m == null || (start >= m.open && end <= m.close);
        }

        static float H(long seed, long day, int k) => Rng.Hash01(seed, day * 64 + k);

        // ------------------------------------------------------------------ building blocks of a day

        /// <summary>Work shift of a character on a given day (minutes of the day). False on days off.</summary>
        public bool ShiftOn(CharacterState c, long day, out string placeId, out int start, out int end)
        {
            placeId = null; start = end = 0;
            if (c == null || c.job == null) return false;
            var biz = sim.GetBusiness(c.job.businessId);
            if (biz == null) return false;
            var meta = Meta(biz.placeId);
            int weekday=GameCalendar.Weekday(day);
            long roster=Rng.StableHash(c.id)&0x7fffffff;
            bool rotating=meta!=null && sim.content.places.TryGetValue(biz.placeId,out var place)
                && WeekendService.Contains(place.type);
            if((rotating ? (weekday+(int)(roster%7))%7 : weekday)>=5) return false;
            placeId=biz.placeId;
            start=c.job.partTime ? CareerSystem.PartStart :
                meta!=null && meta.earlyShift ? 420 : CareerSystem.FullStart;
            int length=c.job.partTime ? CareerSystem.ShiftEnd-CareerSystem.PartStart : 540;
            if(rotating)
            {
                int first=Math.Max(360,meta.open);
                int last=Math.Max(first,meta.close-length);
                start=c.job.partTime ? Math.Max(first,Math.Min(last,start)) :
                    first+(last-first)*(int)((roster/7)%3)/2;
                length=Math.Min(length,meta.close-start);
            }
            if(meta!=null && meta.close>meta.open)
            {
                start=Math.Max(start,meta.open);
                length=Math.Min(length,meta.close-start);
                if(length<=0) { placeId=null; return false; }
            }
            end=start+length;
            return true;
        }

        static readonly HashSet<string> WeekendService = new HashSet<string>
        {
            "supermarket","shop","restaurant","hospital","transport","pharmacy","bakery","delivery",
            "security","police","fire_station","gym","bar","cafe","pizzeria","convenience","gas_station",
            "cinema","mall","park","hotel","stadium","bus_terminal","airport","farm","beach","ice_cream",
            "pool_club","clothing_store","electronics_store","toy_store","museum","theater","nightclub"
        };

        public bool IsSick(CharacterState c, long day)
        {
            var m = c.mind;
            return m != null && m.sickFrom >= 0 && day >= m.sickFrom && day <= m.sickUntil;
        }

        bool GoesToSchool(CharacterState c, long day, int age) => age >= 6 && age < 18 && Places.school != null && sim.education.IsSchoolDay(day);

        bool OddJobDay(CharacterState c, long day, int age, long seed) =>
            c.informalIncome > 0 && c.job == null && !c.retired && age >= 16 && GameCalendar.Weekday(day) < 5
            && Places.oddJobs != null && H(seed, day, 7) < 0.55f;

        bool CourseTonight(CharacterState c, long day) =>
            c.education.InCourse && c != sim.Player && GameCalendar.Weekday(day) < 4 && Places.college != null;

        bool Frugal(CharacterState c)
        {
            string g = c.mind != null ? c.mind.goal : "";
            return g == NpcGoals.Save || g == NpcGoals.Move || g == NpcGoals.Retire;
        }

        /// <summary>Money the household set aside this week for eating out and small purchases.</summary>
        float Pocket(CharacterState c)
        {
            var h = sim.HouseholdOf(c);
            return h == null ? 0f : (float)h.pocket;
        }

        bool Weekend(long day) => GameCalendar.Weekday(day) >= 5;

        bool PlayerLivesIn(HouseholdState h) => h.memberIds.Contains(sim.state.playerId);

        bool PlayerDependsOn(HouseholdState h)
        {
            var p = sim.Player;
            return p != null && p.alive && p.householdId == h.id;
        }

        /// <summary>
        /// Weekend outing of a whole household, decided by a hash of (household, day) so every member agrees:
        /// lunch at a restaurant when the budget allows, otherwise an afternoon at the plaza.
        /// </summary>
        bool FamilyOuting(HouseholdState h, long day, out bool lunch, out string place)
        {
            lunch = false; place = null;
            if (h == null || GameCalendar.Weekday(day) < 5) return false;
            long hs = Rng.StableHash(h.id);
            if (Rng.Hash01(hs, day * 8 + 1) >= 0.22f) return false;
            bool onMap = IsOnMap(h.homePlaceId);
            if (Rng.Hash01(hs, day * 8 + 2) < 0.4f && h.pocket >= sim.economy.Price(Places.meal) * 1.5 * h.memberIds.Count && !PlayerDependsOn(h))
            {
                place = PickPlace("restaurant", onMap, Rng.Hash01(hs, day * 8 + 3), false, h.homePlaceId);
                if (place != null && OpenDuring(place, 12 * 60 + 15, 13 * 60 + 45)) { lunch = true; return true; }
            }
            // Only some families from other districts come all the way to the neighbourhood's plaza.
            if (!onMap && Rng.Hash01(hs, day * 8 + 4) >= 0.3f) return false;
            place = PlazaNear(h.homePlaceId);
            return place != null;
        }

        /// <summary>Free periods of the day in which an NPC could meet someone (bit mask of Slot*). 0 = not available.</summary>
        int FreeSlots(CharacterState c, long day, int age)
        {
            if (!c.alive || age < 6 || IsSick(c, day) || c.needs.happiness < SadMood) return 0;
            int slots;
            bool school = GoesToSchool(c, day, age);
            bool works = ShiftOn(c, day, out _, out int start, out _) && !(school && start < EducationSystem.ClassEnd);
            if (works) slots = start >= 12 * 60 && !school ? SlotMorning | SlotEvening : SlotEvening;
            else if (school) slots = age < 13 ? SlotAfternoon : SlotAfternoon | SlotEvening;
            else if (OddJobDay(c, day, age, Rng.StableHash(c.id))) slots = SlotEvening;
            else slots = age < 13 || age >= 65 ? SlotMorning | SlotAfternoon : SlotMorning | SlotAfternoon | SlotEvening;
            if (CourseTonight(c, day)) slots &= ~SlotEvening;
            if (Weekend(day) && FamilyOuting(sim.HouseholdOf(c), day, out bool lunch, out _) && !lunch) slots &= ~SlotAfternoon;
            return slots;
        }

        static long PairKey(CharacterState a, CharacterState b) => Rng.StableHash(a.id) ^ Rng.StableHash(b.id);

        /// <summary>Daily chance that two people who like each other get together.</summary>
        static float MeetChance(RelationKind kind, float affinity)
        {
            switch (kind)
            {
                case RelationKind.Friend: return 0.03f + affinity * 0.0006f;
                case RelationKind.BestFriend: return 0.15f;
                case RelationKind.Partner: return 0.25f;
                case RelationKind.Spouse: return 0.04f;
            }
            return 0f;
        }

        /// <summary>
        /// The person this NPC would most like to see today among those who are free at a common time.
        /// <paramref name="slots"/> returns the NPC's own free periods (-1 when nobody was even considered).
        /// </summary>
        CharacterState BestCompanion(CharacterState c, long day, int age, out int slots)
        {
            slots = -1;
            CharacterState best = null;
            float bestScore = 1f;
            long seed = Rng.StableHash(c.id);
            var rels = c.relationships;
            for (int i = 0; i < rels.Count; i++)
            {
                var r = rels[i];
                float p = MeetChance(r.kind, r.affinity);
                if (p <= 0) continue;
                // Cheapest test first: on most days the pair's hash says "not today".
                float score = Rng.Hash01(seed ^ Rng.StableHash(r.otherId), day) / p;
                if (score >= bestScore) continue;
                var o = sim.GetCharacter(r.otherId);
                if (o == null || o == sim.Player || !o.alive) continue;
                if (slots < 0)
                {
                    slots = FreeSlots(c, day, age);
                    if (slots == 0) return null;
                }
                if ((slots & FreeSlots(o, day, o.AgeYears(day))) == 0) continue;
                bestScore = score;
                best = o;
            }
            return best;
        }

        /// <summary>
        /// Two NPCs meet when each is the other's first choice for the day. Time and place come from a hash of the
        /// pair, so both sides compute exactly the same meeting without knowing each other's plan.
        /// </summary>
        bool Meeting(CharacterState c, long day, int age, out CharacterState other, out int slot, out int end, out string place, out NpcActivity activity, out float cost)
        {
            other = null; slot = 0; end = 0; place = null; activity = NpcActivity.Leisure; cost = 0;
            var o = BestCompanion(c, day, age, out int mine);
            if (o == null) return false;
            int otherAge = o.AgeYears(day);
            if (BestCompanion(o, day, otherAge, out int theirs) != c) return false;
            int common = mine & theirs;
            if (common <= 0) return false;

            long key = PairKey(c, o);
            bool minors = age < 16 || otherAge < 16;
            // Adults prefer the evening, children the afternoon; otherwise whatever both have free.
            float hs = Rng.Hash01(key, day * 4 + 1);
            if ((common & SlotEvening) != 0 && !minors && (hs < 0.6f || common == SlotEvening)) slot = SlotEvening;
            else if ((common & SlotAfternoon) != 0 && (hs < 0.8f || (common & SlotMorning) == 0)) slot = SlotAfternoon;
            else if ((common & SlotMorning) != 0) slot = SlotMorning;
            else slot = SlotEvening;
            int start = slot == SlotMorning ? MorningStart : slot == SlotAfternoon ? AfternoonStart : EveningStart;
            end = slot == SlotMorning ? MorningEnd : slot == SlotAfternoon ? AfternoonEnd : EveningEnd;

            bool cOn = IsOnMap(c.homePlaceId), oOn = IsOnMap(o.homePlaceId);
            bool around = cOn || oOn || AnchoredOnMap(c, day, age) || AnchoredOnMap(o, day, otherAge);
            float hp = Rng.Hash01(key, day * 4 + 2);
            float price = (float)sim.economy.Price(slot == SlotEvening ? Places.meal : Places.snack);
            if (!minors && hp < 0.3f && Pocket(c) >= price && Pocket(o) >= price)
            {
                string rest = PickPlace("restaurant", around, Rng.Hash01(key, day * 4 + 3), false, cOn ? c.homePlaceId : o.homePlaceId);
                if (rest != null && OpenDuring(rest, start, end)) { other = o; place = rest; activity = NpcActivity.EatOut; cost = price; return true; }
            }
            if (around && Places.plaza != null && hp < 0.65f)
            {
                other = o; place = PlazaNear(cOn ? c.homePlaceId : o.homePlaceId);
                activity = age < 13 && otherAge < 13 ? NpcActivity.Play : NpcActivity.Leisure;
                if (slot == SlotEvening) end = 20 * 60 + 30;
                return true;
            }
            // A visit: the one who lives in the neighbourhood hosts; otherwise the pair's hash decides.
            bool cHosts = cOn != oOn ? cOn : (Rng.Hash01(key, day * 4 + 3) < 0.5f) == (string.CompareOrdinal(c.id, o.id) < 0);
            other = o;
            place = cHosts ? c.homePlaceId : o.homePlaceId;
            activity = cHosts ? NpcActivity.Host : NpcActivity.Visit;
            return place != null;
        }

        /// <summary>True when the NPC is in the neighbourhood that day anyway (works or studies there).</summary>
        bool AnchoredOnMap(CharacterState c, long day, int age)
        {
            if (GoesToSchool(c, day, age)) return IsOnMap(Places.school);
            return ShiftOn(c, day, out string place, out _, out _) && IsOnMap(place);
        }

        void SleepTimes(CharacterState c, long day, int age, long seed, bool dutyDay, int firstDuty, out int wake, out int bed)
        {
            float j = H(seed, day, 0) - 0.5f;
            float dil = c.personality.diligence, ext = c.personality.extroversion;
            int weekday = GameCalendar.Weekday(day);
            int late = weekday == 4 || weekday == 5 ? 1 : 0;   // Friday and Saturday nights
            float w, b;
            if (age < 6) { w = 7 * 60 + j * 40; b = 20 * 60 + j * 30; }
            else if (age < 13) { w = (dutyDay ? 6 * 60 + 20 : 8 * 60) + j * 30 - dil * 20; b = 20 * 60 + 45 + j * 30 + late * 30; }
            else if (age < 18) { w = (dutyDay ? 6 * 60 + 15 : 9 * 60) + j * 40 - dil * 30; b = 22 * 60 + 10 + ext * 40 + j * 30 + late * 40; }
            else if (age < 62) { w = (dutyDay ? 6 * 60 + 25 : 7 * 60 + 45) + j * 40 - dil * 35 + ext * 10; b = 22 * 60 + 20 + ext * 50 - dil * 20 + j * 40 + late * 35; }
            else { w = 5 * 60 + 50 + j * 40 - dil * 20; b = 21 * 60 + 10 + ext * 30 + j * 30; }
            wake = (int)w;
            if (firstDuty > 0 && wake > firstDuty - 35) wake = firstDuty - 35;
            wake = Math.Max(4 * 60 + 30, Math.Min(10 * 60, wake));
            bed = Math.Max(19 * 60 + 30, Math.Min(23 * 60 + 50, (int)b));
        }

        // ------------------------------------------------------------------ the plan

        struct Block
        {
            public int start, end;
            public string place;
            public NpcActivity activity;
            public string with;
            public bool family;
            public float cost;
        }

        readonly Block[] blocks = new Block[10];
        int blockCount;
        readonly DayPlan scratchPlan = new DayPlan();

        /// <summary>Queues an outing. Blocks come in chronological order; appointments with other people win over solo plans.</summary>
        void Out(int start, int end, string place, NpcActivity activity, string with = null, bool family = false, float cost = 0)
        {
            if (place == null || end <= start) return;
            if (blockCount > 0 && start < blocks[blockCount - 1].end)
            {
                if (with == null && !family) return;
                blocks[blockCount - 1].end = start;
                if (blocks[blockCount - 1].end <= blocks[blockCount - 1].start) blockCount--;
            }
            if (blockCount >= blocks.Length) return;
            blocks[blockCount++] = new Block { start = start, end = end, place = place, activity = activity, with = with, family = family, cost = cost };
        }

        void Build(CharacterState c, long day, DayPlan plan)
        {
            plan.Reset(day);
            blockCount = 0;
            string home = c.homePlaceId ?? "";
            var visit=sim.legacy.VisitHome(c,day);
            if(visit!=null) home=visit;
            var annex=sim.development.Assignment(c);
            if(annex!=null && annex.design==0) home=annex.Id;
            int age = c.AgeYears(day);
            if (IsSick(c, day))
            {
                plan.wake = 7 * 60; plan.bed = 21 * 60;
                plan.Add(DayMinutes, home, NpcActivity.Sick);
                return;
            }

            var idx = Places;
            long seed = Rng.StableHash(c.id);
            int weekday = GameCalendar.Weekday(day);
            bool homeOnMap = IsOnMap(home);
            float ext = c.personality.extroversion, dil = c.personality.diligence;
            bool sad = age >= 6 && c.needs.happiness < SadMood;
            float frugal = Frugal(c) ? 0.4f : 1f;
            var household = sim.HouseholdOf(c);
            float pocket = household == null ? 0f : (float)household.pocket;
            float meal = (float)sim.economy.Price(idx.meal), snack = (float)sim.economy.Price(idx.snack);
            string plaza = PlazaNear(home);

            bool school = GoesToSchool(c, day, age);
            bool works = ShiftOn(c, day, out string workPlace, out int shiftStart, out int shiftEnd);
            if(works && annex!=null && annex.design!=0) workPlace=annex.Id;
            if (school && works && shiftStart < EducationSystem.ClassEnd) works = false;   // class comes first
            bool oddJob = !works && !school && OddJobDay(c, day, age, seed);
            bool workOnMap = works && IsOnMap(workPlace);

            int firstDuty = school ? EducationSystem.ClassStart - 10 : works ? shiftStart - 20 : oddJob ? 8 * 60 - 10 : -1;
            SleepTimes(c, day, age, seed, school || (works && shiftStart < 12 * 60) || oddJob, firstDuty, out int wake, out int bed);

            bool outingLunch = false;
            string outingPlace = null;
            bool outing = weekday >= 5 && FamilyOuting(household, day, out outingLunch, out outingPlace);
            bool meeting = Meeting(c, day, age, out var friend, out int meetSlot, out int meetEnd, out string meetPlace, out var meetActivity, out float meetCost);
            bool adultErrands = age >= 18 && (int)(Rng.Hash01(seed, (day / 7) * 16 + 5) * 7) == weekday;   // one market trip a week

            // ---------------- morning
            if (school) Out(EducationSystem.ClassStart - 3 - (int)(H(seed,day,42)*15), EducationSystem.ClassEnd, idx.school, NpcActivity.School);
            else if (oddJob) Out(8 * 60, 15 * 60, idx.oddJobs, NpcActivity.OddJob);
            else if ((!works || shiftStart >= 12 * 60) && age >= 6 && !sad)
            {
                if (age >= 58 && homeOnMap && plaza != null && c.needs.health >= 35 && H(seed, day, 10) < 0.25f + 0.45f * dil)
                    Out(Math.Max(wake + 20, 6 * 60 + 5), 7 * 60 + 30, plaza, NpcActivity.Walk);
                if (meeting && meetSlot == SlotMorning) Out(MorningStart, meetEnd, meetPlace, meetActivity, friend.id, false, meetCost);
                else if (age >= 18 && age < 65 && c.job == null && !c.retired && weekday < 5
                         && H(seed, day, 11) < 0.2f + 0.35f * dil + (c.mind != null && c.mind.goal == NpcGoals.Job ? 0.25f : 0f))
                {
                    var hiring = homeOnMap || H(seed, day, 19) < 0.6f ? InCityOf(home, "hiring") ?? idx.hiringOnMap : idx.hiringOffMap;
                    if (hiring.Count == 0) hiring = idx.hiringOnMap.Count > 0 ? idx.hiringOnMap : idx.hiringOffMap;
                    if (hiring.Count > 0) Out(9 * 60, 11 * 60 + 15, hiring[(int)(H(seed, day, 20) * hiring.Count) % hiring.Count], NpcActivity.JobHunt);
                }
                else if (adultErrands)
                {
                    string market = PickPlace("supermarket", true, H(seed, day, 21), false, home);
                    if (market != null && OpenDuring(market, 9 * 60 + 30, 10 * 60 + 30))
                        Out(9 * 60 + 30, 10 * 60 + 30, market, NpcActivity.Shopping, null, false, Affordable(pocket, (float)sim.economy.Price(BaseMarketExtra)));
                }
                else
                {
                    float r = H(seed, day, 12);
                    float pPlaza = age < 13 ? 0.3f + 0.3f * ext : age >= 60 ? 0.3f : 0.1f + 0.2f * ext;
                    string shop = age >= 16 && r < 0.05f ? PickPlace("shop", homeOnMap, H(seed, day, 22), false, home) : null;
                    if (shop != null && OpenDuring(shop, 10 * 60, 10 * 60 + 50))
                        Out(10 * 60, 10 * 60 + 50, shop, NpcActivity.Shopping, null, false, Affordable(pocket, (float)sim.economy.Price(BaseShopTrip) * frugal));
                    else if (homeOnMap && plaza != null && r < 0.05f + pPlaza)
                        Out(9 * 60 + 30, 11 * 60 + 30, plaza, age < 13 ? NpcActivity.Play : NpcActivity.Leisure);
                }
            }

            // ---------------- work, with a lunch break out when the pocket allows
            int homeworkStart = 13 * 60 + 30;
            if (works)
            {
                int arrive = Math.Max(Meta(workPlace)?.open ?? 0,shiftStart - 5 - (int)(dil * 12));
                if (shiftStart <= 11 * 60 && shiftEnd >= 14 * 60)
                {
                    int lunch = 11 * 60 + 30 + 30 * (int)(Rng.Hash01(seed, -3) * 3);   // staggered breaks keep the counters staffed
                    Out(arrive, lunch, workPlace, NpcActivity.Work);
                    string eat = null;
                    var workMeta = Meta(workPlace);
                    bool eatsAtWork = workMeta != null && workMeta.servesMeals;
                    if (!sad && !eatsAtWork && pocket >= meal && H(seed, day, 3) < (0.12f + 0.3f * ext) * frugal)
                    {
                        eat = PickPlace("restaurant", workOnMap, H(seed, day, 4), true, workPlace);
                        if (eat != null && !OpenDuring(eat, lunch, lunch + 60)) eat = null;
                    }
                    if (eat != null) Out(lunch, lunch + 60, eat, NpcActivity.EatOut, null, false, meal);
                    else Out(lunch, lunch + 60, workPlace, NpcActivity.WorkLunch);
                    Out(lunch + 60, shiftEnd, workPlace, NpcActivity.Work);
                }
                else Out(arrive, shiftEnd, workPlace, NpcActivity.Work);
            }
            else if (!oddJob)
            {
                // ---------------- midday for everyone else
                if (outing && outingLunch)
                    Out(12 * 60 + 15, 13 * 60 + 45, outingPlace, NpcActivity.EatOut, null, true, age < PayingAge ? 0f : meal * 1.5f);   // the grown-ups pay for the children
                else if (school && !sad)
                {
                    float r = H(seed, day, 13);
                    if (!homeOnMap && plaza != null && r < 0.3f)
                    {
                        // Children from other districts hang around a little before the bus home.
                        Out(EducationSystem.ClassEnd, 13 * 60 + 30, plaza, age < 13 ? NpcActivity.Play : NpcActivity.Leisure);
                        homeworkStart = 14 * 60;
                    }
                    else if (age >= 13 && pocket >= snack && r > 0.7f && r < 0.8f + 0.15f * ext)
                    {
                        string bar = PickPlace("restaurant", true, H(seed, day, 4), true, home);
                        if (bar != null && OpenDuring(bar, EducationSystem.ClassEnd, 12 * 60 + 50))
                            Out(EducationSystem.ClassEnd + 5, 12 * 60 + 50, bar, NpcActivity.EatOut, null, false, snack);
                    }
                }
            }

            // ---------------- afternoon
            if (school && !works) Out(homeworkStart, Math.Min(AfternoonStart, homeworkStart + 30 + (int)(dil * 60)), home, NpcActivity.Homework);
            if (!works && !oddJob)
            {
                if (outing && !outingLunch) Out(AfternoonStart, AfternoonEnd, outingPlace, age < 13 ? NpcActivity.Play : NpcActivity.Leisure, null, true);
                else if (meeting && meetSlot == SlotAfternoon) Out(AfternoonStart, meetEnd, meetPlace, meetActivity, friend.id, false, meetCost);
                else if (age >= 6 && !sad)
                {
                    float r = H(seed, day, 14);
                    if (age < 18)
                    {
                        if (homeOnMap && plaza != null && r < 0.3f + 0.4f * ext)
                            Out(AfternoonStart + (int)(H(seed, day, 15) * 30), AfternoonEnd - (age < 10 ? 15 : 0), plaza, age < 13 ? NpcActivity.Play : NpcActivity.Leisure);
                    }
                    else
                    {
                        float pPlaza = age >= 60 ? 0.45f : 0.12f + 0.22f * ext;
                        string shop = r < 0.06f ? PickPlace("shop", homeOnMap, H(seed, day, 22), false, home) : null;
                        if (shop != null && OpenDuring(shop, AfternoonStart, AfternoonStart + 50))
                            Out(AfternoonStart, AfternoonStart + 50, shop, NpcActivity.Shopping, null, false, Affordable(pocket, (float)sim.economy.Price(BaseShopTrip) * frugal));
                        else if (homeOnMap && plaza != null && r < 0.06f + pPlaza)
                            Out(AfternoonStart, 17 * 60 + 15, plaza, NpcActivity.Leisure);
                    }
                }
            }

            // ---------------- on the way home from work
            if (works && !sad)
            {
                float r = H(seed, day, 16);
                bool around = homeOnMap || workOnMap;
                int t0 = shiftEnd + 10;
                if (adultErrands)
                {
                    string market = PickPlace("supermarket", around, H(seed, day, 21), false, workPlace);
                    if (market != null && CityOf(market)==CityOf(workPlace) && OpenDuring(market, t0, t0 + 45))
                        Out(t0, t0 + 45, market, NpcActivity.Shopping, null, false, Affordable(pocket, (float)sim.economy.Price(BaseMarketExtra)));
                }
                else if (r < 0.04f)
                {
                    string shop = PickPlace("shop", around, H(seed, day, 22), false, workPlace);
                    if (shop != null && CityOf(shop)==CityOf(workPlace) && OpenDuring(shop, t0, t0 + 40))
                        Out(t0, t0 + 40, shop, NpcActivity.Shopping, null, false, Affordable(pocket, (float)sim.economy.Price(BaseShopTrip) * frugal));
                }
                else if (pocket >= snack && r < 0.04f + ((weekday == 4 ? 0.12f : 0.04f) + 0.1f * ext) * frugal)
                {
                    string bar = PickPlace("restaurant", workOnMap, H(seed, day, 4), true, workPlace);
                    if (bar != null && OpenDuring(bar, t0, t0 + 70)) Out(t0, t0 + 70, bar, NpcActivity.EatOut, null, false, snack);
                }
                else if (around && plaza != null && r > 0.6f && r < 0.68f + 0.2f * ext)
                    Out(t0 + 5, 18 * 60 + 30, plaza, NpcActivity.Leisure);
            }

            // ---------------- evening
            if (CourseTonight(c, day)) Out(EveningStart, 21 * 60 + 45, idx.college, NpcActivity.Course);
            else if (meeting && meetSlot == SlotEvening) Out(EveningStart, meetEnd, meetPlace, meetActivity, friend.id, false, meetCost);
            else if (!sad && age >= 14 && age < 65)
            {
                bool lateNight = weekday == 4 || weekday == 5;
                if (H(seed, day, 17) < (lateNight ? 0.08f + 0.14f * ext : 0.02f + 0.05f * ext) * frugal)
                {
                    string rest = age >= 16 && pocket >= meal ? PickPlace("restaurant", homeOnMap || workOnMap, H(seed, day, 18), false, homeOnMap ? home : workPlace) : null;
                    if (rest != null && OpenDuring(rest, 19 * 60 + 15, 20 * 60 + 45))
                        Out(19 * 60 + 15, 20 * 60 + 45, rest, NpcActivity.EatOut, null, false, meal);
                    else if (homeOnMap && plaza != null) Out(EveningStart, 20 * 60 + 15, plaza, NpcActivity.Leisure);
                }
            }

            // ---------------- stitch the day together: home between outings
            plan.wake = wake;
            plan.Add(wake, home, NpcActivity.Sleep);
            int cursor = wake;
            for (int i = 0; i < blockCount; i++)
            {
                var b = blocks[i];
                if (b.end <= cursor) continue;
                if (b.start > cursor)
                {
                    int gap = b.start - cursor;
                    bool wasOut = i > 0 && blocks[i - 1].place != home;
                    if (wasOut && gap <= 45)
                        plan.Add(b.start, blocks[i - 1].place, Linger(blocks[i - 1].activity), blocks[i - 1].with, blocks[i - 1].family);   // not worth going home in between
                    else if (wasOut && !homeOnMap && plaza != null && gap < 150 && IsOnMap(blocks[i - 1].place) && IsOnMap(b.place))
                        plan.Add(b.start, plaza, NpcActivity.Leisure);   // lives far away: waits around instead of taking the bus twice
                    else plan.Add(b.start, home, NpcActivity.Home);
                }
                plan.Add(b.end, b.place, b.activity, b.with, b.family, b.cost);
                cursor = b.end;
            }
            if (bed < cursor + 20) bed = cursor + 20;
            if (bed > DayMinutes) bed = DayMinutes;
            plan.bed = bed;
            plan.Add(bed, home, NpcActivity.Home);
            plan.Add(DayMinutes, home, NpcActivity.Sleep);
            // What was agreed with the player comes before the NPC's own plans for the day.
            sim.initiative.ApplyTo(c, day, plan);
            AddJourneys(plan,seed);
        }

        // A trip does not count as attendance at either end. Prefer leaving home
        // earlier and getting back later to preserve booked meetings and classes.
        void AddJourneys(DayPlan plan,long seed)
        {
            var list=plan.segments;
            for(int i=plan.count-1;i>0 && plan.count<list.Length;i--)
            {
                var a=list[i-1];
                var b=list[i];
                if(a.placeId==b.placeId || a.placeId==null || b.placeId==null) continue;
                bool regional=sim.world.DistrictOf(a.placeId)!=sim.world.DistrictOf(b.placeId);
                int duration=(regional?30:6)+(int)(H(seed,plan.day,i+80)*(regional?15:7));
                bool after=b.activity==NpcActivity.Home || b.activity==NpcActivity.Sleep ||
                    b.activity==NpcActivity.WorkLunch || a.activity==NpcActivity.School ||
                    (a.activity==NpcActivity.Work && b.activity!=NpcActivity.Work);
                int before=Math.Min(after?0:duration,a.end-a.start-1);
                int later=Math.Min(duration-before,b.end-b.start-1);
                before=Math.Min(duration-later,a.end-a.start-1);
                if(before+later==0) continue;
                // When lunch is followed by free time at the same location, give
                // back the minutes spent travelling before cutting the meal short.
                if(later>0 && b.activity==NpcActivity.EatOut && i+1<plan.count)
                {
                    ref var rest=ref list[i+1];
                    if(rest.activity==NpcActivity.Leisure && rest.placeId==b.placeId && rest.withId==null)
                    {
                        int recover=Math.Min(later,rest.end-rest.start-1);
                        rest.start+=recover;
                        list[i].end+=recover;
                    }
                }
                Array.Copy(list,i,list,i+1,plan.count-i);
                plan.count++;
                list[i-1].end-=before;
                list[i+1].start+=later;
                list[i]=new DaySegment {start=a.end-before,end=b.start+later,origin=a.placeId,
                    destination=b.placeId,activity=NpcActivity.Travel};
            }
        }

        static float Affordable(float pocket, float cost) => pocket >= cost ? cost : 0f;

        /// <summary>What staying a little longer at the same place looks like (nobody keeps eating for two hours).</summary>
        static NpcActivity Linger(NpcActivity a) => a == NpcActivity.Work || a == NpcActivity.EatOut || a == NpcActivity.Shopping ? NpcActivity.Leisure : a;

        // ------------------------------------------------------------------ queries (pure functions of state + clock)

        /// <summary>The whole day of an NPC. Allocates a new plan: meant for interface screens and tests, not for per-frame use.</summary>
        public DayPlan PlanFor(CharacterState c, long day)
        {
            var plan = new DayPlan();
            if (c == null) return plan;
            if (!c.alive) { plan.Reset(day); return plan; }
            Build(c, day, plan);
            return plan;
        }

        /// <summary>What the NPC is doing at a given moment (place, activity, company).</summary>
        public DaySegment SegmentAt(CharacterState c, long clock)
        {
            if (c == null || !c.alive) return default;
            Build(c, GameCalendar.DayIndex(clock), scratchPlan);
            return scratchPlan.segments[scratchPlan.IndexAt(GameCalendar.MinuteOfDay(clock))];
        }

        /// <summary>Place where an NPC is at a given moment, or null when outside the simulated region.</summary>
        public string PlaceAt(CharacterState c, long clock)
        {
            if (c == null || !c.alive) return null;
            return SegmentAt(c, clock).placeId;
        }

        public List<CharacterState> PeopleAt(string placeId, long clock)
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
                if (c != sim.Player && c.alive && PlaceAt(c, clock) == placeId) list.Add(c);
            return list;
        }

        /// <summary>Everybody's whereabouts in one pass (place id -> people there): use it instead of asking place by place.</summary>
        public Dictionary<string, List<CharacterState>> Whereabouts(long clock)
        {
            var map = new Dictionary<string, List<CharacterState>>();
            foreach (var c in sim.state.characters)
            {
                if (c == sim.Player || !c.alive) continue;
                string at = PlaceAt(c, clock);
                if (at == null) continue;
                if (!map.TryGetValue(at, out var list)) map[at] = list = new List<CharacterState>();
                list.Add(c);
            }
            return map;
        }

        public NpcActivity ActivityKindAt(CharacterState c, long clock) => SegmentAt(c, clock).activity;

        public bool IsAsleep(CharacterState c, long clock)
        {
            if (c == null || !c.alive) return false;
            var seg = SegmentAt(c, clock);
            if (seg.activity == NpcActivity.Sleep) return true;
            int m = GameCalendar.MinuteOfDay(clock);
            return seg.activity == NpcActivity.Sick && (m < 7 * 60 || m >= 21 * 60);
        }

        /// <summary>Who the NPC is with right now (the friend or partner they arranged to meet), or null.</summary>
        public CharacterState CompanionAt(CharacterState c, long clock)
        {
            if (c == null || !c.alive) return null;
            return sim.GetCharacter(SegmentAt(c, clock).withId);
        }

        /// <summary>What the NPC is doing there, for labels and idle behaviour.</summary>
        public string ActivityAt(CharacterState c, long clock)
        {
            if (c == null || !c.alive) return "";
            long day = GameCalendar.DayIndex(clock);
            int minute = GameCalendar.MinuteOfDay(clock);
            Build(c, day, scratchPlan);
            var seg = scratchPlan.segments[scratchPlan.IndexAt(minute)];
            int wake = scratchPlan.wake;
            if (seg.activity == NpcActivity.Travel) return "Em deslocamento";
            if (seg.placeId == null) return "";
            int age = c.AgeYears(day);
            var with = seg.withId != null ? sim.GetCharacter(seg.withId) : null;
            string company = with != null ? " com " + with.firstName : seg.family ? " com a família" : "";
            switch (seg.activity)
            {
                case NpcActivity.Sleep: return "Dormindo";
                case NpcActivity.Sick: return minute < 7 * 60 || minute >= 21 * 60 ? "Dormindo" : "De cama, doente";
                case NpcActivity.Homework: return "Fazendo a lição de casa";
                case NpcActivity.Work: return "Trabalhando";
                case NpcActivity.WorkLunch: return "Almoçando no trabalho";
                case NpcActivity.School: return "Estudando";
                case NpcActivity.Course: return "Na aula do curso";
                case NpcActivity.JobHunt: return "Procurando emprego";
                case NpcActivity.OddJob: return "Fazendo serviços avulsos";
                case NpcActivity.Shopping: return "Fazendo compras";
                case NpcActivity.Walk: return "Caminhando";
                case NpcActivity.Play: return "Brincando" + company;
                case NpcActivity.Visit: return with != null ? "Visitando " + with.firstName : "Fazendo uma visita";
                case NpcActivity.Host: return with != null ? "Recebendo " + with.firstName + " em casa" : "Recebendo visita";
                case NpcActivity.EatOut:
                    return (minute < 15 * 60 ? "Almoçando" : minute < 18 * 60 + 30 ? "Lanchando" : "Jantando fora") + company;
                case NpcActivity.Leisure:
                    if (company != "") return (age < 13 ? "Brincando" : "Passeando") + company;
                    if (age >= 60)
                    {
                        float r = H(Rng.StableHash(c.id), day, 30 + minute / 120);
                        return r < 0.4f ? "Conversando na praça" : r < 0.7f ? "Jogando dominó" : "Tomando sol";
                    }
                    return "Passeando";
            }
            // At home: the label follows the hour.
            if (minute < wake + 40) return "Tomando café da manhã";
            if (minute >= 12 * 60 && minute < 13 * 60) return "Almoçando";
            if (minute >= 19 * 60 && minute < 19 * 60 + 50) return "Jantando";
            if (age >= 6 && c.needs.happiness < SadMood) return "Em casa, sem ânimo";
            if (age < 13) return minute >= 18 * 60 ? "Vendo desenho" : "Brincando em casa";
            float v = H(Rng.StableHash(c.id), day, 40 + minute / 120);
            if (age >= 60 && minute >= 13 * 60 && minute < 14 * 60 + 30) return "Tirando um cochilo";
            if (minute >= 18 * 60) return v < 0.5f ? "Vendo TV" : v < 0.8f ? "Descansando" : "Em casa";
            if (age < 18) return v < 0.5f ? "No celular" : "Em casa";
            return v < 0.45f ? "Cuidando da casa" : v < 0.7f ? "Descansando" : "Em casa";
        }
    }
}
