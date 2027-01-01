// IP + WiFi 一键切换 — DSH 风格图标、圆角输入框、图标按钮与危险确认弹窗
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal enum UiIcon { Copy, Trash, Eye, EyeOff, Warning, Close }

    internal static class UiIcons
    {
        private static Color CanvasOf(Graphics g)
        {
            // 图标所在按钮/卡片的底色：取当前主题的卡片表面色
            return ThemeManager.P.Surface;
        }

        // 统一线性图标：圆角端点、1.5px 描边，跟随 currentColor（DSH 风格）
        public static void Draw(Graphics g, UiIcon icon, RectangleF box, Color color, float scale)
        {
            float w = box.Width, h = box.Height;
            float cx = box.X + w / 2f, cy = box.Y + h / 2f;
            float pw = Math.Max(1.2f, scale * 1.5f);
            using (var pen = new Pen(color, pw))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (icon)
                {
                    case UiIcon.Copy:
                    {
                        float rw = w * 0.50f, rh = h * 0.50f;
                        RectangleF back = new RectangleF(box.X + w * 0.12f, box.Y + h * 0.12f, rw, rh);
                        RectangleF front = new RectangleF(box.X + w * 0.38f, box.Y + h * 0.38f, rw, rh);
                        using (GraphicsPath pb = UiKit.RoundRect(back, rw * 0.22f))
                        using (GraphicsPath pf = UiKit.RoundRect(front, rw * 0.22f))
                        {
                            // 双层叠放卡片：前层用卡片底色盖住后层线，再各自描边
                            using (var b = new SolidBrush(CanvasOf(g)))
                                g.FillPath(b, pf);
                            g.DrawPath(pen, pb);
                            g.DrawPath(pen, pf);
                        }
                        break;
                    }
                    case UiIcon.Trash:
                    {
                        float left = box.X + w * 0.22f, right = box.X + w * 0.78f;
                        float top = box.Y + h * 0.30f, bottom = box.Y + h * 0.84f;
                        g.DrawLine(pen, box.X + w * 0.14f, top - h * 0.08f, box.X + w * 0.86f, top - h * 0.08f);
                        g.DrawLine(pen, box.X + w * 0.36f, box.Y + h * 0.14f, box.X + w * 0.64f, box.Y + h * 0.14f);
                        using (GraphicsPath body = new GraphicsPath())
                        {
                            body.AddLine(left, top, right, top);
                            body.AddLine(right, top, right - w * 0.06f, bottom);
                            body.AddLine(right - w * 0.06f, bottom, left + w * 0.06f, bottom);
                            body.CloseFigure();
                            g.DrawPath(pen, body);
                        }
                        g.DrawLine(pen, cx - w * 0.14f, top + h * 0.14f, cx - w * 0.14f, bottom - h * 0.12f);
                        g.DrawLine(pen, cx + w * 0.14f, top + h * 0.14f, cx + w * 0.14f, bottom - h * 0.12f);
                        break;
                    }
                    case UiIcon.Eye:
                    case UiIcon.EyeOff:
                    {
                        float halfW = w * 0.38f, ry = h * 0.24f;
                        using (GraphicsPath eye = new GraphicsPath())
                        {
                            eye.AddBezier(box.X + w * 0.12f, cy, cx - halfW * 0.25f, cy - ry * 1.9f, cx + halfW * 0.25f, cy - ry * 1.9f, box.X + w * 0.88f, cy);
                            eye.AddBezier(box.X + w * 0.88f, cy, cx + halfW * 0.25f, cy + ry * 1.9f, cx - halfW * 0.25f, cy + ry * 1.9f, box.X + w * 0.12f, cy);
                            g.DrawPath(pen, eye);
                        }
                        float r = h * 0.11f;
                        using (var b = new SolidBrush(color)) g.FillEllipse(b, cx - r, cy - r, 2f * r, 2f * r);
                        if (icon == UiIcon.EyeOff)
                            g.DrawLine(pen, box.X + w * 0.12f, box.Y + h * 0.88f, box.X + w * 0.88f, box.Y + h * 0.12f);
                        break;
                    }
                    case UiIcon.Warning:
                    {
                        using (GraphicsPath tri = new GraphicsPath())
                        {
                            tri.AddLine(cx, box.Y + h * 0.14f, box.X + w * 0.88f, box.Y + h * 0.84f);
                            tri.AddLine(box.X + w * 0.88f, box.Y + h * 0.84f, box.X + w * 0.12f, box.Y + h * 0.84f);
                            tri.CloseFigure();
                            g.DrawPath(pen, tri);
                        }
                        g.DrawLine(pen, cx, box.Y + h * 0.38f, cx, box.Y + h * 0.63f);
                        float dot = Math.Max(1.2f, pw * 0.7f);
                        using (var b = new SolidBrush(color)) g.FillEllipse(b, cx - dot, box.Y + h * 0.72f - dot, dot * 2, dot * 2);
                        break;
                    }
                    case UiIcon.Close:
                    {
                        g.DrawLine(pen, box.X + w * 0.24f, box.Y + h * 0.24f, box.X + w * 0.76f, box.Y + h * 0.76f);
                        g.DrawLine(pen, box.X + w * 0.76f, box.Y + h * 0.24f, box.X + w * 0.24f, box.Y + h * 0.76f);
                        break;
                    }
                }
            }
        }
    }

    internal sealed class IconButton : ClickableControl
    {
        private UiIcon _icon;
        private readonly bool _danger;

        public IconButton(UiIcon icon, bool danger, string accessibleName)
        {
            _icon = icon;
            _danger = danger;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = accessibleName ?? icon.ToString();
            Height = UiKit.S(30);
            Width = UiKit.S(30);
            OnCard = true;
        }

        public UiIcon Icon
        {
            get { return _icon; }
            set { if (_icon != value) { _icon = value; Invalidate(); } }
        }

        public void SetToolTip(ToolTip tip, string text)
        {
            try { tip.SetToolTip(this, text); } catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            float rad = UiKit.SF(9);
            bool hover = Hover && Enabled, press = Pressed && Enabled;
            UiKit.FillRound(g, r, rad, Enabled ? (press ? p.PressOverlay : (hover ? p.HoverOverlay : p.ModeFill)) : p.Surface);
            UiKit.StrokeRound(g, r, rad, Enabled && hover ? p.BorderStrong : p.BorderField, UiKit.SF(1));
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(r, UiKit.SF(2)), Math.Max(0f, rad - UiKit.SF(2)), p.Focus, UiKit.SF(2));
            Color iconColor = !Enabled ? p.TextDisabled : (_danger ? p.DangerText : (hover ? p.TextPrimary : p.TextSecondary));
            RectangleF box = new RectangleF(UiKit.SF(7), UiKit.SF(7), Width - UiKit.SF(14), Height - UiKit.SF(14));
            UiIcons.Draw(g, _icon, box, iconColor, UiKit.DpiScale);
        }
    }

    // 圆角输入框：外层自绘圆角与焦点环，内层标准 TextBox 无边框
    internal sealed class RoundTextBox : ThemedBase
    {
        private readonly TextBox _inner;
        public new event EventHandler TextChanged;
        public new event KeyPressEventHandler KeyPress;
        public new event KeyEventHandler KeyDown;

        public RoundTextBox()
        {
            OnCard = true;
            _inner = new TextBox();
            _inner.BorderStyle = BorderStyle.None;
            _inner.Font = UiKit.FontBody;
            _inner.BackColor = ThemeManager.P.FieldFill;
            _inner.ForeColor = ThemeManager.P.TextPrimary;
            _inner.TabStop = true;
            _inner.TextChanged += delegate(object s, EventArgs e)
            {
                Invalidate();
                EventHandler h = TextChanged;
                if (h != null) h(this, e);
            };
            _inner.KeyPress += delegate(object s, KeyPressEventArgs e)
            {
                KeyPressEventHandler h = KeyPress;
                if (h != null) h(this, e);
            };
            _inner.KeyDown += delegate(object s, KeyEventArgs e)
            {
                KeyEventHandler h = KeyDown;
                if (h != null) h(this, e);
            };
            _inner.Enter += delegate { Invalidate(); };
            _inner.Leave += delegate { Invalidate(); };
            Controls.Add(_inner);
            Height = UiKit.S(34);
        }

        public new string Text
        {
            get { return _inner.Text; }
            set { _inner.Text = value; }
        }
        public char PasswordChar
        {
            get { return _inner.PasswordChar; }
            set { _inner.PasswordChar = value; }
        }
        public new bool Focused { get { return _inner.Focused; } }
        public new void Focus() { _inner.Focus(); }
        public void SelectAll() { _inner.SelectAll(); }

        public void ApplyTheme()
        {
            Palette p = ThemeManager.P;
            _inner.BackColor = p.FieldFill;
            _inner.ForeColor = p.TextPrimary;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int padX = UiKit.S(9), padY = UiKit.S(4);
            _inner.Bounds = new Rectangle(padX, padY, Math.Max(0, Width - padX * 2), Math.Max(0, Height - padY * 2));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            UiKit.FillRound(g, r, UiKit.SF(10), p.FieldFill);
            UiKit.StrokeRound(g, r, UiKit.SF(10), _inner.Focused ? p.Focus : p.BorderField, UiKit.SF(1));
        }
    }

    // DSH 风格危险操作确认弹窗
    internal sealed class DangerConfirmForm : Form
    {
        public DangerConfirmForm(string message, string confirmText = "删除")
        {
            UiKit.Initialize();
            Text = "确认";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            ClientSize = new Size(UiKit.S(440), UiKit.S(196));
            Font = UiKit.FontBody;
            BackColor = ThemeManager.P.Back;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _message = message ?? "";
            _confirmText = confirmText ?? "删除";

            _btnCancel = new TextButton();
            _btnCancel.Text = "取消";
            _btnCancel.Kind = TextButtonStyle.Outline;
            _btnCancel.Height = UiKit.S(32);
            _btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            _btnConfirm = new TextButton();
            _btnConfirm.Text = _confirmText;
            _btnConfirm.Kind = TextButtonStyle.Danger;
            _btnConfirm.Height = UiKit.S(32);
            _btnConfirm.Click += delegate { DialogResult = DialogResult.Yes; Close(); };

            Controls.Add(_btnCancel);
            Controls.Add(_btnConfirm);
            CancelButton = null;
            LayoutChildren();
        }

        private readonly string _message, _confirmText;
        private readonly TextButton _btnCancel, _btnConfirm;

        private void LayoutChildren()
        {
            if (_btnCancel == null || _btnConfirm == null) return;
            int pad = UiKit.S(24);
            int btnW = UiKit.S(88), btnH = UiKit.S(32), gap = UiKit.S(8);
            int y = ClientSize.Height - UiKit.S(24) - btnH;
            _btnConfirm.Bounds = new Rectangle(ClientSize.Width - pad - btnW, y, btnW, btnH);
            _btnCancel.Bounds = new Rectangle(_btnConfirm.Left - gap - btnW, y, btnW, btnH);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(p.Back);
            RectangleF card = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            UiKit.FillRound(g, card, UiKit.SF(20), p.Surface);
            UiKit.StrokeRound(g, card, UiKit.SF(20), p.BorderCard, UiKit.SF(1));

            int pad = UiKit.S(24);
            RectangleF wbox = new RectangleF(pad, UiKit.S(24), UiKit.S(24), UiKit.S(24));
            UiIcons.Draw(g, UiIcon.Warning, wbox, p.Warn, UiKit.DpiScale * 1.1f);
            UiKit.Text(g, "删除 WiFi", UiKit.FontCardTitle, p.TextPrimary,
                new RectangleF(pad + UiKit.S(34), UiKit.S(20), Width - pad * 2 - UiKit.S(34), UiKit.S(32)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            UiKit.Text(g, _message, UiKit.FontBody, p.TextSecondary,
                new RectangleF(pad, UiKit.S(64), Width - pad * 2, UiKit.S(76)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
        }
    }
}
