using System;
using System.Collections.Generic;
using System.Drawing;

namespace TierListExtra
{
    /// <summary>按宽度排版：每行能放几张、行高多少、卡池在哪。</summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>按 <paramref name="width"/> 重排整块内容。</summary>
        private void Arrange(int width)
        {
            width = Math.Max(240, width);
            _layoutWidth = width;
            _rows.Clear();
            _cards.Clear();

            int innerWidth = width - Pad * 2;
            int y = Pad;

            var titleBounds = new Rectangle(Pad, y, innerWidth, TitleHeight);
            _titleInputBounds = new Rectangle(titleBounds.X, titleBounds.Y + 4,
                titleBounds.Width - 4, TitleInputHeight);
            y += TitleHeight;

            for (int i = 0; i < _document.Tiers.Count; i++)
            {
                TierListTier tier = _document.Tiers[i];
                int height = BuildRow(i, tier.Cards, y, innerWidth, false);
                y += height + RowGap;
            }

            int poolHeight = BuildRow(-1, _document.Pool, y + PoolGap, innerWidth,
                true);
            y += PoolGap + poolHeight;

            _contentHeight = y + Pad;
            ResolveImages();
            StartImageLoading();
        }

        /// <summary>
        /// 排一行：左边行名，右边按阅读顺序铺卡，卡片在行内垂直居中。
        /// 返回这一行的高度；卡池的标题条和小标题也在里面一起算。
        /// </summary>
        private int BuildRow(int tier, List<TierListCard> cards, int y,
            int innerWidth, bool isPool)
        {
            int cardAreaWidth = innerWidth - RowPadding * 2 -
                (isPool ? 0 : RowLabelWidth);
            int perLine = PerLine(cardAreaWidth);
            int lines = Math.Max(1, (cards.Count + perLine - 1) / perLine);
            int cardsHeight = lines * CardHeight + (lines - 1) * CardGap;

            int rowHeight;
            int cardsTop;
            if (isPool)
            {
                // 卡池：标题条 + 至少一行卡（空的时候那行放提示文字）。
                rowHeight = PoolHeaderHeight + cardsHeight + RowPadding;
                cardsTop = y + PoolHeaderHeight;
                _poolBounds = new Rectangle(Pad, y, innerWidth, rowHeight);
                _poolHeaderBounds = new Rectangle(Pad + RowPadding, y + 8,
                    innerWidth - RowPadding * 2, 24);
            }
            else
            {
                rowHeight = Math.Max(MinRowHeight, cardsHeight + RowPadding * 2);
                cardsTop = y + (rowHeight - cardsHeight) / 2;
            }

            var row = new BoardRow();
            row.Tier = tier;
            row.IsPool = isPool;
            row.Bounds = new Rectangle(Pad, y, innerWidth, rowHeight);
            row.LabelBounds = isPool
                ? Rectangle.Empty
                : new Rectangle(Pad + 4, y + 4, RowLabelWidth - 8, rowHeight - 8);

            int x0 = Pad + RowPadding + (isPool ? 0 : RowLabelWidth);
            for (int i = 0; i < cards.Count; i++)
            {
                int line = i / perLine;
                int column = i % perLine;
                var bounds = new Rectangle(
                    x0 + column * (CardWidth + CardGap),
                    cardsTop + line * (CardHeight + CardGap),
                    CardWidth, CardHeight);

                var boardCard = new BoardCard();
                boardCard.Card = cards[i];
                boardCard.Tier = tier;
                boardCard.Index = i;
                boardCard.Bounds = bounds;

                row.Cards.Add(boardCard);
                _cards.Add(boardCard);
            }

            _rows.Add(row);
            return rowHeight;
        }

        private static int PerLine(int areaWidth)
        {
            return Math.Max(1, (areaWidth + CardGap) / (CardWidth + CardGap));
        }

        /// <summary>指针下面是哪张卡；没有时返回 null。</summary>
        private BoardCard HitCard(Point point)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i].Bounds.Contains(point))
                    return _cards[i];
            }
            return null;
        }

        /// <summary>指针落在哪一行的矩形里（含行名栏）；不在任何行返回 null。</summary>
        private BoardRow HitRow(Point point)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Bounds.Contains(point))
                    return _rows[i];
            }
            return null;
        }

        /// <summary>行名栏的行号；不在行名栏上返回 -2。</summary>
        private int HitRowLabel(Point point)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                BoardRow row = _rows[i];
                if (!row.IsPool && row.LabelBounds.Contains(point))
                    return row.Tier;
            }
            return -2;
        }

        /// <summary>数据变了以后让下一次绘制重新排版。</summary>
        private void InvalidateLayout()
        {
            _layoutWidth = -1;
        }
        /// <summary>
        /// 拖动时判断松手落在哪一行、插到第几个位置。指针在最后一行
        /// 下方时算卡池，这样把卡拖出去就能回到未分配。
        /// </summary>
        private void UpdateDropTarget(Point point)
        {
            _dropVisible = false;
            _dropTier = -2;
            _dropIndex = 0;
            if (_dragCard == null || _rows.Count == 0)
                return;

            BoardRow target = null;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (point.Y <= _rows[i].Bounds.Bottom + RowGap / 2)
                {
                    target = _rows[i];
                    break;
                }
            }

            if (target == null)
                target = _rows[_rows.Count - 1];

            _dropTier = target.Tier;
            _dropIndex = ComputeInsertIndex(target, point);
            _dropMarker = ComputeDropMarker(target, _dropIndex);
            _dropVisible = true;
        }

        /// <summary>
        /// 按阅读顺序找插入点：指针在某张卡的中心线之前就插到它前面。
        /// 这样行内换位、跨行拖拽用的是同一套判断。
        /// </summary>
        private static int ComputeInsertIndex(BoardRow row, Point point)
        {
            List<BoardCard> cards = row.Cards;
            for (int i = 0; i < cards.Count; i++)
            {
                Rectangle bounds = cards[i].Bounds;
                if (point.Y < bounds.Top + bounds.Height / 2)
                    return i;
                if (point.Y <= bounds.Bottom &&
                    point.X < bounds.Left + bounds.Width / 2)
                {
                    return i;
                }
            }
            return cards.Count;
        }

        /// <summary>插入标记：卡片之间的竖线；空行竖在卡片区左侧。</summary>
        private static Rectangle ComputeDropMarker(BoardRow row, int index)
        {
            if (row.Cards.Count == 0)
            {
                int x = row.Bounds.X + RowPadding +
                    (row.IsPool ? 6 : RowLabelWidth);
                int height = Math.Max(28, row.Bounds.Height - 26);
                return new Rectangle(x, row.Bounds.Y + 12, 4, height);
            }

            if (index < row.Cards.Count)
            {
                Rectangle bounds = row.Cards[index].Bounds;
                return new Rectangle(bounds.Left - 3, bounds.Top, 4, bounds.Height);
            }

            Rectangle last = row.Cards[row.Cards.Count - 1].Bounds;
            return new Rectangle(last.Right + 2, last.Top, 4, last.Height);
        }

        /// <summary>
        /// 排版后顺手把每张卡的图片路径补上：卡表里来的卡按卡号问主程序，
        /// 本地图片直接用文件路径。实际解码在后台线程做。
        /// </summary>
        private void ResolveImages()
        {
            for (int i = 0; i < _cards.Count; i++)
                _images.Resolve(_cards[i].Card);
        }
    }
}
