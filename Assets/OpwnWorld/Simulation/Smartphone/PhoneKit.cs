using System;
using System.Collections.Generic;
using System.Text;

namespace OpwnWorld.Sim
{
    /// <summary>Small helpers shared by the phone apps.</summary>
    public static class PhoneKit
    {
        /// <summary>A line from a pool, chosen from a seed alone (no random numbers are drawn, so the stream stays untouched).</summary>
        public static string Pick(string[] pool, string seedKey, long salt) =>
            pool[(int)(Rng.Hash01(Rng.StableHash(seedKey ?? ""), salt) * pool.Length) % pool.Length];

        /// <summary>
        /// A roll in [0,1) that depends only on a key, a day and a salt. What the phone does by itself every morning (who posts
        /// in a group, who is late) uses it instead of the shared generator: the daily life of the apps must not shift the
        /// random stream that the rest of the simulation reads, and a loaded game must roll the same numbers.
        /// </summary>
        public static float Roll(string key, long day, long salt = 0) => Rng.Hash01(Rng.StableHash(key ?? ""), day * 97 + salt);

        /// <summary>Appends to a list that must stay short: the oldest go first.</summary>
        public static void AddCapped<T>(List<T> list, T item, int cap)
        {
            list.Add(item);
            while (list.Count > cap) list.RemoveAt(0);
        }

        public static string Join(List<string> parts) => parts == null || parts.Count == 0 ? "" : string.Join(", ", parts);

        /// <summary>Message of an action followed by what it changed (money, needs...), as the other menus do.</summary>
        public static string WithDeltas(ActionResult r) =>
            r.deltas != null && r.deltas.Count > 0 ? r.message + " (" + string.Join(", ", r.deltas) + ")" : r.message;

        /// <summary>Days until the next birthday of a person (0 = today).</summary>
        public static int DaysToBirthday(CharacterState c, long day)
        {
            long since = ((day - c.birthDay) % GameCalendar.DaysPerYear + GameCalendar.DaysPerYear) % GameCalendar.DaysPerYear;
            return since == 0 ? 0 : (int)(GameCalendar.DaysPerYear - since);
        }

        public static string Pt(float v, string format = "0.0") => v.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
