using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 挑卡页面左边的系列列表。和设置页侧栏、卡组侧栏里的条目一样：圆角高亮
    /// 条、悬停和选中都铺 <see cref="AppTheme.Divider"/>，文字按底色自动取黑/白，
    /// 没有 ListBox 那种方框边框。列表自己不滚动，交给外面的
    /// <see cref="DarkScrollPanel"/>（8px 细滑条）。
    /// </summary>
    internal sealed class TierListPickerSeriesList : Control
    {
        private const int RowHeight = 32;
        private const int RowGap = 4;
        private const int RowRadius = 10;
        private const int TextIndent = 12;
        private const int EmptyHeight = 120;

        private readonly List<string> _names = new List<string>();
        private readonly Font _font;
        private readonly ToolTip _toolTip;

        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private string _emptyText = "没有可用的卡表数据";
        private string _tipText = string.Empty;
        private bool _recalculating;

        public TierListPickerSeriesList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);

            BackColor = AppTheme.MainBackground;
            TabStop = true;

            _font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 380;
            _toolTip.ReshowDelay = 120;
        }

        /// <summary>用户换了一个系列。</summary>
        public event EventHandler SelectedIndexChanged;

        public int Count
        {
            get { return _names.Count; }
        }

        /// <summary>当前选中的系列名；没有选中时是空字符串。</summary>
        public string SelectedName
        {
            get
            {
                return _selectedIndex >= 0 && _selectedIndex < _names.Count
                    ? _names[_selectedIndex]
                    : string.Empty;
            }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int index = value < 0 || value >= _names.Count ? -1 : value;
                if (_selectedIndex == index)
                    return;

                _selectedIndex = index;
                Invalidate();
                OnSelectedIndexChanged();
            }
        }

        /// <summary>
        /// 填系列名。有内容时默认选第一个（也通知页面去读这个系列），
        /// 免得进来是一屏空白。
        /// </summary>
        public void SetNames(IList<string> names)
        {
            _names.Clear();
            if (names != null)
            {
                for (int i = 0; i < names.Count; i++)
                {
                    if (!string.IsNullOrEmpty(names[i]))
                        _names.Add(names[i]);
                }
            }

            _hoverIndex = -1;
            SetTip(string.Empty);
            _selectedIndex = _names.Count > 0 ? 0 : -1;

            FitToViewport();
            OnSelectedIndexChanged();
        }

        /// <summary>重新按可视高度排版；外层滚动容器改了大小时调用。</summary>
        public void FitToViewport()
        {
            Recalculate();
        }

        /// <summary>换主题：颜色都是绘制时现取的，重绘一次就够。</summary>
        public void ApplyTheme()
        {
            BackColor = AppTheme.MainBackground;
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Recalculate();
        }

        private void Recalculate()
        {
            if (_recalculating)
                return;

            _recalculating = true;
            try
            {
                int height;
                if (_names.Count == 0)
                {
                    int viewport = Parent != null
                        ? Parent.ClientSize.Height
                        : ClientSize.Height;
                    height = Math.Max(EmptyHeight, viewport);
                }
                else
                {
                    height = _names.Count * (RowHeight + RowGap);
                }

                if (Height != height)
                    Height = height;
            }
            finally
            {
                _recalculating = false;
            }

            Invalidate();
        }

        private Rectangle GetRow(int index)
        {
            return new Rectangle(0, index * (RowHeight + RowGap),
                Math.Max(1, ClientSize.Width), RowHeight);
        }

        private int HitTest(Point point)
        {
            if (_names.Count == 0 || point.Y < 0)
                return -1;

            int step = RowHeight + RowGap;
            int index = point.Y / step;
            if (index >= _names.Count || point.Y - index * step > RowHeight)
                return -1;
            return index;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_names.Count == 0)
            {
                TierListDraw.DrawCentered(e.Graphics, _emptyText, _font,
                    AppTheme.TextMuted, ClientRectangle);
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle clip = e.ClipRectangle;
            int step = RowHeight + RowGap;
            int firstRow = Math.Max(0, (clip.Top - RowHeight) / step);
            int lastRow = Math.Min(_names.Count - 1, clip.Bottom / step + 1);

            for (int i = firstRow; i <= lastRow; i++)
            {
                Rectangle row = GetRow(i);
                bool active = i == _selectedIndex || i == _hoverIndex;

                // 和设置页侧栏一致：悬停 / 选中铺 Divider，文字按底色反差取色。
                Color text = AppTheme.TextSoft;
                if (active)
                {
                    TierListDraw.FillRound(e.Graphics, AppTheme.Divider, row,
                        RowRadius);
                    text = AppTheme.ForegroundOn(AppTheme.Divider);
                }

                var textBounds = new Rectangle(row.X + TextIndent, row.Y,
                    Math.Max(1, row.Width - TextIndent - 6), row.Height);
                TierListDraw.DrawClipped(e.Graphics, _names[i], _font, text,
                    textBounds);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int index = HitTest(e.Location);
            if (index != _hoverIndex)
            {
                _hoverIndex = index;
                Invalidate();
            }

            SetTip(index < 0 ? string.Empty : _names[index]);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
            SetTip(string.Empty);
        }

        /// <summary>系列名可能很长，悬停看全名。</summary>
        private void SetTip(string text)
        {
            if (string.Equals(text, _tipText, StringComparison.Ordinal))
                return;

            _tipText = text;
            _toolTip.SetToolTip(this, text);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            Focus();
            SelectedIndex = HitTest(e.Location);
        }

        /// <summary>上下键换系列，和原来的 ListBox 一致。</summary>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Down || keyData == Keys.Up)
            {
                MoveSelection(keyData == Keys.Down ? 1 : -1);
                return true;
            }

            return base.ProcessDialogKey(keyData);
        }

        private void MoveSelection(int delta)
        {
            if (_names.Count == 0)
                return;

            int index = _selectedIndex < 0
                ? 0
                : Math.Max(0, Math.Min(_names.Count - 1, _selectedIndex + delta));
            SelectedIndex = index;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // 滚动交给外面的细滑条容器，滚轮手势不会卡在这一层。
            var host = Parent as DarkScrollPanel;
            if (host != null && host.ScrollByWheel(e.Delta))
            {
                var handled = e as HandledMouseEventArgs;
                if (handled != null)
                    handled.Handled = true;
                return;
            }

            base.OnMouseWheel(e);
        }

        private void OnSelectedIndexChanged()
        {
            EventHandler handler = SelectedIndexChanged;
            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toolTip.Dispose();
                _font.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
