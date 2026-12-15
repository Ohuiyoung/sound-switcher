// Small switch notification above the tray, fades out on its own.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public class Osd : Form
    {
        readonly Timer timer = new Timer();
        string iconName, title, sub;
        bool error;
        int ticks;

        static int S(float v) { return Theme.S(v); }

        public Osd()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.Card;
            DoubleBuffered = true;
            Size = new Size(S(340), S(76));
            timer.Interval = 40;
            timer.Tick += OnTick;
            Click += delegate { Hide(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08000000; // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkWindow(Handle, true); }

        public void Display(string icon, string title, string sub, bool isError)
        {
            iconName = icon; this.title = title; this.sub = sub; error = isError;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - S(16), wa.Bottom - Height - S(16));
            Opacity = 1;
            ticks = 0;
            if (!Visible) { Show(); Native.ShowWindow(Handle, 4 /* SW_SHOWNOACTIVATE */); }
            Invalidate();
            timer.Start();
        }

        void OnTick(object s, EventArgs e)
        {
            ticks++;
            int hold = (error ? 4000 : 1600) / timer.Interval;
            if (ticks <= hold) return;
            Opacity -= 0.1;
            if (Opacity <= 0.05) { timer.Stop(); Hide(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(error ? Theme.Error : Theme.Border)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (SolidBrush b = new SolidBrush(error ? Theme.Error : Theme.Accent)) g.FillRectangle(b, 0, 0, S(4), Height);
            int sz = S(32);
            if (iconName != null)
                using (Bitmap ic = Theme.Tinted(iconName, error ? Theme.Error : Theme.Accent, sz))
                    g.DrawImage(ic, S(20), (Height - sz) / 2);
            int x = S(68), w = Width - x - S(14);
            Theme.Draw(g, title ?? "", Theme.ButtonBold, Theme.Text, new Rectangle(x, S(14), w, S(26)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, sub ?? "", Theme.Small, Theme.SubText, new Rectangle(x, S(40), w, S(22)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }
}
