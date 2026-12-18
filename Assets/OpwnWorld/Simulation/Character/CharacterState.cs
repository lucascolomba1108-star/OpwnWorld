using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public enum Gender { Female, Male }
    public enum LifeStage { Baby, Child, Teen, YoungAdult, Adult, Elder }
    public enum EducationLevel { None = 0, Fundamental = 1, Medio = 2, Superior = 3 }
    public enum RelationKind { Acquaintance, Friend, BestFriend, Classmate, Coworker, Boss, Mother, Father, Child, Sibling, Partner, Spouse, Rival, Neighbor }
    public enum WorkMode { Auto, Manual, Managerial }

    public class Needs
    {
        public float health = 90, energy = 85, satiety = 75, hygiene = 75, happiness = 65, stress = 15;

        public float Get(string key)
        {
            switch (key)
            {
                case "health": return health;
                case "energy": return energy;
                case "satiety": return satiety;
                case "hygiene": return hygiene;
                case "happiness": return happiness;
                case "stress": return stress;
            }
            return 0;
        }

        public void Add(string key, float delta)
        {
            switch (key)
            {
                case "health": health = MathUtil.Clamp100(health + delta); break;
                case "energy": energy = MathUtil.Clamp100(energy + delta); break;
                case "satiety": satiety = MathUtil.Clamp100(satiety + delta); break;
                case "hygiene": hygiene = MathUtil.Clamp100(hygiene + delta); break;
                case "happiness": happiness = MathUtil.Clamp100(happiness + delta); break;
                case "stress": stress = MathUtil.Clamp100(stress + delta); break;
            }
        }

        public static readonly string[] Keys = { "health", "energy", "satiety", "hygiene", "happiness", "stress" };
        public static string Label(string key)
        {
            switch (key)
            {
                case "health": return "Saúde";
                case "energy": return "Energia";
                case "satiety": return "Alimentação";
                case "hygiene": return "Higiene";
                case "happiness": return "Bem-estar";
                case "stress": return "Estresse";
            }
            return key;
        }
    }

    public class Attributes
    {
        public float intelligence = 30, communication = 30, charisma = 30, discipline = 30, creativity = 30, fitness = 30, reputation = 20;

        public static readonly string[] Keys = { "intelligence", "communication", "charisma", "discipline", "creativity", "fitness", "reputation" };

        public float Get(string key)
        {
            switch (key)
            {
                case "intelligence": return intelligence;
                case "communication": return communication;
                case "charisma": return charisma;
                case "discipline": return discipline;
                case "creativity": return creativity;
                case "fitness": return fitness;
                case "reputation": return reputation;
            }
            return 0;
        }

        /// <summary>Sets the raw value (no diminishing returns).</summary>
        public void Set(string key, float v)
        {
            v = MathUtil.Clamp100(v);
            switch (key)
            {
                case "intelligence": intelligence = v; break;
                case "communication": communication = v; break;
                case "charisma": charisma = v; break;
                case "discipline": discipline = v; break;
                case "creativity": creativity = v; break;
                case "fitness": fitness = v; break;
                case "reputation": reputation = v; break;
            }
        }

        /// <summary>Positive gains have diminishing returns as the attribute approaches 100.</summary>
        public void Add(string key, float delta)
        {
            float cur = Get(key);
            if (delta > 0) { float room = 1f - cur / 100f; delta *= Math.Max(0.02f, room * room); }
            Set(key, cur + delta);
        }

        public static string Label(string key)
        {
            switch (key)
            {
                case "intelligence": return "Inteligência";
                case "communication": return "Comunicação";
                case "charisma": return "Carisma";
                case "discipline": return "Disciplina";
                case "creativity": return "Criatividade";
                case "fitness": return "Condicionamento";
                case "reputation": return "Reputação";
            }
            return key;
        }
    }

    public class Appearance
    {
        public int skin, hair, hairStyle, shirt, pants;
        // Zero preserves the procedural choices of pre-editor saves.
        public int identity, bodyType, stature, eyes, faceShape, topStyle, bottomStyle, shoeStyle, fabric;
        public int eyewear, earrings, bag, freckles, beard;

        public Appearance Copy() => (Appearance)MemberwiseClone();
    }

    public class Personality
    {
        public float extroversion = 0.5f, ambition = 0.5f, kindness = 0.5f, diligence = 0.5f;
    }

    public class Relationship
    {
        public string otherId;
        public RelationKind kind;
        public float affinity = 30;
        public long lastDay;
        public int interactions;
        public List<string> history = new List<string>();
    }

    public class YearResult
    {
        public int year;
        public string stage;
        public int grade;
        public float finalGrade;
        public float attendance;
        public bool passed;
    }

    public class EducationRecord
    {
        public EducationLevel level = EducationLevel.None;
        /// <summary>Basic school stage: "" (not enrolled), "fundamental" or "medio".</summary>
        public string stage = "";
        public int grade;                 // school year within the stage (1-based)
        /// <summary>Current course (college, technical, adult education). Independent from basic school.</summary>
        public string courseId = "";
        public bool scholarship;
        public float courseMonthsDone;
        public int courseLatePayments;
        public float knowledge;           // accumulated since the last exam
        public int periodSchoolDays;      // school days since the last exam
        public int yearSchoolDays, yearAttended;
        public List<float> exams = new List<float>();
        public float lastFinalGrade = -1;
        public bool attendedToday, courseAttendedToday;
        public int weekAttended, weekSchoolDays;
        public List<string> completedCourses = new List<string>();
        public List<YearResult> transcript = new List<YearResult>();

        public bool InBasicSchool => stage != "";
        public bool InCourse => courseId != "";
    }

    public class JobState
    {
        public string professionId;
        public int level;
        public string businessId;
        public bool partTime;
        public bool apprentice;
        public bool intern;               // student of the course the profession asks for: half a day until the diploma
        public float performance = 50;
        public float monthsInLevel;
        public long startDay;
        public WorkMode mode = WorkMode.Auto;
        public int weekWorked, weekWorkdays, weekManual;
        public float minutesToday;
        public bool workedToday;
        public int warnings;
        public double lastPay;
        public float raise = 1f;          // personal salary multiplier from negotiated raises
        public string shift = "";         // id of a shift variant of the profession ("" = standard hours)
        public string path = "";          // preferred career track when the ladder forks ("" = main ladder)
        // The player's pay is nominal between yearly readjustments (see Career/PayReadjustment); 0 = not written yet (follows the wage index, as before).
        public double payIndex;           // wage index the pay was last written at
        public double payBase;            // salary * raise it was written for (a different one means the job changed under it)
        public double payRef, payPrices;  // wage and price indexes at the last readjustment, to tell how the year went
        public long payDay = -100000;
    }

    public class HistoryEntry
    {
        public long day;
        public string text;
    }

    /// <summary>Persistent state of any person in the world. The player and NPCs share the same structure.</summary>
    public class CharacterState
    {
        public string id;
        public string firstName, lastName;
        public Gender gender;
        public long birthDay;             // absolute day index (may be negative: born before the epoch)
        public bool alive = true;
        public long deathDay;
        public bool mobilityLoss;
        public long griefUntil;
        public string mourningFor = "";
        public Appearance appearance = new Appearance();
        public Personality personality = new Personality();
        public Needs needs = new Needs();
        public Attributes attr = new Attributes();
        public Dictionary<string, float> skills = new Dictionary<string, float>();
        public Dictionary<string, float> experience = new Dictionary<string, float>(); // months per profession (three per season worked)
        public EducationRecord education = new EducationRecord();
        public JobState job;
        public string householdId;
        public string accountId;
        public string homePlaceId;
        public List<Relationship> relationships = new List<Relationship>();
        public Dictionary<string, int> items = new Dictionary<string, int>();
        public List<HistoryEntry> history = new List<HistoryEntry>();
        public string goal = "";
        public string partnerId = "";
        public long partnerSince;
        public bool retired;
        public float informalIncome;      // weekly odd-job income at wage index 1 (NPCs)
        public NpcMind mind;              // NPCs only: goal, illness, memories of the player (see NPC/NpcState.cs)

        public string FullName => firstName + " " + lastName;

        public int AgeYears(long dayIndex) => (int)Math.Floor((dayIndex - birthDay) / (double)GameCalendar.DaysPerYear);

        public LifeStage Stage(long dayIndex) => StageForAge(AgeYears(dayIndex));

        public static LifeStage StageForAge(int age)
        {
            if (age < 6) return LifeStage.Baby;
            if (age < 12) return LifeStage.Child;
            if (age < 18) return LifeStage.Teen;
            if (age < 30) return LifeStage.YoungAdult;
            if (age < 60) return LifeStage.Adult;
            return LifeStage.Elder;
        }

        public static string StageLabel(LifeStage s)
        {
            switch (s)
            {
                case LifeStage.Baby: return "Bebê";
                case LifeStage.Child: return "Criança";
                case LifeStage.Teen: return "Adolescente";
                case LifeStage.YoungAdult: return "Jovem adulto";
                case LifeStage.Adult: return "Adulto";
                default: return "Idoso";
            }
        }

        public float Skill(string id) => id != null && skills.TryGetValue(id, out var v) ? v : 0f;

        public void AddSkill(string id, float delta)
        {
            if (string.IsNullOrEmpty(id)) return;
            float cur = Skill(id);
            if (delta > 0) delta *= Math.Max(0.1f, 1f - cur / 115f);
            skills[id] = MathUtil.Clamp100(cur + delta);
        }

        public float TotalExperience()
        {
            float t = 0;
            foreach (var kv in experience) t += kv.Value;
            return t;
        }

        public int ItemCount(string id) => items.TryGetValue(id, out var n) ? n : 0;
        public bool HasItem(string id) => ItemCount(id) > 0;

        public Relationship GetRelationship(string otherId)
        {
            for (int i = 0; i < relationships.Count; i++)
                if (relationships[i].otherId == otherId) return relationships[i];
            return null;
        }
    }
}
