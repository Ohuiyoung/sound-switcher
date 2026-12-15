// Settings window, laid out after design/mockup_v2.png (ChatGPT design).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public class MainForm : Form
    {
        readonly App app;
        readonly Dictionary<string, Hotkey> edits = new Dictionary<string, Hotkey>();
        Hotkey editCycle, editG6Toggle, editMute, editEqToggle, editEqCycle;
        bool startupOn, notifyOn;

        readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();
        readonly Dictionary<string, HotkeyBox> boxes = new Dictionary<string, HotkeyBox>();
        readonly List<KeyValuePair<string, int>> sections = new List<KeyValuePair<string, int>>();
        string layoutSignature = "";
        HotkeyBox cycleBox, g6ToggleBox, muteBox, eqToggleBox, eqCycleBox;
        Card eqCard;
        Segmented g6Segment;
        FlatButton saveBtn;
        int headerY, statusY;
        string status = "";
        Color statusColor = Theme.SubText;

        static int S(float v) { return Theme.S(v); }

        public MainForm(App app)
        {
            this.app = app;
            Text = "Sound Switcher";
            Icon = app.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;

            foreach (KeyValuePair<string, Hotkey> kv in app.Settings.Hotkeys) edits[kv.Key] = kv.Value;
            editCycle = app.Settings.Cycle;
            editG6Toggle = app.Settings.G6Toggle;
            editMute = app.Settings.Mute;
            editEqToggle = app.Settings.EqToggle;
            editEqCycle = app.Settings.EqCycle;
            startupOn = Settings.GetStartup();
            notifyOn = app.Settings.Notify;
            BuildAll();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkWindow(Handle, false);
            Shell.SetWindowIdentity(Handle, Settings.LaunchCommand(app.Root, false), System.IO.Path.Combine(app.Root, @"assets\app.ico"));
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); ActiveControl = null; }
        protected override void OnMouseDown(MouseEventArgs e) { ActiveControl = null; base.OnMouseDown(e); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && !(ActiveControl is HotkeyBox)) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Called by App when devices, the default device or the G6 jack change.</summary>
        public void OnTargetsChanged()
        {
            if (Signature() != layoutSignature) { BuildAll(); return; }
            foreach (Target t in app.Targets)
            {
                Card c;
                if (!cards.TryGetValue(t.Key, out c)) continue;
                c.Active = t.Key == app.CurrentKey;
                c.IconName = app.IconOf(t);
                c.SubText = app.SubtitleOf(t);
                c.Invalidate();
            }
            if (g6Segment != null) g6Segment.Selected = app.G6HeadphonesMode ? 0 : 1;
            if (eqCard != null) { eqCard.SubText = EqSummary(); eqCard.Active = app.Settings.EqOn && EqApo.Installed; eqCard.Invalidate(); }
            Invalidate(new Rectangle(0, headerY, ClientSize.Width, S(72)));
        }

        // Layout depends on which devices are listed and whether the G6 card is expanded.
        string Signature()
        {
            List<string> k = new List<string>();
            foreach (Target t in app.Targets) k.Add(t.Key);
            return string.Join("|", k.ToArray()) + "#" + (app.CurrentKey == Target.G6Key) + "#" + app.G6Known + "#" + EqApo.Installed;
        }

        void BuildAll()
        {
            SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in Controls) old.Add(c);
            Controls.Clear();
            foreach (Control c in old) c.Dispose();
            cards.Clear(); boxes.Clear(); sections.Clear();
            g6Segment = null;
            layoutSignature = Signature();

            int pad = S(20), W = S(600), inner = W - 2 * pad;
            int y = S(18);
            headerY = y; y += S(84);

            // ---- Output devices ----
            sections.Add(new KeyValuePair<string, int>("출력 장치", y));
            FlatButton edit = new FlatButton { Text = "장치 편집", Font = Theme.Small, Bounds = new Rectangle(W - pad - S(96), y, S(96), S(30)) };
            edit.Click += delegate { EditDevices(); };
            Controls.Add(edit);
            y += S(38);

            int cardH = S(66), expandH = S(58), gap = S(8);
            List<Target> ts = app.Targets;
            bool g6Expanded = app.CurrentKey == Target.G6Key;
            int contentH = 0;
            foreach (Target t in ts) contentH += cardH + gap + (t.IsG6 && g6Expanded ? expandH : 0);
            contentH = Math.Max(cardH, contentH - gap);
            int maxH = 5 * (cardH + gap) - gap + expandH;
            bool scroll = contentH > maxH;
            Panel panel = new Panel { Location = new Point(pad, y), Size = new Size(inner, Math.Min(contentH, maxH)), BackColor = Theme.Bg, AutoScroll = scroll };
            int cw = scroll ? inner - SystemInformation.VerticalScrollBarWidth - S(4) : inner;
            int cy = 0;
            if (ts.Count == 0)
                panel.Controls.Add(new Card { TitleText = "표시할 출력 장치가 없습니다", SubText = "'장치 편집'에서 표시할 장치를 고르세요", Bounds = new Rectangle(0, 0, cw, cardH) });
            foreach (Target t in ts)
            {
                Target target = t;
                bool expanded = t.IsG6 && g6Expanded;
                Card c = new Card
                {
                    IconName = app.IconOf(t), TitleText = t.Title, SubText = app.SubtitleOf(t),
                    Active = t.Key == app.CurrentKey, Bounds = new Rectangle(0, cy, cw, cardH + (expanded ? expandH : 0)),
                    HeaderHeight = cardH
                };
                FlatButton sw = new FlatButton { Text = "전환", Bounds = new Rectangle(cw - S(16) - S(84), (cardH - S(36)) / 2, S(84), S(36)) };
                sw.Click += delegate { app.SwitchTo(target); };
                HotkeyBox hb = new HotkeyBox { Bounds = new Rectangle(sw.Left - S(12) - S(170), sw.Top, S(170), S(36)) };
                Hotkey h;
                if (edits.TryGetValue(t.Key, out h)) hb.Value = h;
                hb.Error = app.FailedKeys.Contains(t.Key);
                hb.ValueChanged += delegate { edits[target.Key] = hb.Value; ClearStatus(); };
                HookFocus(hb);
                c.TextRight = hb.Left;
                c.Controls.Add(hb);
                c.Controls.Add(sw);
                if (expanded)
                {
                    c.FooterLabel = "출력 단자";
                    g6Segment = new Segmented
                    {
                        Texts = new[] { App.G6ModeText(true), App.G6ModeText(false) },
                        Icons = new[] { "headphones", "speaker" },
                        Selected = app.G6HeadphonesMode ? 0 : 1,
                        Bounds = new Rectangle(S(124), cardH - S(4), cw - S(124) - S(16), S(44))
                    };
                    g6Segment.Picked += delegate { app.SetG6(g6Segment.Selected == 0); };
                    c.Controls.Add(g6Segment);
                }
                panel.Controls.Add(c);
                cards[t.Key] = c;
                boxes[t.Key] = hb;
                cy += c.Height + gap;
            }
            Controls.Add(panel);
            y += panel.Height + S(22);

            // ---- Equalizer (only with Equalizer APO installed) ----
            eqCard = null; eqToggleBox = null; eqCycleBox = null;
            bool eqAvailable = EqApo.Installed;
            if (eqAvailable)
            {
            sections.Add(new KeyValuePair<string, int>("이퀄라이저", y)); y += S(38);
            eqCard = new Card { IconName = "eq", TitleText = "이퀄라이저", SubText = EqSummary(), Bounds = new Rectangle(pad, y, inner, S(62)) };
            FlatButton openEq = new FlatButton { Text = "열기", Bounds = new Rectangle(inner - S(16) - S(84), (S(62) - S(36)) / 2, S(84), S(36)) };
            openEq.Click += delegate { app.ShowEq(); };
            eqCard.TextRight = openEq.Left;
            eqCard.Controls.Add(openEq);
            Controls.Add(eqCard);
            y += S(62) + S(22);
            }

            // ---- Hotkeys ----
            sections.Add(new KeyValuePair<string, int>("단축키", y)); y += S(38);
            cycleBox = AddHotkeyCard("cycle", "다음 장치로 전환", "위 목록 순서대로 돌아가며 전환", editCycle, App.CycleKey, pad, y, inner);
            cycleBox.ValueChanged += delegate { editCycle = cycleBox.Value; };
            y += S(62) + S(8);
            g6ToggleBox = null;
            if (app.G6Known)
            {
                g6ToggleBox = AddHotkeyCard("swap", "G6 헤드셋 ↔ 스피커 전환", "마지막 선택은 자동 저장", editG6Toggle, App.G6ToggleKey, pad, y, inner);
                g6ToggleBox.ValueChanged += delegate { editG6Toggle = g6ToggleBox.Value; };
                y += S(62) + S(8);
            }
            muteBox = AddHotkeyCard("mute", "음소거 켜기/끄기", "지금 쓰는 출력 장치", editMute, App.MuteKey, pad, y, inner);
            muteBox.ValueChanged += delegate { editMute = muteBox.Value; };
            y += S(62) + S(8);
            if (eqAvailable)
            {
            eqToggleBox = AddHotkeyCard("eq", "이퀄라이저 켜기/끄기", "모든 장치의 EQ를 한 번에", editEqToggle, App.EqToggleKey, pad, y, inner);
            eqToggleBox.ValueChanged += delegate { editEqToggle = eqToggleBox.Value; };
            y += S(62) + S(8);
            eqCycleBox = AddHotkeyCard("eq", "EQ 프리셋 바꾸기", "지금 쓰는 장치의 프리셋을 차례로", editEqCycle, App.EqCycleKey, pad, y, inner);
            eqCycleBox.ValueChanged += delegate { editEqCycle = eqCycleBox.Value; };
            y += S(62) + S(8);
            }
            y += S(14);

            // ---- General ----
            sections.Add(new KeyValuePair<string, int>("일반", y)); y += S(38);
            AddToggle("Windows 시작 시 자동 실행", startupOn, v => startupOn = v, pad, y, inner); y += S(52) + S(8);
            AddToggle("전환할 때 알림 표시", notifyOn, v => notifyOn = v, pad, y, inner); y += S(52) + S(24);

            // ---- Buttons ----
            statusY = y;
            FlatButton close = new FlatButton { Text = "닫기", Bounds = new Rectangle(W - pad - S(110), y, S(110), S(40)) };
            close.Click += delegate { Close(); };
            saveBtn = new FlatButton { Text = "저장", Accent = true, Bounds = new Rectangle(close.Left - S(12) - S(110), y, S(110), S(40)) };
            saveBtn.Click += delegate { Save(); };
            Controls.Add(saveBtn);
            Controls.Add(close);
            ClientSize = new Size(W, y + S(40) + S(20));
            if (app.FailedKeys.Count > 0 && status.Length == 0)
            { status = "빨간 단축키는 다른 프로그램이 이미 쓰고 있어 등록하지 못했습니다."; statusColor = Theme.Error; }
            ResumeLayout();
            Invalidate();
        }

        string EqSummary()
        {
            if (!EqApo.Installed) return "Equalizer APO 설치가 필요합니다";
            if (!app.Settings.EqOn) return "꺼짐";
            Target cur = app.Find(app.CurrentKey ?? "");
            return cur == null ? "켜짐" : "지금 장치: " + Eq.PresetName(app.EqOf(app.EqKey(cur)).Preset);
        }

        HotkeyBox AddHotkeyCard(string icon, string title, string sub, Hotkey value, string failKey, int x, int y, int w)
        {
            Card c = new Card { IconName = icon, TitleText = title, SubText = sub, Bounds = new Rectangle(x, y, w, S(62)) };
            HotkeyBox hb = new HotkeyBox { Bounds = new Rectangle(w - S(16) - S(200), (S(62) - S(36)) / 2, S(200), S(36)), Value = value };
            hb.Error = app.FailedKeys.Contains(failKey);
            hb.ValueChanged += delegate { ClearStatus(); };
            HookFocus(hb);
            c.TextRight = hb.Left;
            c.Controls.Add(hb);
            Controls.Add(c);
            return hb;
        }

        void AddToggle(string text, bool on, Action<bool> set, int x, int y, int w)
        {
            Card c = new Card { TitleText = text, Bounds = new Rectangle(x, y, w, S(52)) };
            ToggleSwitch t = new ToggleSwitch { Checked = on, Bounds = new Rectangle(w - S(16) - S(50), (S(52) - S(26)) / 2, S(50), S(26)) };
            t.CheckedChanged += delegate { set(t.Checked); ClearStatus(); };
            c.TextRight = t.Left;
            c.Controls.Add(t);
            Controls.Add(c);
        }

        void HookFocus(HotkeyBox hb)
        {
            // While a box is capturing keys, global hotkeys are released so they reach the box.
            hb.GotFocus += delegate { app.SuspendHotkeys(true); };
            hb.LostFocus += delegate { app.SuspendHotkeys(false); };
        }

        void EditDevices()
        {
            using (DeviceEditor dlg = new DeviceEditor(app))
                if (dlg.ShowDialog(this) == DialogResult.OK) app.ApplyDeviceEntries(dlg.Result);
            BuildAll();
        }

        void ClearStatus() { if (status.Length > 0) { status = ""; Invalidate(new Rectangle(0, statusY, ClientSize.Width, S(40))); } }

        void SetStatus(string s, Color c) { status = s; statusColor = c; Invalidate(new Rectangle(0, statusY, ClientSize.Width, S(40))); }

        void Save()
        {
            ActiveControl = null;
            List<HotkeyBox> all = new List<HotkeyBox>(boxes.Values);
            all.Add(cycleBox);
            if (g6ToggleBox != null) all.Add(g6ToggleBox);
            all.Add(muteBox);
            if (eqToggleBox != null) all.Add(eqToggleBox);
            if (eqCycleBox != null) all.Add(eqCycleBox);
            foreach (HotkeyBox b in all) b.Error = false;

            bool dup = false;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (all[i].Value != null && all[i].Value.SameAs(all[j].Value)) { all[i].Error = all[j].Error = true; dup = true; }
            foreach (HotkeyBox b in all) b.Invalidate();
            if (dup) { SetStatus("같은 단축키가 두 곳 이상에 지정돼 있습니다.", Theme.Error); return; }

            Dictionary<string, Hotkey> visible = new Dictionary<string, Hotkey>();
            foreach (KeyValuePair<string, HotkeyBox> kv in boxes) visible[kv.Key] = kv.Value.Value;
            List<string> failed = app.Apply(visible, cycleBox.Value, g6ToggleBox != null ? g6ToggleBox.Value : editG6Toggle, muteBox.Value,
                eqToggleBox != null ? eqToggleBox.Value : editEqToggle, eqCycleBox != null ? eqCycleBox.Value : editEqCycle, startupOn, notifyOn);
            if (failed.Count == 0) { SetStatus("저장했습니다.", Theme.Accent); return; }
            foreach (string k in failed)
            {
                HotkeyBox b;
                if (k == App.CycleKey) cycleBox.Error = true;
                else if (k == App.G6ToggleKey) { if (g6ToggleBox != null) g6ToggleBox.Error = true; }
                else if (k == App.MuteKey) muteBox.Error = true;
                else if (k == App.EqToggleKey) { if (eqToggleBox != null) eqToggleBox.Error = true; }
                else if (k == App.EqCycleKey) { if (eqCycleBox != null) eqCycleBox.Error = true; }
                else if (boxes.TryGetValue(k, out b)) b.Error = true;
            }
            foreach (HotkeyBox b in all) b.Invalidate();
            SetStatus("빨간 단축키는 다른 프로그램이 이미 쓰고 있어 등록하지 못했습니다.", Theme.Error);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            int pad = S(20);
            g.DrawImage(Theme.Icon("app"), new Rectangle(pad, headerY + S(4), S(60), S(60)));
            int tx = pad + S(78);
            Theme.Draw(g, "Sound Switcher", Theme.Title, Theme.Text, new Rectangle(tx, headerY, ClientSize.Width - tx - pad, S(40)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, "현재: " + app.CurrentName + (app.Muted ? "  ·  음소거" : ""), Theme.Body, app.Muted ? Theme.Error : Theme.SubText, new Rectangle(tx, headerY + S(40), ClientSize.Width - tx - pad, S(28)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            foreach (KeyValuePair<string, int> s in sections)
                Theme.Draw(g, s.Key, Theme.Section, Theme.Text, new Rectangle(pad + S(2), s.Value, S(300), S(30)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (status.Length > 0 && saveBtn != null)
                Theme.Draw(g, status, Theme.Small, statusColor, new Rectangle(pad + S(2), statusY, saveBtn.Left - pad - S(12), S(40)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }
    }
}
