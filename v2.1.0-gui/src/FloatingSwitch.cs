// IP + WiFi 一键切换 — 桌面右下角药丸形悬浮切换开关
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpWifiSwitcher
{
    // 药丸形无边框浮层：左=上网，右=局域网；绿色=已连上，红色=未连上/失败；
    // 左键任意位置切换另一侧，右键直接退出悬浮模式（不弹窗，主窗口恢复，进程继续运行）。
    internal sealed class FloatingSwitch : Form
    {
        private readonly Action<bool> _onToggle;
        private readonly Action _onExit;
        private readonly Timer _anim;
        private bool _isLan;
        private bool _ok;
        private float _knob;
        private float _target;
        private bool _hover;
        private bool _pressed;

        public FloatingSwitch(Action<bool> onToggle, Action onExit)
        {
            UiKit.Initialize();
            _onToggle = onToggle;
            _onExit = onExit;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(UiKit.S(104), UiKit.S(44));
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
            tip.SetToolTip(this, "上网 / 局域网 · 点击切换 · 右键退出悬浮模式");

            _anim = new Timer();
            _anim.Interval = 16;
            _anim.Tick += Anim_Tick;

            ApplyRoundRegion();
            Reposition();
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

        public void Reposition()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Left = wa.Right - Width - UiKit.S(20);
            Top = wa.Bottom - Height - UiKit.S(18);
        }

        private float KnobD { get { return UiKit.SF(36); } }
        private float KnobLeft { get { return UiKit.SF(4); } }
        private float KnobRight { get { return Width - UiKit.SF(4) - KnobD; } }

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

        private void DisplaySettingsChanged(object sender, EventArgs e)
        {
            try { Reposition(); } catch { }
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
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
            if (e.Button == MouseButtons.Left)
            {
                Action<bool> h = _onToggle;
                if (h != null) h(!_isLan);
            }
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
            UiKit.StrokeRound(g, r, rad, accent, UiKit.SF(1.5f));

            float d = KnobD;
            float x = _anim.Enabled ? _knob : _target;
            RectangleF knob = new RectangleF(x, r.Top + UiKit.SF(4), d, d);
            UiKit.FillRound(g, knob, d / 2f, accent);
            if (_hover && !_pressed)
                UiKit.FillRound(g, knob, d / 2f, Color.FromArgb(28, 255, 255, 255));
            UiKit.FillRound(g, UiKit.Inset(knob, d / 2f - UiKit.SF(3)), UiKit.SF(3), p.Surface);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged; } catch { }
                if (_anim != null) _anim.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
