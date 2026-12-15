// Post-processes the ChatGPT-generated icons: black background -> transparency,
// crop, split the device sheet, write PNGs and a multi-size .ico.
// Usage: IconPrep.exe <designDir> <assetsDir>
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class IconPrep
{
    public static int Main(string[] args)
    {
        string design = args[0], assets = args[1];
        Directory.CreateDirectory(assets);

        // App icon (teal on black): keep the hue, alpha from brightness.
        using (Bitmap raw = new Bitmap(Path.Combine(design, "appicon_raw.png")))
        using (Bitmap a = KeyBlack(raw, null))
        using (Bitmap sq = CropSquare(a, new Rectangle(0, 0, a.Width, a.Height), 0.04))
        {
            Save(sq, 256, Path.Combine(assets, "app.png"));
            WriteIco(sq, new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }, Path.Combine(assets, "app.ico"));
        }

        // Icon sheets (white on black): split into columns.
        if (!Sheet(design, assets, "devicons_raw.png", new[] { "headphones", "speaker", "soundbar", "cycle" })) return 1;
        if (!Sheet(design, assets, "uiicons_raw.png", new[] { "up", "down", "trash", "check" })) return 1;
        // Single icons: crop the whole image (no column split).
        foreach (string single in new[] { "mute", "clear", "eq", "keyboard" })
            using (Bitmap raw = new Bitmap(Path.Combine(design, single + "_raw.png")))
            using (Bitmap a = KeyBlack(raw, Color.White))
            using (Bitmap sq = CropSquare(a, new Rectangle(0, 0, a.Width, a.Height), 0.06))
                Save(sq, 128, Path.Combine(assets, single + ".png"));
        Console.WriteLine("ok");
        return 0;
    }

    static bool Sheet(string design, string assets, string file, string[] names)
    {
        using (Bitmap raw = new Bitmap(Path.Combine(design, file)))
        using (Bitmap a = KeyBlack(raw, Color.White))
        {
            List<int[]> cols = Columns(a);
            if (cols.Count != names.Length) { Console.Error.WriteLine(file + ": expected " + names.Length + " icons, found " + cols.Count); return false; }
            for (int i = 0; i < names.Length; i++)
            {
                Rectangle r = new Rectangle(cols[i][0], 0, cols[i][1] - cols[i][0] + 1, a.Height);
                using (Bitmap sq = CropSquare(a, r, 0.06)) Save(sq, 128, Path.Combine(assets, names[i] + ".png"));
            }
        }
        return true;
    }

    static Bitmap KeyBlack(Bitmap src, Color? fixedColor)
    {
        Bitmap dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
            {
                Color c = src.GetPixel(x, y);
                int m = Math.Max(c.R, Math.Max(c.G, c.B));
                int alpha = m < 24 ? 0 : Math.Min(255, (m - 24) * 255 / (255 - 24 - 20));
                if (alpha == 0) { dst.SetPixel(x, y, Color.Transparent); continue; }
                Color col = fixedColor ?? Color.FromArgb(Math.Min(255, c.R * 255 / m), Math.Min(255, c.G * 255 / m), Math.Min(255, c.B * 255 / m));
                dst.SetPixel(x, y, Color.FromArgb(alpha, col));
            }
        return dst;
    }

    static List<int[]> Columns(Bitmap a)
    {
        List<int[]> res = new List<int[]>();
        int start = -1, lastOn = -1;
        for (int x = 0; x < a.Width; x++)
        {
            bool on = false;
            for (int y = 0; y < a.Height && !on; y++) on = a.GetPixel(x, y).A > 60;
            if (on) { if (start < 0) start = x; lastOn = x; }
            else if (start >= 0 && x - lastOn > 40) { res.Add(new[] { start, lastOn }); start = -1; }
        }
        if (start >= 0) res.Add(new[] { start, lastOn });
        return res;
    }

    static Bitmap CropSquare(Bitmap a, Rectangle area, double margin)
    {
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
                if (a.GetPixel(x, y).A > 20) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        int w = x1 - x0 + 1, h = y1 - y0 + 1;
        int side = (int)(Math.Max(w, h) * (1 + 2 * margin));
        Bitmap sq = new Bitmap(side, side, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sq))
        {
            g.Clear(Color.Transparent);
            g.DrawImage(a, new Rectangle((side - w) / 2, (side - h) / 2, w, h), new Rectangle(x0, y0, w, h), GraphicsUnit.Pixel);
        }
        return sq;
    }

    static Bitmap Resize(Bitmap src, int size)
    {
        Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.DrawImage(src, 0, 0, size, size);
        }
        return b;
    }

    static void Save(Bitmap src, int size, string path)
    {
        using (Bitmap b = Resize(src, size)) b.Save(path, ImageFormat.Png);
    }

    static void WriteIco(Bitmap src, int[] sizes, string path)
    {
        List<byte[]> pngs = new List<byte[]>();
        foreach (int s in sizes)
            using (Bitmap b = Resize(src, s))
            using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                w.Write(pngs[i].Length); w.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (byte[] p in pngs) w.Write(p);
        }
    }
}

