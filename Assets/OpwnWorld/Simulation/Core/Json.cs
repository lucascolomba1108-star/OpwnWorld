using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Minimal reflection-based JSON serializer (public instance fields only).
    /// Engine-independent so the simulation can be saved/loaded and tested outside Unity.
    /// Supports: primitives, string, enum, List&lt;T&gt;, T[], Dictionary&lt;string,T&gt;, nested classes.
    /// </summary>
    public static class Json
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();

        static FieldInfo[] Fields(Type t)
        {
            lock (FieldCache)
            {
                if (FieldCache.TryGetValue(t, out var f)) return f;
                var list = new List<FieldInfo>();
                foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!fi.IsNotSerialized && !fi.IsInitOnly && !typeof(Delegate).IsAssignableFrom(fi.FieldType)) list.Add(fi);
                f = list.ToArray();
                FieldCache[t] = f;
                return f;
            }
        }

        static readonly Dictionary<Type, object[]> DefaultCache = new Dictionary<Type, object[]>();

        /// <summary>What each field of a freshly made object holds, or null for a type that cannot be made without arguments.</summary>
        static object[] Defaults(Type t, FieldInfo[] fields)
        {
            lock (DefaultCache)
            {
                if (DefaultCache.TryGetValue(t, out var d)) return d;
                d = null;
                if (t.IsValueType || t.GetConstructor(Type.EmptyTypes) != null)
                {
                    try
                    {
                        var fresh = Activator.CreateInstance(t);
                        d = new object[fields.Length];
                        for (int k = 0; k < fields.Length; k++) d[k] = fields[k].GetValue(fresh);
                    }
                    catch (Exception) { d = null; }
                }
                DefaultCache[t] = d;
                return d;
            }
        }

        static bool IsDefault(object v, object fresh)
        {
            if (fresh == null) return false;
            if (v is string || v is bool || v is int || v is long || v is float || v is double || v is Enum) return v.Equals(fresh);
            return v is ICollection c && c.Count == 0 && fresh is ICollection f && f.Count == 0;
        }

        // ---------------------------------------------------------------- write
        public static string Serialize(object o)
        {
            var sb = new StringBuilder(8192);
            Write(sb, o);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object o)
        {
            if (o == null) { sb.Append("null"); return; }
            switch (o)
            {
                case string s: WriteString(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case float f: sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("R", Inv)); return;
                case double d: sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : d.ToString("R", Inv)); return;
                case int i: sb.Append(i.ToString(Inv)); return;
                case long l: sb.Append(l.ToString(Inv)); return;
                case Enum e: WriteString(sb, e.ToString()); return;
            }
            if (o is IDictionary dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, Convert.ToString(kv.Key, Inv));
                    sb.Append(':');
                    Write(sb, kv.Value);
                }
                sb.Append('}');
                return;
            }
            if (o is IEnumerable en)
            {
                sb.Append('[');
                bool first = true;
                foreach (var item in en)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Write(sb, item);
                }
                sb.Append(']');
                return;
            }
            var type = o.GetType();
            if (type.IsPrimitive) { sb.Append(Convert.ToString(o, Inv)); return; }
            sb.Append('{');
            bool firstField = true;
            var fields = Fields(type);
            var defaults = Defaults(type, fields);
            for (int k = 0; k < fields.Length; k++)
            {
                var fi = fields[k];
                var v = fi.GetValue(o);
                if (v == null) continue;
                // A field that still holds what a new object starts with is left out: reading puts the same value back.
                if (defaults != null && IsDefault(v, defaults[k])) continue;
                if (!firstField) sb.Append(',');
                firstField = false;
                WriteString(sb, fi.Name);
                sb.Append(':');
                Write(sb, v);
            }
            sb.Append('}');
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------------------------------------------------------------- read
        public static T Deserialize<T>(string json) => (T)ConvertTo(Parse(json), typeof(T));

        /// <summary>Parses into a tree of Dictionary&lt;string,object&gt;, List&lt;object&gt;, string, double, long, bool, null.</summary>
        public static object Parse(string json)
        {
            int i = 0;
            var v = ParseValue(json, ref i);
            SkipWs(json, ref i);
            if (i != json.Length) throw new FormatException("JSON: trailing characters at " + i);
            return v;
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ' ' || c == '\n' || c == '\r' || c == '\t' || c == '﻿') i++;
                else break;
            }
        }

        static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON: unexpected end");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                SkipWs(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    SkipWs(s, ref i);
                    string key = ParseString(s, ref i);
                    SkipWs(s, ref i);
                    if (s[i] != ':') throw new FormatException("JSON: expected ':' at " + i);
                    i++;
                    d[key] = ParseValue(s, ref i);
                    SkipWs(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw new FormatException("JSON: expected ',' or '}' at " + i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                SkipWs(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(ParseValue(s, ref i));
                    SkipWs(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw new FormatException("JSON: expected ',' or ']' at " + i);
                }
            }
            if (c == '"') return ParseString(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int start = i;
            bool isFloat = false;
            while (i < s.Length)
            {
                char n = s[i];
                if ((n >= '0' && n <= '9') || n == '-' || n == '+') i++;
                else if (n == '.' || n == 'e' || n == 'E') { isFloat = true; i++; }
                else break;
            }
            if (i == start) throw new FormatException("JSON: unexpected '" + c + "' at " + i);
            string num = s.Substring(start, i - start);
            if (!isFloat && long.TryParse(num, NumberStyles.Integer, Inv, out long lv)) return lv;
            return double.Parse(num, NumberStyles.Float, Inv);
        }

        static string ParseString(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("JSON: expected string at " + i);
            i++;
            StringBuilder sb = null;
            int start = i;
            while (true)
            {
                if (i >= s.Length) throw new FormatException("JSON: unterminated string");
                char c = s[i];
                if (c == '"')
                {
                    string r = sb == null ? s.Substring(start, i - start) : sb.Append(s, start, i - start).ToString();
                    i++;
                    return r;
                }
                if (c == '\\')
                {
                    if (sb == null) sb = new StringBuilder();
                    sb.Append(s, start, i - start);
                    i++;
                    char e = s[i];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            sb.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber, Inv));
                            i += 4;
                            break;
                        default: sb.Append(e); break;
                    }
                    i++;
                    start = i;
                    continue;
                }
                i++;
            }
        }

        public static object ConvertTo(object node, Type t)
        {
            if (node == null) return t.IsValueType ? Activator.CreateInstance(t) : null;
            if (t == typeof(string)) return node as string ?? Convert.ToString(node, Inv);
            if (t == typeof(bool)) return node is bool b ? b : Convert.ToDouble(node, Inv) != 0;
            if (t == typeof(int)) return Convert.ToInt32(node, Inv);
            if (t == typeof(long)) return Convert.ToInt64(node, Inv);
            if (t == typeof(float)) return Convert.ToSingle(node, Inv);
            if (t == typeof(double)) return Convert.ToDouble(node, Inv);
            if (t == typeof(object)) return node;
            if (t.IsEnum)
            {
                if (node is string es) return Enum.Parse(t, es, true);
                return Enum.ToObject(t, Convert.ToInt32(node, Inv));
            }
            if (t.IsArray)
            {
                var src = (List<object>)node;
                var et = t.GetElementType();
                var arr = Array.CreateInstance(et, src.Count);
                for (int k = 0; k < src.Count; k++) arr.SetValue(ConvertTo(src[k], et), k);
                return arr;
            }
            if (typeof(IList).IsAssignableFrom(t) && t.IsGenericType)
            {
                var src = (List<object>)node;
                var et = t.GetGenericArguments()[0];
                var list = (IList)Activator.CreateInstance(t);
                foreach (var item in src) list.Add(ConvertTo(item, et));
                return list;
            }
            if (typeof(IDictionary).IsAssignableFrom(t) && t.IsGenericType)
            {
                var src = (Dictionary<string, object>)node;
                var vt = t.GetGenericArguments()[1];
                var dict = (IDictionary)Activator.CreateInstance(t);
                foreach (var kv in src) dict[kv.Key] = ConvertTo(kv.Value, vt);
                return dict;
            }
            if (node is Dictionary<string, object> obj)
            {
                var inst = Activator.CreateInstance(t);
                foreach (var fi in Fields(t))
                    if (obj.TryGetValue(fi.Name, out var v) && v != null)
                        fi.SetValue(inst, ConvertTo(v, fi.FieldType));
                return inst;
            }
            throw new FormatException("JSON: cannot convert " + node.GetType().Name + " to " + t.Name);
        }
    }
}
