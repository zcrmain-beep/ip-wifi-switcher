// IP + WiFi 一键切换 — DSH 风格图标、圆角输入框、图标按钮与危险确认弹窗
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal enum UiIcon { Copy, Trash, Eye, EyeOff, Warning, Close, Plus }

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
            // 所有图标都按 24×24 设计网格画，再等比缩放居中到目标框，避免被拉扁
            float side = Math.Min(box.Width, box.Height);
            float ox = box.X + (box.Width - side) / 2f, oy = box.Y + (box.Height - side) / 2f;
            float u = side / 24f;
            float cx = 12f, cy = 12f;
            float pw = Math.Max(1.2f, scale * 1.5f);
            GraphicsState old = g.Save();
            try
            {
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(u, u);
                using (var pen = new Pen(color, pw / u))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    switch (icon)
                    {
                        case UiIcon.Copy:
                        {
                            RectangleF back = new RectangleF(4f, 4f, 11f, 11f);
                            RectangleF front = new RectangleF(9f, 9f, 11f, 11f);
                            using (GraphicsPath pb = UiKit.RoundRect(back, 3f))
                            using (GraphicsPath pf = UiKit.RoundRect(front, 3f))
                            {
                                using (var b = new SolidBrush(CanvasOf(g)))
                                    g.FillPath(b, pf);
                                g.DrawPath(pen, pb);
                                g.DrawPath(pen, pf);
                            }
                            break;
                        }
                        case UiIcon.Trash:
                        {
                            g.DrawLine(pen, 4f, 7f, 20f, 7f);
                            g.DrawLine(pen, 9f, 4.5f, 15f, 4.5f);
                            using (GraphicsPath body = new GraphicsPath())
                            {
                                body.AddLine(6f, 7f, 18f, 7f);
                                body.AddLine(18f, 7f, 17f, 19f);
                                body.AddLine(17f, 19f, 7f, 19f);
                                body.CloseFigure();
                                g.DrawPath(pen, body);
                            }
                            g.DrawLine(pen, 10f, 10.5f, 10f, 16f);
                            g.DrawLine(pen, 14f, 10.5f, 14f, 16f);
                            break;
                        }
                        case UiIcon.Eye:
                        case UiIcon.EyeOff:
                        {
                            using (GraphicsPath eye = new GraphicsPath())
                            {
                                eye.AddBezier(4f, 12f, 7.5f, 6.6f, 16.5f, 6.6f, 20f, 12f);
                                eye.AddBezier(20f, 12f, 16.5f, 17.4f, 7.5f, 17.4f, 4f, 12f);
                                g.DrawPath(pen, eye);
                            }
                            using (var b = new SolidBrush(color)) g.FillEllipse(b, cx - 2.3f, cy - 2.3f, 4.6f, 4.6f);
                            if (icon == UiIcon.EyeOff)
                                g.DrawLine(pen, 5f, 19f, 19f, 5f);
                            break;
                        }
                        case UiIcon.Warning:
                        {
                            using (GraphicsPath tri = new GraphicsPath())
                            {
                                tri.AddLine(cx, 3.5f, 21f, 20f);
                                tri.AddLine(21f, 20f, 3f, 20f);
                                tri.CloseFigure();
                                g.DrawPath(pen, tri);
                            }
                            g.DrawLine(pen, cx, 9f, cx, 15f);
                            float dot = Math.Max(1.0f, 1.2f);
                            using (var b = new SolidBrush(color)) g.FillEllipse(b, cx - dot, 17.2f - dot, dot * 2, dot * 2);
                            break;
                        }
                        case UiIcon.Close:
                        {
                            g.DrawLine(pen, 6f, 6f, 18f, 18f);
                            g.DrawLine(pen, 18f, 6f, 6f, 18f);
                            break;
                        }
                        case UiIcon.Plus:
                        {
                            using (GraphicsPath plusBox = UiKit.RoundRect(new RectangleF(4f, 4f, 16f, 16f), 4f))
                                g.DrawPath(pen, plusBox);
                            g.DrawLine(pen, 8f, 12f, 16f, 12f);
                            g.DrawLine(pen, 12f, 8f, 12f, 16f);
                            break;
                        }
                    }
                }
            }
            finally { g.Restore(old); }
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
            ClipInner();
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!_inner.IsHandleCreated) _inner.CreateControl();
            ClipInner();
        }

        // 内层 TextBox 是矩形窗口，按圆角路径裁剪，避免直角底色溢出到圆角外
        private void ClipInner()
        {
            if (!_inner.IsHandleCreated) return;
            using (GraphicsPath path = UiKit.RoundRect(new RectangleF(0, 0, _inner.Width, _inner.Height), UiKit.S(8)))
            {
                Region old = _inner.Region;
                _inner.Region = new Region(path);
                if (old != null) old.Dispose();
            }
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
            _btnCancel.OnCard = true;
            _btnCancel.Height = UiKit.S(32);
            _btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            _btnConfirm = new TextButton();
            _btnConfirm.Text = _confirmText;
            _btnConfirm.Kind = TextButtonStyle.Danger;
            _btnConfirm.OnCard = true;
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
            ApplyRoundRegion();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundRegion();
        }

        // 无标题栏浮层：把窗体本身裁成圆角，避免四角出现矩形直角残留
        private void ApplyRoundRegion()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = UiKit.RoundRect(new RectangleF(0, 0, Width, Height), UiKit.S(20)))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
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
            g.Clear(p.Surface);
            RectangleF card = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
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
