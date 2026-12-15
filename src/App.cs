// Tray-resident application: hotkeys, tray menu, device switching.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SoundSwitcher
{
    public class App : ApplicationContext
    {
        public const string CycleKey = "*cycle*";
        public const string G6ToggleKey = "*g6toggle*";
        public const string MuteKey = "*mute*";
        public const string EqToggleKey = "*eqtoggle*";
        public const string EqCycleKey = "*eqcycle*";
        const int CycleId = 9000, G6ToggleId = 9001, MuteId = 9002, EqToggleId = 9003, EqCycleId = 9004;
        static readonly int[] FixedIds = { CycleId, G6ToggleId, MuteId, EqToggleId, EqCycleId };

        public static void Run(string root, bool startInTray)
        {
            bool created;
            Mutex mutex = new Mutex(true, @"Local\SoundSwitcher_SingleInstance", out created);
            int showMsg = Native.RegisterWindowMessage("SoundSwitcher_ShowSettings");
            if (!created)
            {
                // Already running: ask that instance to open its window.
                if (!startInTray) Native.PostMessage(new IntPtr(0xFFFF), showMsg, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            try
            {
                try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-2))) Native.SetProcessDPIAware(); }
                catch (EntryPointNotFoundException) { Native.SetProcessDPIAware(); }
                Shell.SetProcessAppId();   // own taskbar group/icon instead of PowerShell's
                Application.EnableVisualStyles();
                try { Application.SetCompatibleTextRenderingDefault(false); } catch (InvalidOperationException) { }
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f;
                Theme.AssetDir = Path.Combine(root, "assets");
                Application.ThreadException += (s, e) => Log(e.Exception);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                Application.Run(new App(root, startInTray, showMsg));
            }
            finally { mutex.ReleaseMutex(); mutex.Dispose(); }
        }

        public static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), DateTime.Now + "  " + ex + Environment.NewLine);
            }
            catch { }
        }

        public static void Trace(string s)
        {
            if (Environment.GetEnvironmentVariable("SOUNDSWITCHER_TRACE") != "1") return;
            try { File.AppendAllText(Path.Combine(Settings.Dir, "trace.log"), DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + Environment.NewLine); } catch { }
        }

        readonly string root;
        public string Root { get { return root; } }
        public readonly Settings Settings;
        public List<Target> Connected = new List<Target>(); // every active output
        public List<Target> Targets = new List<Target>();   // shown in the list, in user order
        public string CurrentKey;
        public string CurrentName = "";
        public List<string> FailedKeys = new List<string>();
        public readonly Icon AppIcon;

        readonly SynchronizationContext ui;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly HotkeyWindow hotkeyWindow;
        readonly AudioNotifier notifier;
        readonly Osd osd = new Osd();
        readonly Dictionary<int, string> hotkeyIds = new Dictionary<int, string>();
        MainForm form;
        EqForm eqForm;
        public string EqError;            // last Equalizer APO write error (null = fine)
        public bool EqAccessDenied;
        IntPtr trayIconHandle = IntPtr.Zero;
        int suspendCount;
        int refreshPending;
        bool g6WasPresent;
        IAudioEndpointVolume volume;          // mute control of the current default output
        string volumeDeviceId;
        readonly VolumeWatcher volumeWatcher = new VolumeWatcher();
        bool lastMuted;

        App(string root, bool startInTray, int showMsg)
        {
            this.root = root;
            ui = SynchronizationContext.Current;
            AppIcon = new Icon(Path.Combine(root, @"assets\app.ico"));
            Settings = Settings.Load();

            hotkeyWindow = new HotkeyWindow(this, showMsg);

            menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), Font = new Font("Segoe UI", 10f), ShowImageMargin = true, ShowCheckMargin = false };
            menu.ImageScalingSize = new Size(Theme.S(18), Theme.S(18));
            menu.Opening += delegate { BuildMenu(); };
            tray = new NotifyIcon { ContextMenuStrip = menu, Icon = AppIcon, Text = "Sound Switcher", Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

            notifier = new AudioNotifier();
            notifier.Changed += QueueRefresh;
            volumeWatcher.Changed += delegate { ui.Post(delegate { OnVolumeChanged(); }, null); };
            Audio.Enumerator.RegisterEndpointNotificationCallback(notifier);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            Refresh();
            if (Settings.IsNew) FirstRunDefaults();
            List<string> failed = RegisterHotkeys();
            if (failed.Count > 0)
                osd.Display("cycle", "일부 단축키를 등록하지 못했습니다", "다른 프로그램이 사용 중입니다. 설정에서 바꿔 주세요.", true);
            if (!startInTray || Settings.IsNew) ShowSettings();
        }

        void FirstRunDefaults()
        {
            int n = 1;
            foreach (Target t in Targets)
                if (n <= 9) Settings.Hotkeys[t.Key] = new Hotkey(Native.MOD_CONTROL | Native.MOD_ALT, (int)Keys.D0 + n++);
            Settings.Cycle = new Hotkey(Native.MOD_CONTROL | Native.MOD_ALT, (int)Keys.S);
            Settings.G6Toggle = new Hotkey(Native.MOD_CONTROL | Native.MOD_ALT, (int)Keys.G);
            Settings.Mute = new Hotkey(Native.MOD_CONTROL | Native.MOD_ALT, (int)Keys.M);
            Settings.Save();
            Settings.IsNew = true; // still show the window on first run
            try { Settings.SetStartup(true, root); } catch (Exception ex) { Log(ex); }
        }

        // ---------- state ----------

        void QueueRefresh()
        {
            // Notifications arrive on a COM thread, often several at once: coalesce onto the UI thread.
            if (Interlocked.Exchange(ref refreshPending, 1) == 1) return;
            ui.Post(delegate { Interlocked.Exchange(ref refreshPending, 0); Refresh(); }, null);
        }

        public bool G6HeadphonesMode { get { return Settings.G6Mode != "speakers"; } }
        public static string G6ModeText(bool headphones) { return headphones ? "헤드셋 (전면)" : "스피커 (후면)"; }

        public string IconOf(Target t) { return t.IsG6 ? (G6HeadphonesMode ? "headphones" : "speaker") : t.Icon; }
        public string SubtitleOf(Target t) { return t.IsG6 ? G6ModeText(G6HeadphonesMode) : t.Subtitle; }
        public string NameOf(Target t) { string s = SubtitleOf(t); return s.Length > 0 ? t.Title + " · " + s : t.Title; }
        public Target G6Target { get { return Connected.Find(t => t.IsG6); } }
        public bool G6Known { get { return G6Target != null || Settings.Known.ContainsKey(Target.G6Key); } }

        void Refresh()
        {
            try
            {
                Connected = Target.Build(Audio.GetOutputDevices());
                bool changed = false;
                foreach (Target t in Connected)
                {
                    string[] info = { t.Icon, t.Title, t.Subtitle };
                    string[] old;
                    if (!Settings.Known.TryGetValue(t.Key, out old) || string.Join("|", old) != string.Join("|", info)) { Settings.Known[t.Key] = info; changed = true; }
                    if (!Settings.Order.Contains(t.Key))
                    {
                        // New device: G6 goes first, others to the end.
                        if (t.IsG6) Settings.Order.Insert(0, t.Key); else Settings.Order.Add(t.Key);
                        changed = true;
                    }
                }
                if (changed && !Settings.IsNew) Settings.Save();

                Targets = new List<Target>();
                foreach (string key in Settings.Order)
                {
                    if (Settings.Hidden.Contains(key)) continue;
                    Target t = Connected.Find(x => x.Key == key);
                    if (t != null) Targets.Add(t);
                }

                string def = Audio.GetDefaultId();
                Target cur = Connected.Find(t => t.DeviceId == def);
                CurrentKey = cur != null ? cur.Key : null;
                CurrentName = cur != null ? NameOf(cur) : "알 수 없음";
                WatchVolume(def);

                // G6 just appeared (app start or plugged in): restore the last jack.
                Target g6 = G6Target;
                if (g6 != null && !g6WasPresent && Settings.G6Mode.Length > 0)
                {
                    string err = G6.SetOutput(G6HeadphonesMode);
                    Trace("restore G6 " + Settings.G6Mode + ": " + (err ?? "ok"));
                }
                g6WasPresent = g6 != null;

                if (eqForm == null || eqForm.IsDisposed) ApplyEq(null, null);
                UpdateTray();
                if (form != null && !form.IsDisposed) form.OnTargetsChanged();
                if (eqForm != null && !eqForm.IsDisposed) eqForm.OnTargetsChanged();
            }
            catch (Exception ex) { Log(ex); }
        }

        public Target Find(string key) { return Connected.Find(t => t.Key == key); }

        // ---------- mute ----------

        void WatchVolume(string deviceId)
        {
            if (deviceId == volumeDeviceId) return;
            if (volume != null)
            {
                try { volume.UnregisterControlChangeNotify(volumeWatcher); } catch { }
                System.Runtime.InteropServices.Marshal.ReleaseComObject(volume);
                volume = null;
            }
            volumeDeviceId = deviceId;
            volume = Audio.GetVolume(deviceId);
            if (volume != null) volume.RegisterControlChangeNotify(volumeWatcher);
            lastMuted = Muted;
        }

        public bool Muted
        {
            get
            {
                bool m = false;
                try { if (volume != null) volume.GetMute(out m); } catch { }
                return m;
            }
        }

        void OnVolumeChanged()
        {
            bool m = Muted;
            if (m == lastMuted) return;   // only the volume moved
            lastMuted = m;
            UpdateTray();
            if (form != null && !form.IsDisposed) form.OnTargetsChanged();
        }

        public void ToggleMute()
        {
            Target cur = Find(CurrentKey ?? "");
            if (volume == null) { osd.Display("mute", "음소거할 수 없습니다", "현재 출력 장치를 찾지 못했습니다.", true); return; }
            bool mute = !Muted;
            int hr = volume.SetMute(mute, IntPtr.Zero);
            Trace("SetMute " + mute + " hr=" + hr);
            OnVolumeChanged();
            if (hr != 0) osd.Display("mute", "음소거 변경 실패", "오류 " + hr, true);
            else if (Settings.Notify)
                osd.Display(mute ? "mute" : (cur != null ? IconOf(cur) : "speaker"), mute ? "음소거" : "음소거 해제", CurrentName, false);
        }

        public void SwitchTo(Target t)
        {
            if (t.IsG6) { SetG6(G6HeadphonesMode); return; }
            Trace("SwitchTo " + t.Key);
            string error = null;
            try { Audio.SetDefault(t.DeviceId); }
            catch (Exception ex) { Log(ex); error = ex.Message; }
            Refresh();
            if (error != null) osd.Display(t.Icon, t.Title, error, true);
            else if (Settings.Notify) osd.Display(t.Icon, t.Title, t.Subtitle.Length > 0 ? t.Subtitle : "출력 장치 변경", false);
        }

        /// <summary>Makes the G6 the default output and selects its front or rear jack (remembered).</summary>
        public void SetG6(bool headphones)
        {
            Target g6 = G6Target;
            string icon = headphones ? "headphones" : "speaker";
            if (g6 == null) { osd.Display(icon, "Sound BlasterX G6", "G6가 연결되어 있지 않습니다.", true); return; }
            Trace("SetG6 " + (headphones ? "headphones" : "speakers"));
            string error = null;
            try
            {
                Audio.SetDefault(g6.DeviceId);
                error = G6.SetOutput(headphones);
                if (error == null) { Settings.G6Mode = headphones ? "headphones" : "speakers"; Settings.Save(); }
            }
            catch (Exception ex) { Log(ex); error = ex.Message; }
            Refresh();
            if (error != null) osd.Display(icon, G6ModeText(headphones), error, true);
            else if (Settings.Notify) osd.Display(icon, G6ModeText(headphones), g6.Title, false);
        }

        void ToggleG6()
        {
            Target g6 = G6Target;
            // Not on the G6 yet: switch to it with the last jack; on it already: flip the jack.
            if (g6 != null && CurrentKey != Target.G6Key && Settings.G6Mode.Length > 0) SetG6(G6HeadphonesMode);
            else SetG6(!G6HeadphonesMode);
        }

        void Cycle()
        {
            if (Targets.Count == 0) return;
            int idx = Targets.FindIndex(t => t.Key == CurrentKey);
            SwitchTo(Targets[(idx + 1) % Targets.Count]);
        }

        // ---------- equalizer ----------

        /// <summary>EQ profile key of an output: the device key, or one key per G6 jack.</summary>
        public string EqKey(Target t) { return t.IsG6 ? EqKeyG6(G6HeadphonesMode) : t.Key; }
        public static string EqKeyG6(bool headphones) { return headphones ? "g6:headphones" : "g6:speakers"; }

        public EqProfile EqOf(string key)
        {
            EqProfile p;
            return Settings.Eq.TryGetValue(key, out p) ? p : new EqProfile();
        }

        /// <summary>Writes the Equalizer APO config: saved settings, or (while the EQ window is open) its preview.</summary>
        public void ApplyEq(Dictionary<string, EqProfile> profiles, bool? on)
        {
            if (!EqApo.Installed) { EqError = null; EqAccessDenied = false; return; }
            bool enabled = on ?? Settings.EqOn;
            List<KeyValuePair<string, float[]>> outputs = new List<KeyValuePair<string, float[]>>();
            foreach (Target t in Connected)
            {
                string key = EqKey(t);
                EqProfile p;
                if (profiles == null || !profiles.TryGetValue(key, out p)) p = EqOf(key);
                outputs.Add(new KeyValuePair<string, float[]>(t.DeviceId, enabled ? p.Gains : null));
            }
            bool denied;
            EqError = EqApo.Write(outputs, out denied);
            EqAccessDenied = denied;
            if (EqError != null) Trace("EQ write: " + EqError);
        }

        public void SaveEq(Dictionary<string, EqProfile> profiles, bool on)
        {
            foreach (KeyValuePair<string, EqProfile> kv in profiles) Settings.Eq[kv.Key] = kv.Value.Clone();
            Settings.EqOn = on;
            Settings.Save();
            ApplyEq(null, null);
            UpdateTray();
            if (form != null && !form.IsDisposed) form.OnTargetsChanged();
        }

        bool EqReady()
        {
            if (!EqApo.Installed) { osd.Display("eq", "Equalizer APO가 필요합니다", "이퀄라이저 설정 창에서 설치 안내를 확인하세요.", true); return false; }
            return true;
        }

        void ToggleEq()
        {
            if (!EqReady()) return;
            Settings.EqOn = !Settings.EqOn;
            Settings.Save();
            ApplyEq(null, null);
            AfterEqChange();
            Target cur = Find(CurrentKey ?? "");
            if (EqError != null) osd.Display("eq", "이퀄라이저를 바꾸지 못했습니다", EqError, true);
            else if (Settings.Notify)
                osd.Display("eq", Settings.EqOn ? "이퀄라이저 켜짐" : "이퀄라이저 꺼짐",
                    Settings.EqOn && cur != null ? Eq.PresetName(EqOf(EqKey(cur)).Preset) + " · " + CurrentName : CurrentName, false);
        }

        /// <summary>Next preset for the current output (turns the EQ on if it was off).</summary>
        void CycleEqPreset()
        {
            if (!EqReady()) return;
            Target cur = Find(CurrentKey ?? "");
            if (cur == null) return;
            string key = EqKey(cur);
            EqProfile p = EqOf(key).Clone();
            int i = Eq.PresetIndex(p.Preset);
            do { i = (i + 1) % Eq.PresetIds.Length; }
            while (Eq.PresetIds[i] == "custom" && Eq.IsFlat(p.Custom));   // skip an empty custom preset
            p.Preset = Eq.PresetIds[i];
            Settings.Eq[key] = p;
            Settings.EqOn = true;
            Settings.Save();
            ApplyEq(null, null);
            AfterEqChange();
            if (EqError != null) osd.Display("eq", "이퀄라이저를 바꾸지 못했습니다", EqError, true);
            else if (Settings.Notify) osd.Display("eq", "EQ: " + Eq.PresetName(p.Preset), CurrentName, false);
        }

        void AfterEqChange()
        {
            UpdateTray();
            if (form != null && !form.IsDisposed) form.OnTargetsChanged();
            if (eqForm != null && !eqForm.IsDisposed) eqForm.ReloadFromSettings();
        }

        public void ShowEq()
        {
            if (eqForm == null || eqForm.IsDisposed)
            {
                eqForm = new EqForm(this);
                eqForm.FormClosed += delegate { eqForm = null; ApplyEq(null, null); };
            }
            eqForm.Show();
            Native.ShowWindow(eqForm.Handle, 5 /* SW_SHOW */);
            if (eqForm.WindowState == FormWindowState.Minimized) eqForm.WindowState = FormWindowState.Normal;
            eqForm.Activate();
            Native.SetForegroundWindow(eqForm.Handle);
        }

        // ---------- device list editing ----------

        public class DeviceEntry
        {
            public string Key, Title, Subtitle, Icon;
            public bool Connected, Visible;
        }

        public List<DeviceEntry> DeviceEntries()
        {
            List<DeviceEntry> list = new List<DeviceEntry>();
            foreach (string key in Settings.Order)
            {
                string[] info;
                if (!Settings.Known.TryGetValue(key, out info)) continue;
                list.Add(new DeviceEntry
                {
                    Key = key, Icon = info[0], Title = info[1], Subtitle = info[2],
                    Connected = Find(key) != null, Visible = !Settings.Hidden.Contains(key)
                });
            }
            return list;
        }

        public void ApplyDeviceEntries(List<DeviceEntry> entries)
        {
            List<string> keep = new List<string>();
            Settings.Hidden.Clear();
            foreach (DeviceEntry e in entries)
            {
                keep.Add(e.Key);
                if (!e.Visible) Settings.Hidden.Add(e.Key);
            }
            foreach (string key in Settings.Order)
                if (!keep.Contains(key)) { Settings.Known.Remove(key); Settings.Hotkeys.Remove(key); Settings.Eq.Remove(key); }
            Settings.Order = keep;
            Settings.Save();
            RegisterHotkeys();
            Refresh();
        }

        // ---------- hotkeys ----------

        List<string> RegisterHotkeys()
        {
            foreach (int id in hotkeyIds.Keys) Native.UnregisterHotKey(hotkeyWindow.Handle, id);
            foreach (int id in FixedIds) Native.UnregisterHotKey(hotkeyWindow.Handle, id);
            hotkeyIds.Clear();
            if (suspendCount > 0) return FailedKeys;
            List<string> failed = new List<string>();
            int next = 1;
            foreach (KeyValuePair<string, Hotkey> kv in Settings.Hotkeys)
            {
                if (kv.Value == null || Settings.Hidden.Contains(kv.Key)) continue;
                int id = next++;
                if (Native.RegisterHotKey(hotkeyWindow.Handle, id, kv.Value.Mods | Native.MOD_NOREPEAT, kv.Value.Vk)) hotkeyIds[id] = kv.Key;
                else failed.Add(kv.Key);
            }
            if (Settings.Cycle != null && !Native.RegisterHotKey(hotkeyWindow.Handle, CycleId, Settings.Cycle.Mods | Native.MOD_NOREPEAT, Settings.Cycle.Vk))
                failed.Add(CycleKey);
            if (Settings.G6Toggle != null && !Native.RegisterHotKey(hotkeyWindow.Handle, G6ToggleId, Settings.G6Toggle.Mods | Native.MOD_NOREPEAT, Settings.G6Toggle.Vk))
                failed.Add(G6ToggleKey);
            if (Settings.Mute != null && !Native.RegisterHotKey(hotkeyWindow.Handle, MuteId, Settings.Mute.Mods | Native.MOD_NOREPEAT, Settings.Mute.Vk))
                failed.Add(MuteKey);
            bool eq = EqApo.Installed;
            if (eq && Settings.EqToggle != null && !Native.RegisterHotKey(hotkeyWindow.Handle, EqToggleId, Settings.EqToggle.Mods | Native.MOD_NOREPEAT, Settings.EqToggle.Vk))
                failed.Add(EqToggleKey);
            if (eq && Settings.EqCycle != null && !Native.RegisterHotKey(hotkeyWindow.Handle, EqCycleId, Settings.EqCycle.Mods | Native.MOD_NOREPEAT, Settings.EqCycle.Vk))
                failed.Add(EqCycleKey);
            FailedKeys = failed;
            Trace("RegisterHotkeys: " + hotkeyIds.Count + " ok, failed [" + string.Join(", ", failed.ToArray()) + "]");
            return failed;
        }

        public void SuspendHotkeys(bool suspend)
        {
            suspendCount = Math.Max(0, suspendCount + (suspend ? 1 : -1));
            RegisterHotkeys();
        }

        internal void OnHotkey(int id)
        {
            Trace("WM_HOTKEY id=" + id);
            if (id == CycleId) { Cycle(); return; }
            if (id == G6ToggleId) { ToggleG6(); return; }
            if (id == MuteId) { ToggleMute(); return; }
            if (id == EqToggleId) { ToggleEq(); return; }
            if (id == EqCycleId) { CycleEqPreset(); return; }
            string key;
            if (!hotkeyIds.TryGetValue(id, out key)) return;
            Target t = Find(key);
            if (t == null) { osd.Display("speaker", "장치가 연결되어 있지 않습니다", "이 단축키의 출력 장치를 찾을 수 없습니다.", true); return; }
            SwitchTo(t);
        }

        /// <summary>Releases hotkeys suspended by a capture box when its window closes.</summary>
        public void ResetHotkeySuspend()
        {
            if (suspendCount > 0) { suspendCount = 0; RegisterHotkeys(); }
        }

        public void SetNotify(bool on) { Settings.Notify = on; Settings.Save(); }

        /// <summary>Saves the hotkeys from the hotkey window; returns keys that could not be registered.</summary>
        public List<string> ApplyHotkeys(Dictionary<string, Hotkey> hotkeys, Hotkey cycle, Hotkey g6Toggle, Hotkey mute, Hotkey eqToggle, Hotkey eqCycle)
        {
            foreach (KeyValuePair<string, Hotkey> kv in hotkeys)
            {
                if (kv.Value == null) Settings.Hotkeys.Remove(kv.Key);
                else Settings.Hotkeys[kv.Key] = kv.Value;
            }
            // A hotkey moved onto a visible device must not stay on a hidden or disconnected one.
            List<string> stale = new List<string>();
            foreach (KeyValuePair<string, Hotkey> kv in Settings.Hotkeys)
            {
                if (hotkeys.ContainsKey(kv.Key)) continue;
                bool clash = kv.Value.SameAs(cycle) || kv.Value.SameAs(g6Toggle) || kv.Value.SameAs(mute) || kv.Value.SameAs(eqToggle) || kv.Value.SameAs(eqCycle);
                foreach (Hotkey h in hotkeys.Values) if (kv.Value.SameAs(h)) clash = true;
                if (clash) stale.Add(kv.Key);
            }
            foreach (string k in stale) Settings.Hotkeys.Remove(k);
            Settings.Cycle = cycle;
            Settings.G6Toggle = g6Toggle;
            Settings.Mute = mute;
            Settings.EqToggle = eqToggle;
            Settings.EqCycle = eqCycle;
            Settings.Save();
            List<string> failed = RegisterHotkeys();
            if (form != null && !form.IsDisposed) form.OnTargetsChanged();
            return failed;
        }

        // ---------- tray / windows ----------

        public void ShowSettings()
        {
            if (form == null || form.IsDisposed)
            {
                form = new MainForm(this);
                form.FormClosed += delegate { form = null; ResetHotkeySuspend(); };
            }
            form.Show();
            // If the process was started hidden, Windows turns the first ShowWindow into SW_HIDE: show again.
            Native.ShowWindow(form.Handle, 5 /* SW_SHOW */);
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
            Native.SetForegroundWindow(form.Handle);
        }

        ToolStripMenuItem MenuItem(string text, string icon, bool active, Hotkey hotkey, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text, Theme.Tinted(icon, active ? Theme.Accent : Theme.Text, Theme.S(18)));
            item.Checked = active;
            if (active) item.Font = new Font(menu.Font, FontStyle.Bold);
            if (hotkey != null) item.ShortcutKeyDisplayString = hotkey.ToString();
            item.Click += click;
            return item;
        }

        void BuildMenu()
        {
            foreach (ToolStripItem old in menu.Items) if (old.Image != null) old.Image.Dispose();
            menu.Items.Clear();
            foreach (Target t in Targets)
            {
                Target target = t;
                Hotkey h;
                Settings.Hotkeys.TryGetValue(t.Key, out h);
                menu.Items.Add(MenuItem(t.Title, IconOf(t), t.Key == CurrentKey, h, delegate { SwitchTo(target); }));
                if (t.IsG6)
                {
                    bool onG6 = CurrentKey == Target.G6Key;
                    foreach (bool hp in new[] { true, false })
                    {
                        bool mode = hp;
                        ToolStripMenuItem sub = MenuItem("    " + G6ModeText(hp), hp ? "headphones" : "speaker", onG6 && G6HeadphonesMode == hp, null, delegate { SetG6(mode); });
                        menu.Items.Add(sub);
                    }
                }
            }
            if (Targets.Count == 0) menu.Items.Add(new ToolStripMenuItem("표시할 출력 장치 없음") { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(MenuItem("음소거", "mute", Muted, Settings.Mute, delegate { ToggleMute(); }));
            Target curT = Find(CurrentKey ?? "");
            string eqText = "이퀄라이저" + (Settings.EqOn && curT != null ? " · " + Eq.PresetName(EqOf(EqKey(curT)).Preset) : (Settings.EqOn ? "" : " (꺼짐)"));
            if (EqApo.Installed)
            {
                menu.Items.Add(MenuItem(eqText, "eq", Settings.EqOn, Settings.EqToggle, delegate { ToggleEq(); }));
                menu.Items.Add(new ToolStripMenuItem("이퀄라이저 설정", null, delegate { ShowEq(); }));
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("설정 열기", null, delegate { ShowSettings(); }));
            menu.Items.Add(new ToolStripMenuItem("종료", null, delegate { Quit(); }));
        }

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General) ui.Post(delegate { UpdateTray(); }, null);
        }

        static bool LightTaskbar()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                object v = k == null ? null : k.GetValue("SystemUsesLightTheme");
                return v is int && (int)v == 1;
            }
        }

        void UpdateTray()
        {
            Target cur = Find(CurrentKey ?? "");
            bool muted = Muted;
            string iconName = muted ? "mute" : (cur != null ? IconOf(cur) : "speaker");
            int size = SystemInformation.SmallIconSize.Width;
            Color c = LightTaskbar() ? Color.FromArgb(0x1F, 0x1F, 0x1F) : Color.White;
            using (Bitmap b = Theme.Tinted(iconName, c, size))
            {
                IntPtr h = b.GetHicon();
                tray.Icon = Icon.FromHandle(h);
                if (trayIconHandle != IntPtr.Zero) Native.DestroyIcon(trayIconHandle);
                trayIconHandle = h;
            }
            string tip = "Sound Switcher\n" + CurrentName + (muted ? " (음소거)" : "");
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        void Quit()
        {
            try { Audio.Enumerator.UnregisterEndpointNotificationCallback(notifier); } catch { }
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            foreach (int id in hotkeyIds.Keys) Native.UnregisterHotKey(hotkeyWindow.Handle, id);
            foreach (int id in FixedIds) Native.UnregisterHotKey(hotkeyWindow.Handle, id);
            if (volume != null) try { volume.UnregisterControlChangeNotify(volumeWatcher); } catch { }
            tray.Visible = false;
            tray.Dispose();
            if (form != null && !form.IsDisposed) form.Close();
            if (eqForm != null && !eqForm.IsDisposed) eqForm.Close();
            osd.Dispose();
            hotkeyWindow.DestroyHandle();
            ExitThread();
        }

        class HotkeyWindow : NativeWindow
        {
            readonly App app;
            readonly int showMsg;
            public HotkeyWindow(App app, int showMsg)
            {
                this.app = app;
                this.showMsg = showMsg;
                CreateHandle(new CreateParams { Caption = "SoundSwitcherHotkeys" });
            }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == Native.WM_HOTKEY)
                {
                    try { app.OnHotkey(m.WParam.ToInt32()); } catch (Exception ex) { Log(ex); }
                    return;
                }
                if (m.Msg == showMsg && showMsg != 0) { app.ShowSettings(); return; }
                base.WndProc(ref m);
            }
        }
    }
}
