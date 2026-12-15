// Equalizer: presets, per-output profiles, and the Equalizer APO config file that applies them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace SoundSwitcher
{
    /// <summary>EQ settings of one output (a device, or one G6 jack).</summary>
    public class EqProfile
    {
        public string Preset = "flat";
        public float[] Custom = new float[Eq.BandCount];

        public float[] Gains { get { return Preset == "custom" ? Custom : Eq.PresetGains(Preset); } }

        public string Serialize()
        {
            string[] g = new string[Eq.BandCount];
            for (int i = 0; i < g.Length; i++) g[i] = Custom[i].ToString("0.#", CultureInfo.InvariantCulture);
            return Preset + "|" + string.Join(",", g);
        }

        public static EqProfile Parse(string s)
        {
            EqProfile p = new EqProfile();
            string[] parts = s.Split('|');
            if (Eq.PresetIndex(parts[0]) >= 0) p.Preset = parts[0];
            if (parts.Length > 1)
            {
                string[] g = parts[1].Split(',');
                for (int i = 0; i < g.Length && i < Eq.BandCount; i++)
                {
                    float v;
                    if (float.TryParse(g[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) p.Custom[i] = Eq.Clamp(v);
                }
            }
            return p;
        }

        public EqProfile Clone()
        {
            EqProfile p = new EqProfile { Preset = Preset };
            Array.Copy(Custom, p.Custom, Eq.BandCount);
            return p;
        }
    }

    public static class Eq
    {
        public const int BandCount = 10;
        public const float MaxGain = 12f;
        public static readonly int[] Bands = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };

        public static readonly string[] PresetIds = { "flat", "bass", "treble", "vocal", "game", "movie", "music", "custom" };
        public static readonly string[] PresetNames = { "플랫", "저음 강화", "고음 강화", "보컬", "게임 (발소리)", "영화", "음악", "사용자 지정" };
        static readonly float[][] PresetValues = {
            new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            new float[] { 6, 5, 4, 2, 0, 0, 0, 0, 0, 0 },
            new float[] { 0, 0, 0, 0, 0, 1, 2, 4, 5, 6 },
            new float[] { -2, -2, -1, 0, 2, 4, 4, 2, 0, -1 },
            new float[] { -3, -3, -2, -1, 0, 1, 3, 5, 4, 2 },   // footsteps: less rumble, more 2-8 kHz
            new float[] { 4, 3, 2, 0, -1, 0, 1, 2, 3, 3 },
            new float[] { 4, 3, 1, 0, -1, -1, 0, 2, 3, 4 },
            null };

        public static int PresetIndex(string id) { return Array.IndexOf(PresetIds, id); }
        public static string PresetName(string id) { int i = PresetIndex(id); return i >= 0 ? PresetNames[i] : id; }
        public static float[] PresetGains(string id)
        {
            int i = PresetIndex(id);
            return i >= 0 && PresetValues[i] != null ? (float[])PresetValues[i].Clone() : new float[BandCount];
        }
        public static string BandLabel(int i) { int f = Bands[i]; return f >= 1000 ? (f / 1000) + "k" : f.ToString(); }
        public static float Clamp(float v) { return Math.Max(-MaxGain, Math.Min(MaxGain, v)); }

        public static bool IsFlat(float[] g) { foreach (float v in g) if (Math.Abs(v) > 0.01f) return false; return true; }

        /// <summary>Negative gain that keeps the loudest boost from clipping.</summary>
        public static float Preamp(float[] g)
        {
            float max = 0;
            foreach (float v in g) max = Math.Max(max, v);
            return -max;
        }

        public static string Db(float v) { return (v > 0.04f ? "+" : "") + v.ToString("0.0", CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// Equalizer APO integration. Sound Switcher owns config\SoundSwitcher.txt (one Device: section per
    /// output) and makes config.txt include it. Equalizer APO reloads the files as soon as they change.
    /// </summary>
    public static class EqApo
    {
        public const string FileName = "SoundSwitcher.txt";
        const string ApoClsid = "{EACD2258-FCAC-4FF4-B36D-419E924A6D79}";
        public const string DownloadUrl = "https://sourceforge.net/projects/equalizerapo/files/latest/download";

        static RegistryKey Hklm() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public static string InstallPath
        {
            get
            {
                try
                {
                    using (RegistryKey b = Hklm())
                    using (RegistryKey k = b.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
                    {
                        string p = k == null ? null : k.GetValue("InstallPath") as string;
                        return p != null && Directory.Exists(p) ? p : null;
                    }
                }
                catch { return null; }
            }
        }

        public static bool Installed { get { return InstallPath != null; } }

        public static string ConfigDir
        {
            get
            {
                try
                {
                    using (RegistryKey b = Hklm())
                    using (RegistryKey k = b.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
                    {
                        string p = k == null ? null : k.GetValue("ConfigPath") as string;
                        if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) return p;
                    }
                }
                catch { }
                string ip = InstallPath;
                return ip == null ? null : Path.Combine(ip, "config");
            }
        }

        public static string ConfiguratorPath
        {
            get
            {
                string ip = InstallPath;
                if (ip == null) return null;
                string p = Path.Combine(ip, "DeviceSelector.exe");          // 1.4 and later
                return File.Exists(p) ? p : Path.Combine(ip, "Configurator.exe");
            }
        }

        /// <summary>"{0.0.0.00000000}.{guid}" -> "{guid}"</summary>
        public static string Guid(string deviceId)
        {
            int i = deviceId.LastIndexOf('{');
            return i >= 0 ? deviceId.Substring(i) : deviceId;
        }

        /// <summary>Whether Equalizer APO was installed on this endpoint with its device selector.</summary>
        public static bool EnabledFor(string deviceId)
        {
            if (!Installed || deviceId == null) return false;
            string guid = Guid(deviceId);
            try
            {
                using (RegistryKey b = Hklm())
                {
                    using (RegistryKey k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\" + guid + @"\FxProperties"))
                        if (k != null)
                            foreach (string n in k.GetValueNames())
                            {
                                object v = k.GetValue(n);
                                string s = v as string;
                                if (s == null && v is string[]) s = string.Join(";", (string[])v);
                                if (s != null && s.IndexOf(ApoClsid, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                            }
                    using (RegistryKey k = b.OpenSubKey(@"SOFTWARE\EqualizerAPO\Child APOs\" + guid))
                        if (k != null) return true;
                }
            }
            catch { }
            return false;
        }

        static string lastWritten;

        /// <summary>Writes the profile of each output. Returns null, or an error message.</summary>
        public static string Write(List<KeyValuePair<string, float[]>> outputs, out bool accessDenied)
        {
            accessDenied = false;
            string dir = ConfigDir;
            if (dir == null) return "Equalizer APO가 설치되어 있지 않습니다.";
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Sound Switcher가 자동으로 만드는 파일입니다. 직접 고치면 덮어써집니다.");
            foreach (KeyValuePair<string, float[]> o in outputs)
            {
                float[] g = o.Value;
                if (g == null || Eq.IsFlat(g)) continue;
                sb.AppendLine("Device: " + Guid(o.Key));
                sb.AppendLine("Preamp: " + Eq.Preamp(g).ToString("0.0", CultureInfo.InvariantCulture) + " dB");
                List<string> pairs = new List<string>();
                for (int i = 0; i < Eq.BandCount; i++)
                    pairs.Add(Eq.Bands[i] + " " + g[i].ToString("0.0", CultureInfo.InvariantCulture));
                sb.AppendLine("GraphicEQ: " + string.Join("; ", pairs.ToArray()));
            }
            sb.AppendLine("Device: all");
            string text = sb.ToString();
            try
            {
                EnsureIncluded(dir);
                string path = Path.Combine(dir, FileName);
                if (text == lastWritten && File.Exists(path)) return null;
                if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != text)
                    File.WriteAllText(path, text, new UTF8Encoding(false));
                lastWritten = text;
                return null;
            }
            catch (UnauthorizedAccessException) { accessDenied = true; return "Equalizer APO 설정 폴더에 쓸 권한이 없습니다."; }
            catch (Exception ex) { App.Log(ex); return ex.Message; }
        }

        /// <summary>Makes config.txt load only our file (the original is kept as a backup).</summary>
        static void EnsureIncluded(string dir)
        {
            string cfg = Path.Combine(dir, "config.txt");
            string include = "Include: " + FileName;
            if (File.Exists(cfg))
            {
                foreach (string line in File.ReadAllLines(cfg))
                    if (line.Trim().Equals(include, StringComparison.OrdinalIgnoreCase)) return;
                string backup = Path.Combine(dir, "config.before-soundswitcher.txt");
                if (!File.Exists(backup)) File.Copy(cfg, backup);
            }
            File.WriteAllText(cfg,
                "# Sound Switcher가 이퀄라이저를 관리합니다. 원래 설정은 config.before-soundswitcher.txt 에 있습니다.\r\n" +
                include + "\r\n", new UTF8Encoding(false));
        }

        /// <summary>One UAC prompt: lets normal users write the config folder.</summary>
        public static bool GrantWrite()
        {
            string dir = ConfigDir;
            if (dir == null) return false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "icacls.exe"),
                    "\"" + dir + "\" /grant *S-1-5-32-545:(OI)(CI)M /T /Q")
                { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
                using (Process p = Process.Start(psi)) { p.WaitForExit(15000); return p.ExitCode == 0; }
            }
            catch (Exception ex) { App.Log(ex); return false; }
        }

        /// <summary>Opens Equalizer APO's device selector (needs admin rights).</summary>
        public static void OpenConfigurator()
        {
            string p = ConfiguratorPath;
            if (p == null || !File.Exists(p)) { Process.Start(DownloadUrl); return; }
            try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true, Verb = "runas" }); }
            catch (Exception ex) { App.Log(ex); }
        }
    }
}
