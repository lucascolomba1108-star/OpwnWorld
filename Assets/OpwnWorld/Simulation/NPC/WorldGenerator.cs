using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Builds the initial society of a new game from content data: institutions, businesses, households and people.</summary>
    public static class WorldGenerator
    {
        public static void Populate(Simulation sim, NewGameOptions options)
        {
            var content = sim.content;
            var st = sim.state;
            var eco = sim.economy;

            st.economy.treasuryAccountId = eco.CreateAccount("treasury", "gov", "Tesouro", content.economy.treasuryStart).id;
            st.economy.worldAccountId = eco.CreateAccount("world", "world", "Economia externa", content.economy.worldStart).id;

            foreach (var place in content.placeList)
            {
                var type = content.placeTypes[place.type];
                if (type.jobs.Count > 0 || type.sells.Count > 0 || type.externalRevenue > 0 || type.publicFunded) sim.business.Create(place, type);
            }
            foreach (var b in st.businesses) sim.business.SeedProducts(b);

            long today = sim.Today;
            int npcIndex = 0;
            foreach (var hd in content.population.households)
            {
                var place = content.places[hd.home];
                var h = new HouseholdState { id = sim.NewId("hh"), name = hd.name, homePlaceId = hd.home, rent = place.rent, foodStock = hd.foodStock };
                h.accountId = eco.CreateAccount("household", h.id, hd.name, hd.balance).id;
                sim.Register(h);
                var members = new List<CharacterState>();
                var defs = new List<MemberDef>();
                foreach (var md in hd.members)
                {
                    bool isPlayer = md.role == "player";
                    var c = new CharacterState
                    {
                        id = isPlayer ? "player" : "npc_" + (++npcIndex),
                        firstName = md.first, lastName = md.last,
                        gender = (Gender)Enum.Parse(typeof(Gender), md.gender, true),
                        householdId = h.id, homePlaceId = hd.home,
                        personality = new Personality { extroversion = md.personality.extroversion, ambition = md.personality.ambition, kindness = md.personality.kindness, diligence = md.personality.diligence },
                        goal = md.goal, informalIncome = md.oddJobs
                    };
                    if (isPlayer)
                    {
                        c.gender = options.gender;
                        if (!string.IsNullOrEmpty(options.firstName)) c.firstName = options.firstName;
                        else c.firstName = sim.Rng.Pick(c.gender == Gender.Female ? content.population.femaleNames : content.population.maleNames);
                        st.playerId = c.id;
                        c.accountId = eco.CreateAccount("character", c.id, "Conta de " + c.firstName, 15).id;
                        c.education.stage = "fundamental";
                        c.education.grade = 1;
                        st.meta.locationPlaceId = hd.home;
                    }
                    else c.accountId = h.accountId;

                    // Birthday on the configured season/day, with the configured age today.
                    int year = GameCalendar.YearOf(today) - md.age;
                    long birth = GameCalendar.ToDayIndex(year, md.birthSeason, md.birthDay);
                    if ((today - birth) < (long)md.age * GameCalendar.DaysPerYear) birth -= GameCalendar.DaysPerYear;
                    c.birthDay = birth;

                    SeedAttributes(sim, c, md);
                    SeedAppearance(c, md.age);
                    sim.Register(c);
                    h.memberIds.Add(c.id);
                    members.Add(c);
                    defs.Add(md);

                    if (md.age >= 18)
                    {
                        c.education.level = EducationLevel.Medio;
                        if (md.profession != "")
                        {
                            var prof = content.professions[md.profession];
                            if (prof.RequiredLevel > c.education.level) c.education.level = prof.RequiredLevel;
                            if (prof.requiredCourse != "") c.education.completedCourses.Add(prof.requiredCourse);
                            var biz = sim.BusinessAt(md.workplace);
                            int level = Math.Min(md.level, prof.levels.Count - 1);
                            c.experience[prof.id] = prof.levels[level].minExperience + 6;
                            c.skills[prof.mainSkill] = Math.Max(prof.levels[level].minSkill + 8, 25);
                            if (prof.selfEmployed)
                            {
                                c.job = new JobState { professionId = prof.id, businessId = biz != null ? biz.id : "", startDay = today, performance = 60 };
                                if (biz != null) biz.ownerId = c.id;
                            }
                            else if (biz != null) sim.career.Hire(c, biz, prof, level, false, false);
                        }
                        else if (md.age >= 65) c.retired = true;
                    }
                }

                // Family ties inside the household.
                for (int i = 0; i < members.Count; i++)
                    for (int j = i + 1; j < members.Count; j++)
                        LinkFamily(sim, members[i], defs[i], members[j], defs[j]);
            }

            sim.npcs.SettleEmptyHomes(today);
            sim.npcs.SeedSociety(today);
        }

        static bool IsParent(MemberDef d) => d.role == "mother" || d.role == "father";
        static bool IsChild(MemberDef d) => d.role == "child" || d.role == "player";

        static void LinkFamily(Simulation sim, CharacterState a, MemberDef da, CharacterState b, MemberDef db)
        {
            if (IsParent(da) && IsParent(db))
            {
                sim.relationships.Link(a, b, RelationKind.Spouse, RelationKind.Spouse, 70);
                a.partnerId = b.id; b.partnerId = a.id;
                a.partnerSince = b.partnerSince = sim.Today - 9L * GameCalendar.DaysPerYear;
            }
            else if (IsParent(da) && IsChild(db))
                sim.relationships.Link(a, b, RelationKind.Child, da.role == "mother" ? RelationKind.Mother : RelationKind.Father, 68);
            else if (IsChild(da) && IsParent(db))
                sim.relationships.Link(a, b, db.role == "mother" ? RelationKind.Mother : RelationKind.Father, RelationKind.Child, 68);
            else if (IsChild(da) && IsChild(db))
                sim.relationships.Link(a, b, RelationKind.Sibling, RelationKind.Sibling, 60);
        }

        static void SeedAttributes(Simulation sim, CharacterState c, MemberDef md)
        {
            var rng = sim.Rng;
            // Children start low and grow through school and play; adults start around their life experience.
            float baseValue = md.age < 12 ? 16 + md.age * 1.2f : md.age < 18 ? 32 : 46;
            foreach (var k in Attributes.Keys)
            {
                float v = baseValue + rng.Noise(8);
                if (k == "reputation") v = md.age < 18 ? 20 : 35 + rng.Noise(8);
                if (md.attr.TryGetValue(k, out var o)) v = o;
                c.attr.Set(k, v);
            }
            if (md.personality.extroversion == 0.5f && md.personality.kindness == 0.5f && md.role != "player")
            {
                c.personality.extroversion = rng.Range(0.2f, 0.9f);
                c.personality.kindness = rng.Range(0.3f, 0.95f);
                c.personality.ambition = rng.Range(0.2f, 0.9f);
                c.personality.diligence = rng.Range(0.3f, 0.9f);
            }
        }

        public static void SeedAppearance(CharacterState c, int age)
        {
            long h = Rng.StableHash(c.id + c.firstName);
            c.appearance.skin = (int)(Rng.Hash01(h, 1) * 5);
            c.appearance.hair = (int)(Rng.Hash01(h, 2) * 5);
            c.appearance.hairStyle = (int)(Rng.Hash01(h, 3) * 3);
            c.appearance.shirt = (int)(Rng.Hash01(h, 4) * 8);
            c.appearance.pants = (int)(Rng.Hash01(h, 5) * 4);
        }
    }
}
