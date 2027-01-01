using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using DeadlineWidget.Models;

namespace DeadlineWidget.Services
{
    // Zero-dependency lightweight JSON parser/writer (eliminates System.Web.Extensions.dll & ~15MB RAM overhead)
    public class DataStore
    {
        private readonly string _dataDir;
        private readonly string _deadlinesPath;
        private readonly string _configPath;
        private readonly string _backupDir;
        private const int DailyBackupsKept = 14;

        // Files that failed to load; they must be moved to the backup folder before being overwritten
        private readonly HashSet<string> _untrusted = new HashSet<string>();

        // User-facing explanation when something had to be recovered while loading, otherwise null
        public string LoadWarning { get; private set; }

        // Asked while a file exists but cannot be opened; return true to try again
        public Func<string, bool> AskRetryLocked { get; set; }

        public string DataDir { get { return _dataDir; } }

        public DataStore(string appBaseDir)
        {
            _dataDir = Path.Combine(appBaseDir, "data");
            if (!Directory.Exists(_dataDir))
                Directory.CreateDirectory(_dataDir);

            _deadlinesPath = Path.Combine(_dataDir, "deadlines.json");
            _configPath = Path.Combine(_dataDir, "config.json");
            _backupDir = Path.Combine(_dataDir, "backups");

            string legacyDeadlines = Path.Combine(appBaseDir, "deadlines.json");
            if (!File.Exists(_deadlinesPath) && File.Exists(legacyDeadlines))
            {
                try { File.Copy(legacyDeadlines, _deadlinesPath, false); } catch { }
            }
        }

        public List<DeadlineItem> LoadDeadlines()
        {
            var result = new List<DeadlineItem>();
            var arr = LoadRoot<List<object>>(_deadlinesPath, "Danh sách deadline") as List<object>;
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
            return result;
        }

        public bool SaveDeadlines(List<DeadlineItem> items)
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
            return SaveJson(_deadlinesPath, sb.ToString());
        }

        public AppConfig LoadConfig()
        {
            var cfg = new AppConfig();
            var map = LoadRoot<Dictionary<string, object>>(_configPath, "Cài đặt") as Dictionary<string, object>;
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
                cfg.subTaskReminders = GetStr(map, "subTaskReminders", "light");
                cfg.sortBy = GetStr(map, "sortBy", "due");
                cfg.customPets = GetCustomPets(map, "customPets");
                cfg.savedTags = GetSavedTags(map, "savedTags");
                cfg.petStateScales = GetPetStateScales(map, "petStateScales", cfg);
            }

