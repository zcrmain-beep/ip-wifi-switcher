// IP + WiFi 一键切换 — 四段 IPv4 输入控件（自动跳段、粘贴拆分、0–255 校验）
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal sealed class Ip4Box : ThemedBase
    {
        private readonly TextBox[] _boxes = new TextBox[4];
        private readonly bool[] _invalid = new bool[4];
        private bool _loading = true;

        public event EventHandler ValueChanged;

        public Ip4Box()
        {
            OnCard = true;
            for (int i = 0; i < 4; i++)
            {
                TextBox b = new TextBox();
                b.BorderStyle = BorderStyle.None;
                b.MaxLength = 3;
                b.TextAlign = HorizontalAlignment.Center;
                b.Font = UiKit.FontBody;
                int idx = i;
                b.TextChanged += delegate(object s, EventArgs e) { OnSegmentChanged(idx); };
                b.KeyPress += delegate(object s, KeyPressEventArgs e) { OnSegmentKeyPress(idx, e); };
                b.KeyDown += delegate(object s, KeyEventArgs e) { OnSegmentKeyDown(idx, e); };
                b.Enter += delegate(object s, EventArgs e) { b.SelectAll(); };
                b.Enter += delegate(object s, EventArgs e) { Invalidate(); };
                b.Leave += delegate(object s, EventArgs e) { Invalidate(); };
                _boxes[i] = b;
                Controls.Add(b);
            }
            _loading = false;
        }

        private int DotW { get { return UiKit.S(12); } }
        private int BoxW { get { return Math.Max(UiKit.S(28), (Width - DotW * 3) / 4); } }
        private int BoxH { get { return Math.Max(UiKit.S(20), Height - UiKit.S(4)); } }

        private Rectangle SegmentRect(int i)
        {
            return new Rectangle(i * (BoxW + DotW), UiKit.S(2), BoxW, BoxH);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            for (int i = 0; i < 4; i++)
            {
                Rectangle r = SegmentRect(i);
                int pad = UiKit.S(3);
                _boxes[i].Bounds = new Rectangle(r.X + pad, r.Y + pad, Math.Max(0, r.Width - pad * 2), Math.Max(0, r.Height - pad * 2));
                ApplyRegion(_boxes[i]);
            }
            Invalidate();
        }

        // 内层 TextBox 是矩形窗口，按圆角路径裁剪区域，避免“外圆内方”
        private void ApplyRegion(TextBox box)
        {
            if (!box.IsHandleCreated) return;
            int rad = UiKit.S(6);
            using (GraphicsPath path = UiKit.RoundRect(new RectangleF(0, 0, box.Width, box.Height), rad))
            {
                Region old = box.Region;
                box.Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            foreach (TextBox b in _boxes)
            {
                if (!b.IsHandleCreated) b.CreateControl();
                ApplyRegion(b);
            }
        }

        public string Value
        {
            get { return _boxes[0].Text + "." + _boxes[1].Text + "." + _boxes[2].Text + "." + _boxes[3].Text; }
        }

        public bool IsComplete
        {
            get
            {
                for (int i = 0; i < 4; i++)
                {
                    int v;
                    if (!TryParseSegment(_boxes[i].Text, out v) || v < 0 || v > 255) return false;
                }
                return true;
            }
        }

        // 返回简短错误提示；null 表示合法
        public string Error
        {
            get
            {
                bool anyDigit = false;
                for (int i = 0; i < 4; i++)
                {
                    string t = _boxes[i].Text;
                    if (t.Length == 0) continue;
                    anyDigit = true;
                    int v;
                    if (!TryParseSegment(t, out v) || v < 0 || v > 255) return "0–255";
                }
                if (!IsComplete) return anyDigit || !string.IsNullOrEmpty(Value.Replace(".", "")) ? "请填完整" : null;
                return null;
            }
        }

        private static bool TryParseSegment(string text, out int value)
        {
            value = -1;
            if (string.IsNullOrEmpty(text) || text.Length > 3) return false;
            foreach (char ch in text) if (ch < '0' || ch > '9') return false;
            return int.TryParse(text, out value);
        }

        public void SetValue(string ip)
        {
            _loading = true;
            try
            {
                Clear();
                if (string.IsNullOrEmpty(ip)) return;
                string[] parts;
                if (ip.IndexOf('.') >= 0) parts = ip.Split('.');
                else
                {
                    string digits = "";
                    foreach (char ch in ip) if (ch >= '0' && ch <= '9') digits += ch;
                    parts = new string[4];
                    for (int i = 0; i < 4 && i * 3 < digits.Length; i++)
                        parts[i] = digits.Substring(i * 3, Math.Min(3, digits.Length - i * 3));
                }
                for (int i = 0; i < 4 && i < parts.Length; i++)
                {
                    _boxes[i].Text = parts[i].Trim();
                    int v;
                    _invalid[i] = _boxes[i].Text.Length > 0 && (!TryParseSegment(_boxes[i].Text, out v) || v > 255);
                }
            }
            finally { _loading = false; }
            ApplyTheme();
            FireChanged();
        }

        public void Clear()
        {
            _loading = true;
            try
            {
                for (int i = 0; i < 4; i++) { _boxes[i].Text = ""; _invalid[i] = false; }
            }
            finally { _loading = false; }
            ApplyTheme();
            FireChanged();
        }

        public void FocusSegment(int i)
        {
            if (i < 0 || i > 3) return;
            _boxes[i].Focus();
            _boxes[i].SelectAll();
        }

        private void FireChanged()
        {
            EventHandler h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private void OnSegmentChanged(int idx)
        {
            TextBox b = _boxes[idx];
            string t = b.Text;
            int v;
            bool ok = TryParseSegment(t, out v) && v <= 255;
            _invalid[idx] = t.Length > 0 && !ok;
            ApplyTheme();
            // 满 3 位且合法则自动进入下一段（兼容连续输入 19216800063）
            if (!_loading && t.Length == 3 && ok && idx < 3)
                FocusSegment(idx + 1);
            FireChanged();
        }

        private void OnSegmentKeyPress(int idx, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar)) return;
            if (e.KeyChar == '.' || e.KeyChar == ' ' || e.KeyChar == '\t')
            {
                e.Handled = true;
                if (idx < 3) FocusSegment(idx + 1);
                return;
            }
            if (e.KeyChar < '0' || e.KeyChar > '9')
            {
                e.Handled = true;
                return;
            }
        }

        private void OnSegmentKeyDown(int idx, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.V)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                try { ApplyPaste(Clipboard.GetText(), idx); } catch { }
                return;
            }
            TextBox b = _boxes[idx];
            if (e.KeyCode == Keys.Back && b.TextLength == 0 && idx > 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                _boxes[idx - 1].Focus();
                _boxes[idx - 1].SelectionStart = _boxes[idx - 1].TextLength;
            }
            else if (e.KeyCode == Keys.Left && b.SelectionStart == 0 && b.SelectionLength == 0 && idx > 0)
            {
                e.Handled = true;
                _boxes[idx - 1].Focus();
                _boxes[idx - 1].SelectionStart = _boxes[idx - 1].TextLength;
            }
            else if (e.KeyCode == Keys.Right && b.SelectionStart == b.TextLength && b.SelectionLength == 0 && idx < 3)
            {
                e.Handled = true;
                _boxes[idx + 1].Focus();
                _boxes[idx + 1].SelectionStart = 0;
            }
        }

        private void ApplyPaste(string text, int startIndex)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] parts;
            if (text.IndexOf('.') >= 0 || text.IndexOf(' ') >= 0)
                parts = text.Replace(' ', '.').Split(new char[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            else
            {
                string digits = "";
                foreach (char ch in text) if (ch >= '0' && ch <= '9') digits += ch;
                parts = new string[4];
                for (int i = 0; i < 4 && i * 3 < digits.Length; i++)
                    parts[i] = digits.Substring(i * 3, Math.Min(3, digits.Length - i * 3));
            }
            _loading = true;
            int last = startIndex;
            try
            {
                for (int i = 0; i < parts.Length && startIndex + i < 4; i++)
                {
                    string t = parts[i].Trim();
                    int v;
                    _boxes[startIndex + i].Text = t;
                    _invalid[startIndex + i] = t.Length > 0 && (!TryParseSegment(t, out v) || v > 255);
                    last = startIndex + i;
                }
            }
            finally { _loading = false; }
            ApplyTheme();
            FocusSegment(Math.Min(3, last + 1));
            FireChanged();
        }

        public void ApplyTheme()
        {
            Palette p = ThemeManager.P;
            for (int i = 0; i < 4; i++)
            {
                _boxes[i].BackColor = _invalid[i] ? p.DangerSoft : CanvasColor;
                _boxes[i].ForeColor = _invalid[i] ? p.DangerText : p.TextPrimary;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(CanvasColor);
            for (int i = 0; i < 4; i++)
            {
                Rectangle ri = SegmentRect(i);
                RectangleF r = new RectangleF(ri.X, ri.Y, ri.Width, ri.Height);
                float rad = UiKit.SF(9);
                UiKit.FillRound(g, r, rad, _invalid[i] ? p.DangerSoft : p.FieldFill);
                UiKit.StrokeRound(g, r, rad, _invalid[i] ? p.Danger : (_boxes[i].Focused ? p.Focus : p.BorderField), UiKit.SF(1));
            }
            for (int i = 0; i < 3; i++)
            {
                RectangleF r = new RectangleF((i + 1) * BoxW + i * DotW + UiKit.SF(1), UiKit.SF(2), DotW - UiKit.SF(2), BoxH - UiKit.SF(4));
                UiKit.Text(g, ".", UiKit.FontBodyStrong, p.TextTertiary, r,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }
}
