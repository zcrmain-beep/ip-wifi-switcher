// IP + WiFi 一键切换 — 桌面药丸形悬浮切换开关
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpWifiSwitcher
{
    internal enum PillStatus { Ok, Switching, Failed }

    // 药丸形无边框浮层：左=上网，右=局域网；绿色=已连上，红色=未连上/失败；
    // 黄色=切换中；左键短按切换另一侧，长按可拖动（限制在主显示器工作区），右键直接退出悬浮模式。
    // 采用分层窗口（32bppARGB + UpdateLayeredWindow）逐像素 Alpha 合成，保证圆角与圆形边缘平滑无锯齿。
    internal sealed class FloatingSwitch : Form
    {
        private const int HoldMs = 250;
        private const int PadLogical = 2; // 窗口四周留白，避免抗锯齿边缘被裁切

        private readonly Action<bool> _onToggle;
        private readonly Action _onExit;
        private readonly Timer _anim;
        private readonly Timer _holdTimer;
        private bool _isLan;
        private PillStatus _status;
        private float _knob;
        private float _target;
        private bool _hover;
        private bool _pressed;
        private bool _holdCandidate;
        private bool _dragging;
        private Point _downScreen;
        private Point _downLocation;
        private Point? _customPos;

        [StructLayout(LayoutKind.Sequential)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst,
            ref Size psize, IntPtr hdcSrc, ref Point pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage,
            out IntPtr ppvBits, IntPtr hSection, uint offset);
        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern bool DeleteObject(IntPtr hObject);

        public FloatingSwitch(Action<bool> onToggle, Action onExit, Point? initialPos = null)
        {
            UiKit.Initialize();
            _onToggle = onToggle;
            _onExit = onExit;
            _customPos = initialPos;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(UiKit.S(52 + PadLogical * 2), UiKit.S(22 + PadLogical * 2));
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = "上网 / 局域网悬浮切换";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            try
            {
                Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) Icon = ic;
            }
            catch { }

            var tip = new ToolTip();
            tip.SetToolTip(this, "上网 / 局域网 · 点击切换 · 长按拖动 · 右键退出悬浮模式");

            _anim = new Timer();
            _anim.Interval = 16;
            _anim.Tick += Anim_Tick;

            _holdTimer = new Timer();
            _holdTimer.Interval = HoldMs;
            _holdTimer.Tick += HoldTimer_Tick;

            Reposition(_customPos);
            SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                const int WS_EX_TOOLWINDOW = 0x00000080;
                const int WS_EX_LAYERED = 0x00080000;
                const int WS_EX_NOACTIVATE = 0x08000000;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void ApplyTheme()
        {
            RenderLayer();
        }

        private RectangleF PillRect
        {
            get
            {
                float pad = UiKit.SF(PadLogical);
                return new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f);
            }
        }

        private float KnobD { get { return UiKit.SF(18); } }
        private float KnobLeft { get { return PillRect.Left + UiKit.SF(2); } }
        private float KnobRight { get { return PillRect.Right - UiKit.SF(2) - KnobD; } }

        private Point ClampToWorkArea(Point p)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int margin = UiKit.S(1);
            int x = Math.Max(wa.Left + margin, Math.Min(p.X, wa.Right - Width - margin));
            int y = Math.Max(wa.Top + margin, Math.Min(p.Y, wa.Bottom - Height - margin));
            return new Point(x, y);
        }

        public void Reposition(Point? pos)
        {
            _customPos = pos;
            if (!pos.HasValue)
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = ClampToWorkArea(new Point(wa.Right - Width - UiKit.S(18), wa.Bottom - Height - UiKit.S(16)));
            }
            else
            {
                Location = ClampToWorkArea(pos.Value);
            }
            RenderLayer();
        }

        public void UpdateState(bool isLan, PillStatus status, bool animate)
        {
            bool sideChanged = _isLan != isLan;
            _isLan = isLan;
            _status = status;
            _target = isLan ? KnobRight : KnobLeft;
            if (!animate || !IsHandleCreated)
            {
                _anim.Stop();
                _knob = _target;
            }
            else if (sideChanged && Math.Abs(_target - _knob) > 0.5f)
            {
                _anim.Start();
            }
            string stateText = status == PillStatus.Switching ? "，切换中"
                : (status == PillStatus.Ok ? "，已连接" : "，未连接");
            AccessibleName = (isLan ? "局域网模式" : "上网模式") + stateText;
            RenderLayer();
        }

        private void Anim_Tick(object sender, EventArgs e)
        {
            float diff = _target - _knob;
            if (Math.Abs(diff) < 0.6f)
            {
                _knob = _target;
                _anim.Stop();
            }
            else
            {
                _knob += diff * 0.32f;
            }
            RenderLayer();
        }

        private void HoldTimer_Tick(object sender, EventArgs e)
        {
            _holdTimer.Stop();
            if (_holdCandidate && !_dragging)
                BeginDrag();
        }

        private void BeginDrag()
        {
            _dragging = true;
            _pressed = false;
            try { Capture = true; } catch { }
            RenderLayer();
        }

        private void MoveWithMouse()
        {
            Point cur = Control.MousePosition;
            Point p = new Point(_downLocation.X + cur.X - _downScreen.X,
                                _downLocation.Y + cur.Y - _downScreen.Y);
            Location = ClampToWorkArea(p);
            RenderLayer();
        }

        private void DisplaySettingsChanged(object sender, EventArgs e)
        {
            try { Reposition(_customPos); } catch { }
        }

        // 用 32 位 ARGB 位图 + 逐像素 Alpha 更新分层窗口，避免 Region 硬裁剪带来的锯齿
        private void RenderLayer()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            Palette p = ThemeManager.P;
            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    RectangleF pill = PillRect;
                    float sw = UiKit.SF(1);
                    RectangleF track = UiKit.Inset(pill, sw / 2f);
                    float trackRad = track.Height / 2f;
                    Color trackFill = _status == PillStatus.Switching ? p.WarnSoft
                        : (_status == PillStatus.Ok ? p.SuccessSoft : p.DangerSoft);
                    Color accent = _status == PillStatus.Switching ? p.Warn
                        : (_status == PillStatus.Ok ? p.Success : p.Danger);
                    UiKit.FillRound(g, track, trackRad, trackFill);
                    UiKit.StrokeRound(g, track, trackRad, accent, sw);

                    float d = KnobD;
                    float x = _anim.Enabled ? _knob : _target;
                    // 圆形在药丸内严格垂直居中，上下缝隙完全相等
                    float y = pill.Top + (pill.Height - d) / 2f;
                    RectangleF knob = new RectangleF(x, y, d, d);
                    UiKit.FillRound(g, knob, d / 2f, accent);
                    if (_hover && !_pressed && !_dragging)
                        UiKit.FillRound(g, knob, d / 2f, Color.FromArgb(28, 255, 255, 255));
                }

                BitmapData data = bmp.LockBits(new Rectangle(0, 0, Width, Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr dib = IntPtr.Zero, dibBits = IntPtr.Zero, oldBmp = IntPtr.Zero;
                try
                {
                    var bi = new BITMAPINFO();
                    bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                    bi.bmiHeader.biWidth = Width;
                    bi.bmiHeader.biHeight = -Height; // 自上而下
                    bi.bmiHeader.biPlanes = 1;
                    bi.bmiHeader.biBitCount = 32;
                    bi.bmiHeader.biCompression = 0;
                    dib = CreateDIBSection(memDc, ref bi, 0, out dibBits, IntPtr.Zero, 0);
                    if (dib == IntPtr.Zero || dibBits == IntPtr.Zero) return;

                    // ULW_ALPHA 要求源位图 RGB 已按 Alpha 预乘，否则透明像素的非零 RGB 会漏出白/灰框
                    byte[] buf = new byte[data.Stride * Height];
                    Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                    for (int i = 0; i < buf.Length; i += 4)
                    {
                        int a = buf[i + 3];
                        buf[i] = (byte)(buf[i] * a / 255);
                        buf[i + 1] = (byte)(buf[i + 1] * a / 255);
                        buf[i + 2] = (byte)(buf[i + 2] * a / 255);
                    }
                    Marshal.Copy(buf, 0, dibBits, buf.Length);

                    oldBmp = SelectObject(memDc, dib);
                    Point dst = Location;
                    Size sz = Size;
                    Point src = Point.Empty;
                    var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                    // ULW_ALPHA = 0x2（0x1 是 ULW_COLORKEY，会忽略 Alpha 通道导致透明区变成不透明白框）
                    UpdateLayeredWindow(Handle, screenDc, ref dst, ref sz, memDc, ref src, 0, ref blend, 0x00000002);
                }
                finally
                {
                    if (oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                    bmp.UnlockBits(data);
                    if (dib != IntPtr.Zero) DeleteObject(dib);
                    DeleteDC(memDc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RenderLayer();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_anim == null) return;
            _target = _isLan ? KnobRight : KnobLeft;
            if (!_anim.Enabled) _knob = _target;
            RenderLayer();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                Action h = _onExit;
                if (h != null) h();
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                _holdCandidate = true;
                _dragging = false;
                _downScreen = Control.MousePosition;
                _downLocation = Location;
                _holdTimer.Start();
                RenderLayer();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_holdCandidate) return;
            int threshold = UiKit.S(4);
            int dx = Control.MousePosition.X - _downScreen.X;
            int dy = Control.MousePosition.Y - _downScreen.Y;
            if (!_dragging && (Math.Abs(dx) > threshold || Math.Abs(dy) > threshold))
            {
                _holdTimer.Stop();
                BeginDrag();
            }
            if (_dragging) MoveWithMouse();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _holdTimer.Stop();
            bool wasDragging = _dragging;
            _dragging = false;
            _holdCandidate = false;
            _pressed = false;
            try { if (Capture) Capture = false; } catch { }
            RenderLayer();
            if (e.Button != MouseButtons.Left) return;
            if (wasDragging)
            {
                _customPos = Location;
                return;
            }
            Action<bool> h = _onToggle;
            if (h != null) h(!_isLan);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            RenderLayer();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragging) return;
            _hover = false;
            _pressed = false;
            RenderLayer();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged; } catch { }
                if (_anim != null) _anim.Dispose();
                if (_holdTimer != null) _holdTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
