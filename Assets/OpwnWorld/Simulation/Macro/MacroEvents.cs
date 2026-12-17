using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// World news. Some come up by themselves, a few a month; each one changes numbers of the economy for a while and may
    /// set off others days later (a drought, then dearer food, then a central bank under pressure). Every one of them is a
    /// headline on the phone.
    /// </summary>
    public partial class MacroSystem
    {
        /// <summary>What a piece of news can change. A key ending in ":" takes a name after it; "{country}" stands for the country of the news.</summary>
        public static readonly string[] EffectKeys = { "sentiment", "growth", "inflation", "fx", "rate", "world.growth", "tariff" };
        public static readonly string[] EffectPrefixes = { "commodity:", "group:", "sector:", "fx:", "c.growth:", "c.inflation:", "c.rate:" };
        /// <summary>What a piece of news can ask of the moment. "level:" and "group:" take a name after them.</summary>
        public static readonly string[] ConditionKeys = { "inflation", "rate", "realRate", "growth", "phase", "unemployment", "fx", "fxMove", "index", "indexMove", "competitiveness" };

        WorldEventFile Wx => sim.content.worldEvents;

        public WorldEventDef WorldEvent(string id) { foreach (var e in Wx.events) if (e.id == id) return e; return null; }

        /// <summary>The number a condition looks at.</summary>
        public float Measure(string key)
        {
            Ensure();
            switch (key)
            {
                case "inflation": return Eco.inflation;
                case "rate": return Eco.interestRate;
                case "realRate": return RealRate;
                case "growth": return Eco.growth;
                case "phase": return Eco.phase;
                case "unemployment": return Eco.unemployment;
                case "fx": return (float)S.fxIndex;
                case "fxMove": return (float)(S.fxIndex / Math.Max(0.01, S.fxSeasonAgo) - 1.0);
                case "competitiveness": return Competitiveness;
                case "index": return IndexLevel;
                case "indexMove": return IndexMove(7);
            }
            if (key.StartsWith("level:")) return Level(key.Substring(6));
            if (key.StartsWith("group:")) return Group(key.Substring(6));
            return 0f;
        }

        public bool Holds(WorldEventDef ev)
        {
            foreach (var c in ev.conditions)
            {
                float v = Measure(c.key);
                if (v < c.min || v > c.max) return false;
            }
            return true;
        }

        string PickCountry(WorldEventDef ev, long day)
        {
            string want = ev.country ?? "";
            if (want == "" || Country(want) != null) return want;
            CountryDef best = null;
            if (want.StartsWith("@export:"))
            {
                string what = want.Substring(8);
                foreach (var c in M.countries) if (c.exports.Contains(what) && (best == null || c.weight > best.weight)) best = c;
            }
            if (best == null)
            {
                // Any of them, the bigger partners more often.
                float total = 0;
                foreach (var c in M.countries) total += c.weight;
                float roll = Rng.Hash01(day, Rng.StableHash("country:" + ev.id)) * total;
                foreach (var c in M.countries) { best = c; roll -= c.weight; if (roll <= 0) break; }
            }
            return best != null ? best.id : "";
        }

        string Fill(string text, string country)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text ?? "";
            var c = Country(country);
            return text.Replace("{country}", c != null ? c.name : "um país vizinho").Replace("{currency}", c != null ? c.currency : "moeda")
                       .Replace("{index}", M.indexName);
        }

        /// <summary>The news breaks: its effects start, the headline goes out, and what may follow is put on the calendar.</summary>
        public void Fire(WorldEventDef ev, string country, long day)
        {
            Ensure();
            S.lastFired[ev.id] = day;
            foreach (var e in ev.effects) Push(e.key.Replace("{country}", country ?? ""), e.value, e.days);
            string title = Fill(ev.title, country), text = Fill(ev.text, country);
            string impact = Impact(ev, country);
            if (impact != "") text += " O que muda: " + impact + ".";
            sim.phone.AddNews(title, text, country != null && country != "" ? "mundo" : "economia");
            if (ev.important) sim.Log(LogKind.Economy, title + ". " + text, false);
            foreach (var next in ev.chain)
            {
                long salt = Rng.StableHash(ev.id + ">" + next.id);
                if (Rng.Hash01(day, salt) >= next.chance) continue;
                if (S.queue.Exists(q => q.id == next.id)) continue;
                int span = Math.Max(0, next.afterMax - next.afterMin);
                int wait = next.afterMin + (int)Math.Min(span, Math.Floor(Rng.Hash01(day, salt + 13) * (span + 1)));
                S.queue.Add(new QueuedWorldEvent { id = next.id, country = country ?? "", dueDay = day + Math.Max(1, wait) });
            }
        }

        /// <summary>What a piece of news changes, in a line the reader of the headline can act on.</summary>
        public string Impact(WorldEventDef ev, string country)
        {
            var parts = new List<string>();
            foreach (var e in ev.effects)
            {
                bool up = e.value > 0;
                string key = e.key.Replace("{country}", country ?? "");
                string name = key.IndexOf(':') >= 0 ? key.Substring(key.IndexOf(':') + 1) : "";
                string line = "";
                if (key == "sentiment") line = up ? "bolsa em alta" : "bolsa em baixa";
                else if (key == "growth") line = up ? "economia mais aquecida" : "economia mais fraca";
                else if (key == "inflation") line = up ? "inflação maior" : "inflação menor";
                else if (key == "fx") line = up ? "moeda daqui mais fraca" : "moeda daqui mais forte";
                else if (key == "rate") line = up ? "pressão por juros mais altos aqui" : "espaço para juros menores aqui";
                else if (key == "world.growth") line = up ? "mundo crescendo mais" : "mundo crescendo menos";
                else if (key == "tariff") line = up ? "comércio com mais barreiras" : "comércio com menos barreiras";
                else if (key.StartsWith("commodity:")) line = ExportName(name) + (up ? " em alta" : " em baixa");
                else if (key.StartsWith("group:")) line = "preço de " + ExportName(name) + (up ? " sobe aqui" : " cai aqui");
                else if (key.StartsWith("sector:")) line = "ações e vendas de " + SectorName(name).ToLowerInvariant() + (up ? " sobem" : " caem");
                else if (key.StartsWith("fx:")) { var c = Country(name); if (c != null) line = c.currency + (up ? " mais fraco" : " mais forte"); }
                else if (key.StartsWith("c.rate:")) { var c = Country(name); if (c != null) line = "juros de " + c.name + (up ? " para cima" : " para baixo"); }
                else if (key.StartsWith("c.growth:")) { var c = Country(name); if (c != null) line = c.name + (up ? " cresce mais" : " cresce menos"); }
                if (line != "" && !parts.Contains(line)) parts.Add(line);
                if (parts.Count >= 4) break;
            }
            return string.Join("; ", parts.ToArray());
        }

        bool Rested(WorldEventDef ev, long day) => !S.lastFired.TryGetValue(ev.id, out long last) || day - last >= ev.cooldownDays;

        void WorldDay(long day)
        {
            if (Wx.events.Count == 0) return;
            // What earlier news set off comes first.
            for (int i = 0; i < S.queue.Count; i++)
            {
                var q = S.queue[i];
                if (q.dueDay > day) continue;
                S.queue.RemoveAt(i--);
                var ev = WorldEvent(q.id);
                if (ev != null && Holds(ev)) Fire(ev, q.country != "" ? q.country : PickCountry(ev, day), day);
            }
            if (Rng.Hash01(day, 9401) >= M.dailyEventChance) return;
            WorldEventDef pick = null;
            float total = 0;
            var pool = new List<WorldEventDef>();
            foreach (var ev in Wx.events)
            {
                if (ev.weight <= 0 || !Rested(ev, day) || !Holds(ev) || S.queue.Exists(q => q.id == ev.id)) continue;
                pool.Add(ev); total += ev.weight;
            }
            if (pool.Count == 0) return;
            float roll = Rng.Hash01(day, 9402) * total;
            foreach (var ev in pool) { pick = ev; roll -= ev.weight; if (roll <= 0) break; }
            Fire(pick, PickCountry(pick, day), day);
        }

        /// <summary>Checks the two content files against each other. Returns what is wrong, or "".</summary>
        public static string Validate(MacroFile m, WorldEventFile w, Func<string, bool> placeType)
        {
            var seen = new HashSet<string>();
            foreach (var c in m.countries)
            {
                if (string.IsNullOrEmpty(c.id) || !seen.Add("c:" + c.id)) return "macro.json: country '" + c.id + "' is missing an id or defined twice";
                if (c.fx <= 0 || c.weight <= 0 || c.currency == "") return "macro.json: country '" + c.id + "' needs a currency, a price for it and a share of the trade";
            }
            foreach (var g in m.groups)
                if (g.commodity != "" && !m.commodities.Exists(x => x.id == g.commodity)) return "macro.json: group '" + g.id + "' uses unknown commodity '" + g.commodity + "'";
            foreach (var kv in m.exposure)
            {
                if (!placeType(kv.Key)) return "macro.json: exposure of unknown place type '" + kv.Key + "'";
                if (kv.Value.sector != "" && !m.sectors.Exists(s => s.id == kv.Value.sector)) return "macro.json: place type '" + kv.Key + "' is of unknown sector '" + kv.Value.sector + "'";
            }
            foreach (var c in m.companies)
            {
                if (string.IsNullOrEmpty(c.id) || !seen.Add("s:" + c.id)) return "macro.json: company '" + c.id + "' is missing an id or defined twice";
                if (c.price <= 0 || !m.sectors.Exists(s => s.id == c.sector)) return "macro.json: company '" + c.id + "' needs a price and a known sector";
            }
            foreach (var ev in w.events)
            {
                if (string.IsNullOrEmpty(ev.id) || !seen.Add("e:" + ev.id)) return "world_events.json: event '" + ev.id + "' is missing an id or defined twice";
                if (ev.title == "" || ev.text == "") return "world_events.json: event '" + ev.id + "' needs a headline and a text";
                string where = ev.country ?? "";
                if (where != "" && where != "@any" && !where.StartsWith("@export:") && !m.countries.Exists(c => c.id == where)) return "world_events.json: event '" + ev.id + "' names unknown country '" + where + "'";
                foreach (var e in ev.effects)
                {
                    string err = CheckEffectKey(m, e.key, where != "");
                    if (err != "") return "world_events.json: event '" + ev.id + "': " + err;
                }
                foreach (var c in ev.conditions)
                    if (Array.IndexOf(ConditionKeys, c.key) < 0 && !c.key.StartsWith("level:") && !(c.key.StartsWith("group:") && m.groups.Exists(g => g.id == c.key.Substring(6))))
                        return "world_events.json: event '" + ev.id + "' asks for unknown '" + c.key + "'";
            }
            foreach (var ev in w.events)
                foreach (var next in ev.chain)
                    if (!w.events.Exists(x => x.id == next.id)) return "world_events.json: event '" + ev.id + "' sets off unknown event '" + next.id + "'";
            return "";
        }

        static string CheckEffectKey(MacroFile m, string key, bool hasCountry)
        {
            if (Array.IndexOf(EffectKeys, key) >= 0) return "";
            foreach (string prefix in EffectPrefixes)
            {
                if (!key.StartsWith(prefix)) continue;
                string name = key.Substring(prefix.Length);
                bool country = prefix == "fx:" || prefix == "c.growth:" || prefix == "c.inflation:" || prefix == "c.rate:";
                if (country) return name == "{country}" ? (hasCountry ? "" : "'" + key + "' needs a country") : m.countries.Exists(c => c.id == name) ? "" : "unknown country in '" + key + "'";
                if (prefix == "commodity:") return m.commodities.Exists(c => c.id == name) ? "" : "unknown commodity in '" + key + "'";
                if (prefix == "group:") return m.groups.Exists(g => g.id == name) ? "" : "unknown group in '" + key + "'";
                return m.sectors.Exists(s => s.id == name) ? "" : "unknown sector in '" + key + "'";
            }
            return "unknown effect '" + key + "'";
        }
    }
}
