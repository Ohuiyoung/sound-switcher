// Equalizer window, laid out after design/mockup_eq.png (ChatGPT design).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SoundSwitcher
{
    /// <summary>Outlined pill that fills with the accent color when selected (output tabs).</summary>
    public class PillButton : DarkControl
    {
        public bool Selected;
        bool hover;
        public PillButton() { Cursor = Cursors.Hand; Font = Theme.ButtonFont; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            RectangleF r = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
            using (GraphicsPath p = Theme.Round(r, Theme.S(8)))
            {
                if (Selected) using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
                else
                {
                    if (hover) using (SolidBrush b = new SolidBrush(Theme.CardHover)) g.FillPath(b, p);
                    using (Pen pen = new Pen(Color.FromArgb(0xB8, 0xBE, 0xC6), Theme.S(1.2f))) g.DrawPath(pen, p);
                }
            }
            Theme.Draw(g, Text, Selected ? Theme.ButtonBold : Font, Selected ? Theme.AccentText : Theme.Text,
                new Rectangle(Theme.S(8), 0, Width - Theme.S(16), Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>10-band graphic EQ: drag a knob, scroll over a band, double-click to zero it.</summary>
    public class EqGraph : DarkControl
    {
        float[] gains = new float[Eq.BandCount];
        int drag = -1, hover = -1;
        public bool Dim;
        public event Action<int> BandChanged;   // user edit of one band

        public EqGraph() { BackColor = Theme.Card; Cursor = Cursors.Hand; }

        public float[] Gains { get { return gains; } set { gains = (float[])value.Clone(); Invalidate(); } }

        static int S(float v) { return Theme.S(v); }
        int PlotLeft { get { return S(84); } }
        int PlotRight { get { return Width - S(20); } }
        int PlotTop { get { return S(66); } }
        int PlotBottom { get { return Height - S(54); } }
        float X(int i) { return PlotLeft + (i + 0.5f) * (PlotRight - PlotLeft) / Eq.BandCount; }
        float Y(float db) { return PlotTop + (Eq.MaxGain - db) / (2 * Eq.MaxGain) * (PlotBottom - PlotTop); }
        float Db(int y)
        {
            float v = Eq.MaxGain - (y - PlotTop) * 2 * Eq.MaxGain / (float)(PlotBottom - PlotTop);
            return Eq.Clamp((float)Math.Round(v * 2) / 2f);
        }
        int BandAt(int x)
        {
            float w = (PlotRight - PlotLeft) / (float)Eq.BandCount;
            int i = (int)Math.Floor((x - PlotLeft) / w);
            return i >= 0 && i < Eq.BandCount ? i : -1;
        }

        void Set(int band, float v)
        {
            if (band < 0 || Math.Abs(gains[band] - v) < 0.001f) return;
            gains[band] = v;
            Invalidate();
            if (BandChanged != null) BandChanged(band);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            drag = BandAt(e.X);
            if (drag >= 0) { Capture = true; Set(drag, Db(e.Y)); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag >= 0) { Set(drag, Db(e.Y)); return; }
            int h = BandAt(e.X);
            if (h != hover) { hover = h; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = -1; Capture = false; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); Set(BandAt(e.X), 0); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int b = BandAt(e.X);
            if (b >= 0) Set(b, Eq.Clamp(gains[b] + (e.Delta > 0 ? 0.5f : -0.5f)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), S(8)))
            {
                using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            Color line = Color.FromArgb(0x3A, 0x40, 0x48), track = Color.FromArgb(0x6A, 0x71, 0x7B);
            Color accent = Dim ? Theme.SubText : Theme.Accent;

            foreach (int db in new[] { 12, 6, 0, -6, -12 })
            {
                float y = Y(db);
                using (Pen pen = new Pen(line, S(1))) g.DrawLine(pen, PlotLeft - S(8), y, PlotRight, y);
                string label = (db > 0 ? "+" : (db < 0 ? "−" : "")) + Math.Abs(db) + " dB";
                Theme.Draw(g, label, Theme.Small, Theme.SubText, new Rectangle(0, (int)y - S(12), PlotLeft - S(16), S(24)), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            PointF[] pts = new PointF[Eq.BandCount];
            for (int i = 0; i < Eq.BandCount; i++)
            {
                float x = X(i);
                using (Pen pen = new Pen(i == hover || i == drag ? Theme.SubText : track, S(3)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, x, Y(Eq.MaxGain) - S(4), x, Y(-Eq.MaxGain) + S(4));
                pts[i] = new PointF(x, Y(gains[i]));
                Theme.Draw(g, Eq.Db(gains[i]).Replace("-", "−"), Theme.Body, i == drag ? accent : Theme.Text,
                    new Rectangle((int)x - S(40), S(16), S(80), S(30)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                Theme.Draw(g, Eq.BandLabel(i), Theme.Body, Theme.Text,
                    new Rectangle((int)x - S(40), PlotBottom + S(14), S(80), S(30)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            using (Pen pen = new Pen(accent, S(2.5f)) { LineJoin = LineJoin.Round }) g.DrawCurve(pen, pts, 0.4f);
            for (int i = 0; i < Eq.BandCount; i++)
            {
                float r = S(i == drag || i == hover ? 11 : 9);
                using (SolidBrush b = new SolidBrush(accent)) g.FillEllipse(b, pts[i].X - r, pts[i].Y - r, 2 * r, 2 * r);
            }
        }
    }

    public class EqForm : Form
    {
        class Tab { public string Key, Label, DeviceId; }

        readonly App app;
        Dictionary<string, EqProfile> work = new Dictionary<string, EqProfile>();
        bool eqOn;
        bool dirty;
        string selKey;
        List<Tab> tabs = new List<Tab>();
        string tabSignature = "";

        readonly List<PillButton> tabButtons = new List<PillButton>();
        readonly List<FlatButton> chips = new List<FlatButton>();
        EqGraph graph;
        ToggleSwitch onSwitch;
        FlatButton saveBtn, actionBtn;
        int headerY, presetY, preampY, bottomY;
        string notice = "";
        Color noticeColor = Theme.SubText;
        Action noticeAction;
        readonly Timer previewTimer = new Timer { Interval = 120 };

        static int S(float v) { return Theme.S(v); }

        public EqForm(App app)
        {
            this.app = app;
            Text = "이퀄라이저";
            Icon = app.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;
            KeyPreview = true;
            previewTimer.Tick += delegate { previewTimer.Stop(); Preview(); };
            LoadWork();
            BuildAll();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkWindow(Handle, false);
            Shell.SetWindowIdentity(Handle, Settings.LaunchCommand(app.Root, false), System.IO.Path.Combine(app.Root, @"assets\app.ico"));
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); ActiveControl = null; }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); UpdateNotice(); }   // e.g. back from the device selector
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (dirty && e.CloseReason == CloseReason.UserClosing)
            {
                int r = DarkDialog.Ask(this, "이퀄라이저", "바꾼 설정을 저장할까요?", "저장하지 않으면 이퀄라이저가 이전 설정으로 돌아갑니다.",
                    "eq", false, new[] { "저장", "저장 안 함", "취소" }, 0, 2);
                if (r == 2) { e.Cancel = true; return; }
                if (r == 0) Save();
            }
            previewTimer.Stop();
            base.OnFormClosing(e);
        }

        // ---------- data ----------

        List<Tab> BuildTabs()
        {
            List<Tab> list = new List<Tab>();
            foreach (Target t in app.Targets)
            {
                if (t.IsG6)
                {
                    list.Add(new Tab { Key = App.EqKeyG6(true), Label = t.Title + " · 헤드셋", DeviceId = t.DeviceId });
                    list.Add(new Tab { Key = App.EqKeyG6(false), Label = t.Title + " · 스피커", DeviceId = t.DeviceId });
                }
                else list.Add(new Tab { Key = t.Key, Label = t.Title, DeviceId = t.DeviceId });
            }
            return list;
        }

        string CurrentEqKey()
        {
            Target cur = app.Find(app.CurrentKey ?? "");
            return cur != null ? app.EqKey(cur) : null;
        }

        void LoadWork()
        {
            work = new Dictionary<string, EqProfile>();
            foreach (KeyValuePair<string, EqProfile> kv in app.Settings.Eq) work[kv.Key] = kv.Value.Clone();
            eqOn = app.Settings.EqOn;
            dirty = false;
        }

        EqProfile Sel
        {
            get
            {
                EqProfile p;
                if (selKey == null) return new EqProfile();
                if (!work.TryGetValue(selKey, out p)) { p = new EqProfile(); work[selKey] = p; }
                return p;
            }
        }

        /// <summary>Called by App when a hotkey changed the saved EQ while this window is open.</summary>
        public void ReloadFromSettings()
        {
            LoadWork();
            if (onSwitch != null) onSwitch.Checked = eqOn;
            ShowSelection();
        }

        /// <summary>Called by App when outputs, the default output or the G6 jack change.</summary>
        public void OnTargetsChanged()
        {
            if (TabSignature(BuildTabs()) != tabSignature) BuildAll();
            Invalidate(new Rectangle(0, headerY, ClientSize.Width, S(72)));
            Preview();
        }

        static string TabSignature(List<Tab> list)
        {
            List<string> k = new List<string>();
            foreach (Tab t in list) k.Add(t.Key + "=" + t.Label);
            return string.Join("|", k.ToArray());
        }

        // ---------- layout ----------

        void BuildAll()
        {
            SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in Controls) old.Add(c);
            Controls.Clear();
            foreach (Control c in old) c.Dispose();
            tabButtons.Clear(); chips.Clear();

            tabs = BuildTabs();
            tabSignature = TabSignature(tabs);
            if (selKey == null || tabs.Find(t => t.Key == selKey) == null)
            {
                string cur = CurrentEqKey();
                selKey = tabs.Find(t => t.Key == cur) != null ? cur : (tabs.Count > 0 ? tabs[0].Key : null);
            }

            int pad = S(20), W = S(760), inner = W - 2 * pad;
            int y = S(18);
            headerY = y;
            onSwitch = new ToggleSwitch { Checked = eqOn, Bounds = new Rectangle(W - pad - S(56), y + S(20), S(56), S(30)) };
            onSwitch.CheckedChanged += delegate { eqOn = onSwitch.Checked; dirty = true; graph.Dim = !eqOn; graph.Invalidate(); Preview(); };
            Controls.Add(onSwitch);
            y += S(84);

            // ---- output tabs (3 per row) ----
            int perRow = 3, tabH = S(42), gap = S(12);
            if (tabs.Count == 0)
            {
                Card none = new Card { TitleText = "표시할 출력 장치가 없습니다", Bounds = new Rectangle(pad, y, inner, tabH) };
                Controls.Add(none);
                y += tabH + S(10);
            }
            for (int i = 0; i < tabs.Count; i++)
            {
                int row = i / perRow, col = i % perRow;
                int inRow = Math.Min(perRow, tabs.Count - row * perRow);
                int tw = (inner - (inRow - 1) * gap) / inRow;
                Tab tab = tabs[i];
                PillButton b = new PillButton { Text = tab.Label, Tag = tab.Key, Bounds = new Rectangle(pad + col * (tw + gap), y + row * (tabH + S(10)), tw, tabH) };
                b.Click += delegate { selKey = tab.Key; ShowSelection(); };
                tabButtons.Add(b);
                Controls.Add(b);
            }
            if (tabs.Count > 0) y += ((tabs.Count + perRow - 1) / perRow) * (tabH + S(10));
            y += S(8);

            // ---- presets ----
            presetY = y; y += S(38);
            int chipH = S(40), chipGap = S(10);
            int[] tw2 = new int[Eq.PresetIds.Length];
            int sum = 0;
            using (Graphics g = CreateGraphics())
                for (int i = 0; i < tw2.Length; i++) { tw2[i] = TextRenderer.MeasureText(g, Eq.PresetNames[i], Theme.ButtonBold).Width; sum += tw2[i]; }
            float extra = (inner - sum - chipGap * (tw2.Length - 1)) / (float)tw2.Length;
            float cx = pad;
            for (int i = 0; i < tw2.Length; i++)
            {
                string id = Eq.PresetIds[i];
                int w = (int)Math.Round(tw2[i] + extra);
                if (i == tw2.Length - 1) w = pad + inner - (int)cx;
                FlatButton c = new FlatButton { Text = Eq.PresetNames[i], Tag = id, Bounds = new Rectangle((int)cx, y, w, chipH) };
                c.Click += delegate { PickPreset(id); };
                chips.Add(c);
                Controls.Add(c);
                cx += w + chipGap;
            }
            y += chipH + S(18);

            // ---- graph ----
            graph = new EqGraph { Bounds = new Rectangle(pad - S(4), y, inner + S(8), S(300)), Dim = !eqOn };
            graph.BandChanged += OnBandChanged;
            Controls.Add(graph);
            y += graph.Height + S(14);

            preampY = y;
            FlatButton reset = new FlatButton { Text = "초기화", Bounds = new Rectangle(W - pad - S(150), y, S(150), S(40)) };
            reset.Click += delegate { ResetSel(); };
            Controls.Add(reset);
            y += S(40) + S(26);

            // ---- notice + buttons ----
            bottomY = y;
            FlatButton close = new FlatButton { Text = "닫기", Bounds = new Rectangle(W - pad - S(150), y, S(150), S(48)) };
            close.Click += delegate { Close(); };
            saveBtn = new FlatButton { Text = "저장", Accent = true, Bounds = new Rectangle(close.Left - S(16) - S(150), y, S(150), S(48)) };
            saveBtn.Click += delegate { Save(); };
            actionBtn = new FlatButton { Font = Theme.Small, Visible = false };
            actionBtn.Click += delegate { if (noticeAction != null) noticeAction(); };
            Controls.Add(saveBtn);
            Controls.Add(close);
            Controls.Add(actionBtn);
            ClientSize = new Size(W, y + S(48) + S(20));
            ResumeLayout();
            ShowSelection();
        }

        void ShowSelection()
        {
            foreach (PillButton b in tabButtons) { b.Selected = (string)b.Tag == selKey; b.Invalidate(); }
            EqProfile p = Sel;
            foreach (FlatButton c in chips) { c.Accent = (string)c.Tag == p.Preset; c.Invalidate(); }
            if (graph != null) graph.Gains = p.Gains;
            UpdateNotice();
            Invalidate(new Rectangle(0, preampY, ClientSize.Width, S(40)));
        }

        // ---------- edits ----------

        void PickPreset(string id)
        {
            EqProfile p = Sel;
            p.Preset = id;
            dirty = true;
            ShowSelection();
            Preview();
        }

        void OnBandChanged(int band)
        {
            EqProfile p = Sel;
            if (p.Preset != "custom")
            {
                // Editing a preset turns it into the custom curve, starting from the preset's values.
                p.Custom = p.Gains;
                p.Preset = "custom";
                foreach (FlatButton c in chips) { c.Accent = (string)c.Tag == "custom"; c.Invalidate(); }
            }
            p.Custom[band] = graph.Gains[band];
            dirty = true;
            Invalidate(new Rectangle(0, preampY, ClientSize.Width, S(40)));
            previewTimer.Stop(); previewTimer.Start();
        }

        void ResetSel()
        {
            EqProfile p = Sel;
            p.Preset = "flat";
            p.Custom = new float[Eq.BandCount];
            dirty = true;
            ShowSelection();
            Preview();
        }

        /// <summary>Applies the unsaved settings right away so they can be heard.</summary>
        void Preview()
        {
            app.ApplyEq(work, eqOn);
            UpdateNotice();
        }

        void Save()
        {
            app.SaveEq(work, eqOn);
            dirty = false;
            if (app.EqError == null && EqApo.Installed) SetNotice("저장했습니다.", Theme.Accent, null, null);
            else UpdateNotice();
        }

        // ---------- notice (Equalizer APO state) ----------

        void UpdateNotice()
        {
            Tab tab = tabs.Find(t => t.Key == selKey);
            if (!EqApo.Installed)
                SetNotice("Equalizer APO가 설치되어 있지 않아 EQ가 적용되지 않습니다.", Theme.Error, "설치 페이지 열기",
                    delegate { try { Process.Start(EqApo.DownloadUrl); } catch (Exception ex) { App.Log(ex); } });
            else if (app.EqAccessDenied)
                SetNotice("Equalizer APO 설정 폴더에 쓸 권한이 필요합니다.", Theme.Error, "권한 허용",
                    delegate { if (EqApo.GrantWrite()) Preview(); else UpdateNotice(); });
            else if (app.EqError != null)
                SetNotice(app.EqError, Theme.Error, null, null);
            else if (tab != null && !EqApo.EnabledFor(tab.DeviceId))
                SetNotice("이 장치에는 Equalizer APO가 연결되어 있지 않습니다. 장치 선택 창에서 체크하세요. 바로 적용되지 않으면 재부팅하세요.", Theme.Error, "장치 선택 열기",
                    delegate { EqApo.OpenConfigurator(); });
            else SetNotice("", Theme.SubText, null, null);
        }

        void SetNotice(string text, Color c, string action, Action onAction)
        {
            notice = text; noticeColor = c; noticeAction = onAction;
            if (actionBtn != null && saveBtn != null)
            {
                actionBtn.Visible = action != null;
                if (action != null)
                {
                    int w = S(150);
                    actionBtn.Text = action;
                    actionBtn.Bounds = new Rectangle(saveBtn.Left - S(16) - w, bottomY + S(6), w, S(36));
                    actionBtn.Invalidate();
                }
            }
            Invalidate(new Rectangle(0, bottomY - S(4), ClientSize.Width, S(56)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = S(20);
            using (Bitmap ic = Theme.Tinted("eq", Theme.Accent, S(56))) g.DrawImage(ic, pad, headerY + S(6));
            int tx = pad + S(78);
            int right = onSwitch != null ? onSwitch.Left - S(110) : ClientSize.Width - pad;
            Theme.Draw(g, "이퀄라이저", Theme.Title, Theme.Text, new Rectangle(tx, headerY, right - tx, S(40)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, "현재: " + app.CurrentName, Theme.Body, Theme.SubText, new Rectangle(tx, headerY + S(40), right - tx, S(28)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (onSwitch != null)
                Theme.Draw(g, "EQ 사용", Theme.Body, Theme.Text, new Rectangle(onSwitch.Left - S(100), onSwitch.Top - S(4), S(88), onSwitch.Height + S(8)), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, "프리셋", Theme.Section, Theme.Text, new Rectangle(pad + S(2), presetY, S(300), S(30)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            float[] gains = Sel.Gains;
            Theme.Draw(g, "프리앰프 " + Eq.Db(Eq.Preamp(gains)).Replace("-", "−") + " dB (자동)", Theme.Body, Theme.SubText,
                new Rectangle(pad + S(2), preampY, S(400), S(40)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (notice.Length > 0 && saveBtn != null)
            {
                int nr = (actionBtn != null && actionBtn.Visible ? actionBtn.Left : saveBtn.Left) - S(14);
                Theme.Draw(g, notice, Theme.Small, noticeColor, new Rectangle(pad + S(2), bottomY - S(4), nr - pad, S(56)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            }
        }
    }
}
