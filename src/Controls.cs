// Owner-drawn dark controls matching design/mockup.png (ChatGPT design).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace SoundSwitcher
{
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(0x16, 0x19, 0x1E);
        public static readonly Color Card = Color.FromArgb(0x1E, 0x22, 0x28);
        public static readonly Color CardHover = Color.FromArgb(0x23, 0x28, 0x2F);
        public static readonly Color Border = Color.FromArgb(0x2C, 0x31, 0x39);
        public static readonly Color Text = Color.FromArgb(0xF2, 0xF4, 0xF7);
        public static readonly Color SubText = Color.FromArgb(0x9A, 0xA3, 0xAE);
        public static readonly Color Accent = Color.FromArgb(0x22, 0xE0, 0xD0);
        public static readonly Color AccentText = Color.FromArgb(0x06, 0x1A, 0x19);
        public static readonly Color Button = Color.FromArgb(0x3A, 0x3F, 0x47);
        public static readonly Color ButtonHover = Color.FromArgb(0x48, 0x4E, 0x57);
        public static readonly Color Error = Color.FromArgb(0xFF, 0x6B, 0x6B);

        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        const string FontName = "Segoe UI";
        public static readonly Font Title = new Font(FontName, 20f, FontStyle.Bold);
        public static readonly Font Section = new Font(FontName, 12.5f, FontStyle.Bold);
        public static readonly Font Body = new Font(FontName, 11f);
        public static readonly Font Small = new Font(FontName, 9.5f);
        public static readonly Font Badge = new Font(FontName, 8.5f, FontStyle.Bold);
        public static readonly Font ButtonFont = new Font(FontName, 10.5f);
        public static readonly Font ButtonBold = new Font(FontName, 10.5f, FontStyle.Bold);

        static readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>();
        public static string AssetDir;

        public static Bitmap Icon(string name)
        {
            Bitmap b;
            if (!icons.TryGetValue(name, out b))
            {
                using (FileStream fs = File.OpenRead(Path.Combine(AssetDir, name + ".png")))
                using (Image img = Image.FromStream(fs)) b = new Bitmap(img);
                icons[name] = b;
            }
            return b;
        }

        /// <summary>Recolors a single-color icon, keeping its alpha.</summary>
        public static Bitmap Tinted(string name, Color c, int size)
        {
            Bitmap src = Icon(name);
            Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                ColorMatrix cm = new ColorMatrix(new float[][] {
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, c.A / 255f, 0 },
                    new float[] { c.R / 255f, c.G / 255f, c.B / 255f, 0, 1 } });
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(cm);
                    g.DrawImage(src, new Rectangle(0, 0, size, size), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                }
            }
            return dst;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Draw(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags extra)
        {
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | extra);
        }
    }

    public class DarkControl : Control
    {
        public DarkControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }
        protected void Blur()
        {
            Form f = FindForm();
            if (f != null) { f.ActiveControl = null; if (Focused) f.Focus(); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!(this is HotkeyBox)) Blur();
            base.OnMouseDown(e);
        }
        protected Color ParentColor { get { return Parent != null ? Parent.BackColor : Theme.Bg; } }
        protected void Prepare(Graphics g)
        {
            g.Clear(ParentColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }
    }

    /// <summary>Rounded card with optional icon, title, subtitle and "active" badge.</summary>
    public class Card : DarkControl
    {
        public string IconName;     // asset name, or "swap" (headphones <-> speaker)
        public string TitleText = "";
        public string SubText = "";
        public bool Active;
        public bool Dimmed;
        public int TextRight;       // right edge reserved for child controls
        public int HeaderHeight;    // icon/text are centered in this top band (0 = whole card)
        public int IconX = -1;      // left of the icon (default 22)
        public string FooterLabel;  // small label in the band below the header
        public Font TitleFont = Theme.Body;

        public Card() { BackColor = Theme.Card; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (GraphicsPath p = Theme.Round(r, Theme.S(8)))
            {
                using (SolidBrush b = new SolidBrush(BackColor)) g.FillPath(b, p);
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
                if (Active)
                {
                    g.SetClip(p);
                    using (SolidBrush ab = new SolidBrush(Theme.Accent)) g.FillRectangle(ab, 0, 0, Theme.S(4), Height);
                    g.ResetClip();
                }
            }
            int h = HeaderHeight > 0 ? HeaderHeight : Height;
            int ix = IconX >= 0 ? IconX : Theme.S(22);
            Color iconColor = Active ? Theme.Accent : (Dimmed ? Theme.SubText : Theme.Text);
            int x = Theme.S(20);
            if (IconName == "swap")
            {
                int sz = Theme.S(22);
                using (Bitmap a = Theme.Tinted("headphones", iconColor, sz)) g.DrawImage(a, ix - Theme.S(4), (h - sz) / 2);
                Theme.Draw(g, "↔", Theme.Body, iconColor, new Rectangle(ix + sz - Theme.S(6), 0, Theme.S(24), h), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using (Bitmap b = Theme.Tinted("speaker", iconColor, sz)) g.DrawImage(b, ix + sz + Theme.S(16), (h - sz) / 2);
                x = ix + sz * 2 + Theme.S(30);
            }
            else if (IconName != null)
            {
                int sz = Theme.S(28);
                using (Bitmap ic = Theme.Tinted(IconName, iconColor, sz)) g.DrawImage(ic, ix, (h - sz) / 2);
                x = ix + Theme.S(46);
            }
            int right = (TextRight > 0 ? TextRight : Width) - Theme.S(12);
            bool hasSub = !string.IsNullOrEmpty(SubText);
            Size ts = TextRenderer.MeasureText(g, TitleText, TitleFont, Size.Empty, TextFormatFlags.NoPrefix);
            int badgeW = Active ? Theme.S(56) : 0;
            int titleW = Math.Max(0, Math.Min(ts.Width, right - x - badgeW));
            int titleY = hasSub ? h / 2 - ts.Height + Theme.S(2) : (h - ts.Height) / 2;
            Theme.Draw(g, TitleText, TitleFont, Dimmed ? Theme.SubText : Theme.Text, new Rectangle(x, titleY, titleW, ts.Height), TextFormatFlags.Left);
            if (hasSub)
                Theme.Draw(g, SubText, Theme.Small, Theme.SubText, new Rectangle(x, h / 2 + Theme.S(1), right - x, Theme.S(20)), TextFormatFlags.Left);
            if (Active)
            {
                RectangleF br = new RectangleF(x + titleW + Theme.S(8), titleY + (ts.Height - Theme.S(20)) / 2f, Theme.S(48), Theme.S(20));
                using (GraphicsPath bp = Theme.Round(br, Theme.S(10)))
                using (SolidBrush bb = new SolidBrush(Theme.Accent)) g.FillPath(bb, bp);
                Theme.Draw(g, "사용 중", Theme.Badge, Theme.AccentText, Rectangle.Round(br), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            if (FooterLabel != null && HeaderHeight > 0)
                Theme.Draw(g, FooterLabel, Theme.Small, Theme.SubText, new Rectangle(Theme.S(24), HeaderHeight, Theme.S(100), Height - HeaderHeight - Theme.S(8)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Two-option switch (G6 front / rear).</summary>
    public class Segmented : DarkControl
    {
        public string[] Texts = { "", "" };
        public string[] Icons = { null, null };
        int selected;
        int hover = -1;
        public event EventHandler Picked;   // raised on user click

        public Segmented() { Cursor = Cursors.Hand; }
        public int Selected { get { return selected; } set { selected = value; Invalidate(); } }

        int At(int x) { return x < Width / 2 ? 0 : 1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.X); if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = At(e.X);
            if (i != selected) { selected = i; Invalidate(); if (Picked != null) Picked(this, EventArgs.Empty); }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float rad = Theme.S(6);
            using (GraphicsPath p = Theme.Round(outer, rad))
            {
                using (SolidBrush b = new SolidBrush(Theme.Bg)) g.FillPath(b, p);
                g.SetClip(p);
                for (int i = 0; i < 2; i++)
                {
                    Rectangle seg = new Rectangle(i * Width / 2, 0, Width / 2, Height);
                    Color bg = i == selected ? Theme.Accent : (i == hover ? Theme.CardHover : Theme.Bg);
                    using (SolidBrush sb = new SolidBrush(bg)) g.FillRectangle(sb, seg);
                    Color fg = i == selected ? Theme.AccentText : Theme.Text;
                    Font f = i == selected ? Theme.ButtonBold : Theme.ButtonFont;
                    Size ts = TextRenderer.MeasureText(g, Texts[i], f, Size.Empty, TextFormatFlags.NoPrefix);
                    int isz = Theme.S(20), gap = Theme.S(10);
                    int total = (Icons[i] != null ? isz + gap : 0) + ts.Width;
                    int x0 = seg.X + (seg.Width - total) / 2;
                    if (Icons[i] != null)
                    {
                        using (Bitmap ic = Theme.Tinted(Icons[i], fg, isz)) g.DrawImage(ic, x0, (Height - isz) / 2);
                        x0 += isz + gap;
                    }
                    Theme.Draw(g, Texts[i], f, fg, new Rectangle(x0, 0, ts.Width + 2, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                }
                g.ResetClip();
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
        }
    }

    public class CheckBoxDark : DarkControl
    {
        bool isOn;
        public event EventHandler CheckedChanged;
        public CheckBoxDark() { Cursor = Cursors.Hand; }
        public bool Checked
        {
            get { return isOn; }
            set { if (isOn == value) return; isOn = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            RectangleF r = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
            using (GraphicsPath p = Theme.Round(r, Theme.S(4)))
            {
                if (isOn)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
                    int sz = (int)(r.Width * 0.72f);
                    using (Bitmap ic = Theme.Tinted("check", Theme.AccentText, sz))
                        g.DrawImage(ic, (Width - sz) / 2, (Height - sz) / 2);
                }
                else using (Pen pen = new Pen(Enabled ? Theme.Text : Theme.SubText, Theme.S(1.5f))) g.DrawPath(pen, p);
            }
        }
    }

    /// <summary>Small square outlined button showing an icon (up / down / trash).</summary>
    public class IconButton : DarkControl
    {
        public string IconName;
        public bool Danger;
        bool hover;
        public IconButton() { Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            Color c = !Enabled ? Theme.Border : (Danger ? Theme.Error : Color.FromArgb(0xD8, 0xDC, 0xE1));
            RectangleF r = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
            using (GraphicsPath p = Theme.Round(r, Theme.S(6)))
            {
                if (hover && Enabled) using (SolidBrush b = new SolidBrush(Theme.CardHover)) g.FillPath(b, p);
                using (Pen pen = new Pen(c, Theme.S(1.3f))) g.DrawPath(pen, p);
            }
            int sz = (int)(Math.Min(Width, Height) * 0.5f);
            using (Bitmap ic = Theme.Tinted(IconName, c, sz)) g.DrawImage(ic, (Width - sz) / 2, (Height - sz) / 2);
        }
    }
    public class FlatButton : DarkControl
    {
        public bool Accent;
        bool hover, down;

        public FlatButton() { Cursor = Cursors.Hand; Font = Theme.ButtonFont; }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            Color bg = Accent ? Theme.Accent : (hover ? Theme.ButtonHover : Theme.Button);
            if (Accent && hover) bg = ControlPaint.Light(bg, 0.25f);
            if (down) bg = ControlPaint.Dark(bg, 0.05f);
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(6)))
            using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, p);
            Theme.Draw(g, Text, Accent ? Theme.ButtonBold : Font, Accent ? Theme.AccentText : Theme.Text, ClientRectangle,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    public class ToggleSwitch : DarkControl
    {
        bool isOn;
        public event EventHandler CheckedChanged;
        public ToggleSwitch() { Cursor = Cursors.Hand; }
        public bool Checked
        {
            get { return isOn; }
            set { if (isOn == value) return; isOn = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            RectangleF r = new RectangleF(1, 1, Width - 2, Height - 2);
            using (GraphicsPath p = Theme.Round(r, r.Height / 2))
            {
                if (isOn) { using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, p); }
                else { using (Pen pen = new Pen(Theme.SubText, Theme.S(1.5f))) g.DrawPath(pen, p); }
            }
            float d = r.Height - Theme.S(8);
            float kx = isOn ? r.Right - d - Theme.S(4) : r.X + Theme.S(4);
            using (SolidBrush kb = new SolidBrush(isOn ? Theme.AccentText : Theme.SubText))
                g.FillEllipse(kb, kx, r.Y + Theme.S(4), d, d);
        }
    }

    /// <summary>Click, then press a key combination. Backspace/Delete clears, Esc cancels.</summary>
    public class HotkeyBox : DarkControl
    {
        Hotkey value;
        string partial;
        public bool Error;
        public event EventHandler ValueChanged;

        public HotkeyBox() { TabStop = false; Cursor = Cursors.Hand; Font = Theme.Body; }

        public Hotkey Value
        {
            get { return value; }
            set { this.value = value; Error = false; Invalidate(); }
        }

        // Only focusable after a click, so window activation never auto-selects a box.
        // "x" area at the right edge: shown while a hotkey is set; click removes the hotkey.
        Rectangle ClearRect { get { int w = Theme.S(30); return new Rectangle(Width - w - Theme.S(2), 0, w, Height); } }
        bool ShowClear { get { return value != null && !Focused; } }
        bool hoverClear;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = ShowClear && ClearRect.Contains(e.Location);
            if (h != hoverClear) { hoverClear = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { if (hoverClear) { hoverClear = false; Invalidate(); } base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (ShowClear && ClearRect.Contains(e.Location)) { hoverClear = false; SetValue(null); return; }
            SetStyle(ControlStyles.Selectable, true); Focus(); base.OnMouseDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { partial = null; Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { partial = null; SetStyle(ControlStyles.Selectable, false); Invalidate(); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys keyData) { return true; }

        static int CurrentMods()
        {
            int m = 0;
            Keys k = Control.ModifierKeys;
            if ((k & Keys.Control) != 0) m |= Native.MOD_CONTROL;
            if ((k & Keys.Alt) != 0) m |= Native.MOD_ALT;
            if ((k & Keys.Shift) != 0) m |= Native.MOD_SHIFT;
            if ((Native.GetKeyState(0x5B) & 0x8000) != 0 || (Native.GetKeyState(0x5C) & 0x8000) != 0) m |= Native.MOD_WIN;
            return m;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_CHAR = 0x102, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105, WM_SYSCHAR = 0x106;
            if (m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN)
            {
                int vk = m.WParam.ToInt32();
                int mods = CurrentMods();
                if (vk == 16 || vk == 17 || vk == 18 || vk == 0x5B || vk == 0x5C || vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 || vk == 0xA4 || vk == 0xA5)
                {
                    partial = mods == 0 ? null : Hotkey.ModsText(mods) + " + …";
                    Invalidate();
                }
                else if (mods == 0 && vk == (int)Keys.Escape) { Blur(); }
                else if (mods == 0 && (vk == (int)Keys.Back || vk == (int)Keys.Delete)) { SetValue(null); Blur(); }
                else if (mods == 0 && vk == (int)Keys.Tab) { Blur(); }
                else if (mods != 0 || Hotkey.AllowedAlone(vk))
                {
                    SetValue(new Hotkey(mods, vk));
                    Blur();
                }
                return;
            }
            if (m.Msg == WM_KEYUP || m.Msg == WM_SYSKEYUP)
            {
                if (partial != null && CurrentMods() == 0) { partial = null; Invalidate(); }
                return;
            }
            if (m.Msg == WM_CHAR || m.Msg == WM_SYSCHAR) return;
            base.WndProc(ref m);
        }

        void SetValue(Hotkey h)
        {
            value = h; Error = false; partial = null; Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Prepare(g);
            RectangleF r = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
            Color border = Focused ? Theme.Accent : (Error ? Theme.Error : Color.FromArgb(0xD8, 0xDC, 0xE1));
            using (GraphicsPath p = Theme.Round(r, Theme.S(6)))
            {
                using (SolidBrush b = new SolidBrush(ParentColor)) g.FillPath(b, p);
                using (Pen pen = new Pen(border, Theme.S(Focused ? 2f : 1.3f))) g.DrawPath(pen, p);
            }
            string s; Color c = Theme.Text;
            if (Focused) { s = partial ?? "키를 누르세요 (Del: 삭제)"; c = partial != null ? Theme.Text : Theme.SubText; }
            else if (value == null) { s = "없음"; c = Theme.SubText; }
            else { s = value.ToString(); if (Error) c = Theme.Error; }
            Rectangle textRect = ClientRectangle;
            if (ShowClear)
            {
                Rectangle cr = ClearRect;
                textRect = new Rectangle(Theme.S(8), 0, cr.Left - Theme.S(8), Height);
                if (hoverClear)
                    using (GraphicsPath hp = Theme.Round(new RectangleF(cr.X + Theme.S(3), Theme.S(6), cr.Width - Theme.S(6), Height - Theme.S(12)), Theme.S(4)))
                    using (SolidBrush hb = new SolidBrush(Theme.CardHover)) g.FillPath(hb, hp);
                int sz = Theme.S(11);
                using (Bitmap ic = Theme.Tinted("clear", hoverClear ? Theme.Text : Theme.SubText, sz))
                    g.DrawImage(ic, cr.X + (cr.Width - sz) / 2, (Height - sz) / 2);
            }
            Theme.Draw(g, s, Font, c, textRect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Dark renderer for the tray context menu.</summary>
    public class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
            public override Color MenuBorder { get { return Theme.Border; } }
            public override Color MenuItemBorder { get { return Theme.CardHover; } }
            public override Color MenuItemSelected { get { return Theme.CardHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHover; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Border; } }
            public override Color CheckBackground { get { return Theme.Card; } }
            public override Color CheckSelectedBackground { get { return Theme.CardHover; } }
            public override Color CheckPressedBackground { get { return Theme.CardHover; } }
        }
        public DarkMenuRenderer() : base(new Colors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.SubText;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // Active entry: accent bar instead of the default check glyph; the icon is still drawn.
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.Accent))
                g.FillRectangle(b, 2, Theme.S(4), Theme.S(3), e.Item.Height - Theme.S(8));
            if (e.Image != null) g.DrawImage(e.Image, e.ImageRectangle);
        }
    }
}
