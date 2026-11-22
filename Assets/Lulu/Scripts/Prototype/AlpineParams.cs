using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The alpine meadow lab's parameter table (91_AlpineLab, Docs/ALPINE_UNITY.md). alpine_scene.json (exported from
    /// Blender) is flattened into one table of "a.b.c" -> numbers (a number, or an array of numbers) and strings; a
    /// tuning file (-alpine-tune "file.json", a flat {"name": value} table) overrides any entry by the same name, or adds
    /// one of the Unity-only names (unity.*). Everything that is seen reads its numbers from here.
    /// </summary>
    public class AlpineParams
    {
        public readonly Dictionary<string, float[]> num = new Dictionary<string, float[]>();
        public readonly Dictionary<string, string> str = new Dictionary<string, string>();
        /// <summary>The names that were read (with the default used when they were missing): for the doc / the log.</summary>
        public readonly SortedDictionary<string, string> used = new SortedDictionary<string, string>();
        public readonly List<string> overridden = new List<string>();

        public void LoadJson(string text, bool isOverride)
        {
            var root = MiniJson.Parse(text);
            Flatten(root, "", isOverride);
        }

        void Flatten(object node, string prefix, bool isOverride)
        {
            if (node is Dictionary<string, object> d)
            {
                foreach (var kv in d)
                {
                    // an override file is flat: its keys may contain dots already; a nested override is flattened too
                    string k = prefix.Length == 0 ? kv.Key : prefix + "." + kv.Key;
                    Flatten(kv.Value, k, isOverride);
                }
                return;
            }
            if (node is List<object> l)
            {
                // an array of numbers is one value; an array of objects/arrays is flattened by index
                bool allNum = l.Count > 0;
                foreach (var e in l) if (!(e is double) && !(e is bool)) { allNum = false; break; }
                if (allNum)
                {
                    var f = new float[l.Count];
                    for (int i = 0; i < l.Count; i++) f[i] = l[i] is bool b ? (b ? 1f : 0f) : (float)(double)l[i];
                    Set(prefix, f, isOverride);
                    return;
                }
                for (int i = 0; i < l.Count; i++) Flatten(l[i], prefix + "." + i, isOverride);
                Set(prefix + ".count", new float[] { l.Count }, isOverride);
                return;
            }
            if (node is double dv) { Set(prefix, new float[] { (float)dv }, isOverride); return; }
            if (node is bool bv) { Set(prefix, new float[] { bv ? 1f : 0f }, isOverride); return; }
            if (node is string s) { str[prefix] = s; if (isOverride) overridden.Add(prefix + " = \"" + s + "\""); }
        }

        void Set(string key, float[] v, bool isOverride)
        {
            num[key] = v;
            if (isOverride) overridden.Add(key + " = " + Fmt(v));
        }

        public bool Has(string key) => num.ContainsKey(key);

        public float[] Arr(string key, float[] def)
        {
            if (num.TryGetValue(key, out var v) && v.Length > 0) { Note(key, v); return v; }
            Note(key, def, true);
            return def;
        }

        public float F(string key, float def)
        {
            if (num.TryGetValue(key, out var v) && v.Length > 0) { Note(key, v); return v[0]; }
            Note(key, new[] { def }, true);
            return def;
        }

        /// <summary>The first key that exists wins (JSON names may differ from what was guessed); else the default.</summary>
        public float F(string[] keys, float def)
        {
            foreach (var k in keys) if (num.ContainsKey(k)) return F(k, def);
            return F(keys[0], def);
        }

        public Vector2 V2(string key, Vector2 def)
        {
            var v = Arr(key, new[] { def.x, def.y });
            return v.Length >= 2 ? new Vector2(v[0], v[1]) : def;
        }

        public Vector3 V3(string key, Vector3 def)
        {
            var v = Arr(key, new[] { def.x, def.y, def.z });
            return v.Length >= 3 ? new Vector3(v[0], v[1], v[2]) : def;
        }

        public Vector4 V4(string key, Vector4 def)
        {
            var v = Arr(key, new[] { def.x, def.y, def.z, def.w });
            if (v.Length >= 4) return new Vector4(v[0], v[1], v[2], v[3]);
            if (v.Length == 3) return new Vector4(v[0], v[1], v[2], def.w);
            return def;
        }

        /// <summary>A colour, as the numbers are written (r, g, b[, a]).</summary>
        public Color Col(string key, Color def)
        {
            var v = Arr(key, new[] { def.r, def.g, def.b });
            if (v.Length >= 3) return new Color(v[0], v[1], v[2], v.Length >= 4 ? v[3] : 1f);
            return def;
        }

        public string S(string key, string def)
        {
            if (str.TryGetValue(key, out var s)) { used[key] = "\"" + s + "\""; return s; }
            used[key] = "\"" + def + "\" (default)";
            return def;
        }

        void Note(string key, float[] v, bool isDefault = false)
        {
            if (!used.ContainsKey(key) || isDefault == false) used[key] = Fmt(v) + (isDefault ? " (default)" : "");
        }

        public static string Fmt(float[] v)
        {
            if (v.Length == 1) return v[0].ToString("0.####", CultureInfo.InvariantCulture);
            var sb = new StringBuilder("[");
            for (int i = 0; i < v.Length; i++) { if (i > 0) sb.Append(", "); sb.Append(v[i].ToString("0.####", CultureInfo.InvariantCulture)); }
            return sb.Append("]").ToString();
        }

        public string DumpUsed()
        {
            var sb = new StringBuilder();
            foreach (var kv in used) sb.Append(kv.Key).Append(" = ").Append(kv.Value).Append('\n');
            return sb.ToString();
        }

        public string DumpAll()
        {
            var keys = new List<string>(num.Keys);
            keys.Sort(System.StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (var k in keys) sb.Append(k).Append(" = ").Append(Fmt(num[k])).Append('\n');
            var sk = new List<string>(str.Keys);
            sk.Sort(System.StringComparer.Ordinal);
            foreach (var k in sk) sb.Append(k).Append(" = \"").Append(str[k]).Append("\"\n");
            return sb.ToString();
        }
    }

    /// <summary>A small JSON reader: objects -> Dictionary, arrays -> List, numbers -> double, true/false, null, strings.</summary>
    public static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            var v = Value(s, ref i);
            return v;
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r') { i++; continue; }
                // tolerate // comments in hand-written tuning files
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                break;
            }
        }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                while (true)
                {
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == '}') { i++; break; }
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ':') i++;
                    d[k] = Value(s, ref i);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; break; }
                    if (i >= s.Length) break;
                }
                return d;
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                while (true)
                {
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ']') { i++; break; }
                    l.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; break; }
                    if (i >= s.Length) break;
                }
                return l;
            }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            if (s.Length - i >= 3 && string.CompareOrdinal(s, i, "NaN", 0, 3) == 0) { i += 3; return 0.0; }
            if (s.Length - i >= 8 && string.CompareOrdinal(s, i, "Infinity", 0, 8) == 0) { i += 8; return 1e30; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == st) { i++; return null; }
            double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out double dv);
            return dv;
        }

        static string Str(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length || s[i] != '"') return "";
            i++;
            var sb = new StringBuilder();
            while (i < s.Length && s[i] != '"')
            {
                char c = s[i++];
                if (c == '\\' && i < s.Length)
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 <= s.Length) { sb.Append((char)System.Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            i++;
            return sb.ToString();
        }
    }
}
