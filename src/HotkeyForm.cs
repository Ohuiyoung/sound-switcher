// Hotkey editor popup (opened from the settings window).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public class HotkeyForm : Form
    {
        readonly App app;
        readonly Dictionary<string, HotkeyBox> deviceBoxes = new Dictionary<string, HotkeyBox>();
        readonly Dictionary<string, HotkeyBox> fixedBoxes = new Dictionary<string, HotkeyBox>();  // App.*Key -> box
        readonly List<KeyValuePair<string, int>> sections = new List<KeyValuePair<string, int>>();
        Panel footer;
        FlatButton saveBtn;
        string status = "";
        Color statusColor = Theme.SubText;
        Label statusLabel;

        static int S(float v) { return Theme.S(v); }
        static readonly Color FooterColor = Color.FromArgb(0x12, 0x14, 0x18);

        public HotkeyForm(App app)
        {
            this.app = app;
            Text = "단축키";
            Icon = app.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;
            Build();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkWindow(Handle, true); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); ActiveControl = null; }
        protected override void OnMouseDown(MouseEventArgs e) { ActiveControl = null; base.OnMouseDown(e); }
        protected override void OnFormClosed(FormClosedEventArgs e) { app.ResetHotkeySuspend(); base.OnFormClosed(e); }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && !(ActiveControl is HotkeyBox)) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void Build()
        {
            int pad = S(20), W = S(560), inner = W - 2 * pad;
            int rowH = S(56), gap = S(6);
            Panel body = new Panel { BackColor = Theme.Bg, Location = new Point(0, 0), Width = W };
            int y = S(14);

            Label hint = new Label
            {
                Text = "칸을 클릭한 뒤 키 조합을 누르세요.  Del: 지우기 · Esc: 취소",
                ForeColor = Theme.SubText, Font = Theme.Small, AutoSize = false,
                Bounds = new Rectangle(pad + S(2), y, inner, S(24)), TextAlign = ContentAlignment.MiddleLeft
            };
            body.Controls.Add(hint);
            y += S(32);

            // ---- per device ----
            sections.Add(new KeyValuePair<string, int>("출력 장치로 바로 전환", y)); y += S(34);
            if (app.Targets.Count == 0)
            {
                body.Controls.Add(new Card { TitleText = "표시할 출력 장치가 없습니다", Bounds = new Rectangle(pad, y, inner, rowH) });
                y += rowH + gap;
            }
            foreach (Target t in app.Targets)
            {
                Hotkey h;
                app.Settings.Hotkeys.TryGetValue(t.Key, out h);
                deviceBoxes[t.Key] = AddRow(body, app.IconOf(t), t.Title, t.IsG6 ? "마지막에 쓴 단자로" : t.Subtitle, h, t.Key, pad, y, inner, rowH);
                y += rowH + gap;
            }
            y += S(14);

            // ---- functions ----
            sections.Add(new KeyValuePair<string, int>("기능", y)); y += S(34);
            fixedBoxes[App.CycleKey] = AddRow(body, "cycle", "다음 장치로 전환", "목록 순서대로 돌아가며", app.Settings.Cycle, App.CycleKey, pad, y, inner, rowH);
            y += rowH + gap;
            if (app.G6Known)
            {
                fixedBoxes[App.G6ToggleKey] = AddRow(body, "swap", "G6 헤드셋 ↔ 스피커", "마지막 선택은 자동 저장", app.Settings.G6Toggle, App.G6ToggleKey, pad, y, inner, rowH);
                y += rowH + gap;
            }
            fixedBoxes[App.MuteKey] = AddRow(body, "mute", "음소거 켜기/끄기", "지금 쓰는 출력 장치", app.Settings.Mute, App.MuteKey, pad, y, inner, rowH);
            y += rowH + gap;
            if (EqApo.Installed)
            {
                fixedBoxes[App.EqToggleKey] = AddRow(body, "eq", "이퀄라이저 켜기/끄기", "모든 장치의 EQ를 한 번에", app.Settings.EqToggle, App.EqToggleKey, pad, y, inner, rowH);
                y += rowH + gap;
                fixedBoxes[App.EqCycleKey] = AddRow(body, "eq", "EQ 프리셋 바꾸기", "지금 장치의 프리셋을 차례로", app.Settings.EqCycle, App.EqCycleKey, pad, y, inner, rowH);
                y += rowH + gap;
            }
            y += S(12);

            // Long device lists scroll instead of growing past the screen.
            int maxBody = S(640);
            body.Height = Math.Min(y, maxBody);
            if (y > maxBody) { body.AutoScroll = true; body.AutoScrollMinSize = new Size(0, y); }
            body.Paint += PaintSections;
            Controls.Add(body);

            // ---- footer ----
            int bh = S(38);
            footer = new Panel { BackColor = FooterColor, Bounds = new Rectangle(0, body.Bottom, W, S(16) + bh + S(16)) };
            FlatButton cancel = new FlatButton { Text = "취소", Bounds = new Rectangle(W - pad - S(100), S(16), S(100), bh) };
            cancel.Click += delegate { Close(); };
            saveBtn = new FlatButton { Text = "저장", Accent = true, Bounds = new Rectangle(cancel.Left - S(10) - S(100), S(16), S(100), bh) };
            saveBtn.Click += delegate { Save(); };
            statusLabel = new Label
            {
                AutoSize = false, Font = Theme.Small, BackColor = FooterColor, ForeColor = statusColor,
                Bounds = new Rectangle(pad, S(8), saveBtn.Left - pad - S(12), footer.Height - S(16)), TextAlign = ContentAlignment.MiddleLeft
            };
            footer.Controls.Add(statusLabel);
            footer.Controls.Add(saveBtn);
            footer.Controls.Add(cancel);
            Controls.Add(footer);
            ClientSize = new Size(W, footer.Bottom);

            MarkFailed(app.FailedKeys);
            if (app.FailedKeys.Count > 0) SetStatus("빨간 단축키는 다른 프로그램이 이미 쓰고 있어 등록하지 못했습니다.", Theme.Error);
        }

        HotkeyBox AddRow(Panel body, string icon, string title, string sub, Hotkey value, string key, int x, int y, int w, int h)
        {
            Card c = new Card { IconName = icon, TitleText = title, SubText = sub ?? "", Bounds = new Rectangle(x, y, w, h) };
            HotkeyBox hb = new HotkeyBox { Bounds = new Rectangle(w - S(14) - S(210), (h - S(36)) / 2, S(210), S(36)), Value = value };
            hb.ValueChanged += delegate { SetStatus("", Theme.SubText); };
            hb.GotFocus += delegate { app.SuspendHotkeys(true); };
            hb.LostFocus += delegate { app.SuspendHotkeys(false); };
            c.TextRight = hb.Left;
            c.Controls.Add(hb);
            body.Controls.Add(c);
            return hb;
        }

        void PaintSections(object sender, PaintEventArgs e)
        {
            Panel p = (Panel)sender;
            int dy = p.AutoScrollPosition.Y;
            foreach (KeyValuePair<string, int> s in sections)
                Theme.Draw(e.Graphics, s.Key, Theme.Section, Theme.Text, new Rectangle(S(22), s.Value + dy, S(400), S(28)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        void SetStatus(string s, Color c)
        {
            status = s; statusColor = c;
            if (statusLabel != null) { statusLabel.Text = s; statusLabel.ForeColor = c; }
        }

        void MarkFailed(List<string> failed)
        {
            foreach (KeyValuePair<string, HotkeyBox> kv in deviceBoxes) { kv.Value.Error = failed.Contains(kv.Key); kv.Value.Invalidate(); }
            foreach (KeyValuePair<string, HotkeyBox> kv in fixedBoxes) { kv.Value.Error = failed.Contains(kv.Key); kv.Value.Invalidate(); }
        }

        Hotkey Fixed(string key, Hotkey current)
        {
            HotkeyBox b;
            return fixedBoxes.TryGetValue(key, out b) ? b.Value : current;   // hidden rows keep their value
        }

        void Save()
        {
            ActiveControl = null;
            List<HotkeyBox> all = new List<HotkeyBox>(deviceBoxes.Values);
            all.AddRange(fixedBoxes.Values);
            foreach (HotkeyBox b in all) b.Error = false;
            bool dup = false;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (all[i].Value != null && all[i].Value.SameAs(all[j].Value)) { all[i].Error = all[j].Error = true; dup = true; }
            foreach (HotkeyBox b in all) b.Invalidate();
            if (dup) { SetStatus("같은 단축키가 두 곳 이상에 지정돼 있습니다.", Theme.Error); return; }

            Dictionary<string, Hotkey> devices = new Dictionary<string, Hotkey>();
            foreach (KeyValuePair<string, HotkeyBox> kv in deviceBoxes) devices[kv.Key] = kv.Value.Value;
            Settings st = app.Settings;
            List<string> failed = app.ApplyHotkeys(devices,
                Fixed(App.CycleKey, st.Cycle), Fixed(App.G6ToggleKey, st.G6Toggle), Fixed(App.MuteKey, st.Mute),
                Fixed(App.EqToggleKey, st.EqToggle), Fixed(App.EqCycleKey, st.EqCycle));
            if (failed.Count == 0) { DialogResult = DialogResult.OK; Close(); return; }
            MarkFailed(failed);
            SetStatus("빨간 단축키는 다른 프로그램이 이미 쓰고 있어 등록하지 못했습니다. 다른 키로 바꿔 주세요.", Theme.Error);
        }
    }
}
