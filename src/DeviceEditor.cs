// "장치 편집" dialog, laid out after design/mockup_devices.png (ChatGPT design):
// choose which outputs are listed, their (cycle) order, and forget disconnected ones.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public class DeviceEditor : Form
    {
        public List<App.DeviceEntry> Result;
        readonly List<App.DeviceEntry> entries;
        readonly Panel list;
        int listY;

        static int S(float v) { return Theme.S(v); }

        public DeviceEditor(App app)
        {
            entries = app.DeviceEntries();
            Text = "장치 편집";
            Icon = app.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            DoubleBuffered = true;

            int pad = S(20), W = S(500), inner = W - 2 * pad;
            listY = S(110);
            int rowH = S(64), gap = S(8);
            int listH = Math.Min(Math.Max(1, entries.Count), 6) * (rowH + gap) - gap;
            list = new Panel { Location = new Point(pad, listY), Size = new Size(inner, listH), BackColor = Theme.Bg, AutoScroll = entries.Count > 6 };
            Controls.Add(list);

            int y = listY + listH + S(24);
            FlatButton cancel = new FlatButton { Text = "취소", Bounds = new Rectangle(W - pad - S(110), y, S(110), S(40)) };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            FlatButton ok = new FlatButton { Text = "확인", Accent = true, Bounds = new Rectangle(cancel.Left - S(12) - S(110), y, S(110), S(40)) };
            ok.Click += delegate { Result = entries; DialogResult = DialogResult.OK; };
            Controls.Add(ok);
            Controls.Add(cancel);
            ClientSize = new Size(W, y + S(40) + S(20));
            BuildRows();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkWindow(Handle, false); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void BuildRows()
        {
            int scroll = list.VerticalScroll.Value;
            list.SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in list.Controls) old.Add(c);
            list.Controls.Clear();
            foreach (Control c in old) c.Dispose();

            int rowH = S(64), gap = S(8);
            int cw = list.AutoScroll ? list.Width - SystemInformation.VerticalScrollBarWidth - S(4) : list.Width;
            if (entries.Count == 0)
                list.Controls.Add(new Card { TitleText = "아직 알려진 출력 장치가 없습니다", Bounds = new Rectangle(0, 0, cw, rowH) });
            for (int i = 0; i < entries.Count; i++)
            {
                App.DeviceEntry e = entries[i];
                int index = i;
                string sub = e.Key == Target.G6Key ? "헤드셋/스피커" : e.Subtitle;
                if (!e.Connected) sub = "연결 안 됨";
                Card row = new Card
                {
                    IconName = e.Icon, TitleText = e.Title, SubText = sub, Dimmed = !e.Connected,
                    IconX = S(62), Bounds = new Rectangle(0, i * (rowH + gap), cw, rowH)
                };
                CheckBoxDark cb = new CheckBoxDark { Checked = e.Visible, Bounds = new Rectangle(S(18), (rowH - S(26)) / 2, S(26), S(26)) };
                cb.CheckedChanged += delegate { e.Visible = cb.Checked; };
                row.Controls.Add(cb);

                int bs = S(38), by = (rowH - bs) / 2;
                if (e.Connected)
                {
                    IconButton down = new IconButton { IconName = "down", Bounds = new Rectangle(cw - S(16) - bs, by, bs, bs), Enabled = i < entries.Count - 1 };
                    IconButton up = new IconButton { IconName = "up", Bounds = new Rectangle(down.Left - S(10) - bs, by, bs, bs), Enabled = i > 0 };
                    up.Click += delegate { MoveEntry(index, -1); };
                    down.Click += delegate { MoveEntry(index, 1); };
                    row.Controls.Add(up);
                    row.Controls.Add(down);
                    row.TextRight = up.Left;
                }
                else
                {
                    IconButton trash = new IconButton { IconName = "trash", Danger = true, Bounds = new Rectangle(cw - S(16) - bs, by, bs, bs) };
                    trash.Click += delegate { entries.RemoveAt(index); BuildRows(); };
                    row.Controls.Add(trash);
                    row.TextRight = trash.Left;
                }
                list.Controls.Add(row);
            }
            list.ResumeLayout();
            if (list.AutoScroll) list.VerticalScroll.Value = Math.Min(scroll, list.VerticalScroll.Maximum);
        }

        void MoveEntry(int index, int delta)
        {
            int to = index + delta;
            if (to < 0 || to >= entries.Count) return;
            App.DeviceEntry e = entries[index];
            entries.RemoveAt(index);
            entries.Insert(to, e);
            BuildRows();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int pad = S(20);
            Theme.Draw(g, "목록에 표시할 장치", Theme.Section, Theme.Text, new Rectangle(pad, S(16), ClientSize.Width - 2 * pad, S(32)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, "체크한 장치만 목록과 순환 단축키에 나타납니다.\n위아래 순서가 순환 순서입니다.", Theme.Small, Theme.SubText,
                new Rectangle(pad, S(52), ClientSize.Width - 2 * pad, S(44)), TextFormatFlags.Left | TextFormatFlags.WordBreak);
        }
    }
}
