// IP + WiFi 一键切换 — 内置 WiFi 库管理窗口（DSH NEXT 风格自绘）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal sealed class EntryRow
    {
        public WifiEntry Entry;
        public bool IsLan;
        public bool Bound;
        public string Display;
        public string Detail;
    }

    internal sealed class EntryList : ThemedBase
    {
        private sealed class RenderItem
        {
            public bool IsHeader;
            public string Title;
            public EntryRow Row;
            public int RowIndex;
        }

        private readonly List<EntryRow> _rows = new List<EntryRow>();
        private readonly List<RenderItem> _items = new List<RenderItem>();
        private int _selected = -1;
        private int _hover = -1;
        private int _scrollY = 0;
        private const int RowH = 46;

        public event EventHandler SelectionChanged;

        public EntryList()
        {
            OnCard = true;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public int RowHeight { get { return UiKit.S(RowH); } }
        private int HeaderHeight { get { return UiKit.S(24); } }
        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int n = (value >= 0 && value < _rows.Count) ? value : -1;
                if (_selected != n)
                {
                    _selected = n;
                    EnsureVisible(_selected);
                    Invalidate();
                    EventHandler h = SelectionChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }
        public EntryRow SelectedRow { get { return _selected >= 0 && _selected < _rows.Count ? _rows[_selected] : null; } }
        public int Count { get { return _rows.Count; } }

        public void SetRows(List<EntryRow> rows)
        {
            _rows.Clear();
            if (rows != null) _rows.AddRange(rows);
            if (_selected >= _rows.Count) _selected = _rows.Count - 1;
            if (_selected < 0 && _rows.Count > 0) _selected = 0;
            RebuildItems();
            _scrollY = 0;
            EnsureVisible(_selected);
            Invalidate();
        }

        private void RebuildItems()
        {
            _items.Clear();
            bool hadInternet = false, hadLan = false;
            for (int i = 0; i < _rows.Count; i++)
            {
                EntryRow row = _rows[i];
                if (!row.IsLan && !hadInternet)
                {
                    _items.Add(new RenderItem { IsHeader = true, Title = "上网 WiFi（DHCP）" });
                    hadInternet = true;
                }
                else if (row.IsLan && !hadLan)
                {
                    _items.Add(new RenderItem { IsHeader = true, Title = "局域网 WiFi（静态 IP）" });
                    hadLan = true;
                }
                _items.Add(new RenderItem { Row = row, RowIndex = i });
            }
        }

        private int TotalHeight()
        {
            int h = 0;
            foreach (RenderItem it in _items) h += it.IsHeader ? HeaderHeight : RowHeight;
            return h + UiKit.S(6);
        }

        private void EnsureVisible(int index)
        {
            if (index < 0) { _scrollY = 0; return; }
            int y = 0, top = -1, bottom = -1;
            foreach (RenderItem it in _items)
            {
                int h = it.IsHeader ? HeaderHeight : RowHeight;
                if (!it.IsHeader && it.RowIndex == index) { top = y; bottom = y + h; break; }
                y += h;
            }
            if (top < 0) return;
            if (top < _scrollY) _scrollY = top;
            else if (bottom > _scrollY + ClientSize.Height) _scrollY = bottom - ClientSize.Height;
            _scrollY = Math.Max(0, Math.Min(_scrollY, Math.Max(0, TotalHeight() - ClientSize.Height)));
        }

        private int RowIndexAtY(int viewY)
        {
            int y = -_scrollY;
            foreach (RenderItem it in _items)
            {
                int h = it.IsHeader ? HeaderHeight : RowHeight;
                if (!it.IsHeader && viewY >= y && viewY < y + h) return it.RowIndex;
                y += h;
            }
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int idx = RowIndexAtY(e.Y);
            if (idx >= 0) SelectedIndex = idx;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = RowIndexAtY(e.Y);
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int maxScroll = Math.Max(0, TotalHeight() - ClientSize.Height);
            _scrollY = Math.Max(0, Math.Min(maxScroll, _scrollY + (e.Delta < 0 ? UiKit.S(60) : -UiKit.S(60))));
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Up || k == Keys.Down || k == Keys.PageUp || k == Keys.PageDown) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int delta = 0;
            if (e.KeyCode == Keys.Up) delta = -1;
            else if (e.KeyCode == Keys.Down) delta = 1;
            else if (e.KeyCode == Keys.PageUp) delta = -4;
            else if (e.KeyCode == Keys.PageDown) delta = 4;
            if (delta != 0 && _rows.Count > 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SelectedIndex = Math.Max(0, Math.Min(_rows.Count - 1, (_selected < 0 ? 0 : _selected) + delta));
                return;
            }
            if ((e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) && _selected >= 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnDeleteRequested(EventArgs.Empty);
            }
        }

        public event EventHandler DeleteRequested;
        private void OnDeleteRequested(EventArgs e)
        {
            EventHandler h = DeleteRequested;
            if (h != null) h(this, e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            EnsureVisible(_selected);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            if (_items.Count == 0)
            {
                UiKit.Text(g, "还没有条目", UiKit.FontBody, p.TextTertiary,
                    new RectangleF(0, 0, Width, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            int y = -_scrollY;
            foreach (RenderItem it in _items)
            {
                int h = it.IsHeader ? HeaderHeight : RowHeight;
                if (y + h < 0) { y += h; continue; }
                if (y > Height) break;
                if (it.IsHeader)
                {
                    UiKit.Text(g, it.Title, UiKit.FontCaption, p.TextTertiary,
                        new RectangleF(UiKit.SF(14), y + UiKit.SF(2), Width - UiKit.SF(28), h),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
                else
                {
                    EntryRow row = it.Row;
                    RectangleF r = new RectangleF(UiKit.SF(6), y + UiKit.SF(2), Width - UiKit.SF(12), h - UiKit.SF(4));
                    bool selected = (it.RowIndex == _selected);
                    UiKit.FillRound(g, r, UiKit.SF(10), selected ? p.SelectionFill : (it.RowIndex == _hover ? p.HoverOverlay : p.ModeFill));
                    if (selected) UiKit.StrokeRound(g, r, UiKit.SF(10), p.BorderSelected, UiKit.SF(1));
                    float tx = r.X + UiKit.SF(12);
                    float tw = r.Width - UiKit.SF(24);
                    UiKit.Text(g, row.Display, UiKit.FontBodyStrong, p.TextPrimary,
                        new RectangleF(tx, r.Y + UiKit.SF(3), tw, UiKit.SF(20)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    UiKit.Text(g, row.Detail, UiKit.FontSmall, p.TextTertiary,
                        new RectangleF(tx, r.Y + UiKit.SF(23), tw, UiKit.SF(16)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    if (row.Bound)
                    {
                        string badge = row.IsLan ? "②" : "①";
                        float bw = UiKit.SF(24), bh = UiKit.SF(20);
                        RectangleF br = new RectangleF(r.Right - bw - UiKit.SF(8), r.Y + UiKit.SF(5), bw, bh);
                        UiKit.FillRound(g, br, bh / 2f, p.SuccessSoft);
                        UiKit.Text(g, badge, UiKit.FontPill, p.SuccessText, br,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    }
                }
                y += h;
            }
        }
    }

    internal sealed class WifiLibraryForm : Form
    {
        private readonly string ConfigPath;
        private readonly string WifiLibPath;
        private readonly DateTime InitialMtime;
        private readonly List<WifiEntry> Internet = new List<WifiEntry>();
        private readonly List<WifiEntry> Lan = new List<WifiEntry>();
        private string Wifi1 = "", Wifi2 = "";
        private bool _editingNew = false;
        private bool _editingLan = false;
        private bool _passwordVisible = false;

        public bool Saved;
        public Settings ResultSettings;
        public bool AutoConfirmDelete = false; // 仅测试用：跳过确认弹窗

        private EntryList _list;
        private RoundTextBox _txtSsid, _txtPassword;
        private Ip4Box _ipBox, _maskBox;
        private Label _lblSsid, _lblPassword, _lblIp, _lblMask, _lblError, _lblHint;
        private TextButton _btnSaveEntry, _btnDelete, _btnBind1, _btnBind2;
        private IconButton _btnShowPass;
        private IconButton _copySsid, _clearSsid, _copyPass, _clearPass, _copyIp, _clearIp, _copyMask, _clearMask;
        private ToolTip _tip;
        private TextButton _btnAddInternet, _btnAddLan, _btnImport, _btnExport, _btnCancel, _btnDone;
        private Label _lblInternetCount;
        private bool _loading = true;
        private bool _suppressSelection = false;

        public WifiLibraryForm(Settings settings, string configPath, string wifiLibPath)
        {
            UiKit.Initialize();
            ConfigPath = configPath;
            WifiLibPath = wifiLibPath;
            InitialMtime = ConfigStore.LibraryMtime(wifiLibPath);
            Wifi1 = settings.Wifi1 ?? "";
            Wifi2 = settings.Wifi2 ?? "";
            foreach (WifiEntry e in settings.Internet.Values) Internet.Add(ConfigStore.CloneEntry(e, "上网"));
            foreach (WifiEntry e in settings.Lan.Values) Lan.Add(ConfigStore.CloneEntry(e, "局域网"));

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Font = UiKit.FontBody;
            BackColor = ThemeManager.P.Back;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            ClientSize = new Size(UiKit.S(900), UiKit.S(580));
            try
            {
                Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) Icon = ic;
            }
            catch { }

            BuildUi();
            RefreshList();
            _loading = false;
            LoadSelectedIntoEditor();
            ApplyTheme();
        }

        private void BuildUi()
        {
            _btnAddInternet = NewButton("新增上网 WiFi", TextButtonStyle.Outline);
            _btnAddLan = NewButton("新增局域网 WiFi", TextButtonStyle.Outline);
            _btnImport = NewButton("导入…", TextButtonStyle.Ghost);
            _btnExport = NewButton("导出备份…", TextButtonStyle.Ghost);
            _btnAddInternet.Click += BtnAddInternet_Click;
            _btnAddLan.Click += BtnAddLan_Click;
            _btnImport.Click += BtnImport_Click;
            _btnExport.Click += BtnExport_Click;
            Controls.Add(_btnAddInternet);
            Controls.Add(_btnAddLan);
            Controls.Add(_btnImport);
            Controls.Add(_btnExport);

            _lblInternetCount = NewLabel("", UiKit.FontBodyStrong);
            Controls.Add(_lblInternetCount);

            _list = new EntryList();
            _list.SelectionChanged += List_SelectionChanged;
            _list.DeleteRequested += delegate { BtnDelete_Click(this, EventArgs.Empty); };
            Controls.Add(_list);

            _lblSsid = NewLabel("WiFi 名字 (SSID)", UiKit.FontLabel);
            _lblPassword = NewLabel("密码", UiKit.FontLabel);
            _lblIp = NewLabel("静态 IP", UiKit.FontLabel);
            _lblMask = NewLabel("子网掩码", UiKit.FontLabel);
            Controls.Add(_lblSsid);
            Controls.Add(_lblPassword);
            Controls.Add(_lblIp);
            Controls.Add(_lblMask);

            _txtSsid = NewTextBox();
            _txtPassword = NewTextBox();
            _txtPassword.PasswordChar = '\u2022';
            _ipBox = new Ip4Box();
            _maskBox = new Ip4Box();
            _txtSsid.TextChanged += Field_Changed;
            _txtPassword.TextChanged += Field_Changed;
            _ipBox.ValueChanged += Field_Changed;
            _maskBox.ValueChanged += Field_Changed;
            Controls.Add(_txtSsid);
            Controls.Add(_txtPassword);
            Controls.Add(_ipBox);
            Controls.Add(_maskBox);

            _tip = new ToolTip();
            _copySsid = NewIconButton(UiIcon.Copy, "复制 WiFi 名字");
            _clearSsid = NewIconButton(UiIcon.Trash, "清空 WiFi 名字");
            _copyPass = NewIconButton(UiIcon.Copy, "复制密码");
            _clearPass = NewIconButton(UiIcon.Trash, "清空密码");
            _copyIp = NewIconButton(UiIcon.Copy, "复制 IP");
            _clearIp = NewIconButton(UiIcon.Trash, "清空 IP");
            _copyMask = NewIconButton(UiIcon.Copy, "复制掩码");
            _clearMask = NewIconButton(UiIcon.Trash, "清空掩码");
            _copySsid.Click += delegate { CopyText(_txtSsid.Text); };
            _clearSsid.Click += delegate { _txtSsid.Text = ""; _txtSsid.Focus(); };
            _copyPass.Click += delegate { CopyText(_txtPassword.Text); };
            _clearPass.Click += delegate { _txtPassword.Text = ""; _txtPassword.Focus(); };
            _copyIp.Click += delegate { CopyText(_ipBox.Value); };
            _clearIp.Click += delegate { _ipBox.Clear(); _ipBox.FocusSegment(0); };
            _copyMask.Click += delegate { CopyText(_maskBox.Value); };
            _clearMask.Click += delegate { _maskBox.Clear(); _maskBox.FocusSegment(0); };
            Controls.Add(_copySsid); Controls.Add(_clearSsid);
            Controls.Add(_copyPass); Controls.Add(_clearPass);
            Controls.Add(_copyIp); Controls.Add(_clearIp);
            Controls.Add(_copyMask); Controls.Add(_clearMask);

            _btnShowPass = NewIconButton(UiIcon.Eye, "显示密码");
            _btnShowPass.Click += delegate
            {
                _passwordVisible = !_passwordVisible;
                _txtPassword.PasswordChar = _passwordVisible ? '\0' : '\u2022';
                _btnShowPass.Icon = _passwordVisible ? UiIcon.EyeOff : UiIcon.Eye;
                _btnShowPass.AccessibleName = _passwordVisible ? "隐藏密码" : "显示密码";
                _tip.SetToolTip(_btnShowPass, _passwordVisible ? "隐藏密码" : "显示密码");
            };
            Controls.Add(_btnShowPass);

            _lblError = NewLabel("", UiKit.FontSmall);
            Controls.Add(_lblError);

            _btnSaveEntry = NewButton("保存条目", TextButtonStyle.Outline);
            _btnDelete = NewButton("删除选中", TextButtonStyle.Danger);
            _btnBind1 = NewButton("设为 ① 上网", TextButtonStyle.Ghost);
            _btnBind2 = NewButton("设为 ② 局域网", TextButtonStyle.Ghost);
            _btnSaveEntry.OnCard = _btnDelete.OnCard = _btnBind1.OnCard = _btnBind2.OnCard = true;
            _btnSaveEntry.Click += BtnSaveEntry_Click;
            _btnDelete.Click += BtnDelete_Click;
            _btnBind1.Click += BtnBind1_Click;
            _btnBind2.Click += BtnBind2_Click;
            Controls.Add(_btnSaveEntry);
            Controls.Add(_btnDelete);
            Controls.Add(_btnBind1);
            Controls.Add(_btnBind2);

            _lblHint = NewLabel("明文保存，请勿外发", UiKit.FontSmall);
            Controls.Add(_lblHint);

            _btnCancel = NewButton("取消", TextButtonStyle.Outline);
            _btnDone = NewButton("完成（保存并关闭）", TextButtonStyle.Primary);
            _btnCancel.Click += delegate { Close(); };
            _btnDone.Click += BtnDone_Click;
            Controls.Add(_btnCancel);
            Controls.Add(_btnDone);

            LayoutChildren();
        }

        private TextButton NewButton(string text, TextButtonStyle style)
        {
            var b = new TextButton();
            b.Text = text;
            b.Kind = style;
            b.AccessibleName = text;
            b.Height = UiKit.S(28);
            return b;
        }

        private IconButton NewIconButton(UiIcon icon, string tip)
        {
            var b = new IconButton(icon, false, tip);
            b.Height = UiKit.S(30);
            b.Width = UiKit.S(30);
            if (_tip != null) _tip.SetToolTip(b, tip);
            return b;
        }

        private void CopyText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { Clipboard.SetText(text); } catch { }
        }

        private Label NewLabel(string text, Font font)
        {
            var l = new Label();
            l.Text = text;
            l.Font = font;
            l.AutoSize = false;
            l.BackColor = Color.Transparent;
            return l;
        }

        private RoundTextBox NewTextBox()
        {
            var t = new RoundTextBox();
            t.Height = UiKit.S(34);
            return t;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeTheme.ApplyTitleBar(Handle, ThemeManager.IsDark);
        }

        private void LayoutChildren()
        {
            if (_list == null || _btnDone == null) return;
            int pad = UiKit.S(24);
            int gap = UiKit.S(16);
            int w = ClientSize.Width;
            int btnH = UiKit.S(28);
            int toolY = UiKit.S(62);
            _btnAddInternet.Bounds = new Rectangle(pad, toolY, UiKit.S(132), btnH);
            _btnAddLan.Bounds = new Rectangle(_btnAddInternet.Right + UiKit.S(8), toolY, UiKit.S(142), btnH);
            _btnExport.Bounds = new Rectangle(w - pad - UiKit.S(96), toolY, UiKit.S(96), btnH);
            _btnImport.Bounds = new Rectangle(_btnExport.Left - UiKit.S(8) - UiKit.S(72), toolY, UiKit.S(72), btnH);

            int bodyY = UiKit.S(106);
            int footerH = UiKit.S(48);
            int bodyH = Math.Max(UiKit.S(120), ClientSize.Height - bodyY - footerH - UiKit.S(16));
            int leftW = Math.Max(UiKit.S(240), (w - pad * 2 - gap) * 48 / 100);
            int rightX = pad + leftW + gap;
            int rightW = w - pad - rightX;

            _lblInternetCount.Bounds = new Rectangle(pad + UiKit.S(16), bodyY + UiKit.S(12), leftW - UiKit.S(32), UiKit.S(22));
            int listTop = bodyY + UiKit.S(38);
            _list.Bounds = new Rectangle(pad + UiKit.S(12), listTop, leftW - UiKit.S(24), bodyH - UiKit.S(50));

            int formY = bodyY + UiKit.S(44);
            int fieldX = rightX + UiKit.S(16);
            int formW = rightW - UiKit.S(32);
            int labelH = UiKit.S(18);
            int fh = UiKit.S(30);
            int fgap = UiKit.S(8);
            // 右侧操作列：密码行「眼睛」在「复制」正上方，同列不重叠
            int rbW = UiKit.S(30), rbGap = UiKit.S(6);
            int fieldW = Math.Max(UiKit.S(100), formW - rbW * 2 - rbGap - UiKit.S(6));
            int rbX = fieldX + formW - rbW * 2 - rbGap;

            _lblSsid.Bounds = new Rectangle(fieldX, formY, formW, labelH);
            _txtSsid.Bounds = new Rectangle(fieldX, formY + labelH + UiKit.S(2), fieldW, fh);
            _copySsid.Bounds = new Rectangle(rbX, formY + labelH + UiKit.S(2), rbW, UiKit.S(30));
            _clearSsid.Bounds = new Rectangle(rbX + rbW + rbGap, formY + labelH + UiKit.S(2), rbW, UiKit.S(30));
            int y = _txtSsid.Bottom + fgap;

            _lblPassword.Bounds = new Rectangle(fieldX, y, formW, labelH);
            _txtPassword.Bounds = new Rectangle(fieldX, y + labelH + UiKit.S(2), fieldW, fh);
            _btnShowPass.Bounds = new Rectangle(rbX, y + labelH + UiKit.S(2), rbW, UiKit.S(30));
            _copyPass.Bounds = new Rectangle(rbX, _btnShowPass.Bottom + UiKit.S(4), rbW, UiKit.S(30));
            _clearPass.Bounds = new Rectangle(rbX + rbW + rbGap, _btnShowPass.Bottom + UiKit.S(4), rbW, UiKit.S(30));
            y = Math.Max(_txtPassword.Bottom, _copyPass.Bottom) + fgap;

            if (_editingLan)
            {
                _lblIp.Bounds = new Rectangle(fieldX, y, formW, labelH);
                _ipBox.Bounds = new Rectangle(fieldX, y + labelH + UiKit.S(2), fieldW, fh);
                _copyIp.Bounds = new Rectangle(rbX, y + labelH + UiKit.S(2), rbW, UiKit.S(30));
                _clearIp.Bounds = new Rectangle(rbX + rbW + rbGap, y + labelH + UiKit.S(2), rbW, UiKit.S(30));
                y = _ipBox.Bottom + fgap;

                _lblMask.Bounds = new Rectangle(fieldX, y, formW, labelH);
                _maskBox.Bounds = new Rectangle(fieldX, y + labelH + UiKit.S(2), fieldW, fh);
                _copyMask.Bounds = new Rectangle(rbX, y + labelH + UiKit.S(2), rbW, UiKit.S(30));
                _clearMask.Bounds = new Rectangle(rbX + rbW + rbGap, y + labelH + UiKit.S(2), rbW, UiKit.S(30));
                y = _maskBox.Bottom + UiKit.S(6);
            }
            else y += UiKit.S(10);

            _lblError.Bounds = new Rectangle(fieldX, y, formW, UiKit.S(30));
            y += UiKit.S(34);

            int btnW = (formW - UiKit.S(16)) / 3;
            int bindW = Math.Max(btnW, UiKit.S(132));
            _btnSaveEntry.Bounds = new Rectangle(fieldX, y, btnW, btnH);
            _btnDelete.Bounds = new Rectangle(fieldX + btnW + UiKit.S(8), y, btnW, btnH);
            _btnBind1.Bounds = new Rectangle(fieldX, y + btnH + UiKit.S(8), bindW, btnH);
            _btnBind2.Bounds = new Rectangle(fieldX, y + btnH + UiKit.S(8), bindW, btnH);

            int footerY = ClientSize.Height - UiKit.S(16) - UiKit.S(34);
            _lblHint.Bounds = new Rectangle(pad, footerY + UiKit.S(4), Math.Max(0, w - pad * 2 - UiKit.S(280)), UiKit.S(28));
            _btnDone.Bounds = new Rectangle(w - pad - UiKit.S(160), footerY + UiKit.S(2), UiKit.S(160), UiKit.S(32));
            _btnCancel.Bounds = new Rectangle(_btnDone.Left - UiKit.S(8) - UiKit.S(80), footerY + UiKit.S(2), UiKit.S(80), UiKit.S(32));

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_lblInternetCount == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(p.Back);

            int pad = UiKit.S(24);
            UiKit.Text(g, "管理 WiFi 库", UiKit.FontTitle, p.TextPrimary,
                new RectangleF(pad, UiKit.S(12), ClientSize.Width - pad * 2, UiKit.S(28)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            UiKit.Text(g, "管理上网 / 局域网 WiFi 与 ① / ② 绑定",
                UiKit.FontSubtitle, p.TextTertiary,
                new RectangleF(pad, UiKit.S(38), ClientSize.Width - pad * 2, UiKit.S(20)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            int gap = UiKit.S(16);
            int bodyY = UiKit.S(106);
            int footerH = UiKit.S(48);
            int bodyH = Math.Max(UiKit.S(120), ClientSize.Height - bodyY - footerH - UiKit.S(16));
            int leftW = Math.Max(UiKit.S(240), (ClientSize.Width - pad * 2 - gap) * 48 / 100);
            int rightX = pad + leftW + gap;
            int rightW = ClientSize.Width - pad - rightX;

            UiKit.FillRound(g, new RectangleF(pad + UiKit.SF(0.5f), bodyY + UiKit.SF(0.5f), leftW - UiKit.SF(1), bodyH - UiKit.SF(1)), UiKit.SF(16), p.Surface);
            UiKit.StrokeRound(g, new RectangleF(pad + UiKit.SF(0.5f), bodyY + UiKit.SF(0.5f), leftW - UiKit.SF(1), bodyH - UiKit.SF(1)), UiKit.SF(16), p.BorderCard, UiKit.SF(1));
            UiKit.FillRound(g, new RectangleF(rightX + UiKit.SF(0.5f), bodyY + UiKit.SF(0.5f), rightW - UiKit.SF(1), bodyH - UiKit.SF(1)), UiKit.SF(16), p.Surface);
            UiKit.StrokeRound(g, new RectangleF(rightX + UiKit.SF(0.5f), bodyY + UiKit.SF(0.5f), rightW - UiKit.SF(1), bodyH - UiKit.SF(1)), UiKit.SF(16), p.BorderCard, UiKit.SF(1));

            UiKit.Text(g, "编辑条目", UiKit.FontBodyStrong, p.TextPrimary,
                new RectangleF(rightX + UiKit.SF(16), bodyY + UiKit.SF(14), rightW - UiKit.SF(32), UiKit.SF(22)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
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
        }

        public void ApplyTheme()
        {
            Palette p = ThemeManager.P;
            BackColor = p.Back;
            _txtSsid.ApplyTheme();
            _txtPassword.ApplyTheme();
            _ipBox.ApplyTheme();
            _maskBox.ApplyTheme();
            if (_tip != null) _tip.BackColor = p.PopupFill;
            foreach (Control c in Controls)
            {
                if (c is Label) c.ForeColor = p.TextSecondary;
                c.Invalidate();
            }
            _lblError.ForeColor = p.DangerText;
            _lblHint.ForeColor = p.TextTertiary;
            _lblInternetCount.ForeColor = p.TextPrimary;
            NativeTheme.ApplyTitleBar(IsHandleCreated ? Handle : IntPtr.Zero, ThemeManager.IsDark);
            Invalidate(true);
        }

        // ---------- 列表与表单 ----------

        private void RefreshList()
        {
            var rows = new List<EntryRow>();
            foreach (WifiEntry e in Internet)
                rows.Add(new EntryRow { Entry = e, IsLan = false, Bound = string.Equals(Wifi1, e.Ssid, StringComparison.OrdinalIgnoreCase),
                    Display = e.Ssid, Detail = "密码 " + MaskPassword(e.Password) });
            foreach (WifiEntry e in Lan)
                rows.Add(new EntryRow { Entry = e, IsLan = true, Bound = string.Equals(Wifi2, e.Ssid, StringComparison.OrdinalIgnoreCase),
                    Display = e.Ssid, Detail = e.Ip + " / " + e.Mask + "  ·  密码 " + MaskPassword(e.Password) });
            _list.SetRows(rows);
            UpdateCountLabels();
        }

        private static string MaskPassword(string pw)
        {
            if (string.IsNullOrEmpty(pw)) return "(空)";
            return new string('\u2022', Math.Min(12, pw.Length));
        }

        private void UpdateCountLabels()
        {
            _lblInternetCount.Text = "WiFi 库  ·  上网 " + Internet.Count + " 条 / 局域网 " + Lan.Count + " 条";
        }

        private void List_SelectionChanged(object sender, EventArgs e)
        {
            if (_loading || _suppressSelection) return;
            _editingNew = false;
            LoadSelectedIntoEditor();
        }

        private void LoadSelectedIntoEditor()
        {
            EntryRow row = _list.SelectedRow;
            bool lan = row != null && row.IsLan;
            WifiEntry e = row == null ? null : row.Entry;
            _editingLan = lan;
            _lblIp.Visible = _ipBox.Visible = _lblMask.Visible = _maskBox.Visible = lan;
            _copyIp.Visible = _clearIp.Visible = _copyMask.Visible = _clearMask.Visible = lan;
            LayoutChildren();
            _btnBind1.Visible = row != null && !lan;
            _btnBind2.Visible = row != null && lan;
            _btnBind1.Enabled = _btnBind1.Visible;
            _btnBind2.Enabled = _btnBind2.Visible;
            _btnDelete.Enabled = row != null;
            _txtSsid.Text = e == null ? "" : e.Ssid;
            _txtPassword.Text = e == null ? "" : e.Password;
            _ipBox.SetValue(e == null || !lan ? "" : e.Ip);
            _maskBox.SetValue(e == null || !lan ? "" : e.Mask);
            _btnSaveEntry.Text = _editingNew ? "添加条目" : "保存条目";
            ValidateFields();
        }

        private void Field_Changed(object sender, EventArgs e)
        {
            if (_loading) return;
            ValidateFields();
        }

        private string CurrentError()
        {
            string ssid = _txtSsid.Text.Trim();
            string pw = _txtPassword.Text.Trim();
            if (ssid.Length == 0) return "请填写 WiFi 名字 (SSID)";
            if (ssid.IndexOf('|') >= 0) return "WiFi 名字不能包含「|」";
            if (pw.IndexOf('|') >= 0) return "密码不能包含「|」";
            IList<WifiEntry> list = _editingLan ? (IList<WifiEntry>)Lan : Internet;
            int selected = _list.SelectedIndex;
            int currentIndex = (!_editingNew && _list.SelectedRow != null && _list.SelectedRow.IsLan == _editingLan)
                ? (selected - (_editingLan ? Internet.Count : 0)) : -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (i == currentIndex) continue;
                if (string.Equals(list[i].Ssid, ssid, StringComparison.Ordinal))
                    return "同类别中已有同名 WiFi：" + ssid;
            }
            if (_editingLan)
            {
                string ipErr = _ipBox.Error;
                if (ipErr != null) return ipErr;
                string maskErr = _maskBox.Error;
                if (maskErr != null) return maskErr;
                try { ConfigStore.ValidateEntry(new WifiEntry { Ssid = ssid, Password = pw, Ip = _ipBox.Value, Mask = _maskBox.Value, Category = "局域网" }); }
                catch (Exception ex) { return ex.Message; }
            }
            return null;
        }

        private bool ValidateFields()
        {
            string err = CurrentError();
            _lblError.Text = err ?? "";
            _lblError.ForeColor = ThemeManager.P.DangerText;
            _btnSaveEntry.Enabled = err == null;
            return err == null;
        }

        private void BtnAddInternet_Click(object sender, EventArgs e) { StartNewEntry(false); }
        private void BtnAddLan_Click(object sender, EventArgs e) { StartNewEntry(true); }

        private void StartNewEntry(bool lan)
        {
            _editingNew = true;
            _editingLan = lan;
            _suppressSelection = true;
            try { _list.SelectedIndex = -1; }
            finally { _suppressSelection = false; }
            _lblIp.Visible = _ipBox.Visible = _lblMask.Visible = _maskBox.Visible = lan;
            _copyIp.Visible = _clearIp.Visible = _copyMask.Visible = _clearMask.Visible = lan;
            LayoutChildren();
            _btnBind1.Visible = false;
            _btnBind2.Visible = false;
            _btnDelete.Enabled = false;
            _txtSsid.Text = "";
            _txtPassword.Text = "";
            _ipBox.SetValue(lan ? "192.168.0.64" : "");
            _maskBox.SetValue(lan ? "255.255.255.0" : "");
            _btnSaveEntry.Text = "添加条目";
            _txtSsid.Focus();
            ValidateFields();
        }

        private void BtnSaveEntry_Click(object sender, EventArgs e)
        {
            if (!ValidateFields()) return;
            WifiEntry entry = new WifiEntry
            {
                Ssid = _txtSsid.Text.Trim(),
                Password = _txtPassword.Text.Trim(),
                Ip = _ipBox.Value,
                Mask = _maskBox.Value,
                Category = _editingLan ? "局域网" : "上网"
            };
            IList<WifiEntry> list = _editingLan ? (IList<WifiEntry>)Lan : Internet;
            int idx = -1;
            if (!_editingNew && _list.SelectedRow != null && _list.SelectedRow.IsLan == _editingLan)
                idx = _list.SelectedIndex - (_editingLan ? Internet.Count : 0);
            if (idx >= 0 && idx < list.Count)
            {
                string oldSsid = list[idx].Ssid;
                list[idx] = entry;
                if (!_editingLan && string.Equals(Wifi1, oldSsid, StringComparison.OrdinalIgnoreCase)) Wifi1 = entry.Ssid;
                if (_editingLan && string.Equals(Wifi2, oldSsid, StringComparison.OrdinalIgnoreCase)) Wifi2 = entry.Ssid;
            }
            else
            {
                list.Add(entry);
            }
            _editingNew = false;
            RefreshList();
            int newIndex = (_editingLan ? Internet.Count : 0) + (idx >= 0 ? idx : list.Count - 1);
            _list.SelectedIndex = newIndex;
            LoadSelectedIntoEditor();
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            EntryRow row = _list.SelectedRow;
            if (row == null) return;
            if (!AutoConfirmDelete)
            {
                using (var confirm = new DangerConfirmForm("将永久删除 WiFi「" + row.Entry.Ssid + "」及其绑定设置，无法撤销。", "删除"))
                {
                    if (confirm.ShowDialog(this) != DialogResult.Yes) return;
                }
            }
            IList<WifiEntry> list = row.IsLan ? (IList<WifiEntry>)Lan : Internet;
            int listIndex = _list.SelectedIndex - (row.IsLan ? Internet.Count : 0);
            if (listIndex < 0 || listIndex >= list.Count) return;
            list.RemoveAt(listIndex);
            if (!row.IsLan && string.Equals(Wifi1, row.Entry.Ssid, StringComparison.OrdinalIgnoreCase)) Wifi1 = "";
            if (row.IsLan && string.Equals(Wifi2, row.Entry.Ssid, StringComparison.OrdinalIgnoreCase)) Wifi2 = "";
            RefreshList();
            LoadSelectedIntoEditor();
        }

        private void BtnBind1_Click(object sender, EventArgs e)
        {
            EntryRow row = _list.SelectedRow;
            if (row == null || row.IsLan) return;
            Wifi1 = row.Entry.Ssid;
            RefreshList();
        }

        private void BtnBind2_Click(object sender, EventArgs e)
        {
            EntryRow row = _list.SelectedRow;
            if (row == null || !row.IsLan) return;
            Wifi2 = row.Entry.Ssid;
            RefreshList();
        }

        // ---------- 导入 / 导出 / 保存 ----------

        private void BtnExport_Click(object sender, EventArgs e)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "导出 WiFi 库备份";
                dlg.Filter = "INI 文件 (*.ini)|*.ini|所有文件 (*.*)|*.*";
                dlg.FileName = "wifi-library-backup-" + stamp + ".ini";
                dlg.InitialDirectory = Path.GetDirectoryName(WifiLibPath);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ConfigStore.SaveLibrary(dlg.FileName, Internet, Lan);
                    MessageBox.Show(this, "已导出备份：" + dlg.FileName, "导出 WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, "导出失败：" + ex.Message, "导出 WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void BtnImport_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "从文件导入 WiFi 库";
                dlg.Filter = "INI 文件 (*.ini)|*.ini|所有文件 (*.*)|*.*";
                dlg.InitialDirectory = Path.GetDirectoryName(WifiLibPath);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Settings imported = new Settings();
                    ConfigStore.ReadLibrary(imported, dlg.FileName);
                    if (MessageBox.Show(this,
                        "已读取 " + imported.Internet.Count + " 条上网 WiFi、" + imported.Lan.Count + " 条局域网 WiFi。\r\n\r\n替换当前列表？",
                        "导入 WiFi 库", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    Internet.Clear(); Lan.Clear();
                    foreach (WifiEntry en in imported.Internet.Values) Internet.Add(ConfigStore.CloneEntry(en, "上网"));
                    foreach (WifiEntry en in imported.Lan.Values) Lan.Add(ConfigStore.CloneEntry(en, "局域网"));
                    if (!Internet.Exists(delegate(WifiEntry x) { return x.Ssid == Wifi1; })) Wifi1 = "";
                    if (!Lan.Exists(delegate(WifiEntry x) { return x.Ssid == Wifi2; })) Wifi2 = "";
                    _editingNew = false;
                    _list.SelectedIndex = -1;
                    RefreshList();
                    LoadSelectedIntoEditor();
                }
                catch (Exception ex) { MessageBox.Show(this, "导入失败：" + ex.Message, "导入 WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void BtnDone_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(CurrentError()) && _editingNew)
            {
                MessageBox.Show(this, "当前正在添加的新条目尚未通过校验：" + CurrentError(), "WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DateTime currentMtime = ConfigStore.LibraryMtime(WifiLibPath);
            if (currentMtime != InitialMtime)
            {
                DialogResult r = MessageBox.Show(this,
                    "wifi-library.ini 在打开后被外部修改了。\r\n\r\n「是」= 用本窗口内容覆盖；「否」= 重新加载外部内容；「取消」= 返回继续编辑。",
                    "文件已被外部修改", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.No)
                {
                    try
                    {
                        Settings fresh = ConfigStore.Read(ConfigPath, WifiLibPath);
                        Internet.Clear(); Lan.Clear();
                        foreach (WifiEntry en in fresh.Internet.Values) Internet.Add(ConfigStore.CloneEntry(en, "上网"));
                        foreach (WifiEntry en in fresh.Lan.Values) Lan.Add(ConfigStore.CloneEntry(en, "局域网"));
                        Wifi1 = fresh.Wifi1; Wifi2 = fresh.Wifi2;
                        RefreshList();
                        LoadSelectedIntoEditor();
                        return;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "重新加载失败：" + ex.Message, "WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
            }
            try
            {
                string dup = FindDuplicateLanAddress();
                if (dup != null)
                {
                    MessageBox.Show(this, "局域网 IP 重复：" + dup, "WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ConfigStore.SaveLibrary(WifiLibPath, Internet, Lan);
                Settings result = ConfigStore.ReadConfigOnly(ConfigPath);
                result.Wifi1 = Wifi1;
                result.Wifi2 = Wifi2;
                ConfigStore.Save(ConfigPath, result);
                ResultSettings = result;
                Saved = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存失败：" + ex.Message, "WiFi 库", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string FindDuplicateLanAddress()
        {
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (WifiEntry e in Lan)
            {
                string key = (e.Ip ?? "").Trim() + "/" + (e.Mask ?? "").Trim();
                if (!seen.Add(key)) return key.Replace('/', ' ');
            }
            return null;
        }
    }
}
