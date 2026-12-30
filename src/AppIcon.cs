using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SandDPI
{
    public static class AppIcon
    {
        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly Color BodyFill = Color.FromArgb(0x20, 0x22, 0x26);
        private static readonly Color BodyBorderIdle = Color.FromArgb(0x46, 0x4C, 0x57);
        private static readonly Color BodyBorderActive = Color.FromArgb(0x1F, 0x9D, 0x6B);
        private static readonly Color InnerMarkStroke = Color.FromArgb(0xF2, 0xF3, 0xF5);
        private static readonly Color AccentGreen = Color.FromArgb(0x1F, 0x9D, 0x6B);
        private static readonly Color AccentAmber = Color.FromArgb(0xD9, 0x8A, 0x1C);
        private static readonly Color AccentIdle = Color.FromArgb(0x71, 0x77, 0x84);
        private static readonly Color DotCutout = Color.FromArgb(0x18, 0x19, 0x1C);

        private static readonly object IconLock = new object();
        private static Icon _cachedAppIcon;
        private static readonly Dictionary<string, Icon> TrayIconCache = new Dictionary<string, Icon>(StringComparer.Ordinal);

        public static Icon CreateAppIcon()
        {
            lock (IconLock)
            {
                if (_cachedAppIcon == null)
                {
                    using (Bitmap bmp = CreateShieldBitmap(64, true, false, false))
                    {
                        _cachedAppIcon = CreateManagedIconFromBitmap(bmp);
                    }
                }
                return (Icon)_cachedAppIcon.Clone();
            }
        }

        public static Icon CreateMainIcon()
        {
            return CreateAppIcon();
        }

        public static Icon CreateShieldIcon()
        {
            return CreateAppIcon();
        }

        public static Icon CreateStatusShieldIcon(bool isRunning)
        {
            return CreateTrayIcon(isRunning, false);
        }

        public static Icon CreateTrayIcon(bool active, bool busy)
        {
            Size sz = SystemInformation.SmallIconSize;
            int iconSize = Math.Max(16, Math.Min(32, Math.Max(sz.Width, sz.Height)));
            string cacheKey = string.Format("{0}:{1}:{2}", iconSize, active ? 1 : 0, busy ? 1 : 0);

            lock (IconLock)
            {
                Icon cached;
                if (!TrayIconCache.TryGetValue(cacheKey, out cached) || cached == null)
                {
                    using (Bitmap bmp = CreateShieldBitmap(iconSize, active, busy, true))
                    {
                        cached = CreateManagedIconFromBitmap(bmp);
                    }
                    TrayIconCache[cacheKey] = cached;
                }
                return (Icon)cached.Clone();
            }
        }

        public static Bitmap CreateShieldBitmap(int size)
        {
            return CreateShieldBitmap(size, true, false, false);
        }

        public static Bitmap CreateShieldBitmap(int size, bool active, bool busy)
        {
            return CreateShieldBitmap(size, active, busy, false);
        }

        private static Bitmap CreateShieldBitmap(int size, bool active, bool busy, bool showStatusDot)
        {
            if (size < 16)
            {
                size = 16;
            }

            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.Transparent);

                float s = size;
                float pad = Math.Max(1.0f, s * 0.08f);
                float left = pad;
                float right = s - pad;
                float top = pad;
                float bottom = s - pad;
                float cx = s * 0.5f;
                float shoulderY = top + (bottom - top) * 0.16f;
                float midY = top + (bottom - top) * 0.56f;

                using (GraphicsPath shield = new GraphicsPath())
                {
                    shield.AddLines(new PointF[]
                    {
                        new PointF(cx, top),
                        new PointF(right, shoulderY),
                        new PointF(right, midY),
                        new PointF(cx, bottom),
                        new PointF(left, midY),
                        new PointF(left, shoulderY)
                    });
                    shield.CloseFigure();

                    using (SolidBrush fill = new SolidBrush(BodyFill))
                    {
                        g.FillPath(fill, shield);
                    }

                    Color borderColor = busy ? AccentAmber : (active ? BodyBorderActive : BodyBorderIdle);
                    float borderWidth = Math.Max(1.25f, s * 0.065f);
                    using (Pen borderPen = new Pen(borderColor, borderWidth))
                    {
                        borderPen.LineJoin = LineJoin.Round;
                        g.DrawPath(borderPen, shield);
                    }
                }

                // Inner clean geometric open-gate / upward chevron stroke
                float strokeWidth = Math.Max(1.6f, s * 0.105f);
                float gateLeft = cx - s * 0.19f;
                float gateRight = cx + s * 0.19f;
                float gateTop = top + (bottom - top) * 0.30f;
                float gateMid = top + (bottom - top) * 0.48f;
                float gateBottom = top + (bottom - top) * 0.68f;

                using (Pen markPen = new Pen(InnerMarkStroke, strokeWidth))
                {
                    markPen.StartCap = LineCap.Round;
                    markPen.EndCap = LineCap.Round;
                    markPen.LineJoin = LineJoin.Round;
                    g.DrawLines(markPen, new PointF[]
                    {
                        new PointF(gateLeft, gateMid),
                        new PointF(cx, gateTop),
                        new PointF(gateRight, gateMid)
                    });
                }

                // Bottom accent bar inside gate (active = emerald, busy = amber, idle = muted)
                Color barColor = busy ? AccentAmber : (active ? AccentGreen : AccentIdle);
                using (Pen barPen = new Pen(barColor, strokeWidth))
                {
                    barPen.StartCap = LineCap.Round;
                    barPen.EndCap = LineCap.Round;
                    g.DrawLine(barPen, cx - s * 0.12f, gateBottom, cx + s * 0.12f, gateBottom);
                }

                if (showStatusDot)
                {
                    float dotDia = Math.Max(4.0f, (float)Math.Round(s * 0.28f));
                    float dotX = s - dotDia - 0.5f;
                    float dotY = s - dotDia - 0.5f;
                    Color dotColor = busy ? AccentAmber : (active ? AccentGreen : AccentIdle);

                    using (SolidBrush ringBrush = new SolidBrush(DotCutout))
                    {
                        g.FillEllipse(ringBrush, dotX - 1.2f, dotY - 1.2f, dotDia + 2.4f, dotDia + 2.4f);
                    }
                    using (SolidBrush dotBrush = new SolidBrush(dotColor))
                    {
                        g.FillEllipse(dotBrush, dotX, dotY, dotDia, dotDia);
                    }
                }
            }

            return bmp;
        }

        private static Icon CreateManagedIconFromBitmap(Bitmap bmp)
        {
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using (Icon temp = Icon.FromHandle(hIcon))
                {
                    return (Icon)temp.Clone();
                }
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }

        public static void SaveIcoFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("Icon output path cannot be empty.", "path");
            }

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            int[] sizes = new int[] { 16, 32, 48, 64, 256 };
            List<byte[]> pngImages = new List<byte[]>(sizes.Length);

            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap bmp = CreateShieldBitmap(sizes[i], true, false, false))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngImages.Add(ms.ToArray());
                }
            }

            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)sizes.Length);

                int dataOffset = 6 + (16 * sizes.Length);
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    byte[] imgBytes = pngImages[i];

                    bw.Write(sz >= 256 ? (byte)0 : (byte)sz);
                    bw.Write(sz >= 256 ? (byte)0 : (byte)sz);
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
                    bw.Write((uint)imgBytes.Length);
                    bw.Write((uint)dataOffset);

                    dataOffset += imgBytes.Length;
                }

                for (int i = 0; i < pngImages.Count; i++)
                {
                    bw.Write(pngImages[i]);
                }
            }
        }
    }
}
