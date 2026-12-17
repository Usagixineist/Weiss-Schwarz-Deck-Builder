using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 挑卡用的卡图网格：整张卡按原比例平铺，卡与卡之间只留 2px，格子上不写
    /// 卡号（悬停提示），也不画边框。单击选中、Ctrl 加点选、Shift 连选；双击
    /// 直接把这张卡交给页面。
    ///
    /// 网格自己不滚动：它按当前宽度排好，把需要的高度写回自己的 Height，由外面
    /// 的 <see cref="DarkScrollPanel"/> 提供和卡牌页、卡组页一样的 8px 细滑条。
    /// 绘制只画可见的那几行，一个系列几百张卡也不卡。
    /// </summary>
    internal sealed class TierListPickerGrid : Control
    {
        /// <summary>卡片之间的空隙：板子上也是 2px，挑卡时看起来一致。</summary>
        private const int Gap = 2;

        /// <summary>
        /// 解码尺寸，和卡牌页的缩略图一致（140×196 ≈ 卡面 400×559）。挑卡和
        /// 板子共用这一张竖版图，入板时再从上方裁正方形。
        /// </summary>
        internal const int ThumbWidth = 140;
        internal const int ThumbHeight = 196;

        private const int CellRadius = 4;
        private const int EmptyHeight = 160;

        private readonly List<TierListCard> _cards = new List<TierListCard>();
        private readonly HashSet<int> _selection = new HashSet<int>();
        private readonly HashSet<string> _added =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Font _emptyFont;
        private readonly Font _codeFont;
        private readonly ToolTip _toolTip;

        private int _columns = 1;
        private int _cellWidth = ThumbWidth;
        private int _cellHeight = ThumbHeight;
        private int _rows;
        private int _hoverIndex = -1;
        private int _anchorIndex = -1;
        private string _emptyText = string.Empty;
        private string _tipText = string.Empty;
        private bool _recalculating;

        public TierListPickerGrid()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);

            BackColor = AppTheme.MainBackground;
            TabStop = true;

            _emptyFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            _codeFont = new Font("Microsoft YaHei UI", 7.5F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 380;
            _toolTip.ReshowDelay = 120;
        }

        /// <summary>双击一张卡：页面负责把它加进 T 表。</summary>
        public event Action<TierListCard> CardActivated;

        /// <summary>回车：把当前选中的一批卡交给页面。</summary>
        public event EventHandler SelectionActivated;

        /// <summary>选中项变了（页脚要更新“已选 N 张”）。</summary>
        public event EventHandler SelectionChanged;

        /// <summary>当前系列的卡，按卡号顺序。</summary>
        public IList<TierListCard> Cards
        {
            get { return _cards; }
        }

        public int SelectedCount
        {
            get { return _selection.Count; }
        }

        /// <summary>已经加进 T 表的张数（本次打开挑卡页面以来）。</summary>
        public int AddedCount
        {
            get { return _added.Count; }
        }

        /// <summary>
        /// 换一批卡。<paramref name="emptyText"/> 是空网格时中间那行字，
        /// 读取中 / 出错 / 没有卡图都走它。「已加入」的对勾跟着本次挑卡的
        /// 整个过程保留，换个系列再换回来还认得哪些卡进过表。
        /// </summary>
        public void SetCards(IList<TierListCard> cards, string emptyText)
        {
            _cards.Clear();
            if (cards != null)
                _cards.AddRange(cards);

            _selection.Clear();
            _hoverIndex = -1;
            _anchorIndex = -1;
            _emptyText = emptyText ?? string.Empty;
            SetTip(string.Empty);

            FitToViewport();
        }

        public IList<TierListCard> GetSelected()
        {
            var picked = new List<TierListCard>(_selection.Count);
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_selection.Contains(i))
                    picked.Add(_cards[i]);
            }
            return picked;
        }

        public void SelectAll()
        {
            if (_cards.Count == 0)
                return;

            _selection.Clear();
            for (int i = 0; i < _cards.Count; i++)
                _selection.Add(i);
            _anchorIndex = _cards.Count - 1;

            Invalidate();
            OnSelectionChanged();
        }

        public void ClearSelection()
        {
            if (_selection.Count == 0)
                return;

            _selection.Clear();
            _anchorIndex = -1;
            Invalidate();
            OnSelectionChanged();
        }

        /// <summary>在卡图上打个勾：这些卡已经在 T 表里了。</summary>
        public void MarkAdded(IEnumerable<TierListCard> cards)
        {
            if (cards == null)
                return;

            bool changed = false;
            foreach (TierListCard card in cards)
            {
                if (card != null && _added.Add(card.Key))
                    changed = true;
            }

            if (!changed)
                return;

            SetTip(string.Empty);
            Invalidate();
        }

        /// <summary>重新按当前宽度排版；外层滚动容器改了大小时调用。</summary>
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
                int width = Math.Max(1, ClientSize.Width);
                int columns = Math.Max(1, (width + Gap) / (ThumbWidth + Gap));
                int cell = (width - Gap * (columns - 1)) / columns;
                if (cell < 24)
                {
                    columns = 1;
                    cell = width;
                }

                _columns = columns;
                _cellWidth = Math.Max(1, cell);
                _cellHeight = Math.Max(1, (int)Math.Round(
                    cell * (double)ThumbHeight / ThumbWidth));
                _rows = _cards.Count == 0
                    ? 0
                    : (_cards.Count + columns - 1) / columns;

                int height;
                if (_rows == 0)
                {
                    // 空网格撑满可视区域，中间那行提示才落在正中。
                    int viewport = Parent != null
                        ? Parent.ClientSize.Height
                        : ClientSize.Height;
                    height = Math.Max(EmptyHeight, viewport);
                }
                else
                {
                    height = _rows * _cellHeight + Math.Max(0, _rows - 1) * Gap;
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

        private Rectangle GetCell(int index)
        {
            int row = index / _columns;
            int column = index % _columns;
            return new Rectangle(
                column * (_cellWidth + Gap),
                row * (_cellHeight + Gap),
                _cellWidth,
                _cellHeight);
        }

        private int HitTest(Point point)
        {
            if (_cards.Count == 0 || _cellWidth <= 0 || _cellHeight <= 0)
                return -1;
            if (point.X < 0 || point.Y < 0)
                return -1;

            int columnStep = _cellWidth + Gap;
            int column = point.X / columnStep;
            if (column >= _columns || point.X - column * columnStep > _cellWidth)
                return -1;

            int rowStep = _cellHeight + Gap;
            int row = point.Y / rowStep;
            if (row >= _rows || point.Y - row * rowStep > _cellHeight)
                return -1;

            int index = row * _columns + column;
            return index < _cards.Count ? index : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_cards.Count == 0)
            {
                TierListDraw.DrawCentered(e.Graphics, _emptyText, _emptyFont,
                    AppTheme.TextMuted, ClientRectangle);
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // 只画和重绘区域相交的那几行：一个系列几百张卡也只画屏幕上的这些。
            Rectangle clip = e.ClipRectangle;
            int rowStep = _cellHeight + Gap;
            int firstRow = Math.Max(0, (clip.Top - _cellHeight) / rowStep);
            int lastRow = Math.Min(_rows - 1, clip.Bottom / rowStep + 1);

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = 0; column < _columns; column++)
                {
                    int index = row * _columns + column;
                    if (index >= _cards.Count)
                        break;
                    DrawCard(e.Graphics, index, GetCell(index));
                }
            }
        }

        private void DrawCard(Graphics graphics, int index, Rectangle bounds)
        {
            TierListCard card = _cards[index];

            if (!DrawArtwork(graphics, card.Thumbnail, bounds))
            {
                // 图还没解好 / 句柄失效：铺一块底色，卡号照样看得到。
                TierListDraw.FillRound(graphics, AppTheme.TileBackground, bounds,
                    CellRadius);
                TierListDraw.DrawRound(graphics, AppTheme.Border, bounds,
                    CellRadius, 1F);
                if (!string.IsNullOrEmpty(card.Code))
                {
                    TierListDraw.DrawCentered(graphics, card.Code, _codeFont,
                        AppTheme.TextMuted, Rectangle.Inflate(bounds, -4, -4));
                }
            }

            if (_added.Contains(card.Key))
                DrawAdded(graphics, bounds);

            if (_selection.Contains(index))
                TierListDraw.DrawRound(graphics, AppTheme.Accent, bounds,
                    CellRadius, 2.2F);
            else if (index == _hoverIndex)
                TierListDraw.DrawRound(graphics, AppTheme.Text, bounds,
                    CellRadius, 1.6F);
        }

        /// <summary>
        /// 把整张卡（不裁切）画进格子，四角和板子上的卡一样带一点圆角。
        /// 缩略图不可用时返回 false，调用方退回去画占位块。
        /// </summary>
        private static bool DrawArtwork(Graphics graphics, Image image,
            Rectangle bounds)
        {
            int width;
            int height;
            try
            {
                if (image == null)
                    return false;

                width = image.Width;
                height = image.Height;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (ExternalException)
            {
                return false;
            }

            if (width <= 0 || height <= 0)
                return false;

            GraphicsState state = graphics.Save();
            try
            {
                using (GraphicsPath path =
                    AppTheme.CreateRoundedRectangle(bounds, CellRadius))
                {
                    graphics.SetClip(path);
                }

                InterpolationMode mode = graphics.InterpolationMode;
                try
                {
                    graphics.InterpolationMode =
                        InterpolationMode.HighQualityBilinear;
                    graphics.DrawImage(image, bounds);
                }
                finally
                {
                    graphics.InterpolationMode = mode;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (ExternalException)
            {
                return false;
            }
            finally
            {
                graphics.Restore(state);
            }

            return true;
        }

        /// <summary>
        /// 已加入的标记：压一层半透明遮罩 + 右下角一个蓝色对勾，既能一眼看出
        /// 哪些挑过了，也不会把卡图完全盖住。
        /// </summary>
        private static void DrawAdded(Graphics graphics, Rectangle bounds)
        {
            using (GraphicsPath path =
                AppTheme.CreateRoundedRectangle(bounds, CellRadius))
            using (var scrim = new SolidBrush(Color.FromArgb(126, AppTheme.Scrim)))
            {
                graphics.FillPath(scrim, path);
            }

            int diameter = Math.Max(14,
                Math.Min(bounds.Width, bounds.Height) / 4);
            var badge = new Rectangle(
                bounds.Right - diameter - 3,
                bounds.Bottom - diameter - 3,
                diameter,
                diameter);

            using (var halo = new SolidBrush(Color.FromArgb(150, AppTheme.Scrim)))
                graphics.FillEllipse(halo, Rectangle.Inflate(badge, 2, 2));
            using (var fill = new SolidBrush(AppTheme.Accent))
                graphics.FillEllipse(fill, badge);

            using (var pen = new Pen(Color.White,
                Math.Max(1.4F, diameter / 9F)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                graphics.DrawLines(pen, new[]
                {
                    new PointF(badge.Left + diameter * 0.28F,
                        badge.Top + diameter * 0.53F),
                    new PointF(badge.Left + diameter * 0.44F,
                        badge.Top + diameter * 0.70F),
                    new PointF(badge.Left + diameter * 0.74F,
                        badge.Top + diameter * 0.30F)
                });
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

            SetTip(index < 0 ? string.Empty : TipFor(index));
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

        /// <summary>悬停提示就是卡号（有系列名时补在后面），已加入的再标一句。</summary>
        private string TipFor(int index)
        {
            TierListCard card = _cards[index];
            string text = card.Code ?? string.Empty;
            if (!string.IsNullOrEmpty(card.SeriesName))
                text += " · " + card.SeriesName;
            if (_added.Contains(card.Key))
                text += "  （已加入 T 表）";
            return text;
        }

        /// <summary>提示文字只在真的变了时才重设，否则 ToolTip 会一直闪。</summary>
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

            bool ctrl = (ModifierKeys & Keys.Control) == Keys.Control;
            bool shift = (ModifierKeys & Keys.Shift) == Keys.Shift;
            int index = HitTest(e.Location);

            if (index < 0)
            {
                // 点空白处只清掉选中，接着挑。
                if (!ctrl)
                    ClearSelection();
                return;
            }

            if (shift && _anchorIndex >= 0 && _anchorIndex < _cards.Count)
            {
                if (!ctrl)
                    _selection.Clear();

                int from = Math.Min(_anchorIndex, index);
                int to = Math.Max(_anchorIndex, index);
                for (int i = from; i <= to; i++)
                    _selection.Add(i);
            }
            else if (ctrl)
            {
                if (!_selection.Remove(index))
                    _selection.Add(index);
                _anchorIndex = index;
            }
            else
            {
                _selection.Clear();
                _selection.Add(index);
                _anchorIndex = index;
            }

            _hoverIndex = index;
            Invalidate();
            OnSelectionChanged();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left)
                return;

            int index = HitTest(e.Location);
            if (index < 0)
                return;

            Action<TierListCard> handler = CardActivated;
            if (handler != null)
                handler(_cards[index]);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.Control && e.KeyCode == Keys.A)
            {
                SelectAll();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                ClearSelection();
                e.Handled = true;
            }
        }

        /// <summary>回车是对话框键，接住它当成“把选中的卡加入 T 表”。</summary>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                EventHandler handler = SelectionActivated;
                if (handler != null && _selection.Count > 0)
                {
                    handler(this, EventArgs.Empty);
                    return true;
                }
            }

            return base.ProcessDialogKey(keyData);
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

        private void OnSelectionChanged()
        {
            EventHandler handler = SelectionChanged;
            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toolTip.Dispose();
                _emptyFont.Dispose();
                _codeFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
