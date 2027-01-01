// IP + WiFi 一键切换 — 桌面药丸形悬浮切换开关
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpWifiSwitcher
{
    // 药丸形无边框浮层：左=上网，右=局域网；绿色=已连上，红色=未连上/失败；
    // 左键短按切换另一侧，长按可拖动（限制在主显示器工作区），右键直接退出悬浮模式。
    internal sealed class FloatingSwitch : Form
    {
        private const int HoldMs = 250;
        private readonly Action<bool> _onToggle;
        private readonly Action _onExit;
        private readonly Timer _anim;
        private readonly Timer _holdTimer;
        private bool _isLan;
        private bool _ok;
        private float _knob;
        private float _target;
        private bool _hover;
        private bool _pressed;
        private bool _holdCandidate;
        private bool _dragging;
        private Point _downScreen;
        private Point _downLocation;
        private Point? _customPos;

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
            ClientSize = new Size(UiKit.S(52), UiKit.S(22));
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

            ApplyRoundRegion();
            Reposition(_customPos);
            SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                const int WS_EX_TOOLWINDOW = 0x00000080;
                const int WS_EX_NOACTIVATE = 0x08000000;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void ApplyTheme()
        {
            BackColor = ThemeManager.P.Surface;
            Invalidate();
        }

        private Point ClampToWorkArea(Point p)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int margin = UiKit.S(2);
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
                Point p = new Point(wa.Right - Width - UiKit.S(20), wa.Bottom - Height - UiKit.S(18));
                Location = ClampToWorkArea(p);
            }
            else
            {
                Location = ClampToWorkArea(pos.Value);
            }
        }

        private float KnobD { get { return UiKit.SF(18); } }
        private float KnobLeft { get { return UiKit.SF(2); } }
        private float KnobRight { get { return Width - UiKit.SF(2) - KnobD; } }

        public void UpdateState(bool isLan, bool ok, bool animate)
        {
            bool sideChanged = _isLan != isLan;
            _isLan = isLan;
            _ok = ok;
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
            AccessibleName = (isLan ? "局域网模式" : "上网模式") + (ok ? "，已连接" : "，未连接");
            Invalidate();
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
            Invalidate();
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
            Invalidate();
        }

        private void MoveWithMouse()
        {
            Point cur = Control.MousePosition;
            Point p = new Point(_downLocation.X + cur.X - _downScreen.X,
                                _downLocation.Y + cur.Y - _downScreen.Y);
            Location = ClampToWorkArea(p);
        }

        private void DisplaySettingsChanged(object sender, EventArgs e)
        {
            try { Reposition(_customPos); } catch { }
        }

        private void ApplyRoundRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = UiKit.RoundRect(new RectangleF(0, 0, Width, Height), Height / 2f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundRegion();
            if (_anim == null) return;
            _knob = _target;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundRegion();
            if (_anim == null) return;
            _target = _isLan ? KnobRight : KnobLeft;
            if (!_anim.Enabled) _knob = _target;
            Invalidate();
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
                Invalidate();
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
            Invalidate();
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
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragging) return;
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(p.Surface);

            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            float rad = r.Height / 2f;
            Color trackFill = _ok ? p.SuccessSoft : p.DangerSoft;
            Color accent = _ok ? p.Success : p.Danger;
            UiKit.FillRound(g, r, rad, trackFill);
            UiKit.StrokeRound(g, r, rad, accent, UiKit.SF(1));

            float d = KnobD;
            float x = _anim.Enabled ? _knob : _target;
            RectangleF knob = new RectangleF(x, r.Top + UiKit.SF(2), d, d);
            UiKit.FillRound(g, knob, d / 2f, accent);
            if (_hover && !_pressed && !_dragging)
                UiKit.FillRound(g, knob, d / 2f, Color.FromArgb(28, 255, 255, 255));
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
