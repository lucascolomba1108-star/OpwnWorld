using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What an NPC is doing during a stretch of the day. The label shown to the player is derived from it.</summary>
    public enum NpcActivity
    {
        Sleep, Home, Homework, Sick,
        Work, WorkLunch, School, Course, JobHunt, OddJob,
        EatOut, Shopping, Leisure, Walk, Play, Visit, Host, Travel
    }

    /// <summary>How an NPC feels about the player, from open hostility to closeness.</summary>
    public enum NpcAttitude { Hostile, Cold, Neutral, Warm, Close }

    /// <summary>What an NPC does when the player comes near.</summary>
    public enum NpcReaction { Ignore, Avoid, Greet, Approach }

    /// <summary>Goal ids. A goal steers the monthly decisions of an NPC (job seeking, courses, saving, moving, retiring).</summary>
    public static class NpcGoals
    {
        public const string School = "escola";      // children: grow up and finish school
        public const string Job = "emprego";        // find work
        public const string Study = "estudar";      // take a course / graduate
        public const string Career = "carreira";    // promotion or a better job
        public const string Family = "familia";     // find a partner, marry, have children
        public const string Save = "poupar";        // save for something for the home
        public const string Move = "mudar";         // move into a house of the neighbourhood
        public const string Retire = "aposentar";   // build a cushion and retire
        public const string Enjoy = "viver";        // retired life: friends, plaza, family
    }

    /// <summary>Something the player did that the NPC still remembers.</summary>
    public class NpcMemory
    {
        public long day;
        public string text;
        /// <summary>Positive = good memory, negative = grudge. Roughly the affinity change it caused.</summary>
        public float impact;
    }

    /// <summary>
    /// Inner life of an NPC beyond what every character has: the current goal, pending mood swings, illness and
    /// what they remember about the player. Mood and health themselves live in <see cref="CharacterState.needs"/>
    /// (happiness, health), and NPC–NPC friendships and rivalries in <see cref="CharacterState.relationships"/>.
    /// </summary>
    public class NpcMind
    {
        public string goal = "";
        public long goalSince;
        /// <summary>Reference value captured when the goal started (job level, family stage...).</summary>
        public float goalMark;
        /// <summary>Item the household is saving for (goal "poupar").</summary>
        public string goalItem = "";
        public string lastGoal = "";
        public int achieved;
        /// <summary>Mood change waiting to be applied at the next dawn, so a day's plan never changes halfway.</summary>
        public float moodPending;
        /// <summary>First and last day (inclusive) of the current illness; -1 = healthy.</summary>
        public long sickFrom = -1, sickUntil = -1;
        /// <summary>Failed college entrance exams so far, and the day of the next attempt (a year of cramming in between).</summary>
        public int examTries;
        public long examDay;
        /// <summary>Last day a social novelty about this NPC reached the player (keeps the phone quiet).</summary>
        public long lastNewsDay = -100000;
        public List<NpcMemory> memories = new List<NpcMemory>();
        /// <summary>How hurt the NPC is with the player (0 = not at all; see BondSystem for the levels), since when and why.</summary>
        public float grudge;
        public long grudgeDay;
        public string grudgeText = "";
        /// <summary>The NPC already told their friends about this grudge.</summary>
        public bool gossiped;
        /// <summary>Last day the NPC spoke well of the player around (once a year at most).</summary>
        public long praiseDay = -100000;
        /// <summary>What the person loves and dislikes at this stage of life: "a:like,like,dislike" (see BondSystem).</summary>
        public string tastes = "";
    }

    /// <summary>World-level bookkeeping of the NPC system.</summary>
    public class NpcWorldState
    {
        /// <summary>Last day whose paid outings (lunches, shopping) were charged to the households.</summary>
        public long settledDay = -1;
    }

    /// <summary>One stretch of an NPC's day: [start, end) in minutes of the day, at a single place.</summary>
    public struct DaySegment
    {
        public int start, end;
        public string placeId;
        public NpcActivity activity;
        public string origin, destination;
        /// <summary>Who they are with (friend, partner), or null.</summary>
        public string withId;
        /// <summary>True for household outings (the whole family goes together).</summary>
        public bool family;
        /// <summary>What the outing costs the household, already at current prices (0 = free).</summary>
        public float cost;
    }

    /// <summary>The whole day of an NPC as contiguous segments covering 00:00–24:00. Derived, never saved.</summary>
    public sealed class DayPlan
    {
        public const int MaxSegments = 48;
        public long day;
        public int wake, bed;
        public int count;
        public readonly DaySegment[] segments = new DaySegment[MaxSegments];

        public void Reset(long day)
        {
            this.day = day;
            count = 0;
            wake = 0;
            bed = GameCalendar.MinutesPerDay;
        }

        int Cursor => count == 0 ? 0 : segments[count - 1].end;

        /// <summary>Appends a segment from the end of the previous one until <paramref name="end"/>.</summary>
        public void Add(int end, string placeId, NpcActivity activity, string withId = null, bool family = false, float cost = 0)
        {
            int start = Cursor;
            if (end > GameCalendar.MinutesPerDay) end = GameCalendar.MinutesPerDay;
            if (end <= start) return;
            if (count > 0)
            {
                // Same thing as before: just extend it.
                ref var last = ref segments[count - 1];
                if (last.placeId == placeId && last.activity == activity && last.withId == withId && last.family == family && last.cost == 0 && cost == 0)
                {
                    last.end = end;
                    return;
                }
            }
            if (count >= MaxSegments) { segments[count - 1].end = end; return; }
            segments[count++] = new DaySegment { start = start, end = end, placeId = placeId, activity = activity, withId = withId, family = family, cost = cost };
        }

        /// <summary>
        /// Replaces whatever was planned between <paramref name="start"/> and <paramref name="end"/> with one segment
        /// (an appointment that came up after the day was planned). What was before and after stays as it was.
        /// </summary>
        public void Carve(int start, int end, string placeId, NpcActivity activity, string withId = null)
        {
            if (start < 0) start = 0;
            if (end > GameCalendar.MinutesPerDay) end = GameCalendar.MinutesPerDay;
            if (end <= start || count == 0) return;
            var old = new DaySegment[count];
            Array.Copy(segments, old, count);
            int n = count;
            count = 0;
            bool placed = false;
            for (int i = 0; i < n; i++)
            {
                var s = old[i];
                if (s.end <= start || s.start >= end) { Push(s); continue; }
                if (s.start < start) { var head = s; head.end = start; Push(head); }
                if (!placed) { placed = true; Push(new DaySegment { start = start, end = end, placeId = placeId, activity = activity, withId = withId }); }
                if (s.end > end) { var tail = s; tail.start = end; Push(tail); }
            }
            if (bed > start && bed < end) bed = end;
            if (wake > start && wake < end) wake = start;
        }

        void Push(DaySegment s)
        {
            if (count >= MaxSegments) { segments[count - 1].end = s.end; return; }
            segments[count++] = s;
        }

        public int IndexAt(int minuteOfDay)
        {
            for (int i = 0; i < count; i++)
                if (minuteOfDay < segments[i].end) return i;
            return count - 1;
        }
    }
}
