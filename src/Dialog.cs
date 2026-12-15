// Dark message / confirmation dialog in the app's style (replaces the Windows MessageBox).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public class DarkDialog : Form
    {
        readonly string heading, message, iconName;
        readonly bool danger;
        int result;
        int cancelIndex;
        readonly List<FlatButton> buttons = new List<FlatButton>();
        int footerY, textX, headingH, messageH;

        static int S(float v) { return Theme.S(v); }
        // TextBoxControl also breaks words that are too long for a line (paths).
        const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
        static readonly Color Footer = Color.FromArgb(0x12, 0x14, 0x18);

        /// <summary>
        /// Shows the dialog and returns the index of the clicked button
        /// (Esc or the close box give cancelIndex). icon: asset name, or "app" for the color app icon.
        /// </summary>
        public static int Ask(IWin32Window owner, string title, string heading, string message, string icon, bool danger,
                              string[] buttonTexts, int accentIndex, int cancelIndex)
        {
            using (DarkDialog d = new DarkDialog(title, heading, message, icon, danger, buttonTexts, accentIndex, cancelIndex, owner))
            {
                if (owner != null) d.ShowDialog(owner); else d.ShowDialog();
                return d.result;
            }
        }

        public static void Info(IWin32Window owner, string title, string heading, string message, string icon, bool danger)
        {
            Ask(owner, title, heading, message, icon, danger, new[] { "확인" }, 0, 0);
        }

        /// <summary>For scripts (installer/uninstaller) that use the dialog without App.Run.</summary>
        public static void InitTheme(string assetDir)
        {
            try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-2))) Native.SetProcessDPIAware(); }
            catch (EntryPointNotFoundException) { Native.SetProcessDPIAware(); }
            catch { }
            Application.EnableVisualStyles();
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f;
            Theme.AssetDir = assetDir;
        }

        DarkDialog(string title, string heading, string message, string icon, bool danger,
                   string[] texts, int accentIndex, int cancelIndex, IWin32Window owner)
        {
            this.heading = heading ?? "";
            this.message = message ?? "";
            this.iconName = icon;
            this.danger = danger;
            this.cancelIndex = cancelIndex;
            result = cancelIndex;

            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;
            KeyPreview = true;
            StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            ShowInTaskbar = owner == null;
            if (owner == null) TopMost = true;
            string ico = Theme.AssetDir == null ? null : Path.Combine(Theme.AssetDir, "app.ico");
            if (ico != null && File.Exists(ico)) Icon = new Icon(ico); else ShowIcon = false;

            int W = S(540), pad = S(24);
            textX = pad + S(56) + S(18);
            int textW = W - textX - pad;
            using (Graphics g = CreateGraphics())
            {
                headingH = this.heading.Length == 0 ? 0 :
                    TextRenderer.MeasureText(g, this.heading, Theme.Section, new Size(textW, 1000), Wrap).Height;
                messageH = this.message.Length == 0 ? 0 :
                    TextRenderer.MeasureText(g, this.message, Theme.Body, new Size(textW, 2000), Wrap).Height;
            }
            int contentH = Math.Max(S(56), headingH + (headingH > 0 && messageH > 0 ? S(8) : 0) + messageH);
            footerY = pad + contentH + S(24);

            int bw = S(108), bh = S(38), gap = S(10);
            Panel footer = new Panel { Bounds = new Rectangle(0, footerY + 1, W, S(16) + bh + S(16) - 1), BackColor = Footer };
            Controls.Add(footer);
            int x = W - pad;
            for (int i = texts.Length - 1; i >= 0; i--)
            {
                using (Graphics g = CreateGraphics())
                    bw = Math.Max(S(96), TextRenderer.MeasureText(g, texts[i], Theme.ButtonBold).Width + S(36));
                x -= bw;
                FlatButton b = new FlatButton { Text = texts[i], Accent = i == accentIndex, Bounds = new Rectangle(x, S(16) - 1, bw, bh) };
                int idx = i;
                b.Click += delegate { result = idx; Close(); };
                buttons.Insert(0, b);
                footer.Controls.Add(b);
                x -= gap;
            }
            ClientSize = new Size(W, footerY + S(16) + bh + S(16));
            if (accentIndex >= 0 && accentIndex < buttons.Count) AcceptIndex = accentIndex;
        }

        int AcceptIndex = -1;

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkWindow(Handle, true); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); ActiveControl = null; Activate(); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { result = cancelIndex; Close(); return true; }
            if (keyData == Keys.Enter && AcceptIndex >= 0) { result = AcceptIndex; Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int pad = S(24);
            using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 0, footerY, ClientSize.Width, footerY);

            Rectangle iconRect = new Rectangle(pad, pad, S(56), S(56));
            if (iconName == "app")
                g.DrawImage(Theme.Icon("app"), iconRect);
            else if (iconName != null)
            {
                Color c = danger ? Theme.Error : Theme.Accent;
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(40, c))) g.FillEllipse(cb, iconRect);
                int sz = S(28);
                using (Bitmap ic = Theme.Tinted(iconName, c, sz)) g.DrawImage(ic, iconRect.X + (iconRect.Width - sz) / 2, iconRect.Y + (iconRect.Height - sz) / 2);
            }

            int textW = ClientSize.Width - textX - pad;
            int contentH = headingH + (headingH > 0 && messageH > 0 ? S(8) : 0) + messageH;
            int y = pad + Math.Max(0, (S(56) - contentH) / 2);
            if (headingH > 0)
            {
                TextRenderer.DrawText(g, heading, Theme.Section, new Rectangle(textX, y, textW, headingH), Theme.Text, TextFormatFlags.Left | Wrap);
                y += headingH + S(8);
            }
            if (messageH > 0)
                TextRenderer.DrawText(g, message, Theme.Body, new Rectangle(textX, y, textW, messageH), Theme.SubText,
                    TextFormatFlags.Left | Wrap);
        }
    }
}
