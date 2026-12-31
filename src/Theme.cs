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
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const uint MonitorDefaultToNearest = 2;
        private const int MdtEffectiveDpi = 0;
        public const int WmDpiChanged = 0x02E0;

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

        private static volatile bool _getDpiForMonitorUnavailable;

        public static float GetSystemDpiScale()
        {
            return SystemDpiScale;
        }

        public static float GetMonitorDpiScaleAtPoint(Point screenPoint)
        {
            if (!_getDpiForMonitorUnavailable)
            {
                try
                {
                    POINT pt;
                    pt.X = screenPoint.X;
                    pt.Y = screenPoint.Y;
                    IntPtr hmon = MonitorFromPoint(pt, MonitorDefaultToNearest);
                    if (hmon != IntPtr.Zero)
                    {
                        uint dpiX;
                        uint dpiY;
                        if (GetDpiForMonitor(hmon, MdtEffectiveDpi, out dpiX, out dpiY) == 0 && dpiX >= 96 && dpiX <= 480)
                        {
                            return dpiX / 96.0f;
                        }
                    }
                }
                catch (EntryPointNotFoundException)
                {
                    _getDpiForMonitorUnavailable = true;
                }
                catch
                {
                }
            }

            return SystemDpiScale;
        }

        public static float GetMonitorDpiScale(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
            {
                if (!_getDpiForWindowUnavailable)
                {
                    try
                    {
                        uint dpi = GetDpiForWindow(hwnd);
                        if (dpi >= 96 && dpi <= 480)
                        {
                            return dpi / 96.0f;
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

                if (!_getDpiForMonitorUnavailable)
                {
                    try
                    {
                        IntPtr hmon = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
                        if (hmon != IntPtr.Zero)
                        {
                            uint dpiX;
                            uint dpiY;
                            if (GetDpiForMonitor(hmon, MdtEffectiveDpi, out dpiX, out dpiY) == 0 && dpiX >= 96 && dpiX <= 480)
                            {
                                return dpiX / 96.0f;
                            }
                        }
                    }
                    catch (EntryPointNotFoundException)
                    {
                        _getDpiForMonitorUnavailable = true;
                    }
                    catch
                    {
                    }
                }
            }

            return SystemDpiScale;
        }

        public static float ClampScaleToWorkingArea(float rawScale, int logicalW, int logicalH, Rectangle workingArea)
        {
            float scale = rawScale > 0.1f ? rawScale : 1.0f;
            if (logicalW <= 0 || logicalH <= 0 || workingArea.Width <= 0 || workingArea.Height <= 0)
            {
                return scale;
            }

            int availW = Math.Max(320, workingArea.Width - 24);
            int availH = Math.Max(320, workingArea.Height - 52);

            float maxScaleW = (availW * 0.88f) / logicalW;
            float maxScaleH = (availH * 0.72f) / logicalH;
            float maxFit = Math.Min(maxScaleW, maxScaleH);

            if (scale > maxFit)
            {
                scale = maxFit;
            }
            if (scale < 0.82f)
            {
                scale = 0.82f;
            }
            return scale;
        }

        public static float GetWindowScale(Form form, int logicalW, int logicalH)
        {
            Screen scr = null;
            float rawScale;
            if (form != null && !form.IsDisposed && form.IsHandleCreated)
            {
                rawScale = GetMonitorDpiScale(form.Handle);
                scr = Screen.FromControl(form);
            }
            else if (form != null && form.Owner != null && !form.Owner.IsDisposed && form.Owner.IsHandleCreated)
            {
                rawScale = GetMonitorDpiScale(form.Owner.Handle);
                scr = Screen.FromControl(form.Owner);
            }
            else
            {
                Point pt = Cursor.Position;
                rawScale = GetMonitorDpiScaleAtPoint(pt);
                scr = Screen.FromPoint(pt);
            }

            if (scr == null)
            {
                scr = Screen.PrimaryScreen;
            }

            Rectangle wa = scr != null ? scr.WorkingArea : new Rectangle(0, 0, 1920, 1080);
            return ClampScaleToWorkingArea(rawScale, logicalW, logicalH, wa);
        }

        public static float GetDpiScale(Control c)
        {
            Control probe = c;
            while (probe != null && !probe.IsDisposed)
            {
                if (probe.IsHandleCreated)
                {
                    return GetMonitorDpiScale(probe.Handle);
                }
                probe = probe.Parent;
            }

            return GetMonitorDpiScaleAtPoint(Cursor.Position);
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

    /// <summary>
    /// Drift-free PerMonitorV2 DPI scaling helper for fixed-layout WinForms windows.
    /// Snapshots baseline logical bounds, fonts, and custom control metrics once,
    /// then reapplies them cleanly on WM_DPICHANGED or screen working-area changes.
    /// </summary>
    public sealed class DpiScaleAdapter : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private sealed class ControlSnapshot
        {
            public Control Ctrl;
            public Rectangle BaseBounds;
            public float BaseFontPx;
            public string FontFamilyName;
            public FontStyle FontStyle;
            public bool IsSharedThemeFont;
            public int BaseCornerRadius = -1;
            public int BaseBarThickness = -1;
            public int BaseColumnWidthsSum;
            public int[] BaseColumnWidths;
        }

        private readonly Form _form;
        private readonly int _logicalW;
        private readonly int _logicalH;
        private readonly float _baselineScale;
        private readonly List<ControlSnapshot> _snapshots = new List<ControlSnapshot>();
        private readonly List<Font> _ownedFonts = new List<Font>();
        private float _currentScale;
        private bool _applying;

        public float CurrentScale { get { return _currentScale; } }

        public DpiScaleAdapter(Form form, int logicalW, int logicalH, float baselineScale)
        {
            _form = form;
            _logicalW = logicalW;
            _logicalH = logicalH;
            _baselineScale = baselineScale > 0.1f ? baselineScale : 1.0f;
            _currentScale = _baselineScale;

            if (_form != null)
            {
                CaptureTree(_form);
            }
        }

        private void CaptureTree(Control root)
        {
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                if (c == null || c.IsDisposed)
                {
                    continue;
                }

                ControlSnapshot snap = new ControlSnapshot();
                snap.Ctrl = c;
                Rectangle b = c.Bounds;
                snap.BaseBounds = new Rectangle(b.X, b.Y, b.Width, b.Height);

                Font f = c.Font;
                if (f != null)
                {
                    float sysScale = Theme.GetSystemDpiScale();
                    float pxAtBase = (f.Unit == GraphicsUnit.Point)
                        ? (f.Size * (96.0f / 72.0f) * sysScale)
                        : f.Size;
                    snap.BaseFontPx = pxAtBase / _baselineScale;
                    snap.FontFamilyName = f.FontFamily.Name;
                    snap.FontStyle = f.Style;
                    snap.IsSharedThemeFont =
                        ReferenceEquals(f, Theme.FontHero) ||
                        ReferenceEquals(f, Theme.FontTitle) ||
                        ReferenceEquals(f, Theme.FontSection) ||
                        ReferenceEquals(f, Theme.FontBody) ||
                        ReferenceEquals(f, Theme.FontPrimaryCta) ||
                        ReferenceEquals(f, Theme.FontCaption) ||
                        ReferenceEquals(f, Theme.FontMono);
                }

                CalmCardPanel card = c as CalmCardPanel;
                if (card != null)
                {
                    snap.BaseCornerRadius = card.CornerRadius;
                }
                else
                {
                    CalmButton btn = c as CalmButton;
                    if (btn != null)
                    {
                        snap.BaseCornerRadius = btn.CornerRadius;
                    }
                    else
                    {
                        SegmentedControl seg = c as SegmentedControl;
                        if (seg != null)
                        {
                            snap.BaseCornerRadius = seg.CornerRadius;
                        }
                        else
                        {
                            CalmProgressBar pb = c as CalmProgressBar;
                            if (pb != null)
                            {
                                snap.BaseBarThickness = pb.BarThickness;
                            }
                        }
                    }
                }

                DataGridView dgv = c as DataGridView;
                if (dgv != null && dgv.Columns.Count > 0)
                {
                    snap.BaseColumnWidths = new int[dgv.Columns.Count];
                    int sum = 0;
                    for (int col = 0; col < dgv.Columns.Count; col++)
                    {
                        snap.BaseColumnWidths[col] = dgv.Columns[col].Width;
                        sum += dgv.Columns[col].Width;
                    }
                    snap.BaseColumnWidthsSum = sum;
                }

                _snapshots.Add(snap);

                if (!(c is DataGridView) && c.Controls.Count > 0)
                {
                    CaptureTree(c);
                }
            }
        }

        public void SyncToCurrentMonitor()
        {
            if (_form == null || _form.IsDisposed || _applying)
            {
                return;
            }

            float desired = Theme.GetWindowScale(_form, _logicalW, _logicalH);
            if (Math.Abs(desired - _currentScale) > 0.02f)
            {
                ApplyScale(desired, null);
            }
        }

        public bool HandleWmDpiChanged(ref Message m)
        {
            if (_form == null || _form.IsDisposed || _applying)
            {
                return false;
            }

            int newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
            if (newDpi < 96 || newDpi > 480)
            {
                return false;
            }

            Rectangle suggested = Rectangle.Empty;
            if (m.LParam != IntPtr.Zero)
            {
                try
                {
                    NativeRect nr = (NativeRect)Marshal.PtrToStructure(m.LParam, typeof(NativeRect));
                    suggested = new Rectangle(nr.Left, nr.Top, nr.Right - nr.Left, nr.Bottom - nr.Top);
                }
                catch
                {
                }
            }

            Screen targetScr = !suggested.IsEmpty
                ? Screen.FromRectangle(suggested)
                : Screen.FromControl(_form);
            Rectangle wa = targetScr != null ? targetScr.WorkingArea : new Rectangle(0, 0, 1920, 1080);

            float rawScale = newDpi / 96.0f;
            float targetScale = Theme.ClampScaleToWorkingArea(rawScale, _logicalW, _logicalH, wa);

            Point? anchor = !suggested.IsEmpty
                ? (Point?)new Point(suggested.Left, suggested.Top)
                : null;
            ApplyScale(targetScale, anchor);
            return true;
        }

        public void ApplyScale(float targetScale, Point? targetLocation)
        {
            if (_form == null || _form.IsDisposed || _applying)
            {
                return;
            }

            float ratio = targetScale / _baselineScale;
            if (ratio <= 0.1f)
            {
                return;
            }

            _applying = true;
            try
            {
                _form.SuspendLayout();

                int newClientW = (int)Math.Round(_logicalW * targetScale);
                int newClientH = (int)Math.Round(_logicalH * targetScale);
                _form.ClientSize = new Size(newClientW, newClientH);

                if (targetLocation.HasValue)
                {
                    _form.Location = targetLocation.Value;
                }

                Dictionary<string, Font> fontReuse = new Dictionary<string, Font>(StringComparer.Ordinal);
                List<Font> newFonts = new List<Font>();

                for (int i = 0; i < _snapshots.Count; i++)
                {
                    ControlSnapshot snap = _snapshots[i];
                    Control c = snap.Ctrl;
                    if (c == null || c.IsDisposed)
                    {
                        continue;
                    }

                    int x = (int)Math.Round(snap.BaseBounds.X * ratio);
                    int y = (int)Math.Round(snap.BaseBounds.Y * ratio);
                    int w = Math.Max(1, (int)Math.Round(snap.BaseBounds.Width * ratio));
                    int h = Math.Max(1, (int)Math.Round(snap.BaseBounds.Height * ratio));

                    // Preserve exact 1px divider hairlines
                    if (snap.BaseBounds.Height == 1)
                    {
                        h = 1;
                    }
                    if (snap.BaseBounds.Width == 1)
                    {
                        w = 1;
                    }

                    c.Bounds = new Rectangle(x, y, w, h);

                    if (snap.BaseFontPx > 0.5f && !string.IsNullOrEmpty(snap.FontFamilyName))
                    {
                        float scaledPx = Math.Max(8.0f, snap.BaseFontPx * targetScale);
                        string fKey = snap.FontFamilyName + "|" + ((int)snap.FontStyle) + "|" + ((int)Math.Round(scaledPx * 4.0f));
                        Font scaledFont;
                        if (!fontReuse.TryGetValue(fKey, out scaledFont))
                        {
                            try
                            {
                                scaledFont = new Font(snap.FontFamilyName, scaledPx, snap.FontStyle, GraphicsUnit.Pixel);
                            }
                            catch
                            {
                                scaledFont = c.Font;
                            }
                            if (scaledFont != null && !ReferenceEquals(scaledFont, c.Font))
                            {
                                newFonts.Add(scaledFont);
                            }
                            fontReuse[fKey] = scaledFont;
                        }
                        if (scaledFont != null)
                        {
                            c.Font = scaledFont;
                        }
                    }

                    if (snap.BaseCornerRadius > 0)
                    {
                        int r = Math.Max(2, (int)Math.Round(snap.BaseCornerRadius * ratio));
                        CalmCardPanel card = c as CalmCardPanel;
                        if (card != null)
                        {
                            card.CornerRadius = r;
                        }
                        else
                        {
                            CalmButton btn = c as CalmButton;
                            if (btn != null)
                            {
                                btn.CornerRadius = r;
                            }
                            else
                            {
                                SegmentedControl seg = c as SegmentedControl;
                                if (seg != null)
                                {
                                    seg.CornerRadius = r;
                                }
                            }
                        }
                    }

                    if (snap.BaseBarThickness > 0)
                    {
                        CalmProgressBar pb = c as CalmProgressBar;
                        if (pb != null)
                        {
                            pb.BarThickness = Math.Max(3, (int)Math.Round(snap.BaseBarThickness * ratio));
                        }
                    }

                    DataGridView dgv = c as DataGridView;
                    if (dgv != null && snap.BaseColumnWidths != null && dgv.Columns.Count == snap.BaseColumnWidths.Length)
                    {
                        for (int col = 0; col < dgv.Columns.Count; col++)
                        {
                            if (dgv.Columns[col].AutoSizeMode != DataGridViewAutoSizeColumnMode.Fill)
                            {
                                dgv.Columns[col].Width = Math.Max(36, (int)Math.Round(snap.BaseColumnWidths[col] * ratio));
                            }
                        }
                    }
                }

                // Dispose previous adapter-owned fonts after assigning replacements
                for (int i = 0; i < _ownedFonts.Count; i++)
                {
                    try { _ownedFonts[i].Dispose(); } catch { }
                }
                _ownedFonts.Clear();
                _ownedFonts.AddRange(newFonts);

                _currentScale = targetScale;
                _form.ResumeLayout(true);
                _form.Invalidate(true);
            }
            finally
            {
                _applying = false;
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _ownedFonts.Count; i++)
            {
                try { _ownedFonts[i].Dispose(); } catch { }
            }
            _ownedFonts.Clear();
        }
    }
}
