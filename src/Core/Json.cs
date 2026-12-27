using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace PlanResearch.Core
{
    /// <summary>Marks a property that is never written to a file.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class NotSavedAttribute : Attribute { }

    public sealed class JsonException : Exception
    {
        public JsonException(string message) : base(message) { }
    }

    /// <summary>
    /// Small JSON reader and writer. The plug-in must stay a single file without extra libraries,
    /// and must behave the same on .NET Framework (Eclipse) and .NET (tests).
    /// </summary>
    public static class Json
    {
        private const string DateFormat = "yyyy-MM-ddTHH:mm:ss";

        /// <summary>Text to Dictionary, List, string, double, bool or null.</summary>
        public static object Parse(string text)
        {
            var p = new Parser(text ?? "");
            object v = p.Value(0);
            p.SkipSpace();
            if (!p.AtEnd) throw p.Error("unexpected text after the end");
            return v;
        }

        /// <summary>Strict reading: an unknown name is an error, so a typing mistake in a rule file is never ignored.</summary>
        public static T Read<T>(string text) { return (T)ToType(Parse(text), typeof(T), "", true); }

        /// <summary>For saved records: names that this version does not know are skipped.</summary>
        public static T ReadLenient<T>(string text) { return (T)ToType(Parse(text), typeof(T), "", false); }

        public static string Write(object value, bool indent = true)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, indent ? 0 : -1);
            return sb.ToString();
        }

        // ---------------------------------------------------------------- reading into classes

        private static object ToType(object node, Type t, string path, bool strict)
        {
            Type inner = Nullable.GetUnderlyingType(t);
            if (node == null)
            {
                if (t.IsValueType && inner == null) throw new JsonException(At(path) + "a value is missing");
                return null;
            }
            if (inner != null) t = inner;
            if (t == typeof(object)) return node;
            if (t == typeof(string))
            {
                if (node is string) return node;
                throw new JsonException(At(path) + "text expected");
            }
            if (t == typeof(bool))
            {
                if (node is bool) return node;
                throw new JsonException(At(path) + "true or false expected");
            }
            if (t == typeof(double) || t == typeof(float) || t == typeof(int) || t == typeof(long))
            {
                if (!(node is double)) throw new JsonException(At(path) + "number expected");
                double d = (double)node;
                if (t == typeof(double)) return d;
                if (t == typeof(float)) return (float)d;
                if (d != Math.Floor(d)) throw new JsonException(At(path) + "whole number expected");
                if (t == typeof(int)) return (int)d;
                return (long)d;
            }
            if (t == typeof(DateTime))
            {
                DateTime dt;
                string s = node as string;
                if (s != null && DateTime.TryParseExact(s, new[] { DateFormat, "yyyy-MM-dd" }, CultureInfo.InvariantCulture,
                                                        DateTimeStyles.None, out dt)) return dt;
                throw new JsonException(At(path) + "date expected, for example 2026-12-25");
            }
            if (t.IsEnum)
            {
                string s = node as string;
                if (s != null)
                    foreach (string n in Enum.GetNames(t))
                        if (string.Equals(n, s, StringComparison.OrdinalIgnoreCase)) return Enum.Parse(t, n);
                throw new JsonException(At(path) + "expected one of: " + string.Join(", ", Enum.GetNames(t)));
            }
            var list = node as List<object>;
            if (t.IsArray)
            {
                if (list == null) throw new JsonException(At(path) + "list expected");
                Type et = t.GetElementType();
                Array a = Array.CreateInstance(et, list.Count);
                for (int i = 0; i < list.Count; i++) a.SetValue(ToType(list[i], et, path + "[" + i + "]", strict), i);
                return a;
            }
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))
            {
                if (list == null) throw new JsonException(At(path) + "list expected");
                Type et = t.GetGenericArguments()[0];
                IList l = (IList)Activator.CreateInstance(t);
                for (int i = 0; i < list.Count; i++) l.Add(ToType(list[i], et, path + "[" + i + "]", strict));
                return l;
            }
            var map = node as Dictionary<string, object>;
            if (map == null) throw new JsonException(At(path) + "a group in { } expected");
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                Type vt = t.GetGenericArguments()[1];
                IDictionary d = (IDictionary)Activator.CreateInstance(t);
                foreach (var kv in map) d[kv.Key] = ToType(kv.Value, vt, path + "." + kv.Key, strict);
                return d;
            }
            object o = Activator.CreateInstance(t);
            Dictionary<string, PropertyInfo> known = Properties(t);
            foreach (var kv in map)
            {
                PropertyInfo p;
                if (!known.TryGetValue(kv.Key, out p))
                {
                    if (strict) throw new JsonException(At(path) + "unknown name \"" + kv.Key + "\"");
                    continue;
                }
                p.SetValue(o, ToType(kv.Value, p.PropertyType, path.Length == 0 ? kv.Key : path + "." + kv.Key, strict), null);
            }
            return o;
        }

        private static string At(string path) { return path.Length == 0 ? "" : path + ": "; }

        private static readonly Dictionary<Type, Dictionary<string, PropertyInfo>> Seen = new Dictionary<Type, Dictionary<string, PropertyInfo>>();

        /// <summary>The properties of a class that are saved, by their name in the file. Looked up once for each class, because that is slow.</summary>
        internal static Dictionary<string, PropertyInfo> Properties(Type t)
        {
            lock (Seen)
            {
                Dictionary<string, PropertyInfo> d;
                if (Seen.TryGetValue(t, out d)) return d;
                d = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    if (p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && !Attribute.IsDefined(p, typeof(NotSavedAttribute)))
                        d.Add(char.ToLowerInvariant(p.Name[0]) + p.Name.Substring(1), p);
                return Seen[t] = d;
            }
        }

        // ---------------------------------------------------------------- writing

        private static readonly Dictionary<Type, PropertyInfo[]> Whole = new Dictionary<Type, PropertyInfo[]>();

        /// <summary>A copy that shares nothing with the original. It also takes the values that are not kept in files.</summary>
        public static T Copy<T>(T value) { return (T)CopyOf(value); }

        private static object CopyOf(object v)
        {
            if (v == null || v is string) return v;
            Type t = v.GetType();
            if (t.IsValueType) return v;
            var array = v as Array;
            if (array != null)
            {
                var a = (Array)array.Clone();
                if (!t.GetElementType().IsValueType) for (int i = 0; i < a.Length; i++) a.SetValue(CopyOf(array.GetValue(i)), i);
                return a;
            }
            object c = Activator.CreateInstance(t);
            var list = v as IList;
            if (list != null) { foreach (object x in list) ((IList)c).Add(CopyOf(x)); return c; }
            var map = v as IDictionary;
            if (map != null) { foreach (DictionaryEntry x in map) ((IDictionary)c).Add(x.Key, CopyOf(x.Value)); return c; }
            PropertyInfo[] all;
            lock (Whole)
                if (!Whole.TryGetValue(t, out all))
                    Whole[t] = all = t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0).ToArray();
            foreach (PropertyInfo p in all) p.SetValue(c, CopyOf(p.GetValue(v, null)), null);
            return c;
        }

        private static void WriteValue(StringBuilder sb, object v, int depth)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string) { WriteString(sb, (string)v); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is double) { WriteNumber(sb, (double)v); return; }
            if (v is float) { WriteNumber(sb, Math.Round((double)(float)v, 4)); return; }
            if (v is int || v is long) { sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return; }
            if (v is DateTime) { WriteString(sb, ((DateTime)v).ToString(DateFormat, CultureInfo.InvariantCulture)); return; }
            if (v is Enum) { WriteString(sb, v.ToString()); return; }
            var dict = v as IDictionary;
            if (dict != null)
            {
                var items = new List<KeyValuePair<string, object>>();
                foreach (DictionaryEntry e in dict) items.Add(new KeyValuePair<string, object>((string)e.Key, e.Value));
                WriteGroup(sb, items, depth);
                return;
            }
            var seq = v as IEnumerable;
            if (seq != null)
            {
                bool simple = true, any = false;
                foreach (object o in seq) { any = true; if (!(o == null || o is string || o.GetType().IsPrimitive || o is Enum)) simple = false; }
                if (!any) { sb.Append("[]"); return; }
                bool first = true;
                sb.Append('[');
                foreach (object o in seq)
                {
                    if (!first) sb.Append(simple && depth >= 0 ? ", " : ",");
                    first = false;
                    if (!simple) NewLine(sb, depth, 1);
                    WriteValue(sb, o, depth < 0 ? -1 : depth + 1);
                }
                if (!simple) NewLine(sb, depth, 0);
                sb.Append(']');
                return;
            }
            var props = new List<KeyValuePair<string, object>>();
            foreach (var p in Properties(v.GetType()))
            {
                object pv = p.Value.GetValue(v, null);
                if (pv == null) continue;                       // empty values are left out, they read back as empty
                if (pv is double && (double.IsNaN((double)pv) || double.IsInfinity((double)pv))) continue;
                props.Add(new KeyValuePair<string, object>(p.Key, pv));
            }
            WriteGroup(sb, props, depth);
        }

        private static void WriteGroup(StringBuilder sb, List<KeyValuePair<string, object>> items, int depth)
        {
            if (items.Count == 0) { sb.Append("{}"); return; }
            sb.Append('{');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                NewLine(sb, depth, 1);
                WriteString(sb, items[i].Key);
                sb.Append(depth >= 0 ? ": " : ":");
                WriteValue(sb, items[i].Value, depth < 0 ? -1 : depth + 1);
            }
            NewLine(sb, depth, 0);
            sb.Append('}');
        }

        private static void NewLine(StringBuilder sb, int depth, int extra)
        {
            if (depth < 0) return;
            sb.Append("\r\n").Append(' ', 2 * (depth + extra));
        }

        private static void WriteNumber(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void WriteString(StringBuilder sb, string s)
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
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------------------------------------------------------------- text reader

        private sealed class Parser
        {
            private readonly string s;
            private int i;

            public Parser(string text) { s = text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text; }

            public bool AtEnd { get { return i >= s.Length; } }

            public JsonException Error(string what)
            {
                int line = 1, col = 1;
                for (int k = 0; k < i && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
                return new JsonException("line " + line + ", column " + col + ": " + what);
            }

            public void SkipSpace()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            }

            public object Value(int depth)
            {
                if (depth > 60) throw Error("too many nested levels");
                SkipSpace();
                if (AtEnd) throw Error("the text ends too early");
                char c = s[i];
                if (c == '{') return Group(depth);
                if (c == '[') return List(depth);
                if (c == '"') return Text();
                if (c == '-' || (c >= '0' && c <= '9')) return Number();
                if (Word("true")) return true;
                if (Word("false")) return false;
                if (Word("null")) return null;
                throw Error("a value was expected, found '" + c + "'");
            }

            private bool Word(string w)
            {
                if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
                i += w.Length;
                return true;
            }

            private Dictionary<string, object> Group(int depth)
            {
                var d = new Dictionary<string, object>();
                i++;
                SkipSpace();
                if (!AtEnd && s[i] == '}') { i++; return d; }
                while (true)
                {
                    SkipSpace();
                    if (AtEnd || s[i] != '"') throw Error("a name in quotes was expected");
                    string name = Text();
                    SkipSpace();
                    if (AtEnd || s[i] != ':') throw Error("':' was expected after \"" + name + "\"");
                    i++;
                    if (d.ContainsKey(name)) throw Error("\"" + name + "\" is written twice");
                    d[name] = Value(depth + 1);
                    SkipSpace();
                    if (AtEnd) throw Error("'}' is missing");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw Error("',' or '}' was expected");
                }
            }

            private List<object> List(int depth)
            {
                var l = new List<object>();
                i++;
                SkipSpace();
                if (!AtEnd && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(depth + 1));
                    SkipSpace();
                    if (AtEnd) throw Error("']' is missing");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw Error("',' or ']' was expected");
                }
            }

            private string Text()
            {
                var sb = new StringBuilder();
                i++;
                while (true)
                {
                    if (AtEnd) throw Error("a closing quote is missing");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\n') { i--; throw Error("a closing quote is missing on this line"); }
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw Error("a closing quote is missing");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            int code;
                            if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw Error("four hexadecimal digits were expected after \\u");
                            sb.Append((char)code);
                            i += 4;
                            break;
                        default: i--; throw Error("unknown sign after \\");
                    }
                }
            }

            private object Number()
            {
                int start = i;
                if (s[i] == '-') i++;
                while (i < s.Length && ("0123456789.eE+-".IndexOf(s[i]) >= 0)) i++;
                double d;
                if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                {
                    i = start;
                    throw Error("this is not a number");
                }
                return d;
            }
        }
    }
}
