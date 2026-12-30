using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SandDPI
{
    public static class Theme
    {
        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private const int LogPixelsX = 88;

        [DllImport("dwmapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        private static readonly Color DarkBgCanvas = Color.FromArgb(24, 25, 28);
        private static readonly Color DarkBgSurface = Color.FromArgb(32, 34, 38);
        private static readonly Color DarkBgElevated = Color.FromArgb(42, 45, 51);
        private static readonly Color DarkBgElevatedHover = Color.FromArgb(50, 54, 62);
        private static readonly Color DarkBgInput = Color.FromArgb(20, 21, 24);
        private static readonly Color DarkBorderSubtle = Color.FromArgb(46, 49, 56);
        private static readonly Color DarkBorderStrong = Color.FromArgb(63, 68, 78);
        private static readonly Color DarkTextPrimary = Color.FromArgb(242, 243, 245);
        private static readonly Color DarkTextSecondary = Color.FromArgb(165, 171, 182);
        private static readonly Color DarkTextMuted = Color.FromArgb(113, 119, 132);
        private static readonly Color DarkAccentPrimary = Color.FromArgb(31, 157, 107);
        private static readonly Color DarkAccentHover = Color.FromArgb(25, 135, 91);
        private static readonly Color DarkAccentPressed = Color.FromArgb(20, 110, 74);
        private static readonly Color DarkAccentSoftBg = Color.FromArgb(23, 46, 37);
        private static readonly Color DarkWarning = Color.FromArgb(217, 138, 28);
        private static readonly Color DarkWarningSoftBg = Color.FromArgb(44, 34, 20);
        private static readonly Color DarkDanger = Color.FromArgb(214, 69, 69);
        private static readonly Color DarkDangerHover = Color.FromArgb(186, 56, 56);
        private static readonly Color DarkDangerPressed = Color.FromArgb(158, 46, 46);
        private static readonly Color DarkDangerSoftBg = Color.FromArgb(46, 26, 28);
        private static readonly Color DarkDangerSoftBorder = Color.FromArgb(95, 45, 48);
        private static readonly Color DarkDangerSoftHover = Color.FromArgb(64, 32, 35);
        private static readonly Color DarkOverlayBorder = Color.FromArgb(48, 51, 59);

        private static readonly object ResourceLock = new object();
        private static readonly Dictionary<int, SolidBrush> BrushCache = new Dictionary<int, SolidBrush>();
        private static readonly Dictionary<long, Pen> PenCache = new Dictionary<long, Pen>();

        private static readonly string UiFontFamily;
        private static readonly string UiSemiboldFamily;
        private static readonly bool HasDedicatedSemibold;
        private static readonly string MonoFontFamily;
        private static readonly float SystemDpiScale;
        private static volatile bool _getDpiForWindowUnavailable;

        public static readonly Font FontHero;
        public static readonly Font FontTitle;
        public static readonly Font FontSection;
        public static readonly Font FontBody;
        public static readonly Font FontPrimaryCta;
        public static readonly Font FontCaption;
        public static readonly Font FontMono;

        static Theme()
        {
            SystemDpiScale = ReadSystemDpiScale();

            HashSet<string> installed = ReadInstalledFontNames();
            if (installed.Contains("Segoe UI Variable Text"))
            {
                UiFontFamily = "Segoe UI Variable Text";
                if (installed.Contains("Segoe UI Variable Text Semibold"))
                {
                    UiSemiboldFamily = "Segoe UI Variable Text Semibold";
                    HasDedicatedSemibold = true;
                }
                else if (installed.Contains("Segoe UI Semibold"))
                {
                    UiSemiboldFamily = "Segoe UI Semibold";
                    HasDedicatedSemibold = true;
                }
                else
                {
                    UiSemiboldFamily = UiFontFamily;
                    HasDedicatedSemibold = false;
                }
            }
            else if (installed.Contains("Segoe UI"))
            {
                UiFontFamily = "Segoe UI";
                if (installed.Contains("Segoe UI Semibold"))
                {
                    UiSemiboldFamily = "Segoe UI Semibold";
                    HasDedicatedSemibold = true;
                }
                else
                {
                    UiSemiboldFamily = UiFontFamily;
                    HasDedicatedSemibold = false;
                }
            }
            else
            {
                UiFontFamily = FontFamily.GenericSansSerif.Name;
                UiSemiboldFamily = UiFontFamily;
                HasDedicatedSemibold = false;
            }

            MonoFontFamily = installed.Contains("Consolas")
                ? "Consolas"
                : FontFamily.GenericMonospace.Name;

            FontStyle semiboldStyle = HasDedicatedSemibold ? FontStyle.Regular : FontStyle.Bold;
            FontHero = CreateFontSafe(UiSemiboldFamily, 15.0f, semiboldStyle, FontFamily.GenericSansSerif);
            FontTitle = CreateFontSafe(UiSemiboldFamily, 12.5f, semiboldStyle, FontFamily.GenericSansSerif);
            FontSection = CreateFontSafe(UiFontFamily, 9.5f, FontStyle.Bold, FontFamily.GenericSansSerif);
            FontBody = CreateFontSafe(UiFontFamily, 9.5f, FontStyle.Regular, FontFamily.GenericSansSerif);
            FontPrimaryCta = CreateFontSafe(UiFontFamily, 10.0f, FontStyle.Bold, FontFamily.GenericSansSerif);
            FontCaption = CreateFontSafe(UiFontFamily, 8.5f, FontStyle.Regular, FontFamily.GenericSansSerif);
            FontMono = CreateFontSafe(MonoFontFamily, 9.0f, FontStyle.Regular, FontFamily.GenericMonospace);
        }

        public static bool IsHighContrast
        {
            get { return SystemInformation.HighContrast; }
        }

        public static Color BgCanvas
        {
            get { return IsHighContrast ? SystemColors.Window : DarkBgCanvas; }
        }

        public static Color BgSurface
        {
            get { return IsHighContrast ? SystemColors.Window : DarkBgSurface; }
        }

        public static Color BgElevated
        {
            get { return IsHighContrast ? SystemColors.ButtonFace : DarkBgElevated; }
        }

        public static Color BgElevatedHover
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkBgElevatedHover; }
        }

        public static Color BgInput
        {
            get { return IsHighContrast ? SystemColors.Window : DarkBgInput; }
        }

        public static Color BorderSubtle
        {
            get { return IsHighContrast ? SystemColors.WindowFrame : DarkBorderSubtle; }
        }

        public static Color BorderStrong
        {
            get { return IsHighContrast ? SystemColors.ControlText : DarkBorderStrong; }
        }

        public static Color TextPrimary
        {
            get { return IsHighContrast ? SystemColors.WindowText : DarkTextPrimary; }
        }

        public static Color TextSecondary
        {
            get { return IsHighContrast ? SystemColors.WindowText : DarkTextSecondary; }
        }

        public static Color TextMuted
        {
            get { return IsHighContrast ? SystemColors.GrayText : DarkTextMuted; }
        }

        public static Color TextOnAccent
        {
            get { return IsHighContrast ? SystemColors.HighlightText : Color.White; }
        }

        public static Color AccentPrimary
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkAccentPrimary; }
        }

        public static Color AccentHover
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkAccentHover; }
        }

        public static Color AccentPressed
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkAccentPressed; }
        }

        public static Color AccentSoftBg
        {
            get { return IsHighContrast ? SystemColors.Window : DarkAccentSoftBg; }
        }

        public static Color Warning
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkWarning; }
        }

        public static Color WarningSoftBg
        {
            get { return IsHighContrast ? SystemColors.Window : DarkWarningSoftBg; }
        }

        public static Color Danger
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkDanger; }
        }

        public static Color DangerHover
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkDangerHover; }
        }

        public static Color DangerPressed
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkDangerPressed; }
        }

        public static Color DangerSoftBg
        {
            get { return IsHighContrast ? SystemColors.Window : DarkDangerSoftBg; }
        }

        public static Color DangerSoftBorder
        {
            get { return IsHighContrast ? SystemColors.WindowFrame : DarkDangerSoftBorder; }
        }

        public static Color DangerSoftHover
        {
            get { return IsHighContrast ? SystemColors.Highlight : DarkDangerSoftHover; }
        }

        public static Color OverlayBorder
        {
            get { return IsHighContrast ? SystemColors.WindowFrame : DarkOverlayBorder; }
        }

        public static SolidBrush BrushBgCanvas { get { return GetBrush(BgCanvas); } }
        public static SolidBrush BrushBgSurface { get { return GetBrush(BgSurface); } }
        public static SolidBrush BrushBgElevated { get { return GetBrush(BgElevated); } }
        public static SolidBrush BrushBgElevatedHover { get { return GetBrush(BgElevatedHover); } }
        public static SolidBrush BrushBgInput { get { return GetBrush(BgInput); } }
        public static SolidBrush BrushTextPrimary { get { return GetBrush(TextPrimary); } }
        public static SolidBrush BrushTextSecondary { get { return GetBrush(TextSecondary); } }
        public static SolidBrush BrushTextMuted { get { return GetBrush(TextMuted); } }
        public static SolidBrush BrushAccentPrimary { get { return GetBrush(AccentPrimary); } }
        public static SolidBrush BrushAccentSoftBg { get { return GetBrush(AccentSoftBg); } }
        public static SolidBrush BrushWarning { get { return GetBrush(Warning); } }
        public static SolidBrush BrushWarningSoftBg { get { return GetBrush(WarningSoftBg); } }
        public static SolidBrush BrushDanger { get { return GetBrush(Danger); } }
        public static SolidBrush BrushDangerSoftBg { get { return GetBrush(DangerSoftBg); } }

        public static Pen PenBorderSubtle { get { return GetPen(BorderSubtle, 1.0f); } }
        public static Pen PenBorderStrong { get { return GetPen(BorderStrong, 1.0f); } }
        public static Pen PenAccentPrimary { get { return GetPen(AccentPrimary, 1.0f); } }
        public static Pen PenDanger { get { return GetPen(Danger, 1.0f); } }

        public static SolidBrush GetBrush(Color color)
        {
            int key = color.ToArgb();
            lock (ResourceLock)
            {
                SolidBrush brush;
                if (!BrushCache.TryGetValue(key, out brush))
                {
                    brush = new SolidBrush(color);
                    BrushCache[key] = brush;
                }
                return brush;
            }
        }

        public static Pen GetPen(Color color, float width)
        {
            float safeWidth = width > 0.1f ? width : 1.0f;
            int widthKey = (int)Math.Round(safeWidth * 100.0f);
            long key = (((long)color.ToArgb()) << 32) | ((uint)widthKey);
            lock (ResourceLock)
            {
                Pen pen;
                if (!PenCache.TryGetValue(key, out pen))
                {
                    pen = new Pen(color, safeWidth);
                    PenCache[key] = pen;
                }
                return pen;
            }
        }

        public static Pen GetPen(Color color)
        {
            return GetPen(color, 1.0f);
        }

        public static Font CreateFont(float sizePt, FontStyle style, bool monospace)
        {
            string family = monospace ? MonoFontFamily : UiFontFamily;
            FontFamily fallback = monospace ? FontFamily.GenericMonospace : FontFamily.GenericSansSerif;
            return CreateFontSafe(family, sizePt, style, fallback);
        }

        public static void ApplyDarkTitleBar(Form form)
        {
            if (form == null || form.IsDisposed)
            {
                return;
            }

            form.HandleCreated -= OnDarkTitleBarHandleCreated;
            form.HandleCreated += OnDarkTitleBarHandleCreated;

            if (form.IsHandleCreated)
            {
                ApplyDarkTitleBarCore(form.Handle);
            }
        }

        public static void ApplyDarkScrollbar(Control ctrl)
        {
            if (ctrl == null || ctrl.IsDisposed)
            {
                return;
            }

            ctrl.HandleCreated -= OnDarkScrollbarHandleCreated;
            ctrl.HandleCreated += OnDarkScrollbarHandleCreated;

            if (ctrl.IsHandleCreated)
            {
                ApplyDarkScrollbarCore(ctrl.Handle);
            }

            DataGridView dgv = ctrl as DataGridView;
            if (dgv != null)
            {
                for (int i = 0; i < dgv.Controls.Count; i++)
                {
                    ScrollBar sb = dgv.Controls[i] as ScrollBar;
                    if (sb != null)
                    {
                        ApplyDarkScrollbar(sb);
                    }
                }
            }
        }

        internal static void ApplyDarkScrollbarToHandle(IntPtr hwnd)
        {
            ApplyDarkScrollbarCore(hwnd);
        }

        public static float GetDpiScale(Control c)
        {
            if (!_getDpiForWindowUnavailable)
            {
                try
                {
                    Control probe = c;
                    while (probe != null && !probe.IsDisposed)
                    {
                        if (probe.IsHandleCreated)
                        {
                            uint dpi = GetDpiForWindow(probe.Handle);
                            if (dpi >= 96 && dpi <= 480)
                            {
                                return dpi / 96.0f;
                            }
                            break;
                        }
                        probe = probe.Parent;
                    }
                }
                catch (EntryPointNotFoundException)
                {
                    _getDpiForWindowUnavailable = true;
                }
                catch
                {
                }
            }

            return SystemDpiScale;
        }

        public static int Scale(Control c, int px)
        {
            return (int)Math.Round(px * GetDpiScale(c));
        }

        public static float ScaleF(Control c, float px)
        {
            return px * GetDpiScale(c);
        }

        public static int Scale(float dpiScale, int px)
        {
            float safe = dpiScale >= 1.0f ? dpiScale : 1.0f;
            return (int)Math.Round(px * safe);
        }

        public static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            return CreateRoundedRect(new RectangleF(r.X, r.Y, r.Width, r.Height), radius);
        }

        public static GraphicsPath CreateRoundedRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (r.Width <= 0.0f || r.Height <= 0.0f)
            {
                return path;
            }

            if (radius <= 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }

            float d = Math.Min(radius * 2.0f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }

            path.AddArc(r.X, r.Y, d, d, 180.0f, 90.0f);
            path.AddArc(r.Right - d, r.Y, d, d, 270.0f, 90.0f);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0.0f, 90.0f);
            path.AddArc(r.X, r.Bottom - d, d, d, 90.0f, 90.0f);
            path.CloseFigure();
            return path;
        }

        public static Color ResolveParentBackColor(Control ctrl)
        {
            Control cur = ctrl != null ? ctrl.Parent : null;
            while (cur != null)
            {
                if (cur.BackColor != Color.Empty && cur.BackColor != Color.Transparent)
                {
                    return cur.BackColor;
                }
                cur = cur.Parent;
            }
            return BgCanvas;
        }

        private static void OnDarkTitleBarHandleCreated(object sender, EventArgs e)
        {
            Form form = sender as Form;
            if (form != null && !form.IsDisposed && form.IsHandleCreated)
            {
                ApplyDarkTitleBarCore(form.Handle);
            }
        }

        private static void OnDarkScrollbarHandleCreated(object sender, EventArgs e)
        {
            Control ctrl = sender as Control;
            if (ctrl != null && !ctrl.IsDisposed && ctrl.IsHandleCreated)
            {
                ApplyDarkScrollbarCore(ctrl.Handle);
            }
        }

        private static void ApplyDarkTitleBarCore(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || IsHighContrast)
            {
                return;
            }

            try
            {
                int useDark = 1;
                int hr = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref useDark, sizeof(int));
                }

                // Best-effort Windows 11 caption/text sync with BgCanvas (#18191C)
                int captionBgr = ToColorRef(DarkBgCanvas);
                DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionBgr, sizeof(int));
                int textBgr = ToColorRef(DarkTextPrimary);
                DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textBgr, sizeof(int));
            }
            catch
            {
            }
        }

        private static void ApplyDarkScrollbarCore(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || IsHighContrast)
            {
                return;
            }

            try
            {
                SetWindowTheme(hwnd, "DarkMode_Explorer", null);
            }
            catch
            {
            }
        }

        private static int ToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        private static float ReadSystemDpiScale()
        {
            IntPtr hdc = IntPtr.Zero;
            try
            {
                hdc = GetDC(IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    int dpiX = GetDeviceCaps(hdc, LogPixelsX);
                    if (dpiX >= 96 && dpiX <= 480)
                    {
                        return dpiX / 96.0f;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (hdc != IntPtr.Zero)
                {
                    ReleaseDC(IntPtr.Zero, hdc);
                }
            }

            return 1.0f;
        }

        private static HashSet<string> ReadInstalledFontNames()
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    FontFamily[] families = ifc.Families;
                    for (int i = 0; i < families.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(families[i].Name))
                        {
                            names.Add(families[i].Name);
                        }
                    }
                }
            }
            catch
            {
            }
            return names;
        }

        private static Font CreateFontSafe(string familyName, float sizePt, FontStyle style, FontFamily fallbackFamily)
        {
            try
            {
                return new Font(familyName, sizePt, style, GraphicsUnit.Point);
            }
            catch
            {
                try
                {
                    return new Font(fallbackFamily, sizePt, style, GraphicsUnit.Point);
                }
                catch
                {
                    return new Font(fallbackFamily, sizePt, FontStyle.Regular, GraphicsUnit.Point);
                }
            }
        }
    }
}
