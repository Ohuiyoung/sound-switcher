// Settings window, laid out after design/mockup_v2.png (ChatGPT design), compacted:
// hotkeys live in their own popup (HotkeyForm), general toggles apply immediately.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public class MainForm : Form
    {
        readonly App app;
        readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();
        readonly List<KeyValuePair<string, int>> sections = new List<KeyValuePair<string, int>>();
        string layoutSignature = "";
        Segmented g6Segment;
        Card eqCard, hotkeyCard;
        int headerY;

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
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Called by App when devices, the default device, the G6 jack, EQ or hotkeys change.</summary>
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
            if (eqCard != null) { eqCard.SubText = EqSummary(); eqCard.Invalidate(); }
            if (hotkeyCard != null) { hotkeyCard.SubText = HotkeySummary(); hotkeyCard.Invalidate(); }
            Invalidate(new Rectangle(0, headerY, ClientSize.Width, S(72)));
        }

        // Layout depends on which devices are listed, whether the G6 card is expanded and whether EQ exists.
        string Signature()
        {
            List<string> k = new List<string>();
            foreach (Target t in app.Targets) k.Add(t.Key);
            return string.Join("|", k.ToArray()) + "#" + (app.CurrentKey == Target.G6Key) + "#" + EqApo.Installed;
        }

        void BuildAll()
        {
            SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in Controls) old.Add(c);
            Controls.Clear();
            foreach (Control c in old) c.Dispose();
            cards.Clear(); sections.Clear();
            g6Segment = null; eqCard = null; hotkeyCard = null;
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
                c.TextRight = sw.Left;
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
                cy += c.Height + gap;
            }
            Controls.Add(panel);
            y += panel.Height + S(22);

            // ---- Settings: two cards per row ----
            sections.Add(new KeyValuePair<string, int>("설정", y)); y += S(38);
            int half = (inner - S(12)) / 2, rowH = S(62);
            int hx = pad, hw = inner;
            if (EqApo.Installed)
            {
                eqCard = AddButtonCard("eq", "이퀄라이저", EqSummary(), "열기", pad, y, half, rowH);
                eqCard.Controls[0].Click += delegate { app.ShowEq(); };
                hx = pad + half + S(12); hw = half;
            }
            hotkeyCard = AddButtonCard("keyboard", "단축키", HotkeySummary(), "설정", hx, y, hw, rowH);
            hotkeyCard.Controls[0].Click += delegate { EditHotkeys(); };
            y += rowH + S(8);

            AddToggle("시작 시 자동 실행", Settings.GetStartup(), v => { try { Settings.SetStartup(v, app.Root); } catch (Exception ex) { App.Log(ex); } }, pad, y, half);
            AddToggle("전환 알림 표시", app.Settings.Notify, v => app.SetNotify(v), pad + half + S(12), y, half);
            y += S(52) + S(20);

            ClientSize = new Size(W, y);
            ResumeLayout();
            Invalidate();
        }

        Card AddButtonCard(string icon, string title, string sub, string button, int x, int y, int w, int h)
        {
            Card c = new Card { IconName = icon, IconX = S(18), TitleText = title, SubText = sub, Bounds = new Rectangle(x, y, w, h) };
            FlatButton b = new FlatButton { Text = button, Bounds = new Rectangle(w - S(14) - S(68), (h - S(36)) / 2, S(68), S(36)) };
            c.Controls.Add(b);
            c.TextRight = b.Left;
            Controls.Add(c);
            return c;
        }

        void AddToggle(string text, bool on, Action<bool> set, int x, int y, int w)
        {
            Card c = new Card { TitleText = text, Bounds = new Rectangle(x, y, w, S(52)) };
            ToggleSwitch t = new ToggleSwitch { Checked = on, Bounds = new Rectangle(w - S(14) - S(50), (S(52) - S(26)) / 2, S(50), S(26)) };
            t.CheckedChanged += delegate { set(t.Checked); };
            c.TextRight = t.Left;
            c.Controls.Add(t);
            Controls.Add(c);
        }

        string EqSummary()
        {
            if (!app.Settings.EqOn) return "꺼짐";
            Target cur = app.Find(app.CurrentKey ?? "");
            return cur == null ? "켜짐" : Eq.PresetName(app.EqOf(app.EqKey(cur)).Preset);
        }

        string HotkeySummary()
        {
            if (app.FailedKeys.Count > 0) return "등록 못 한 키 " + app.FailedKeys.Count + "개";
            Settings s = app.Settings;
            int n = 0;
            foreach (KeyValuePair<string, Hotkey> kv in s.Hotkeys) if (kv.Value != null && !s.Hidden.Contains(kv.Key)) n++;
            foreach (Hotkey h in new[] { s.Cycle, s.G6Toggle, s.Mute }) if (h != null) n++;
            if (EqApo.Installed) foreach (Hotkey h in new[] { s.EqToggle, s.EqCycle }) if (h != null) n++;
            return n == 0 ? "지정된 키 없음" : n + "개 지정됨";
        }

        void EditHotkeys()
        {
            using (HotkeyForm dlg = new HotkeyForm(app)) dlg.ShowDialog(this);
            OnTargetsChanged();
        }

        void EditDevices()
        {
            using (DeviceEditor dlg = new DeviceEditor(app))
                if (dlg.ShowDialog(this) == DialogResult.OK) app.ApplyDeviceEntries(dlg.Result);
            BuildAll();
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
        }
    }
}