            cfg.Normalize();
            return cfg;
        }

        public bool SaveConfig(AppConfig cfg)
        {
            if (cfg == null) return false;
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
            WritePetStateScales(sb, "petStateScales", cfg.petStateScales);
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
            WriteKvStr(sb, "subTaskReminders", cfg.subTaskReminders, true, "  ");
            WriteKvStr(sb, "sortBy", cfg.sortBy, true, "  ");
            WriteCustomPets(sb, "customPets", cfg.customPets, true);
            WriteSavedTags(sb, "savedTags", cfg.savedTags);
            sb.Append("}");
            return SaveJson(_configPath, sb.ToString());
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
                var st = new SubTaskItem(txt, GetBool(itemMap, "done", false));
                st.id = GetStr(itemMap, "id", st.id);
                st.due = GetStr(itemMap, "due", "");
                st.start = GetStr(itemMap, "start", "");
                st.notified = GetIntList(itemMap, "notified", null);
                st.snoozedUntil = GetStr(itemMap, "snoozedUntil", "");
                res.Add(st);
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
                    sb.Append(", \"done\": ").Append(st.done ? "true" : "false");
                    sb.Append(", \"id\": ");
                    AppendEscaped(sb, st.id ?? "");
                    if (!string.IsNullOrEmpty(st.due))
                    {
                        sb.Append(", \"due\": ");
                        AppendEscaped(sb, st.due);
                        if (!string.IsNullOrEmpty(st.start))
                        {
                            sb.Append(", \"start\": ");
                            AppendEscaped(sb, st.start);
                        }
                        sb.Append(", \"notified\": [").Append(string.Join(", ", st.notified)).Append("]");
                        if (!string.IsNullOrEmpty(st.snoozedUntil))
                        {
                            sb.Append(", \"snoozedUntil\": ");
                            AppendEscaped(sb, st.snoozedUntil);
                        }
                    }
                    sb.Append(" }");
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

        private static void WritePetStateScales(StringBuilder sb, string k, Dictionary<string, List<int>> scales)
        {
            sb.Append("  \"").Append(k).Append("\": {");
            bool first = true;
            if (scales != null)
            {
                foreach (var kv in scales)
                {
                    if (kv.Value == null) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.AppendLine();
                    sb.Append("    ");
                    AppendEscaped(sb, kv.Key);
                    sb.Append(": [").Append(string.Join(", ", kv.Value)).Append("]");
                }
            }
            if (!first) { sb.AppendLine(); sb.Append("  "); }
            sb.AppendLine("},");
        }

        private static Dictionary<string, List<int>> GetPetStateScales(Dictionary<string, object> m, string k, AppConfig cfg)
        {
            var res = new Dictionary<string, List<int>>();
            object v;
            if (!m.TryGetValue(k, out v)) return res;
            var d = v as Dictionary<string, object>;
            if (d == null) return res;
            foreach (string style in d.Keys)
            {
                // Drop entries left behind by GIF pets that were deleted in an earlier session
                if (style.StartsWith("custom:") && cfg.FindCustomPet(style) == null) continue;
                res[style] = GetIntList(d, style, null);
            }
            return res;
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

        // Loads a JSON file whose root must be T. A damaged, unreadable or missing file is never treated as "empty":
        // the newest intact backup is used instead, and the original is kept in data/backups for manual recovery.
        private object LoadRoot<T>(string path, string label) where T : class
        {
            bool exists = File.Exists(path);
            bool unreadable = false;
            object partial = null;
            if (exists)
            {
                bool clean;
                object root = ReadJson(path, out clean, out unreadable);
                while (unreadable && AskRetryLocked != null && AskRetryLocked(path))
                    root = ReadJson(path, out clean, out unreadable);
                if (clean && root is T)
                {
                    BackupDaily(path);
                    return root;
                }
                partial = root as T;
            }

            string usedBackup = null;
            object recovered = null;
            foreach (string candidate in BackupCandidates(path))
            {
                bool clean, blocked;
                object root = ReadJson(candidate, out clean, out blocked);
                if (clean && root is T)
                {
                    recovered = root;
                    usedBackup = candidate;
                    break;
                }
            }
            if (!exists && recovered == null) return null; // Genuine first run

            _untrusted.Add(path);
            string kept = null;
            if (exists)
            {
                try { kept = SetAside(path); }
                catch { } // Still locked: SaveJson retries this before it writes anything
            }

            var sb = new StringBuilder();
            sb.Append(label).Append(!exists ? ": không tìm thấy file dữ liệu. " : (unreadable ? ": không mở được file dữ liệu. " : ": file dữ liệu bị hỏng. "));
            if (recovered != null)
                sb.AppendFormat("Đã khôi phục từ bản sao lưu lúc {0}.", File.GetLastWriteTime(usedBackup).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
            else if (partial != null)
                sb.Append("Không có bản sao lưu, chỉ đọc lại được một phần.");
            else
                sb.Append("Không có bản sao lưu để khôi phục.");
            if (kept != null) sb.Append("\nFile gốc được giữ tại: ").Append(kept);
            else if (exists) sb.Append("\nFile gốc sẽ được cất vào thư mục data\\backups trước khi lưu bản mới.");
            LoadWarning = LoadWarning == null ? sb.ToString() : LoadWarning + "\n\n" + sb;

            return recovered ?? partial;
        }

        private static object ReadJson(string path, out bool clean, out bool unreadable)
        {
            clean = false;
            unreadable = false;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return MiniJson.Parse(File.ReadAllText(path, Encoding.UTF8), out clean);
                }
                catch (Exception)
                {
                    // Antivirus / sync tools often hold the file only briefly
                    if (attempt >= 4)
                    {
                        unreadable = true;
                        return null;
                    }
                    Thread.Sleep(150);
                }
            }
        }

        // Newest first: the previous save, then the daily copies
        private List<string> BackupCandidates(string path)
        {
            var list = new List<string>();
            if (File.Exists(path + ".bak")) list.Add(path + ".bak");
            list.AddRange(DailyBackups(path));
            return list;
        }

        private List<string> DailyBackups(string path)
        {
            var list = new List<string>();
            try
            {
                if (Directory.Exists(_backupDir))
                    list.AddRange(Directory.GetFiles(_backupDir, Path.GetFileNameWithoutExtension(path) + "-????-??-??.json"));
            }
            catch { }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            list.Reverse();
            return list;
        }

        // Keeps the first intact version of each day. Best effort: a failed backup must not block the app.
        private void BackupDaily(string path)
        {
            try
            {
                string target = Path.Combine(_backupDir, Path.GetFileNameWithoutExtension(path)
                    + DateTime.Now.ToString("-yyyy-MM-dd", CultureInfo.InvariantCulture) + ".json");
                if (File.Exists(target) || !File.Exists(path) || new FileInfo(path).Length <= 2) return; // "[]" is not worth a slot
                Directory.CreateDirectory(_backupDir);
                File.Copy(path, target, false);
                var all = DailyBackups(path);
                for (int i = DailyBackupsKept; i < all.Count; i++)
                    File.Delete(all[i]);
            }
            catch { }
        }

        private string SetAside(string path)
        {
            if (!File.Exists(path)) return null;
            Directory.CreateDirectory(_backupDir);
            string target = Path.Combine(_backupDir, Path.GetFileNameWithoutExtension(path) + "-damaged-"
                + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".json");
            File.Move(path, target);
            return target;
        }

        // Returns false when nothing was written; the previous file is then still intact
        private bool SaveJson(string path, string content)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (_untrusted.Contains(path))
                    {
                        SetAside(path);
                        _untrusted.Remove(path);
                    }
                    BackupDaily(path);
                    WriteAtomic(path, content);
                    return true;
                }
                catch (Exception)
                {
                    if (attempt >= 2) return false;
                    Thread.Sleep(100);
                }
            }
        }

        private static void WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true); // On disk before the swap, so a power cut cannot leave an empty file
            }
            if (File.Exists(path))
                File.Replace(tmp, path, path + ".bak", true);
            else
                File.Move(tmp, path);
        }

        // Fast minimal recursive-descent JSON parser (zero external assemblies)
        private sealed class MiniJson
        {
            private readonly string _s;
            private int _i;
            private bool _malformed;

            private MiniJson(string s) { _s = s; _i = 0; }

            // Reads as much as possible; clean is false when the text is truncated or otherwise not valid JSON
            public static object Parse(string s, out bool clean)
            {
                clean = false;
                if (string.IsNullOrEmpty(s)) return null;
                var p = new MiniJson(s);
                object root = p.ReadValue();
                p.SkipWs();
                clean = !p._malformed && p._i >= s.Length;
                return root;
            }

            private object ReadLiteral(string word, object value)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) _malformed = true;
                _i += word.Length;
                return value;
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
                if (_i >= _s.Length) { _malformed = true; return null; }
                char c = _s[_i];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't') return ReadLiteral("true", true);
                if (c == 'f') return ReadLiteral("false", false);
                if (c == 'n') return ReadLiteral("null", null);
                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject()
            {
                var d = new Dictionary<string, object>();
                _i++; // '{'
                SkipWs();
                if (_i < _s.Length && _s[_i] == '}') { _i++; return d; }
                while (true)
                {
                    SkipWs();
                    string key = ReadString();
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ':') _i++;
                    else _malformed = true;
                    object val = ReadValue();
                    if (key != null) d[key] = val;
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ',') { _i++; continue; }
                    if (_i < _s.Length && _s[_i] == '}') { _i++; break; }
                    _malformed = true;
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
                while (true)
                {
                    list.Add(ReadValue());
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ',') { _i++; continue; }
                    if (_i < _s.Length && _s[_i] == ']') { _i++; break; }
                    _malformed = true;
                    break;
                }
                return list;
            }

            private string ReadString()
            {
                if (_i >= _s.Length || _s[_i] != '"') { _malformed = true; return ""; }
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
                _malformed = true; // Closing quote missing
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
                if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Any, CultureInfo.InvariantCulture, out v))
                    _malformed = true;
                return v;
            }
        }
    }
}
