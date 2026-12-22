using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DeadlineWidget.Models;

namespace DeadlineWidget.Services
{
    // Zero-dependency lightweight JSON parser/writer (eliminates System.Web.Extensions.dll & ~15MB RAM overhead)
    public class DataStore
    {
        private readonly string _dataDir;
        private readonly string _deadlinesPath;
        private readonly string _configPath;

        public string DataDir { get { return _dataDir; } }

        public DataStore(string appBaseDir)
        {
            _dataDir = Path.Combine(appBaseDir, "data");
            if (!Directory.Exists(_dataDir))
                Directory.CreateDirectory(_dataDir);

            _deadlinesPath = Path.Combine(_dataDir, "deadlines.json");
            _configPath = Path.Combine(_dataDir, "config.json");

            string legacyDeadlines = Path.Combine(appBaseDir, "deadlines.json");
            if (!File.Exists(_deadlinesPath) && File.Exists(legacyDeadlines))
            {
                try { File.Copy(legacyDeadlines, _deadlinesPath, false); } catch { }
            }
        }

        public List<DeadlineItem> LoadDeadlines()
        {
            var result = new List<DeadlineItem>();
            if (!File.Exists(_deadlinesPath)) return result;

            try
            {
                string raw = File.ReadAllText(_deadlinesPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw)) return result;

                object parsed = MiniJson.Parse(raw);
                var arr = parsed as List<object>;
                if (arr != null)
                {
                    for (int i = 0; i < arr.Count; i++)
                    {
                        var map = arr[i] as Dictionary<string, object>;
                        if (map == null) continue;
                        string title = GetStr(map, "title", "");
                        string due = GetStr(map, "due", "");
                        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(due)) continue;

                        var it = new DeadlineItem
                        {
                            id = GetStr(map, "id", ""),
                            title = title,
                            due = due,
                            tag = GetStr(map, "tag", ""),
                            tagColor = GetStr(map, "tagColor", ""),
                            priority = GetInt(map, "priority", 0),
                            note = GetStr(map, "note", ""),
                            completed = GetBool(map, "completed", false),
                            completedAt = GetStr(map, "completedAt", ""),
                            notifiedMilestones = GetIntList(map, "notifiedMilestones", null),
                            snoozedUntil = GetStr(map, "snoozedUntil", ""),
                            lastOverdueNotify = GetStr(map, "lastOverdueNotify", ""),
                            lastPeriodicNotify = GetStr(map, "lastPeriodicNotify", ""),
                            subTasks = GetSubTasks(map, "subTasks")
                        };
                        if (string.IsNullOrWhiteSpace(it.id)) it.id = Guid.NewGuid().ToString();
                        result.Add(it);
                    }
                }
            }
            catch
            {
                try { File.Copy(_deadlinesPath, _deadlinesPath + ".bak", true); } catch { }
            }
            return result;
        }

        public void SaveDeadlines(List<DeadlineItem> items)
        {
            var sb = new StringBuilder(1024);
            sb.Append("[");
            bool first = true;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    if (it == null || string.IsNullOrWhiteSpace(it.title) || string.IsNullOrWhiteSpace(it.due))
                        continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.AppendLine();
                    sb.AppendLine("  {");
                    WriteKvStr(sb, "id", it.id, true);
                    WriteKvStr(sb, "title", it.title, true);
                    WriteKvStr(sb, "due", it.due, true);
                    WriteKvStr(sb, "tag", it.tag ?? "", true);
                    WriteKvStr(sb, "tagColor", it.tagColor ?? "", true);
                    WriteKvInt(sb, "priority", it.priority, true);
                    WriteKvStr(sb, "note", it.note ?? "", true);
                    WriteKvBool(sb, "completed", it.completed, true);
                    WriteKvStr(sb, "completedAt", it.completedAt ?? "", true);
                    WriteKvIntList(sb, "notifiedMilestones", it.notifiedMilestones, true);
                    WriteKvStr(sb, "snoozedUntil", it.snoozedUntil ?? "", true);
                    WriteKvStr(sb, "lastOverdueNotify", it.lastOverdueNotify ?? "", true);
                    WriteKvStr(sb, "lastPeriodicNotify", it.lastPeriodicNotify ?? "", true);
                    WriteSubTasks(sb, "subTasks", it.subTasks);
                    sb.Append("  }");
                }
            }
            if (!first) sb.AppendLine();
            sb.Append("]");
            WriteAtomic(_deadlinesPath, sb.ToString());
        }

        public AppConfig LoadConfig()
        {
            var cfg = new AppConfig();
            if (!File.Exists(_configPath))
            {
                cfg.Normalize();
                return cfg;
            }

            try
            {
                string raw = File.ReadAllText(_configPath, Encoding.UTF8);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var map = MiniJson.Parse(raw) as Dictionary<string, object>;
                    if (map != null)
                    {
                        cfg.left = GetDouble(map, "left", -9999);
                        cfg.top = GetDouble(map, "top", -9999);
                        cfg.petLeft = GetDouble(map, "petLeft", -9999);
                        cfg.petTop = GetDouble(map, "petTop", -9999);
                        cfg.theme = GetStr(map, "theme", "light");
                        cfg.labelColorMode = GetStr(map, "labelColorMode", "pastel");
                        cfg.defaultTagColor = GetStr(map, "defaultTagColor", "auto");
                        cfg.opacity = GetDouble(map, "opacity", 1.0);
                        cfg.windowScale = GetDouble(map, "windowScale", 1.0);
                        cfg.petStyle = GetStr(map, "petStyle", "cat");
                        cfg.petScale = GetDouble(map, "petScale", 1.0);
                        cfg.petTopmost = GetBool(map, "petTopmost", true);
                        cfg.petShowHoverCard = GetBool(map, "petShowHoverCard", true);
                        cfg.widgetPinMode = GetStr(map, "widgetPinMode", "normal");
                        cfg.snapToEdge = GetBool(map, "snapToEdge", true);
                        cfg.startAsPet = GetBool(map, "startAsPet", false);
                        cfg.compactCards = GetBool(map, "compactCards", false);
                        cfg.notifyEnabled = GetBool(map, "notifyEnabled", true);
                        cfg.notifySound = GetBool(map, "notifySound", true);
                        cfg.soundVolume = GetDouble(map, "soundVolume", 0.7);
                        cfg.notifyDurationSec = GetInt(map, "notifyDurationSec", 8);
                        cfg.notifyMilestones = GetIntList(map, "notifyMilestones", new List<int> { 60, 45, 30, 15, 5, 0 });
                        cfg.repeatNotifyMinutes = GetInt(map, "repeatNotifyMinutes", 0);
                        cfg.repeatOverdueMinutes = GetInt(map, "repeatOverdueMinutes", 60);
                        cfg.snoozeMinutes = GetInt(map, "snoozeMinutes", 15);
                        cfg.sortBy = GetStr(map, "sortBy", "due");
                        cfg.customPets = GetCustomPets(map, "customPets");
                        cfg.savedTags = GetSavedTags(map, "savedTags");
                    }
                }
            }
            catch { }

            cfg.Normalize();
            return cfg;
        }

        public void SaveConfig(AppConfig cfg)
        {
            if (cfg == null) return;
            cfg.Normalize();
            var sb = new StringBuilder(512);
            sb.AppendLine("{");
            WriteKvDouble(sb, "left", cfg.left, true, "  ");
            WriteKvDouble(sb, "top", cfg.top, true, "  ");
            WriteKvDouble(sb, "petLeft", cfg.petLeft, true, "  ");
            WriteKvDouble(sb, "petTop", cfg.petTop, true, "  ");
            WriteKvStr(sb, "theme", cfg.theme, true, "  ");
            WriteKvStr(sb, "labelColorMode", cfg.labelColorMode, true, "  ");
            WriteKvStr(sb, "defaultTagColor", cfg.defaultTagColor, true, "  ");
            WriteKvDouble(sb, "opacity", cfg.opacity, true, "  ");
            WriteKvDouble(sb, "windowScale", cfg.windowScale, true, "  ");
            WriteKvStr(sb, "petStyle", cfg.petStyle, true, "  ");
            WriteKvDouble(sb, "petScale", cfg.petScale, true, "  ");
            WriteKvBool(sb, "petTopmost", cfg.petTopmost, true, "  ");
            WriteKvBool(sb, "petShowHoverCard", cfg.petShowHoverCard, true, "  ");
            WriteKvStr(sb, "widgetPinMode", cfg.widgetPinMode, true, "  ");
            WriteKvBool(sb, "snapToEdge", cfg.snapToEdge, true, "  ");
            WriteKvBool(sb, "startAsPet", cfg.startAsPet, true, "  ");
            WriteKvBool(sb, "compactCards", cfg.compactCards, true, "  ");
            WriteKvBool(sb, "notifyEnabled", cfg.notifyEnabled, true, "  ");
            WriteKvBool(sb, "notifySound", cfg.notifySound, true, "  ");
            WriteKvDouble(sb, "soundVolume", cfg.soundVolume, true, "  ");
            WriteKvInt(sb, "notifyDurationSec", cfg.notifyDurationSec, true, "  ");
            WriteKvIntList(sb, "notifyMilestones", cfg.notifyMilestones, true, "  ");
            WriteKvInt(sb, "repeatNotifyMinutes", cfg.repeatNotifyMinutes, true, "  ");
            WriteKvInt(sb, "repeatOverdueMinutes", cfg.repeatOverdueMinutes, true, "  ");
            WriteKvInt(sb, "snoozeMinutes", cfg.snoozeMinutes, true, "  ");
            WriteKvStr(sb, "sortBy", cfg.sortBy, true, "  ");
            WriteCustomPets(sb, "customPets", cfg.customPets, true);
            WriteSavedTags(sb, "savedTags", cfg.savedTags);
            sb.Append("}");
            WriteAtomic(_configPath, sb.ToString());
        }

        private static void WriteKvStr(StringBuilder sb, string k, string v, bool comma, string indent = "    ")
        {
            sb.Append(indent).Append('"').Append(k).Append("\": ");
            AppendEscaped(sb, v ?? "");
            if (comma) sb.Append(',');
            sb.AppendLine();
        }

        private static void WriteKvInt(StringBuilder sb, string k, int v, bool comma, string indent = "    ")
        {
            sb.Append(indent).Append('"').Append(k).Append("\": ").Append(v);
            if (comma) sb.Append(',');
            sb.AppendLine();
        }

        private static void WriteKvDouble(StringBuilder sb, string k, double v, bool comma, string indent = "    ")
        {
            sb.Append(indent).Append('"').Append(k).Append("\": ").Append(v.ToString(CultureInfo.InvariantCulture));
            if (comma) sb.Append(',');
            sb.AppendLine();
        }

        private static void WriteKvBool(StringBuilder sb, string k, bool v, bool comma, string indent = "    ")
        {
            sb.Append(indent).Append('"').Append(k).Append("\": ").Append(v ? "true" : "false");
            if (comma) sb.Append(',');
            sb.AppendLine();
        }

        private static void WriteKvIntList(StringBuilder sb, string k, List<int> list, bool comma, string indent = "    ")
        {
            sb.Append(indent).Append('"').Append(k).Append("\": [");
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(list[i]);
                }
            }
            sb.Append(']');
            if (comma) sb.Append(',');
            sb.AppendLine();
        }

        private static void AppendEscaped(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.AppendFormat(CultureInfo.InvariantCulture, "\\u{0:X4}", (int)c);
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        private static string GetStr(Dictionary<string, object> m, string k, string def)
        {
            object v;
            return (m.TryGetValue(k, out v) && v != null) ? v.ToString() : def;
        }

        private static int GetInt(Dictionary<string, object> m, string k, int def)
        {
            object v;
            if (!m.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (int)Math.Round((double)v);
            int res;
            return int.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out res) ? res : def;
        }

        private static double GetDouble(Dictionary<string, object> m, string k, double def)
        {
            object v;
            if (!m.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (double)v;
            double res;
            return double.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out res) ? res : def;
        }

        private static bool GetBool(Dictionary<string, object> m, string k, bool def)
        {
            object v;
            if (!m.TryGetValue(k, out v) || v == null) return def;
            if (v is bool) return (bool)v;
            bool res;
            return bool.TryParse(v.ToString(), out res) ? res : def;
        }

        private static List<int> GetIntList(Dictionary<string, object> m, string k, List<int> def)
        {
            object v;
            if (!m.TryGetValue(k, out v) || v == null)
                return def != null ? new List<int>(def) : new List<int>();
            var arr = v as List<object>;
            if (arr == null)
                return def != null ? new List<int>(def) : new List<int>();
            var res = new List<int>(arr.Count);
            for (int i = 0; i < arr.Count; i++)
            {
                if (arr[i] is double) res.Add((int)Math.Round((double)arr[i]));
                else
                {
                    int n;
                    if (arr[i] != null && int.TryParse(arr[i].ToString(), out n)) res.Add(n);
                }
            }
            return res;
        }

        private static List<SubTaskItem> GetSubTasks(Dictionary<string, object> m, string k)
        {
            var res = new List<SubTaskItem>();
            object v;
            if (!m.TryGetValue(k, out v) || v == null) return res;
            var arr = v as List<object>;
            if (arr == null) return res;
            for (int i = 0; i < arr.Count; i++)
            {
                var itemMap = arr[i] as Dictionary<string, object>;
                if (itemMap == null) continue;
                string txt = GetStr(itemMap, "text", "").Trim();
                if (string.IsNullOrEmpty(txt)) continue;
                res.Add(new SubTaskItem(txt, GetBool(itemMap, "done", false)));
            }
            return res;
        }

        private static void WriteSubTasks(StringBuilder sb, string k, List<SubTaskItem> list)
        {
            sb.Append("    \"").Append(k).Append("\": [");
            if (list != null && list.Count > 0)
            {
                bool first = true;
                for (int i = 0; i < list.Count; i++)
                {
                    var st = list[i];
                    if (st == null || string.IsNullOrWhiteSpace(st.text)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.AppendLine();
                    sb.Append("      { \"text\": ");
                    AppendEscaped(sb, st.text.Trim());
                    sb.Append(", \"done\": ").Append(st.done ? "true" : "false").Append(" }");
                }
                if (!first) sb.AppendLine().Append("    ");
            }
            sb.AppendLine("]");
        }

        private static void WriteCustomPets(StringBuilder sb, string k, List<CustomPetProfile> pets, bool trailingComma)
        {
            sb.Append("  \"").Append(k).Append("\": [");
            if (pets != null && pets.Count > 0)
            {
                bool first = true;
                for (int i = 0; i < pets.Count; i++)
                {
                    var p = pets[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.id)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.AppendLine();
                    sb.AppendLine("    {");
                    WriteKvStr(sb, "id", p.id, true, "      ");
                    WriteKvStr(sb, "name", p.name ?? "Pet GIF", true, "      ");
                    WriteKvStr(sb, "gifNormal", p.gifNormal ?? "", true, "      ");
                    WriteKvStr(sb, "gifAlert", p.gifAlert ?? "", true, "      ");
                    WriteKvStr(sb, "gif30m", p.gif30m ?? "", true, "      ");
                    WriteKvStr(sb, "gif15m", p.gif15m ?? "", true, "      ");
                    WriteKvDouble(sb, "speed", p.speed > 0 ? p.speed : 1.0, true, "      ");
                    WriteKvBool(sb, "flipX", p.flipX, false, "      ");
                    sb.Append("    }");
                }
                if (!first) { sb.AppendLine(); sb.Append("  "); }
            }
            sb.Append("]");
            if (trailingComma) sb.Append(",");
            sb.AppendLine();
        }

        private static void WriteSavedTags(StringBuilder sb, string k, List<SavedSubjectTag> tags)
        {
            sb.Append("  \"").Append(k).Append("\": [");
            if (tags != null && tags.Count > 0)
            {
                bool first = true;
                for (int i = 0; i < tags.Count; i++)
                {
                    var t = tags[i];
                    if (t == null || string.IsNullOrWhiteSpace(t.name)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.AppendLine();
                    sb.Append("    { \"name\": ");
                    AppendEscaped(sb, t.name);
                    sb.Append(", \"color\": ");
                    AppendEscaped(sb, t.color ?? "");
                    sb.Append(" }");
                }
                if (!first) { sb.AppendLine(); sb.Append("  "); }
            }
            sb.AppendLine("]");
        }

        private static List<SavedSubjectTag> GetSavedTags(Dictionary<string, object> m, string k)
        {
            var list = new List<SavedSubjectTag>();
            object v;
            if (!m.TryGetValue(k, out v) || v == null) return list;
            var arr = v as List<object>;
            if (arr == null) return list;
            for (int i = 0; i < arr.Count; i++)
            {
                var d = arr[i] as Dictionary<string, object>;
                if (d == null) continue;
                string name = GetStr(d, "name", "").Trim();
                if (string.IsNullOrEmpty(name)) continue;
                list.Add(new SavedSubjectTag { name = name, color = GetStr(d, "color", "") });
            }
            return list;
        }

        private static List<CustomPetProfile> GetCustomPets(Dictionary<string, object> m, string k)
        {
            var list = new List<CustomPetProfile>();
            object v;
            if (!m.TryGetValue(k, out v) || v == null) return list;
            var arr = v as List<object>;
            if (arr == null) return list;
            for (int i = 0; i < arr.Count; i++)
            {
                var d = arr[i] as Dictionary<string, object>;
                if (d == null) continue;
                string id = GetStr(d, "id", "");
                if (string.IsNullOrWhiteSpace(id)) continue;
                double spd = GetDouble(d, "speed", 1.0);
                if (spd < 0.3 || spd > 3.0) spd = 1.0;
                list.Add(new CustomPetProfile
                {
                    id = id,
                    name = GetStr(d, "name", "Pet GIF"),
                    gifNormal = GetStr(d, "gifNormal", ""),
                    gifAlert = GetStr(d, "gifAlert", ""),
                    gif30m = GetStr(d, "gif30m", ""),
                    gif15m = GetStr(d, "gif15m", ""),
                    speed = spd,
                    flipX = GetBool(d, "flipX", false)
                });
            }
            return list;
        }

        private static void WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, null); return; }
                catch { }
            }
            File.Copy(tmp, path, true);
            try { File.Delete(tmp); } catch { }
        }

        // Fast minimal recursive-descent JSON parser (zero external assemblies)
        private sealed class MiniJson
        {
            private readonly string _s;
            private int _i;

            private MiniJson(string s) { _s = s; _i = 0; }

            public static object Parse(string s)
            {
                if (string.IsNullOrEmpty(s)) return null;
                var p = new MiniJson(s);
                p.SkipWs();
                return p.ReadValue();
            }

            private void SkipWs()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\uFEFF') _i++;
                    else break;
                }
            }

            private object ReadValue()
            {
                SkipWs();
                if (_i >= _s.Length) return null;
                char c = _s[_i];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't') { _i += 4; return true; }
                if (c == 'f') { _i += 5; return false; }
                if (c == 'n') { _i += 4; return null; }
                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject()
            {
                var d = new Dictionary<string, object>();
                _i++; // '{'
                SkipWs();
                if (_i < _s.Length && _s[_i] == '}') { _i++; return d; }
                while (_i < _s.Length)
                {
                    SkipWs();
                    string key = ReadString();
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ':') _i++;
                    object val = ReadValue();
                    if (key != null) d[key] = val;
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ',') { _i++; continue; }
                    if (_i < _s.Length && _s[_i] == '}') { _i++; break; }
                    break;
                }
                return d;
            }

            private List<object> ReadArray()
            {
                var list = new List<object>();
                _i++; // '['
                SkipWs();
                if (_i < _s.Length && _s[_i] == ']') { _i++; return list; }
                while (_i < _s.Length)
                {
                    list.Add(ReadValue());
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ',') { _i++; continue; }
                    if (_i < _s.Length && _s[_i] == ']') { _i++; break; }
                    break;
                }
                return list;
            }

            private string ReadString()
            {
                if (_i >= _s.Length || _s[_i] != '"') return "";
                _i++;
                var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && _i < _s.Length)
                    {
                        char e = _s[_i++];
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
                                if (_i + 4 <= _s.Length)
                                {
                                    int code;
                                    if (int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                        sb.Append((char)code);
                                    _i += 4;
                                }
                                break;
                            default: sb.Append(e); break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private double ReadNumber()
            {
                int start = _i;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                        _i++;
                    else break;
                }
                double v;
                double.TryParse(_s.Substring(start, _i - start), NumberStyles.Any, CultureInfo.InvariantCulture, out v);
                return v;
            }
        }
    }
}
