// IP + WiFi 一键切换 — DSH NEXT 风格设计 token 与轻量自绘控件
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpWifiSwitcher
{
    internal sealed class Palette
    {
        public string Name;
        public Color Back, Surface, ModeFill, ModeHover, ModeSelected, FieldFill, PopupFill;
        public Color TextPrimary, TextSecondary, TextTertiary, TextCaption, TextDisabled, TextOnPrimary;
        public Color BorderCard, BorderField, BorderStrong, BorderSelected;
        public Color HoverOverlay, PressOverlay, SelectionFill;
        public Color PrimaryFill, PrimaryHover, Focus, Accent, AccentSoft;
        public Color Success, SuccessText, SuccessSoft, Danger, DangerText, DangerSoft, DangerHover, Warn, WarnText, WarnSoft;
        public Color SwitchTrackOff, SwitchThumbOff, SwitchOnFill, SwitchThumbOn;
        public Color IconInternetBg, IconInternetFg, IconLanBg, IconLanFg;
    }

    internal static class ThemeManager
    {
        private static Palette _p = BuildLight();

        public static Palette P { get { return _p; } }
        public static string Preference = "system";
        public static bool IsDark = false;

        public static void Apply(string preference)
        {
            string p = ConfigStore.NormalizeTheme(preference);
            Preference = p;
            bool dark = p == "dark" || (p == "system" && SystemPrefersDark());
            IsDark = dark;
            _p = dark ? BuildDark() : BuildLight();
        }

        private static bool SystemPrefersDark()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k == null) return false;
                    object v = k.GetValue("AppsUseLightTheme");
                    if (v == null) return false;
                    return Convert.ToInt32(v) == 0;
                }
            }
            catch { return false; }
        }

        private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        // 浅色：对齐 DSH NEXT 的 light token（白底、中性 bluish 文本、近黑主按钮、蓝/绿/红状态色）
        private static Palette BuildLight()
        {
            return new Palette
            {
                Name = "light",
                Back = C(255, 255, 255),
                Surface = C(249, 250, 251),
                ModeFill = C(245, 246, 247),
                ModeHover = C(238, 241, 244),
                ModeSelected = C(235, 238, 242),
                FieldFill = C(255, 255, 255),
                PopupFill = C(255, 255, 255),
                TextPrimary = C(15, 17, 21),
                TextSecondary = C(97, 102, 107),
                TextTertiary = C(129, 133, 140),
                TextCaption = C(151, 157, 166),
                TextDisabled = C(180, 186, 193),
                TextOnPrimary = C(255, 255, 255),
                BorderCard = Color.FromArgb(20, 0, 0, 0),
                BorderField = Color.FromArgb(31, 0, 0, 0),
                BorderStrong = Color.FromArgb(46, 0, 0, 0),
                BorderSelected = C(97, 102, 107),
                HoverOverlay = Color.FromArgb(15, 38, 49, 72),
                PressOverlay = Color.FromArgb(26, 38, 49, 72),
                SelectionFill = C(235, 238, 242),
                PrimaryFill = C(15, 17, 21),
                PrimaryHover = C(67, 69, 74),
                Focus = C(65, 118, 230),
                Accent = C(65, 118, 230),
                AccentSoft = C(228, 237, 253),
                Success = C(34, 197, 94),
                SuccessText = C(21, 128, 61),
                SuccessSoft = C(230, 250, 237),
                Danger = C(236, 19, 19),
                DangerText = C(200, 30, 30),
                DangerSoft = C(254, 226, 226),
                DangerHover = Color.FromArgb(13, 236, 19, 19),
                Warn = C(245, 158, 11),
                WarnText = C(180, 83, 9),
                WarnSoft = C(254, 245, 231),
                SwitchTrackOff = Color.FromArgb(31, 0, 0, 0),
                SwitchThumbOff = C(255, 255, 255),
                SwitchOnFill = C(15, 17, 21),
                SwitchThumbOn = C(255, 255, 255),
                IconInternetBg = C(228, 237, 253),
                IconInternetFg = C(65, 118, 230),
                IconLanBg = C(230, 250, 237),
                IconLanFg = C(21, 128, 61)
            };
        }

        // 深色：对齐 DSH NEXT 的 dark token（近黑底、中性 bluish 文本、白色主按钮）
        private static Palette BuildDark()
        {
            return new Palette
            {
                Name = "dark",
                Back = C(21, 21, 23),
                Surface = C(27, 27, 28),
                ModeFill = C(35, 35, 36),
                ModeHover = C(44, 44, 46),
                ModeSelected = C(53, 54, 56),
                FieldFill = C(44, 44, 46),
                PopupFill = C(44, 44, 46),
                TextPrimary = C(249, 250, 251),
                TextSecondary = C(207, 211, 214),
                TextTertiary = C(173, 178, 184),
                TextCaption = C(129, 133, 140),
                TextDisabled = C(107, 110, 116),
                TextOnPrimary = C(15, 17, 21),
                BorderCard = Color.FromArgb(20, 255, 255, 255),
                BorderField = Color.FromArgb(31, 255, 255, 255),
                BorderStrong = Color.FromArgb(46, 255, 255, 255),
                BorderSelected = C(151, 157, 166),
                HoverOverlay = Color.FromArgb(20, 255, 255, 255),
                PressOverlay = Color.FromArgb(36, 255, 255, 255),
                SelectionFill = C(67, 69, 74),
                PrimaryFill = C(249, 250, 251),
                PrimaryHover = C(235, 238, 242),
                Focus = C(122, 170, 255),
                Accent = C(122, 170, 255),
                AccentSoft = C(52, 65, 91),
                Success = C(78, 209, 126),
                SuccessText = C(78, 209, 126),
                SuccessSoft = C(35, 60, 44),
                Danger = C(242, 90, 90),
                DangerText = C(242, 90, 90),
                DangerSoft = C(87, 12, 12),
                DangerHover = Color.FromArgb(38, 242, 90, 90),
                Warn = C(245, 158, 11),
                WarnText = C(247, 173, 49),
                WarnSoft = C(39, 36, 31),
                SwitchTrackOff = Color.FromArgb(41, 255, 255, 255),
                SwitchThumbOff = C(173, 178, 184),
                SwitchOnFill = C(249, 250, 251),
                SwitchThumbOn = C(15, 17, 21),
                IconInternetBg = C(52, 65, 91),
                IconInternetFg = C(122, 170, 255),
                IconLanBg = C(35, 60, 44),
                IconLanFg = C(78, 209, 126)
            };
        }
    }

    internal static class UiKit
    {
        public const string AppVersion = "v2.1.6";
        public static float DpiScale = 1f;
        public static string UiFamily = "Segoe UI";
        public static string CodeFamily = "Consolas";
        private static bool _initialized;

        public static Font FontTitle, FontSubtitle, FontBody, FontBodyStrong, FontCaption, FontSmall;
        public static Font FontCardTitle, FontCardSubtitle, FontCardDetail, FontPill, FontButton, FontLink, FontLabel, FontCode;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    DpiScale = g.DpiX / 96f;
                if (DpiScale < 1f) DpiScale = 1f;
            }
            catch { DpiScale = 1f; }
            UiFamily = PickFamily(new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" }, "Segoe UI");
            CodeFamily = PickFamily(new string[] { "Cascadia Mono", "Consolas", "Courier New" }, "Courier New");
            FontTitle = new Font(UiFamily, 16.5f, FontStyle.Bold, GraphicsUnit.Point);
            FontSubtitle = new Font(UiFamily, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            FontBody = new Font(UiFamily, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            FontBodyStrong = new Font(UiFamily, 10.5f, FontStyle.Bold, GraphicsUnit.Point);
            FontCaption = new Font(UiFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
            FontSmall = new Font(UiFamily, 8.75f, FontStyle.Regular, GraphicsUnit.Point);
            FontCardTitle = new Font(UiFamily, 12f, FontStyle.Bold, GraphicsUnit.Point);
            FontCardSubtitle = new Font(UiFamily, 10f, FontStyle.Regular, GraphicsUnit.Point);
            FontCardDetail = new Font(UiFamily, 9.25f, FontStyle.Regular, GraphicsUnit.Point);
            FontPill = new Font(UiFamily, 8.75f, FontStyle.Regular, GraphicsUnit.Point);
            FontButton = new Font(UiFamily, 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            FontLink = new Font(UiFamily, 9.25f, FontStyle.Regular, GraphicsUnit.Point);
            FontLabel = new Font(UiFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
            FontCode = new Font(CodeFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
        }

        private static string PickFamily(string[] candidates, string fallback)
        {
            try
            {
                FontFamily[] families = FontFamily.Families;
                foreach (string c in candidates)
                    foreach (FontFamily f in families)
                        if (string.Equals(f.Name, c, StringComparison.OrdinalIgnoreCase)) return f.Name;
            }
            catch { }
            return fallback;
        }

        public static int S(float v) { return (int)Math.Round(v * DpiScale); }
        public static float SF(float v) { return v * DpiScale; }

        public static RectangleF Inset(RectangleF r, float d) { return new RectangleF(r.X + d, r.Y + d, Math.Max(0f, r.Width - 2 * d), Math.Max(0f, r.Height - 2 * d)); }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            if (r.Width <= 0f || r.Height <= 0f) return path;
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.01f) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, RectangleF r, float radius, Color color)
        {
            using (GraphicsPath path = RoundRect(r, radius))
            using (var b = new SolidBrush(color))
                g.FillPath(b, path);
        }

        public static void StrokeRound(Graphics g, RectangleF r, float radius, Color color, float width)
        {
            RectangleF rr = Inset(r, width / 2f);
            float rad = Math.Max(0f, radius - width / 2f);
            using (GraphicsPath path = RoundRect(rr, rad))
            using (var p = new Pen(color, width))
            {
                p.LineJoin = LineJoin.Round;
                g.DrawPath(p, path);
            }
        }

        public static Color Mix(Color over, double t, Color under) { return Color.FromArgb((int)Math.Round(over.A * (1 - t) + under.A * t), (int)Math.Round(over.R * (1 - t) + under.R * t), (int)Math.Round(over.G * (1 - t) + under.G * t), (int)Math.Round(over.B * (1 - t) + under.B * t)); }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect, TextFormatFlags flags)
        {
            if (text == null) text = "";
            Rectangle r = new Rectangle((int)Math.Round(rect.X), (int)Math.Round(rect.Y), (int)Math.Round(rect.Width), (int)Math.Round(rect.Height));
            if (r.Width <= 0 || r.Height <= 0) return;
            TextRenderer.DrawText(g, text, font, r, color, flags | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        public static int TextWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Size s = TextRenderer.MeasureText(text, font, new Size(20000, 1000), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            return s.Width + S(1);
        }

        public static void DrawWifi(Graphics g, RectangleF box, Color color)
        {
            float cx = box.X + box.Width / 2f;
            float baseY = box.Y + box.Height * 0.80f;
            float penW = Math.Max(SF(1.4f), box.Width * 0.075f);
            float dotR = Math.Max(SF(1.2f), box.Width * 0.065f);
            using (var pen = new Pen(color, penW))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                foreach (float k in new float[] { 0.16f, 0.29f, 0.42f })
                {
                    float r = box.Width * k;
                    g.DrawArc(pen, cx - r, baseY - r, 2f * r, 2f * r, 215f, 110f);
                }
            }
            using (var b = new SolidBrush(color)) g.FillEllipse(b, cx - dotR, baseY - dotR, 2f * dotR, 2f * dotR);
        }

        public static void DrawLan(Graphics g, RectangleF box, Color color)
        {
            float cx = box.X + box.Width / 2f;
            PointF hub = new PointF(cx, box.Y + box.Height * 0.16f);
            PointF bus = new PointF(cx, box.Y + box.Height * 0.44f);
            PointF left = new PointF(box.X + box.Width * 0.18f, box.Y + box.Height * 0.80f);
            PointF mid = new PointF(cx, box.Y + box.Height * 0.80f);
            PointF right = new PointF(box.X + box.Width * 0.82f, box.Y + box.Height * 0.80f);
            float penW = Math.Max(SF(1.4f), box.Width * 0.075f);
            float dotR = Math.Max(SF(1.5f), box.Width * 0.088f);
            using (var pen = new Pen(color, penW))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, hub, bus);
                g.DrawLine(pen, left.X, bus.Y, right.X, bus.Y);
                g.DrawLine(pen, left.X, bus.Y, left.X, left.Y);
                g.DrawLine(pen, mid.X, bus.Y, mid.X, mid.Y);
                g.DrawLine(pen, right.X, bus.Y, right.X, right.Y);
            }
            using (var b = new SolidBrush(color))
            {
                g.FillEllipse(b, hub.X - dotR, hub.Y - dotR, 2f * dotR, 2f * dotR);
                g.FillEllipse(b, left.X - dotR, left.Y - dotR, 2f * dotR, 2f * dotR);
                g.FillEllipse(b, mid.X - dotR, mid.Y - dotR, 2f * dotR, 2f * dotR);
                g.FillEllipse(b, right.X - dotR, right.Y - dotR, 2f * dotR, 2f * dotR);
            }
        }

        public static void DrawChevron(Graphics g, RectangleF box, Color color, bool up, float width)
        {
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height / 2f;
            float w = box.Width * 0.42f;
            float h = box.Height * 0.22f;
            PointF[] pts;
            if (up) pts = new PointF[] { new PointF(cx - w, cy + h), new PointF(cx, cy - h), new PointF(cx + w, cy + h) };
            else pts = new PointF[] { new PointF(cx - w, cy - h), new PointF(cx, cy + h), new PointF(cx + w, cy - h) };
            using (var pen = new Pen(color, width))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLines(pen, pts);
            }
        }

        public static void DrawSwapMark(Graphics g, RectangleF box, Color color, float width)
        {
            float l = box.X + box.Width * 0.26f, r = box.X + box.Width * 0.74f;
            float y1 = box.Y + box.Height * 0.38f, y2 = box.Y + box.Height * 0.62f;
            float a = box.Width * 0.11f;
            using (var pen = new Pen(color, width))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, l, y1, r, y1);
                g.DrawLines(pen, new PointF[] { new PointF(r - a, y1 - a), new PointF(r, y1), new PointF(r - a, y1 + a) });
                g.DrawLine(pen, r, y2, l, y2);
                g.DrawLines(pen, new PointF[] { new PointF(l + a, y2 - a), new PointF(l, y2), new PointF(l + a, y2 + a) });
            }
        }

        public static void DrawDot(Graphics g, PointF center, float radius, Color color)
        {
            using (var b = new SolidBrush(color)) g.FillEllipse(b, center.X - radius, center.Y - radius, 2f * radius, 2f * radius);
        }
    }

    internal static class NativeTheme
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        public static void ApplyTitleBar(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int v = dark ? 1 : 0;
                int hr = DwmSetWindowAttribute(hwnd, 20, ref v, sizeof(int));
                if (hr != 0) DwmSetWindowAttribute(hwnd, 19, ref v, sizeof(int));
            }
            catch { }
        }

        public static void ApplyScrollTheme(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return;
            try { SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : "Explorer", null); }
            catch { }
        }
    }

    internal abstract class ThemedBase : Control
    {
        public bool OnCard;

        protected ThemedBase()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected Color CanvasColor { get { return OnCard ? ThemeManager.P.Surface : ThemeManager.P.Back; } }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }
    }

    internal abstract class ClickableControl : ThemedBase
    {
        protected bool Hover;
        protected bool Pressed;

        protected ClickableControl()
        {
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardClick, false);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        protected bool ShowFocusRing { get { return Focused && ShowFocusCues; } }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!Enabled) return;
            Hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Hover = false;
            Pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            Pressed = true;
            Capture = true;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool wasPressed = Pressed;
            Pressed = false;
            if (Capture) Capture = false;
            Invalidate();
            if (wasPressed && Enabled && ClientRectangle.Contains(e.Location)) OnClick(EventArgs.Empty);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) { Pressed = false; Invalidate(); }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || !Enabled) return;
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && e.Modifiers == Keys.None)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Enter || k == Keys.Space) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled) { Hover = false; Pressed = false; }
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        }
    }

    internal enum TextButtonStyle { Ghost, Outline, Link, Primary, Danger }

    internal sealed class TextButton : ClickableControl
    {
        private TextButtonStyle _kind = TextButtonStyle.Ghost;

        public TextButtonStyle Kind
        {
            get { return _kind; }
            set { if (_kind != value) { _kind = value; Invalidate(); } }
        }

        public TextButton()
        {
            AccessibleRole = AccessibleRole.PushButton;
            Height = UiKit.S(28);
        }

        public int PreferredWidth()
        {
            Font f = Kind == TextButtonStyle.Link ? UiKit.FontLink : UiKit.FontButton;
            return UiKit.TextWidth(Text, f) + UiKit.S(Kind == TextButtonStyle.Link ? 16 : 26);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            bool hover = Hover && Enabled, press = Pressed && Enabled;
            float radius = UiKit.SF(Kind == TextButtonStyle.Link ? 6 : 9);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            if (Kind == TextButtonStyle.Primary)
            {
                UiKit.FillRound(g, r, radius, !Enabled ? p.BorderField : (press ? p.PrimaryHover : (hover ? p.PrimaryHover : p.PrimaryFill)));
                UiKit.Text(g, Text, UiKit.FontButton, !Enabled ? p.TextDisabled : p.TextOnPrimary,
                    new RectangleF(0, 0, Width, Height),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (ShowFocusRing)
                    UiKit.StrokeRound(g, UiKit.Inset(r, UiKit.SF(2)), Math.Max(0f, radius - UiKit.SF(2)), p.Focus, UiKit.SF(2));
                return;
            }
            Color fg = !Enabled ? p.TextDisabled
                : (Kind == TextButtonStyle.Danger ? p.DangerText
                : (Kind == TextButtonStyle.Link ? p.Accent : (hover || press ? p.TextPrimary : p.TextSecondary)));
            if (hover || press)
            {
                using (GraphicsPath path = UiKit.RoundRect(r, radius))
                using (var b = new SolidBrush(press ? p.PressOverlay : (Kind == TextButtonStyle.Danger ? p.DangerHover : p.HoverOverlay)))
                    g.FillPath(b, path);
            }
            if (Kind == TextButtonStyle.Outline || Kind == TextButtonStyle.Danger)
                UiKit.StrokeRound(g, r, radius, Enabled ? p.BorderField : p.BorderCard, UiKit.SF(1));
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(r, UiKit.SF(1.5f)), Math.Max(0f, radius - UiKit.SF(1.5f)), p.Focus, UiKit.SF(2));
            Font f = Kind == TextButtonStyle.Link ? UiKit.FontLink : UiKit.FontButton;
            UiKit.Text(g, Text, f, fg, new RectangleF(0, 0, Width, Height),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ThemeSegmented : ClickableControl
    {
        public event Action<string> SelectionChanged;
        private int _hoverSeg = -1;
        private int _pressedSeg = -1;

        public ThemeSegmented()
        {
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "外观";
            AccessibleDescription = "浅色 / 深色 / 跟随系统";
            Height = UiKit.S(30);
            Width = UiKit.S(196);
        }

        private int[] Weights { get { return new int[] { 0, 1, 2 }; } }

        private RectangleF TrackRect { get { return new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1)); } }
        private float InnerX { get { return UiKit.SF(3); } }
        private float InnerY { get { return UiKit.SF(3); } }
        private float InnerW { get { return Width - UiKit.SF(6); } }
        private float InnerH { get { return Height - UiKit.SF(6); } }
        private float SegW { get { return InnerW / 3f; } }

        private int SegmentAt(int x)
        {
            float rel = x - InnerX;
            if (rel < 0 || rel >= InnerW) return -1;
            int i = (int)(rel / SegW);
            return i < 0 || i > 2 ? -1 : i;
        }

        private int SelectedIndex()
        {
            string pref = ThemeManager.Preference;
            if (pref == "light") return 0;
            if (pref == "dark") return 1;
            return 2;
        }

        private static string PrefAt(int i) { return i == 0 ? "light" : (i == 1 ? "dark" : "system"); }

        private void ApplySegment(int i)
        {
            if (!Enabled || i < 0 || i > 2) return;
            string pref = PrefAt(i);
            if (pref == ThemeManager.Preference) return;
            Action<string> h = SelectionChanged;
            if (h != null) h(pref);
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            if (_pressedSeg >= 0) ApplySegment(_pressedSeg);
            base.OnClick(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) _pressedSeg = SegmentAt(e.X);
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressedSeg = -1;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int seg = Enabled && !Pressed ? SegmentAt(e.X) : -1;
            if (seg != _hoverSeg) { _hoverSeg = seg; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverSeg = -1;
            base.OnMouseLeave(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Handled) { base.OnKeyDown(e); return; }
            if (Enabled && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Home || e.KeyCode == Keys.End))
            {
                int cur = SelectedIndex(), nxt = cur;
                if (e.KeyCode == Keys.Left) nxt = Math.Max(0, cur - 1);
                else if (e.KeyCode == Keys.Right) nxt = Math.Min(2, cur + 1);
                else if (e.KeyCode == Keys.Home) nxt = 0;
                else nxt = 2;
                e.Handled = true;
                e.SuppressKeyPress = true;
                ApplySegment(nxt);
                return;
            }
            base.OnKeyDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            UiKit.FillRound(g, TrackRect, UiKit.SF(10), p.ModeFill);
            UiKit.StrokeRound(g, TrackRect, UiKit.SF(10), p.BorderCard, UiKit.SF(1));
            int sel = SelectedIndex();
            string[] labels = new string[] { "浅色", "深色", "跟随系统" };
            for (int i = 0; i < 3; i++)
            {
                RectangleF sr = new RectangleF(InnerX + SegW * i, InnerY, SegW, InnerH);
                if (i == sel) UiKit.FillRound(g, sr, UiKit.SF(8), p.SelectionFill);
                else if (i == _hoverSeg && Enabled) UiKit.FillRound(g, sr, UiKit.SF(8), p.HoverOverlay);
                Color c = !Enabled ? p.TextDisabled : (i == sel ? p.TextPrimary : p.TextSecondary);
                UiKit.Text(g, labels[i], UiKit.FontSmall, c, sr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(TrackRect, UiKit.SF(1.5f)), UiKit.SF(8.5f), p.Focus, UiKit.SF(2));
        }
    }

    // 标题栏「悬浮窗模式」开关：与主题分段同高的胶囊 + 圆形滑块
    internal sealed class FloatingToggle : ClickableControl
    {
        private bool _on;

        public FloatingToggle()
        {
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = "悬浮窗模式";
            Height = UiKit.S(30);
            Width = UiKit.S(52);
            OnCard = true;
        }

        public bool On
        {
            get { return _on; }
            set { if (_on != value) { _on = value; Invalidate(); } }
        }

        public void SetToolTip(ToolTip tip, string text)
        {
            try { tip.SetToolTip(this, text); } catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            float rad = Height / 2f;
            UiKit.FillRound(g, r, rad, _on ? p.AccentSoft : p.ModeFill);
            if (Hover && Enabled && !_on) UiKit.FillRound(g, r, rad, p.HoverOverlay);
            UiKit.StrokeRound(g, r, rad, _on ? p.Accent : p.BorderCard, UiKit.SF(1));

            float d = Height - UiKit.SF(8);
            float x = _on ? r.Right - UiKit.SF(4) - d : r.Left + UiKit.SF(4);
            RectangleF knob = new RectangleF(x, r.Top + UiKit.SF(4), d, d);
            Color knobColor = !Enabled ? p.TextDisabled : (_on ? p.Accent : p.TextSecondary);
            UiKit.FillRound(g, knob, d / 2f, knobColor);
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(r, UiKit.SF(2)), Math.Max(0f, rad - UiKit.SF(2)), p.Focus, UiKit.SF(2));
        }
    }

    internal sealed class ToggleRow : ClickableControl
    {
        private bool _checked;
        public string Description = "";
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set { if (_checked != value) { _checked = value; Invalidate(); } }
        }

        public ToggleRow()
        {
            AccessibleRole = AccessibleRole.CheckButton;
            Height = UiKit.S(54);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Text; Invalidate(); }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            Invalidate();
            EventHandler h = CheckedChanged;
            if (h != null) h(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            float sw = UiKit.SF(36), sh = UiKit.SF(20);
            float sx = Width - sw, sy = (Height - sh) / 2f;
            float textW = Math.Max(0f, sx - UiKit.SF(12));
            Color titleColor = Enabled ? p.TextPrimary : p.TextDisabled;
            Color descColor = Enabled ? p.TextTertiary : p.TextDisabled;
            UiKit.Text(g, Text, UiKit.FontBody, titleColor, new RectangleF(0, UiKit.SF(0), textW, UiKit.SF(20)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            UiKit.Text(g, Description, UiKit.FontSmall, descColor, new RectangleF(0, UiKit.SF(21), textW, UiKit.SF(18)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            float radius = sh / 2f;
            Color track = !Enabled ? p.BorderField : (Checked ? p.SwitchOnFill : p.SwitchTrackOff);
            UiKit.FillRound(g, new RectangleF(sx, sy, sw, sh), radius, track);
            float pad = UiKit.SF(2f);
            float ts = sh - pad * 2f;
            float tx = Checked ? sx + sw - pad - ts : sx + pad;
            Color thumb = !Enabled ? p.TextDisabled : (Checked ? p.SwitchThumbOn : p.SwitchThumbOff);
            using (var b = new SolidBrush(thumb)) g.FillEllipse(b, tx, sy + pad, ts, ts);
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1)), UiKit.SF(2)), UiKit.SF(8), p.Focus, UiKit.SF(2));
        }
    }

    internal sealed class SelectItem
    {
        public string Text;
        public string Value;
        public SelectItem(string text, string value) { Text = text; Value = value; }
        public override string ToString() { return Text; }
    }

    internal sealed class SelectBox : ClickableControl
    {
        private readonly List<SelectItem> _items = new List<SelectItem>();
        private int _selectedIndex = -1;
        private SelectPopupForm _popup;
        public string Placeholder = "请选择";
        public event EventHandler SelectedIndexChanged;

        public SelectBox()
        {
            AccessibleRole = AccessibleRole.ComboBox;
            Height = UiKit.S(34);
            OnCard = true;
        }

        public int ItemCount { get { return _items.Count; } }
        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int n = (value >= 0 && value < _items.Count) ? value : -1;
                if (_selectedIndex != n) { _selectedIndex = n; Invalidate(); }
            }
        }
        public SelectItem SelectedItem { get { return _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null; } }
        public string SelectedValue { get { SelectItem it = SelectedItem; return it == null ? "" : (it.Value ?? ""); } }
        public string SelectedText { get { SelectItem it = SelectedItem; return it == null ? Placeholder : it.Text; } }

        public void ClearItems()
        {
            ClosePopup();
            _items.Clear();
            _selectedIndex = -1;
            Invalidate();
        }

        public void AddItem(string text, string value)
        {
            _items.Add(new SelectItem(text ?? "", value ?? ""));
            if (_selectedIndex < 0) _selectedIndex = 0;
            Invalidate();
        }

        private void ClosePopup()
        {
            if (_popup != null)
            {
                try { _popup.Close(); } catch { }
            }
        }

        protected override void OnClick(EventArgs e)
        {
            OpenPopup();
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Handled) { base.OnKeyDown(e); return; }
            if (Enabled && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up || e.KeyCode == Keys.F4))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OpenPopup();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Down || k == Keys.Up || k == Keys.F4) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            float radius = UiKit.SF(10);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            UiKit.FillRound(g, r, radius, p.FieldFill);
            Color border = !Enabled ? p.BorderCard : ((_popup != null) ? p.BorderSelected : (Hover ? p.BorderStrong : p.BorderField));
            UiKit.StrokeRound(g, r, radius, border, UiKit.SF(1));
            RectangleF tr = new RectangleF(UiKit.SF(12), 0, Math.Max(0f, Width - UiKit.SF(12) - UiKit.SF(32)), Height);
            SelectItem it = SelectedItem;
            string txt = it == null ? Placeholder : it.Text;
            Color tc = it == null ? p.TextTertiary : (Enabled ? p.TextPrimary : p.TextDisabled);
            UiKit.Text(g, txt, UiKit.FontBody, tc, tr, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            RectangleF cr = new RectangleF(Width - UiKit.SF(26), (Height - UiKit.SF(14)) / 2f, UiKit.SF(12), UiKit.SF(14));
            UiKit.DrawChevron(g, cr, Enabled ? p.TextTertiary : p.TextDisabled, _popup != null, UiKit.SF(1.5f));
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(r, UiKit.SF(1.5f)), Math.Max(0f, radius - UiKit.SF(1.5f)), p.Focus, UiKit.SF(2));
        }

        private void OpenPopup()
        {
            if (!Enabled || _popup != null || _items.Count == 0) return;
            SelectPopupForm popup = new SelectPopupForm(_items, _selectedIndex);
            _popup = popup;
            Invalidate();

            popup.FormClosed += delegate
            {
                int result = popup.ResultIndex;
                _popup = null;
                try { popup.Dispose(); } catch { }
                if (result >= 0 && result != _selectedIndex && result < _items.Count)
                {
                    _selectedIndex = result;
                    Invalidate();
                    EventHandler h = SelectedIndexChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
                else Invalidate();
                if (!IsDisposed)
                {
                    try
                    {
                        if (IsHandleCreated)
                            BeginInvoke(new Action(delegate { if (!IsDisposed) { try { Focus(); } catch { } } }));
                    }
                    catch { }
                }
            };

            int maxW = UiKit.S(220);
            foreach (SelectItem it in _items)
                maxW = Math.Max(maxW, UiKit.TextWidth(it.Text, UiKit.FontBody) + UiKit.S(12) * 2 + UiKit.S(24));
            int itemH = UiKit.S(30);
            int height = Math.Min(UiKit.S(300), Math.Max(UiKit.S(44), _items.Count * itemH + UiKit.S(8)));
            Rectangle work = Screen.FromControl(this).WorkingArea;
            int width = Math.Min(maxW, Math.Max(UiKit.S(160), work.Width - UiKit.S(16)));
            Point below = PointToScreen(new Point(0, Height + UiKit.S(4)));
            int x = Math.Max(work.Left + UiKit.S(4), Math.Min(below.X, work.Right - width - UiKit.S(4)));
            int y = below.Y;
            if (y + height > work.Bottom - UiKit.S(4))
            {
                y = PointToScreen(new Point(0, 0)).Y - height - UiKit.S(4);
                if (y < work.Top + UiKit.S(4)) y = Math.Max(work.Top + UiKit.S(4), work.Bottom - height - UiKit.S(4));
            }
            popup.StartPosition = FormStartPosition.Manual;
            popup.Location = new Point(x, y);
            popup.Size = new Size(width, height);
            Form owner = FindForm();
            try
            {
                if (owner != null) popup.Show(owner); else popup.Show();
            }
            catch
            {
                _popup = null;
                try { popup.Dispose(); } catch { }
                Invalidate();
            }
        }
    }

    internal sealed class SelectPopupForm : Form
    {
        private readonly ListBox _list;
        private readonly List<SelectItem> _items;
        private int _hover = -1;
        public int ResultIndex = -1;

        public SelectPopupForm(List<SelectItem> items, int initialIndex)
        {
            _items = new List<SelectItem>(items);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            Padding = new Padding(UiKit.S(4));
            BackColor = ThemeManager.P.PopupFill;
            Font = UiKit.FontBody;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            _list = new ListBox();
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = UiKit.S(30);
            _list.IntegralHeight = false;
            _list.BackColor = ThemeManager.P.PopupFill;
            _list.ForeColor = ThemeManager.P.TextSecondary;
            _list.Font = UiKit.FontBody;
            _list.Dock = DockStyle.Fill;
            _list.TabStop = false;
            _list.DrawItem += List_DrawItem;
            _list.MouseClick += List_MouseClick;
            _list.MouseMove += List_MouseMove;
            _list.MouseLeave += delegate { _hover = -1; _list.Invalidate(); };
            _list.HandleCreated += delegate { NativeTheme.ApplyScrollTheme(_list.Handle, ThemeManager.IsDark); };
            _list.BeginUpdate();
            foreach (SelectItem it in _items) _list.Items.Add(it);
            _list.EndUpdate();
            if (_items.Count > 0)
            {
                int idx = initialIndex >= 0 && initialIndex < _items.Count ? initialIndex : 0;
                _list.SelectedIndex = idx;
            }
            Controls.Add(_list);
            Deactivate += delegate { Close(); };
            Shown += delegate { try { _list.Focus(); } catch { } try { NativeTheme.ApplyScrollTheme(_list.Handle, ThemeManager.IsDark); } catch { } };
            Resize += delegate { UpdateRegionShape(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        private void UpdateRegionShape()
        {
            try
            {
                using (GraphicsPath path = UiKit.RoundRect(new RectangleF(0, 0, Width, Height), UiKit.SF(12)))
                {
                    Region old = Region;
                    Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (GraphicsPath path = UiKit.RoundRect(new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1)), UiKit.SF(12)))
            using (var pen = new Pen(ThemeManager.P.BorderField, UiKit.SF(1)))
                e.Graphics.DrawPath(pen, path);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Close();
            }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (_list.SelectedIndex >= 0) ResultIndex = _list.SelectedIndex;
                Close();
            }
        }

        private void List_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int idx = _list.IndexFromPoint(e.Location);
            if (idx < 0) return;
            ResultIndex = idx;
            Close();
        }

        private void List_MouseMove(object sender, MouseEventArgs e)
        {
            int idx = _list.IndexFromPoint(e.Location);
            if (idx != _hover)
            {
                _hover = idx;
                _list.Invalidate();
            }
        }

        private void List_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _items.Count) return;
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            SelectItem it = _items[e.Index];
            Rectangle b = e.Bounds;
            using (var back = new SolidBrush(p.PopupFill)) g.FillRectangle(back, b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            RectangleF rr = new RectangleF(b.X + UiKit.SF(3), b.Y + UiKit.SF(2), b.Width - UiKit.SF(6), b.Height - UiKit.SF(4));
            if (selected) UiKit.FillRound(g, rr, UiKit.SF(8), p.SelectionFill);
            else if (e.Index == _hover) UiKit.FillRound(g, rr, UiKit.SF(8), p.HoverOverlay);
            Color c = selected ? p.TextPrimary : p.TextSecondary;
            UiKit.Text(g, it.Text, UiKit.FontBody, c, new RectangleF(b.X + UiKit.SF(12), b.Y, b.Width - UiKit.SF(24), b.Height),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }
}
