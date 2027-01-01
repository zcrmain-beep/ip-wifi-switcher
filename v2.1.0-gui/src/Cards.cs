// IP + WiFi 一键切换 — 卡片类控件
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal sealed class ModeCard : ClickableControl
    {
        public bool IsInternet;
        public string Subtitle = "";
        public string Detail = "";
        private bool _isCurrent;

        public bool IsCurrent
        {
            get { return _isCurrent; }
            set { if (_isCurrent != value) { _isCurrent = value; Invalidate(); } }
        }

        public ModeCard()
        {
            AccessibleRole = AccessibleRole.PushButton;
            Height = UiKit.S(118);
        }

        public void SetData(string subtitle, string detail, bool current)
        {
            Subtitle = subtitle ?? "";
            Detail = detail ?? "";
            _isCurrent = current;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            float radius = UiKit.SF(20);
            bool selected = Enabled && _isCurrent;
            UiKit.FillRound(g, r, radius, selected ? p.ModeSelected : p.ModeFill);
            if (Enabled && (Hover || Pressed))
            {
                using (GraphicsPath path = UiKit.RoundRect(r, radius))
                using (var b = new SolidBrush(Pressed ? p.PressOverlay : p.HoverOverlay))
                    g.FillPath(b, path);
            }
            UiKit.StrokeRound(g, r, radius, selected ? p.BorderSelected : p.BorderCard, UiKit.SF(1));
            if (ShowFocusRing)
                UiKit.StrokeRound(g, UiKit.Inset(r, UiKit.SF(2)), radius - UiKit.SF(2), p.Focus, UiKit.SF(2));

            float pad = UiKit.SF(18);
            RectangleF tile = new RectangleF(pad, pad, UiKit.SF(40), UiKit.SF(40));
            Color tileBg, tileFg;
            if (!Enabled) { tileBg = p.Surface; tileFg = p.TextDisabled; }
            else if (IsInternet) { tileBg = p.IconInternetBg; tileFg = p.IconInternetFg; }
            else { tileBg = p.IconLanBg; tileFg = p.IconLanFg; }
            UiKit.FillRound(g, tile, UiKit.SF(11), tileBg);
            RectangleF icon = new RectangleF(tile.X + UiKit.SF(9), tile.Y + UiKit.SF(9), UiKit.SF(22), UiKit.SF(22));
            if (IsInternet) UiKit.DrawWifi(g, icon, tileFg); else UiKit.DrawLan(g, icon, tileFg);

            bool badge = _isCurrent;
            float badgeW = 0f;
            if (badge)
            {
                string bt = "当前";
                float tw = UiKit.TextWidth(bt, UiKit.FontPill);
                float dot = UiKit.SF(6);
                badgeW = UiKit.SF(12) + dot + UiKit.SF(6) + tw + UiKit.SF(12);
                float bh = UiKit.SF(22);
                RectangleF br = new RectangleF(Width - pad - badgeW, pad, badgeW, bh);
                UiKit.FillRound(g, br, bh / 2f, p.SuccessSoft);
                UiKit.DrawDot(g, new PointF(br.X + UiKit.SF(12) + dot / 2f, br.Y + bh / 2f), dot / 2f, p.Success);
                UiKit.Text(g, bt, UiKit.FontPill, p.SuccessText,
                    new RectangleF(br.X + UiKit.SF(12) + dot + UiKit.SF(6), br.Y, tw + UiKit.SF(4), bh),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }

            float textX = pad + UiKit.SF(40) + UiKit.SF(12);
            float right = Width - pad - (badge ? badgeW + UiKit.SF(10) : 0f);
            float titleW = Math.Max(0f, right - textX);
            Color titleColor = Enabled ? p.TextPrimary : p.TextDisabled;
            Color subColor = Enabled ? p.TextSecondary : p.TextDisabled;
            Color detailColor = Enabled ? p.TextTertiary : p.TextDisabled;
            UiKit.Text(g, Text, UiKit.FontCardTitle, titleColor,
                new RectangleF(textX, pad - UiKit.SF(3), titleW, UiKit.SF(26)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            UiKit.Text(g, Subtitle, UiKit.FontCardSubtitle, subColor,
                new RectangleF(textX, pad + UiKit.SF(26), Math.Max(0f, Width - pad - textX), UiKit.SF(22)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            UiKit.Text(g, Detail, UiKit.FontCardDetail, detailColor,
                new RectangleF(textX, pad + UiKit.SF(54), Math.Max(0f, Width - pad - textX), UiKit.SF(20)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class StatusInfo
    {
        public string AdapterValue = "";
        public string AdapterSub = "";
        public string WifiValue = "";
        public string WifiSub = "";
        public string ModeValue = "";
        public bool ModeKnown;
        public bool ModeIsDhcp;
        public string IpValue = "";
        public string IpSub = "";
        public bool AdapterMissing;
    }

    internal sealed class StatusCard : ThemedBase
    {
        public StatusInfo Info = new StatusInfo();
        public readonly IconButton CaptureButton;

        public StatusCard()
        {
            Height = UiKit.S(86);
            AccessibleRole = AccessibleRole.StaticText;
            CaptureButton = new IconButton(UiIcon.Plus, false, "将当前 WiFi 写入库");
            CaptureButton.Height = UiKit.S(28);
            CaptureButton.Width = UiKit.S(28);
            Controls.Add(CaptureButton);
        }

        public void SetInfo(StatusInfo info)
        {
            Info = info ?? new StatusInfo();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (CaptureButton == null) return;
            float padX = UiKit.SF(18);
            float innerW = Width - 2f * padX;
            float x2 = padX + (float)(innerW * 0.45); // 当前 WiFi 列右边界
            CaptureButton.Bounds = new Rectangle((int)(x2 - UiKit.S(28) - UiKit.S(6)), UiKit.S(32), UiKit.S(28), UiKit.S(28));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            UiKit.FillRound(g, r, UiKit.SF(16), p.Surface);
            UiKit.StrokeRound(g, r, UiKit.SF(16), p.BorderCard, UiKit.SF(1));

            float padX = UiKit.SF(18), padY = UiKit.SF(14);
            double[] frac = new double[] { 0.21, 0.24, 0.17, 0.38 };
            float innerW = Width - 2f * padX;
            float[] x = new float[5];
            x[0] = padX;
            for (int i = 0; i < 4; i++) x[i + 1] = x[i] + (float)(innerW * frac[i]);

            using (var pen = new Pen(p.BorderCard, UiKit.SF(1)))
            {
                for (int i = 1; i < 4; i++)
                    g.DrawLine(pen, x[i], padY + UiKit.SF(2), x[i], Height - padY - UiKit.SF(2));
            }

            string[] caps = new string[] { "目标网卡", "当前 WiFi", "IPv4 模式", "IPv4 地址" };
            float valueY = padY + UiKit.SF(20);
            float subY = padY + UiKit.SF(44);
            for (int i = 0; i < 4; i++)
            {
                float cellX = x[i] + (i == 0 ? 0f : UiKit.SF(14));
                float cellRight = x[i + 1] - (i == 3 ? 0f : UiKit.SF(6));
                float cellW = Math.Max(0f, cellRight - cellX);
                UiKit.Text(g, caps[i], UiKit.FontCaption, p.TextTertiary,
                    new RectangleF(cellX, padY, cellW, UiKit.SF(18)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (i == 0)
                {
                    Color vc = Info.AdapterMissing ? p.DangerText : p.TextPrimary;
                    UiKit.Text(g, Info.AdapterValue, UiKit.FontBodyStrong, vc,
                        new RectangleF(cellX, valueY, cellW, UiKit.SF(24)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    UiKit.Text(g, Info.AdapterSub, UiKit.FontSmall, Info.AdapterMissing ? p.DangerText : p.TextCaption,
                        new RectangleF(cellX, subY, cellW, UiKit.SF(16)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
                else if (i == 1)
                {
                    UiKit.Text(g, Info.WifiValue, UiKit.FontBodyStrong, p.TextPrimary,
                        new RectangleF(cellX, valueY, Math.Max(0f, cellW - UiKit.SF(34)), UiKit.SF(24)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    UiKit.Text(g, Info.WifiSub, UiKit.FontSmall, p.TextCaption,
                        new RectangleF(cellX, subY, cellW, UiKit.SF(16)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
                else if (i == 2)
                {
                    if (Info.ModeKnown && !string.IsNullOrEmpty(Info.ModeValue))
                    {
                        float tw = UiKit.TextWidth(Info.ModeValue, UiKit.FontPill);
                        float bh = UiKit.SF(22);
                        float bw = Math.Min(cellW, tw + UiKit.SF(18));
                        RectangleF pr = new RectangleF(cellX, valueY + (UiKit.SF(24) - bh) / 2f, bw, bh);
                        if (Info.ModeIsDhcp) UiKit.FillRound(g, pr, bh / 2f, p.AccentSoft);
                        else UiKit.FillRound(g, pr, bh / 2f, p.ModeFill);
                        UiKit.Text(g, Info.ModeValue, UiKit.FontPill, Info.ModeIsDhcp ? p.Accent : p.TextPrimary,
                            new RectangleF(pr.X + UiKit.SF(4), pr.Y, pr.Width - UiKit.SF(8), pr.Height),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    }
                    else
                    {
                        UiKit.Text(g, "—", UiKit.FontBodyStrong, p.TextTertiary,
                            new RectangleF(cellX, valueY, cellW, UiKit.SF(24)),
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    }
                }
                else
                {
                    UiKit.Text(g, Info.IpValue, UiKit.FontBodyStrong, p.TextPrimary,
                        new RectangleF(cellX, valueY, cellW, UiKit.SF(24)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    UiKit.Text(g, Info.IpSub, UiKit.FontSmall, p.TextCaption,
                        new RectangleF(cellX, subY, cellW, UiKit.SF(16)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    internal sealed class SettingsCard : ThemedBase
    {
        public SelectBox InternetBox;
        public SelectBox LanBox;
        public SelectBox AdapterBox;
        public TextButton RefreshButton;
        public ToggleRow ConflictRow;

        public SettingsCard()
        {
            Height = UiKit.S(148);
        }

        private int PadX { get { return UiKit.S(16); } }
        private int PadY { get { return UiKit.S(14); } }
        private int LabelH { get { return UiKit.S(18); } }
        private int FieldGap { get { return UiKit.S(2); } }
        private int FieldH { get { return UiKit.S(34); } }
        private int RowGap { get { return UiKit.S(12); } }
        private int ColGap { get { return UiKit.S(16); } }

        private int ColW { get { return Math.Max(0, (ClientSize.Width - 2 * PadX - ColGap) / 2); } }
        private int Row1LabelY { get { return PadY; } }
        private int Row1FieldY { get { return PadY + LabelH + FieldGap; } }
        private int Row2LabelY { get { return Row1FieldY + FieldH + RowGap; } }
        private int Row2FieldY { get { return Row2LabelY + LabelH + FieldGap; } }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            ArrangeChildren();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ArrangeChildren();
            Invalidate();
        }

        public void ArrangeChildren()
        {
            int colW = ColW;
            int col2X = PadX + colW + ColGap;
            if (InternetBox != null) InternetBox.Bounds = new Rectangle(PadX, Row1FieldY, colW, FieldH);
            if (LanBox != null) LanBox.Bounds = new Rectangle(col2X, Row1FieldY, colW, FieldH);
            if (AdapterBox != null) AdapterBox.Bounds = new Rectangle(PadX, Row2FieldY, colW, FieldH);
            if (ConflictRow != null) ConflictRow.Bounds = new Rectangle(col2X, Row2LabelY, colW, LabelH + FieldGap + FieldH);
            if (RefreshButton != null)
            {
                int w = RefreshButton.PreferredWidth();
                RefreshButton.Bounds = new Rectangle(PadX + colW - w, Row2LabelY - UiKit.S(3), w, UiKit.S(22));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            UiKit.FillRound(g, r, UiKit.SF(16), p.Surface);
            UiKit.StrokeRound(g, r, UiKit.SF(16), p.BorderCard, UiKit.SF(1));
            int colW = ColW;
            int col2X = PadX + colW + ColGap;
            UiKit.Text(g, "上网 WiFi", UiKit.FontCaption, p.TextTertiary,
                new RectangleF(PadX, Row1LabelY, colW, LabelH),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            UiKit.Text(g, "局域网 WiFi", UiKit.FontCaption, p.TextTertiary,
                new RectangleF(col2X, Row1LabelY, colW, LabelH),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            UiKit.Text(g, "目标网卡", UiKit.FontCaption, p.TextTertiary,
                new RectangleF(PadX, Row2LabelY, colW, LabelH),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class LogCard : ThemedBase
    {
        public readonly TextBox Box;
        public readonly TextButton ClearButton;
        public readonly TextButton EditButton;
        public readonly TextButton HelpButton;

        public LogCard()
        {
            Box = new TextBox();
            Box.Multiline = true;
            Box.ReadOnly = true;
            Box.BorderStyle = BorderStyle.None;
            Box.WordWrap = true;
            Box.ScrollBars = ScrollBars.Vertical;
            Box.TabStop = false;
            Box.Font = UiKit.FontCode;
            Box.BackColor = ThemeManager.P.Surface;
            Box.ForeColor = ThemeManager.P.TextSecondary;
            Box.HandleCreated += delegate { NativeTheme.ApplyScrollTheme(Box.Handle, ThemeManager.IsDark); };

            ClearButton = new TextButton();
            ClearButton.OnCard = true;
            ClearButton.Kind = TextButtonStyle.Outline;
            ClearButton.Text = "清空日志";
            ClearButton.AccessibleName = "清空日志";
            ClearButton.Height = UiKit.S(28);

            EditButton = new TextButton();
            EditButton.OnCard = true;
            EditButton.Kind = TextButtonStyle.Outline;
            EditButton.Text = "管理 WiFi 库…";
            EditButton.AccessibleName = "管理 WiFi 库";
            EditButton.Height = UiKit.S(28);

            HelpButton = new TextButton();
            HelpButton.OnCard = true;
            HelpButton.Kind = TextButtonStyle.Ghost;
            HelpButton.Text = "帮助";
            HelpButton.AccessibleName = "帮助（F1）";
            HelpButton.Height = UiKit.S(28);

            Controls.Add(Box);
            Controls.Add(ClearButton);
            Controls.Add(EditButton);
            Controls.Add(HelpButton);
        }

        public void Append(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (Box.TextLength == 0) Box.Text = text;
            else Box.AppendText(text);
            Box.SelectionStart = Box.TextLength;
            Box.ScrollToCaret();
        }

        public void ApplyTheme()
        {
            Palette p = ThemeManager.P;
            Box.BackColor = p.Surface;
            Box.ForeColor = p.TextSecondary;
            if (Box.IsHandleCreated) NativeTheme.ApplyScrollTheme(Box.Handle, ThemeManager.IsDark);
            Invalidate(true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ArrangeChildren();
            Invalidate();
        }

        private void ArrangeChildren()
        {
            int padX = UiKit.S(16);
            int headerH = UiKit.S(40);
            int btnH = UiKit.S(28);
            int btnY = UiKit.S(6);
            int gap = UiKit.S(8);
            int helpW = HelpButton.PreferredWidth();
            HelpButton.Bounds = new Rectangle(ClientSize.Width - padX - helpW, btnY, helpW, btnH);
            int editW = EditButton.PreferredWidth();
            EditButton.Bounds = new Rectangle(HelpButton.Left - gap - editW, btnY, editW, btnH);
            int clearW = ClearButton.PreferredWidth();
            ClearButton.Bounds = new Rectangle(EditButton.Left - gap - clearW, btnY, clearW, btnH);
            int boxH = Math.Max(UiKit.S(20), ClientSize.Height - headerH - UiKit.S(12));
            Box.Bounds = new Rectangle(padX, headerH, Math.Max(0, ClientSize.Width - 2 * padX), boxH);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            RectangleF r = new RectangleF(UiKit.SF(0.5f), UiKit.SF(0.5f), Width - UiKit.SF(1), Height - UiKit.SF(1));
            UiKit.FillRound(g, r, UiKit.SF(16), p.Surface);
            UiKit.StrokeRound(g, r, UiKit.SF(16), p.BorderCard, UiKit.SF(1));
            UiKit.Text(g, "活动日志", UiKit.FontLabel, p.TextTertiary,
                new RectangleF(UiKit.SF(16), UiKit.SF(8), UiKit.SF(200), UiKit.SF(24)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}
