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
    ///
    /// Reading goes straight from the text into the objects asked for, with no tree in between: the game reads a few
    /// megabytes of content every time it opens, and a save of the same size, on phones with little memory.
    /// </summary>
    public static class Json
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        enum Kind { String, Bool, Int, Long, Float, Double, Any, Enum, Array, List, Dictionary, Object }

        /// <summary>Everything reflection has to say about one type, asked once.</summary>
        sealed class Shape
        {
            public Kind kind;
            public Type type;
            public Type element;                           // of an array or a list, or the value of a dictionary
            public FieldInfo[] fields;
            public string[] labels;                        // "name": of each field, ready to write
            public object[] defaults;                      // what each field of a fresh object holds, or null
            public Dictionary<string, FieldInfo> byName;
            public Dictionary<string, object> enumValues;  // names already read
        }

        static readonly Dictionary<Type, Shape> Shapes = new Dictionary<Type, Shape>();
        static readonly Dictionary<Enum, string> EnumNames = new Dictionary<Enum, string>();

        static Shape ShapeOf(Type t)
        {
            lock (Shapes)
            {
                if (Shapes.TryGetValue(t, out var s)) return s;
                s = new Shape { type = t };
                if (t == typeof(string)) s.kind = Kind.String;
                else if (t == typeof(bool)) s.kind = Kind.Bool;
                else if (t == typeof(int)) s.kind = Kind.Int;
                else if (t == typeof(long)) s.kind = Kind.Long;
                else if (t == typeof(float)) s.kind = Kind.Float;
                else if (t == typeof(double)) s.kind = Kind.Double;
                else if (t == typeof(object)) s.kind = Kind.Any;
                else if (t.IsEnum) { s.kind = Kind.Enum; s.enumValues = new Dictionary<string, object>(); }
                else if (t.IsArray) { s.kind = Kind.Array; s.element = t.GetElementType(); }
                else if (typeof(IList).IsAssignableFrom(t) && t.IsGenericType) { s.kind = Kind.List; s.element = t.GetGenericArguments()[0]; }
                else if (typeof(IDictionary).IsAssignableFrom(t) && t.IsGenericType) { s.kind = Kind.Dictionary; s.element = t.GetGenericArguments()[1]; }
                else
                {
                    s.kind = Kind.Object;
                    var list = new List<FieldInfo>();
                    foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (!fi.IsNotSerialized && !fi.IsInitOnly && !typeof(Delegate).IsAssignableFrom(fi.FieldType)) list.Add(fi);
                    s.fields = list.ToArray();
                    s.labels = new string[s.fields.Length];
                    s.byName = new Dictionary<string, FieldInfo>(s.fields.Length);
                    for (int k = 0; k < s.fields.Length; k++)
                    {
                        var sb = new StringBuilder();
                        WriteString(sb, s.fields[k].Name);
                        s.labels[k] = sb.Append(':').ToString();
                        s.byName[s.fields[k].Name] = s.fields[k];
                    }
                    // What each field of a freshly made object holds, or nothing for a type that cannot be made without arguments.
                    if (t.IsValueType || t.GetConstructor(Type.EmptyTypes) != null)
                    {
                        try
                        {
                            var fresh = Activator.CreateInstance(t);
                            s.defaults = new object[s.fields.Length];
                            for (int k = 0; k < s.fields.Length; k++) s.defaults[k] = s.fields[k].GetValue(fresh);
                        }
                        catch (Exception) { s.defaults = null; }
                    }
                }
                Shapes[t] = s;
                return s;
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
            var sb = new StringBuilder(1 << 16);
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
                case float f: WriteFloat(sb, f); return;
                case double d: WriteDouble(sb, d); return;
                case int i: WriteLong(sb, i); return;
                case long l: WriteLong(sb, l); return;
                case Enum e: WriteString(sb, NameOf(e)); return;

                // The collections a save is mostly made of, written without boxing each entry.
                case Dictionary<string, float> df:
                    sb.Append('{');
                    { bool first = true; foreach (var kv in df) { if (!first) sb.Append(','); first = false; WriteString(sb, kv.Key); sb.Append(':'); WriteFloat(sb, kv.Value); } }
                    sb.Append('}');
                    return;
                case Dictionary<string, int> di:
                    sb.Append('{');
                    { bool first = true; foreach (var kv in di) { if (!first) sb.Append(','); first = false; WriteString(sb, kv.Key); sb.Append(':'); WriteLong(sb, kv.Value); } }
                    sb.Append('}');
                    return;
                case Dictionary<string, long> dl:
                    sb.Append('{');
                    { bool first = true; foreach (var kv in dl) { if (!first) sb.Append(','); first = false; WriteString(sb, kv.Key); sb.Append(':'); WriteLong(sb, kv.Value); } }
                    sb.Append('}');
                    return;
                case Dictionary<string, string> ds:
                    sb.Append('{');
                    {
                        bool first = true;
                        foreach (var kv in ds)
                        {
                            if (!first) sb.Append(',');
                            first = false;
                            WriteString(sb, kv.Key);
                            sb.Append(':');
                            if (kv.Value == null) sb.Append("null"); else WriteString(sb, kv.Value);
                        }
                    }
                    sb.Append('}');
                    return;
                case List<string> ls:
                    sb.Append('[');
                    for (int k = 0; k < ls.Count; k++) { if (k > 0) sb.Append(','); if (ls[k] == null) sb.Append("null"); else WriteString(sb, ls[k]); }
                    sb.Append(']');
                    return;
                case List<int> li:
                    sb.Append('[');
                    for (int k = 0; k < li.Count; k++) { if (k > 0) sb.Append(','); WriteLong(sb, li[k]); }
                    sb.Append(']');
                    return;
                case List<float> lf:
                    sb.Append('[');
                    for (int k = 0; k < lf.Count; k++) { if (k > 0) sb.Append(','); WriteFloat(sb, lf[k]); }
                    sb.Append(']');
                    return;
            }
            if (o is IDictionary dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, kv.Key as string ?? Convert.ToString(kv.Key, Inv));
                    sb.Append(':');
                    Write(sb, kv.Value);
                }
                sb.Append('}');
                return;
            }
            if (o is IList il)
            {
                sb.Append('[');
                for (int k = 0, n = il.Count; k < n; k++)
                {
                    if (k > 0) sb.Append(',');
                    Write(sb, il[k]);
                }
                sb.Append(']');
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
            var shape = ShapeOf(type);
            sb.Append('{');
            bool firstField = true;
            var fields = shape.fields;
            var defaults = shape.defaults;
            for (int k = 0; k < fields.Length; k++)
            {
                var v = fields[k].GetValue(o);
                if (v == null) continue;
                // A field that still holds what a new object starts with is left out: reading puts the same value back.
                if (defaults != null && IsDefault(v, defaults[k])) continue;
                if (!firstField) sb.Append(',');
                firstField = false;
                sb.Append(shape.labels[k]);
                Write(sb, v);
            }
            sb.Append('}');
        }

        static string NameOf(Enum e)
        {
            lock (EnumNames)
            {
                if (!EnumNames.TryGetValue(e, out var name)) EnumNames[e] = name = e.ToString();
                return name;
            }
        }

        static readonly char[] Digits = new char[20];

        /// <summary>The digits of a whole number, as ToString writes them, without making a string for each one.</summary>
        static void WriteLong(StringBuilder sb, long v)
        {
            if (v >= 0 && v < 10) { sb.Append((char)('0' + v)); return; }
            if (v == long.MinValue) { sb.Append("-9223372036854775808"); return; }
            lock (Digits)
            {
                bool negative = v < 0;
                if (negative) v = -v;
                int at = Digits.Length;
                while (v > 0) { Digits[--at] = (char)('0' + v % 10); v /= 10; }
                if (negative) Digits[--at] = '-';
                sb.Append(Digits, at, Digits.Length - at);
            }
        }

        static void WriteFloat(StringBuilder sb, float f)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) { sb.Append('0'); return; }
            // A whole number of ordinary size reads the same written digit by digit (zero is left out: it has a sign).
            if (f != 0f && f > -1000000f && f < 1000000f && f == (int)f) { WriteLong(sb, (int)f); return; }
            sb.Append(f.ToString("R", Inv));
        }

        static void WriteDouble(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append('0'); return; }
            if (d != 0d && d > -1000000000d && d < 1000000000d && d == (long)d) { WriteLong(sb, (long)d); return; }
            sb.Append(d.ToString("R", Inv));
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            int from = 0;
            for (int k = 0; k < s.Length; k++)
            {
                char c = s[k];
                if (c >= 0x20 && c != '"' && c != '\\') continue;
                // Most text needs no escaping at all and goes in whole.
                if (k > from) sb.Append(s, from, k - from);
                from = k + 1;
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append("\\u").Append(((int)c).ToString("x4")); break;
                }
            }
            if (from == 0) sb.Append(s);
            else if (from < s.Length) sb.Append(s, from, s.Length - from);
            sb.Append('"');
        }

        // ---------------------------------------------------------------- read
        public static T Deserialize<T>(string json)
        {
            int i = 0;
            var v = Read(json, ref i, typeof(T));
            SkipWs(json, ref i);
            if (i != json.Length) throw new FormatException("JSON: trailing characters at " + i);
            return (T)v;
        }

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

        static bool IsNull(string s, int i) => string.CompareOrdinal(s, i, "null", 0, 4) == 0;

        /// <summary>
        /// Reads the next value as a <paramref name="t"/>. Anything that is not written the plain way (a number in
        /// quotes, a flag as 0 or 1...) goes through the tree and <see cref="ConvertTo"/>, which decides what it means.
        /// </summary>
        static object Read(string s, ref int i, Type t)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON: unexpected end");
            char c = s[i];
            if (c == 'n' && IsNull(s, i)) { i += 4; return t.IsValueType ? Activator.CreateInstance(t) : null; }
            var shape = ShapeOf(t);
            switch (shape.kind)
            {
                case Kind.String:
                    if (c == '"') return ParseString(s, ref i);
                    break;
                case Kind.Int:
                case Kind.Long:
                case Kind.Float:
                case Kind.Double:
                    if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        bool whole = ParseNumber(s, ref i, out long lv, out double dv);
                        switch (shape.kind)
                        {
                            case Kind.Int: return whole ? Convert.ToInt32(lv) : Convert.ToInt32(dv);
                            case Kind.Long: return whole ? lv : Convert.ToInt64(dv);
                            case Kind.Float: return whole ? Convert.ToSingle(lv) : Convert.ToSingle(dv);
                            default: return whole ? Convert.ToDouble(lv) : dv;
                        }
                    }
                    break;
                case Kind.Bool:
                    if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
                    if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
                    break;
                case Kind.Enum:
                    if (c == '"')
                    {
                        string name = ParseString(s, ref i);
                        lock (shape.enumValues)
                        {
                            if (!shape.enumValues.TryGetValue(name, out var value)) shape.enumValues[name] = value = Enum.Parse(t, name, true);
                            return value;
                        }
                    }
                    break;
                case Kind.Array:
                    if (c == '[')
                    {
                        var items = new List<object>();
                        i++;
                        SkipWs(s, ref i);
                        if (s[i] == ']') i++;
                        else
                            while (true)
                            {
                                items.Add(Read(s, ref i, shape.element));
                                SkipWs(s, ref i);
                                if (s[i] == ',') { i++; continue; }
                                if (s[i] == ']') { i++; break; }
                                throw new FormatException("JSON: expected ',' or ']' at " + i);
                            }
                        var arr = Array.CreateInstance(shape.element, items.Count);
                        for (int k = 0; k < items.Count; k++) arr.SetValue(items[k], k);
                        return arr;
                    }
                    break;
                case Kind.List:
                    if (c == '[')
                    {
                        var list = (IList)Activator.CreateInstance(t);
                        i++;
                        SkipWs(s, ref i);
                        if (s[i] == ']') { i++; return list; }
                        while (true)
                        {
                            list.Add(Read(s, ref i, shape.element));
                            SkipWs(s, ref i);
                            if (s[i] == ',') { i++; continue; }
                            if (s[i] == ']') { i++; return list; }
                            throw new FormatException("JSON: expected ',' or ']' at " + i);
                        }
                    }
                    break;
                case Kind.Dictionary:
                    if (c == '{')
                    {
                        var dict = (IDictionary)Activator.CreateInstance(t);
                        i++;
                        SkipWs(s, ref i);
                        if (s[i] == '}') { i++; return dict; }
                        while (true)
                        {
                            SkipWs(s, ref i);
                            string key = ParseString(s, ref i);
                            SkipWs(s, ref i);
                            if (s[i] != ':') throw new FormatException("JSON: expected ':' at " + i);
                            i++;
                            dict[key] = Read(s, ref i, shape.element);
                            SkipWs(s, ref i);
                            if (s[i] == ',') { i++; continue; }
                            if (s[i] == '}') { i++; return dict; }
                            throw new FormatException("JSON: expected ',' or '}' at " + i);
                        }
                    }
                    break;
                case Kind.Object:
                    if (c == '{')
                    {
                        var inst = Activator.CreateInstance(t);
                        i++;
                        SkipWs(s, ref i);
                        if (s[i] == '}') { i++; return inst; }
                        while (true)
                        {
                            SkipWs(s, ref i);
                            string key = ParseString(s, ref i);
                            SkipWs(s, ref i);
                            if (s[i] != ':') throw new FormatException("JSON: expected ':' at " + i);
                            i++;
                            if (shape.byName.TryGetValue(key, out var fi))
                            {
                                SkipWs(s, ref i);
                                // Nothing written leaves what a new object starts with.
                                if (i < s.Length && s[i] == 'n' && IsNull(s, i)) i += 4;
                                else fi.SetValue(inst, Read(s, ref i, fi.FieldType));
                            }
                            else Skip(s, ref i);   // a field this version does not know: passed over without building it
                            SkipWs(s, ref i);
                            if (s[i] == ',') { i++; continue; }
                            if (s[i] == '}') { i++; return inst; }
                            throw new FormatException("JSON: expected ',' or '}' at " + i);
                        }
                    }
                    break;
            }
            return ConvertTo(ParseValue(s, ref i), t);
        }

        /// <summary>Passes over one value of any size without building anything.</summary>
        static void Skip(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON: unexpected end");
            char c = s[i];
            if (c != '{' && c != '[')
            {
                if (c == '"') SkipString(s, ref i); else ParseValue(s, ref i);
                return;
            }
            int depth = 0;
            while (i < s.Length)
            {
                c = s[i];
                if (c == '"') { SkipString(s, ref i); continue; }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') { depth--; if (depth == 0) { i++; return; } }
                i++;
            }
            throw new FormatException("JSON: unexpected end");
        }

        static void SkipString(string s, ref int i)
        {
            i++;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\\') { i += 2; continue; }
                i++;
                if (c == '"') return;
            }
            throw new FormatException("JSON: unterminated string");
        }

        /// <summary>Reads a number the way the tree does: a whole one as a long (true), anything else as a double.</summary>
        static bool ParseNumber(string s, ref int i, out long whole, out double real)
        {
            int start = i;
            bool isFloat = false, plain = true;
            int digits = 0;
            long value = 0;
            while (i < s.Length)
            {
                char n = s[i];
                if (n >= '0' && n <= '9') { value = value * 10 + (n - '0'); digits++; i++; }
                else if (n == '-' || n == '+') { if (n == '+' || i != start) plain = false; i++; }
                else if (n == '.' || n == 'e' || n == 'E') { isFloat = true; i++; }
                else break;
            }
            if (i == start) throw new FormatException("JSON: unexpected '" + s[start] + "' at " + i);
            whole = 0;
            real = 0;
            // The usual case, an optional minus and a few digits, needs no text cut out to be understood.
            if (!isFloat && plain && digits > 0 && digits <= 18) { whole = s[start] == '-' ? -value : value; return true; }
            string num = s.Substring(start, i - start);
            if (!isFloat && long.TryParse(num, NumberStyles.Integer, Inv, out whole)) return true;
            real = double.Parse(num, NumberStyles.Float, Inv);
            return false;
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
            if (IsNull(s, i)) { i += 4; return null; }
            if (ParseNumber(s, ref i, out long lv, out double dv)) return lv;
            return dv;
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
                foreach (var fi in ShapeOf(t).fields)
                    if (obj.TryGetValue(fi.Name, out var v) && v != null)
                        fi.SetValue(inst, ConvertTo(v, fi.FieldType));
                return inst;
            }
            throw new FormatException("JSON: cannot convert " + node.GetType().Name + " to " + t.Name);
        }
    }
}
