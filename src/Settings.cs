using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SoundSwitcher
{
    public class Hotkey
    {
        public int Mods;  // Native.MOD_*
        public int Vk;
        public Hotkey(int mods, int vk) { Mods = mods; Vk = vk; }

        public static Hotkey Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] p = s.Split(':');
            int m, v;
            if (p.Length != 2 || !int.TryParse(p[0], out m) || !int.TryParse(p[1], out v) || v == 0) return null;
            return new Hotkey(m, v);
        }
        public string Serialize() { return Mods + ":" + Vk; }
        public bool SameAs(Hotkey o) { return o != null && o.Mods == Mods && o.Vk == Vk; }

        /// <summary>
        /// Keys that may be used without Ctrl/Alt/Shift/Win: everything except normal typing and
        /// navigation keys. This covers F1-F24, media/volume/launch keys and the extra keys that
        /// mechanical keyboards send for Fn combinations.
        /// </summary>
        public static bool AllowedAlone(int vk)
        {
            if (vk <= 0 || vk >= 0xFF || vk == 0xE7) return false;    // 0xE7 = VK_PACKET (injected text)
            if (vk == 0x08 || vk == 0x09 || vk == 0x0D || vk == 0x1B || vk == 0x20) return false; // back, tab, enter, esc, space
            if (vk >= 0x21 && vk <= 0x28) return false;   // page/home/end/arrows
            if (vk == 0x2E) return false;                 // delete
            if (vk >= 0x30 && vk <= 0x5A) return false;  // digits, letters
            if (vk >= 0x60 && vk <= 0x6F) return false;   // numpad
            if (vk >= 0xBA && vk <= 0xC0) return false;   // ; = , - . / `
            if (vk >= 0xDB && vk <= 0xDF) return false;   // [ \ ] '
            if (vk == 0xE2) return false;
            return true;
        }

        public static string ModsText(int mods)
        {
            List<string> parts = new List<string>();
            if ((mods & Native.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((mods & Native.MOD_ALT) != 0) parts.Add("Alt");
            if ((mods & Native.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((mods & Native.MOD_WIN) != 0) parts.Add("Win");
            return string.Join(" + ", parts.ToArray());
        }

        public override string ToString()
        {
            string m = ModsText(Mods);
            return m.Length > 0 ? m + " + " + KeyName(Vk) : KeyName(Vk);
        }

        static string KeyName(int vk)
        {
            Keys k = (Keys)vk;
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (vk - (int)Keys.D0))).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (vk - (int)Keys.NumPad0);
            switch (k)
            {
                case Keys.Oemtilde: return "`";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.Oem6: return "]";
                case Keys.Oem5: return "\\";
                case Keys.Oem1: return ";";
                case Keys.Oem7: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.Next: return "PageDown";
                case Keys.Prior: return "PageUp";
                case Keys.Return: return "Enter";
                case Keys.Multiply: return "Num *";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
                case Keys.Divide: return "Num /";
                case Keys.Decimal: return "Num .";
                case Keys.Pause: return "Pause";
                case Keys.Scroll: return "ScrollLock";
                case Keys.PrintScreen: return "PrtSc";
                case Keys.Apps: return "메뉴 키";
                case Keys.VolumeUp: return "볼륨 +";
                case Keys.VolumeDown: return "볼륨 -";
                case Keys.VolumeMute: return "음소거";
                case Keys.MediaPlayPause: return "재생/일시정지";
                case Keys.MediaNextTrack: return "다음 곡";
                case Keys.MediaPreviousTrack: return "이전 곡";
                case Keys.MediaStop: return "정지";
                case Keys.LaunchMail: return "메일 키";
                case Keys.SelectMedia: return "미디어 키";
                case Keys.LaunchApplication1: return "내 PC 키";
                case Keys.LaunchApplication2: return "계산기 키";
                case Keys.BrowserBack: return "브라우저 뒤로";
                case Keys.BrowserForward: return "브라우저 앞으로";
                case Keys.BrowserRefresh: return "브라우저 새로고침";
                case Keys.BrowserStop: return "브라우저 중지";
                case Keys.BrowserSearch: return "검색 키";
                case Keys.BrowserFavorites: return "즐겨찾기 키";
                case Keys.BrowserHome: return "홈 키";
            }
            string name = k.ToString();
            int n;
            return int.TryParse(name, out n) ? "키 #" + vk : name;
        }
    }

    public class Settings
    {
        public bool Notify = true;
        public string G6Mode = "";  // last G6 jack: "headphones" | "speakers" | "" (never set)
        public Hotkey Cycle;
        public Hotkey G6Toggle;
        public Hotkey Mute;
        public bool EqOn = true;
        public Hotkey EqToggle;
        public Hotkey EqCycle;
        public Dictionary<string, EqProfile> Eq = new Dictionary<string, EqProfile>(); // profile key -> EQ
        public Dictionary<string, Hotkey> Hotkeys = new Dictionary<string, Hotkey>();
        public List<string> Order = new List<string>();          // device keys, user order (cycle order)
        public HashSet<string> Hidden = new HashSet<string>();    // keys not shown in the list
        public Dictionary<string, string[]> Known = new Dictionary<string, string[]>(); // key -> icon, title, subtitle
        public bool IsNew;

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoundSwitcher"); }
        }
        static string FilePath { get { return Path.Combine(Dir, "settings.txt"); } }

        public static Settings Load()
        {
            Settings s = new Settings();
            if (!File.Exists(FilePath)) { s.IsNew = true; return s; }
            bool sawMute = false;
            foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (k == "notify") s.Notify = v != "0";
                else if (k == "g6mode") s.G6Mode = v;
                else if (k == "cycle") s.Cycle = Hotkey.Parse(v);
                else if (k == "g6toggle") s.G6Toggle = Hotkey.Parse(v);
                else if (k == "mute") { s.Mute = Hotkey.Parse(v); sawMute = true; }
                else if (k == "eqon") s.EqOn = v != "0";
                else if (k == "eqtoggle") s.EqToggle = Hotkey.Parse(v);
                else if (k == "eqcycle") s.EqCycle = Hotkey.Parse(v);
                else if (k.StartsWith("eq.")) s.Eq[k.Substring(3)] = EqProfile.Parse(v);
                else if (k == "order") s.Order = Split(v);
                else if (k == "hidden") s.Hidden = new HashSet<string>(Split(v));
                else if (k.StartsWith("known."))
                {
                    string[] p = v.Split('|');
                    if (p.Length == 3) s.Known[k.Substring(6)] = p;
                }
                else if (k.StartsWith("hotkey."))
                {
                    string key = k.Substring(7);
                    if (key == "g6:headphones") key = Target.G6Key;   // older format
                    else if (key == "g6:speakers") continue;
                    Hotkey h = Hotkey.Parse(v);
                    if (h != null) s.Hotkeys[key] = h;
                }
            }
            // Settings saved before the mute hotkey existed get its default.
            if (!sawMute) s.Mute = new Hotkey(Native.MOD_CONTROL | Native.MOD_ALT, (int)Keys.M);
            return s;
        }

        static List<string> Split(string v)
        {
            List<string> r = new List<string>();
            foreach (string p in v.Split('|')) if (p.Length > 0) r.Add(p);
            return r;
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("notify=" + (Notify ? "1" : "0"));
            sb.AppendLine("g6mode=" + G6Mode);
            sb.AppendLine("cycle=" + (Cycle == null ? "" : Cycle.Serialize()));
            sb.AppendLine("g6toggle=" + (G6Toggle == null ? "" : G6Toggle.Serialize()));
            sb.AppendLine("mute=" + (Mute == null ? "" : Mute.Serialize()));
            sb.AppendLine("eqon=" + (EqOn ? "1" : "0"));
            sb.AppendLine("eqtoggle=" + (EqToggle == null ? "" : EqToggle.Serialize()));
            sb.AppendLine("eqcycle=" + (EqCycle == null ? "" : EqCycle.Serialize()));
            sb.AppendLine("order=" + string.Join("|", Order.ToArray()));
            sb.AppendLine("hidden=" + string.Join("|", new List<string>(Hidden).ToArray()));
            foreach (KeyValuePair<string, string[]> kv in Known)
                sb.AppendLine("known." + kv.Key + "=" + string.Join("|", Array.ConvertAll(kv.Value, x => (x ?? "").Replace("|", "/"))));
            foreach (KeyValuePair<string, EqProfile> kv in Eq)
                sb.AppendLine("eq." + kv.Key + "=" + kv.Value.Serialize());
            foreach (KeyValuePair<string, Hotkey> kv in Hotkeys)
                if (kv.Value != null) sb.AppendLine("hotkey." + kv.Key + "=" + kv.Value.Serialize());
            File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            IsNew = false;
        }

        // ---- Start with Windows (HKCU Run) ----
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "SoundSwitcher";

        public static string LaunchCommand(string root, bool tray)
        {
            string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
            return "\"" + Path.Combine(sys, "conhost.exe") + "\" --headless \"" +
                   Path.Combine(sys, @"WindowsPowerShell\v1.0\powershell.exe") +
                   "\" -NoProfile -ExecutionPolicy Bypass -File \"" +
                   Path.Combine(root, "SoundSwitcher.ps1") + "\"" + (tray ? " -Tray" : "");
        }

        public static bool GetStartup()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(RunName) != null;
        }

        public static void SetStartup(bool on, string root)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunName, LaunchCommand(root, true));
                else if (k.GetValue(RunName) != null) k.DeleteValue(RunName);
            }
        }
    }

    /// <summary>A switchable output: a Windows endpoint. The G6 is one target whose jack is chosen separately.</summary>
    public class Target
    {
        public const string G6Key = "g6";
        public string Key;        // device id, or "g6"
        public string DeviceId;
        public bool IsG6;
        public string Title;
        public string Subtitle;   // static description (not used for G6)
        public string Icon;       // headphones | speaker | soundbar

        public static List<Target> Build(List<AudioDevice> devices)
        {
            List<Target> list = new List<Target>();
            foreach (AudioDevice d in devices)
            {
                if (G6.IsG6(d))
                {
                    list.Add(new Target { Key = G6Key, DeviceId = d.Id, IsG6 = true, Title = d.Name, Subtitle = "헤드셋/스피커", Icon = "headphones" });
                    continue;
                }
                string lower = (d.Name + " " + d.Description).ToLowerInvariant();
                string icon = (d.FormFactor == 3 || d.FormFactor == 5 || lower.Contains("headphone") || lower.Contains("headset") || lower.Contains("헤드"))
                    ? "headphones" : (lower.Contains("stage") || lower.Contains("bar") ? "soundbar" : "speaker");
                string sub = d.Description;
                if (sub == "스피커" || sub.Equals("Speakers", StringComparison.OrdinalIgnoreCase) || d.Name.Contains(sub)) sub = "";
                list.Add(new Target { Key = d.Id, DeviceId = d.Id, Title = d.Name, Subtitle = sub, Icon = icon });
            }
            return list;
        }
    }
}
