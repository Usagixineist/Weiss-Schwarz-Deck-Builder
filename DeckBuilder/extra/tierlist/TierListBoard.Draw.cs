using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>板子的绘制：标题、等级行、卡池、插入标记和拖动预览。</summary>
    internal sealed partial class TierListBoard
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (_layoutWidth != Math.Max(240, Width))
                Arrange(Width);

            // 标题输入框是子控件，位置跟着排版走；导出时排版是临时的，不摆。
            PlaceTitleBox();

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (var brush = new SolidBrush(BackColor))
                g.FillRectangle(brush, ClientRectangle);

            // 屏幕上标题文字由输入框自己画，导出到 Bitmap 时才由这里画。
            DrawContent(g, false);
        }

        /// <summary>
        /// 画标题、每一行、插入标记和拖动预览。OnPaint 和导出 PNG 共用，
        /// 导出时 Graphics 来自 Bitmap，不需要控件已经按导出尺寸排版。
        /// <paramref name="forExport"/> 为 true 时标题文字画进图上（屏幕上
        /// 交给输入框），并且省掉“点标题改名”这类操作提示。
        /// </summary>
        private void DrawContent(Graphics g, bool forExport)
        {
            DrawTitle(g, forExport);

            for (int i = 0; i < _rows.Count; i++)
            {
                BoardRow row = _rows[i];
                if (row.IsPool)
                    DrawPool(g, row);
                else
                    DrawTierRow(g, row);
            }

            DrawDropFeedback(g);

            if (_dragging && _dragCard != null)
                DrawGhost(g, _dragCard, _dragPoint);
        }

        /// <summary>
        /// 标题区：一个圆角输入框 + 一行小字。屏幕上输入框（子控件）负责
        /// 文字和光标，这里只垫底色和边框；导出时自己把标题画进去。
        /// </summary>
        private void DrawTitle(Graphics g, bool forExport)
        {
            Rectangle box = _titleInputBounds;
            if (box.Width <= 0)
                return;

            if (forExport)
            {
                string title = _document.Title;
                if (string.IsNullOrEmpty(title))
                    title = TierListDocument.DefaultTitle;

                TierListDraw.DrawClipped(g, title, _fonts.Title, AppTheme.Text,
                    new Rectangle(box.X + TitleInputPad, box.Y,
                        box.Width - TitleInputPad * 2, box.Height));
            }
            else
            {
                // TextBox 画不了圆角，板子先垫一层底色 + 边框；聚焦时用强调色。
                TierListDraw.FillRound(g, AppTheme.InputBackground, box, 8);
                bool focused = _titleBox != null && _titleBox.Focused;
                TierListDraw.DrawRound(g,
                    focused ? AppTheme.Accent : AppTheme.Border, box, 8, 1.2F);
            }

            string subtitle = "共 " + _document.CardCount + " 张卡 · " +
                _document.Tiers.Count + " 个等级";
            if (!forExport)
                subtitle += " · 拖动卡图排序 · 点标题改名";

            TierListDraw.DrawClipped(g, subtitle, _fonts.Small, AppTheme.TextMuted,
                new Rectangle(box.X + TitleInputPad, box.Bottom + 4,
                    box.Width - TitleInputPad * 2, 20));
        }

        private void DrawTierRow(Graphics g, BoardRow row)
        {
            // 删过行以后排版里的行号可能还没更新，越界时宁可不画也不能抛异常。
            if (row.Tier < 0 || row.Tier >= _document.Tiers.Count)
                return;

            TierListTier tier = _document.Tiers[row.Tier];
            Color color = tier.Color;

            Color rowBack = AppTheme.IsDark
                ? TierListDraw.Blend(color, Color.FromArgb(26, 28, 33), 0.16)
                : TierListDraw.Blend(color, Color.FromArgb(246, 247, 250), 0.16);
            TierListDraw.Fill(g, rowBack, row.Bounds);

            TierListDraw.FillRound(g, color, row.LabelBounds, 8);
            DrawTierLabel(g, row);

            if (row.Cards.Count == 0)
            {
                var hint = new Rectangle(
                    row.Bounds.X + RowLabelWidth + RowPadding,
                    row.Bounds.Y + RowPadding,
                    row.Bounds.Width - RowLabelWidth - RowPadding * 2,
                    row.Bounds.Height - RowPadding * 2);
                TierListDraw.DrawDashedRound(g, AppTheme.Border, hint, 8, 1.2F);
                TierListDraw.DrawCentered(g, "把卡拖到这里", _fonts.Small,
                    AppTheme.TextMuted, hint);
            }

            for (int i = 0; i < row.Cards.Count; i++)
                DrawBoardCard(g, row.Cards[i]);
        }
        /// <summary>
        /// 行首的等级名（6 / 5 / 4 / 3 / 2 / 1）：字高取行名格内部宽度的 70%，
        /// 不随行高变化，卡多换行把等级行撑高时字也不会跟着变大；用矢量路径
        /// 缩放，字号不会被字体度量或取整拉走，名字太长时按宽度收，不会被裁掉。
        /// 字色固定白色，深色块和浅色块上都看得清，也不再画张数。
        /// </summary>
        private void DrawTierLabel(Graphics g, BoardRow row)
        {
            string name = _document.Tiers[row.Tier].Name;
            if (string.IsNullOrEmpty(name))
                return;

            var band = new Rectangle(row.LabelBounds.X + 4, row.LabelBounds.Y + 2,
                row.LabelBounds.Width - 8, Math.Max(16, row.LabelBounds.Height - 4));

            TierListDraw.DrawFitted(g, name, _fonts.TierName, Color.White, band,
                band.Width * RowLabelTextPercent / 100, true);
        }

        private void DrawPool(Graphics g, BoardRow row)
        {
            TierListDraw.FillRound(g, AppTheme.TileBackground, row.Bounds, 10);
            TierListDraw.DrawDashedRound(g, AppTheme.Border, row.Bounds, 10, 1.4F);

            int x = _poolHeaderBounds.X;
            int y = _poolHeaderBounds.Y;
            TierListDraw.DrawText(g, "未分配", _fonts.Small, AppTheme.Text, x, y);
            int titleWidth = TierListDraw.Measure("未分配", _fonts.Small);
            TierListDraw.DrawText(g, "· " + _document.Pool.Count + " 张",
                _fonts.Small, AppTheme.TextMuted, x + titleWidth + 6, y);

            string hint = "从卡表 / 图片导入的卡先放这里，再拖进等级行";
            int hintWidth = TierListDraw.Measure(hint, _fonts.Tiny);
            if (_poolHeaderBounds.Width > titleWidth + hintWidth + 60)
            {
                TierListDraw.DrawText(g, hint, _fonts.Tiny, AppTheme.TextMuted,
                    _poolHeaderBounds.Right - hintWidth, y + 2);
            }

            if (row.Cards.Count == 0)
            {
                var empty = new Rectangle(row.Bounds.X + RowPadding,
                    row.Bounds.Y + PoolHeaderHeight,
                    row.Bounds.Width - RowPadding * 2,
                    Math.Max(CardHeight, row.Bounds.Height - PoolHeaderHeight - 6));
                TierListDraw.DrawCentered(g,
                    "还没有卡片 · 点上方“导入卡表”或“导入图片”",
                    _fonts.Small, AppTheme.TextMuted, empty);
                return;
            }

            for (int i = 0; i < row.Cards.Count; i++)
                DrawBoardCard(g, row.Cards[i]);
        }

        private void DrawBoardCard(Graphics g, BoardCard card)
        {
            bool hovered = !_dragging && ReferenceEquals(card.Card, _hover);
            bool moving = _dragging && ReferenceEquals(card.Card, _dragCard);

            TierListCardRenderer.Draw(g, card.Bounds.Location, card.Card,
                card.Card.Thumbnail, _fonts, _captions, ImageWidth, ImageHeight,
                hovered, false);

            if (moving)
            {
                TierListDraw.FillRound(g,
                    Color.FromArgb(150, AppTheme.MainBackground), card.Bounds, 8);
            }
        }

        /// <summary>插入位置：竖线 + 空行的高亮边框。</summary>
        private void DrawDropFeedback(Graphics g)
        {
            if (!_dropVisible)
                return;

            BoardRow row = FindRow(_dropTier);
            if (row != null && row.Cards.Count == 0)
                TierListDraw.DrawRound(g, AppTheme.Accent, row.Bounds, 0, 2F);

            TierListDraw.FillRound(g, AppTheme.Accent, _dropMarker, 2);

            var cap = new Rectangle(_dropMarker.X - 3, _dropMarker.Y - 4, 10, 4);
            TierListDraw.FillRound(g, AppTheme.Accent, cap, 2);
            cap.Y = _dropMarker.Bottom;
            TierListDraw.FillRound(g, AppTheme.Accent, cap, 2);
        }

        /// <summary>跟手的拖动预览：一张半透明卡跟着指针走。</summary>
        private void DrawGhost(Graphics g, TierListCard card, Point point)
        {
            var origin = new Point(point.X - CardWidth / 2,
                point.Y - CardHeight / 2);
            TierListDraw.FillRound(g, Color.FromArgb(70, 0, 0, 0),
                new Rectangle(origin.X + 4, origin.Y + 4, CardWidth, CardHeight),
                8);
            TierListCardRenderer.Draw(g, origin, card, card.Thumbnail, _fonts,
                _captions, ImageWidth, ImageHeight, false, false);
            TierListDraw.DrawRound(g, AppTheme.Accent,
                new Rectangle(origin.X, origin.Y, CardWidth, CardHeight), 8, 2F);
        }

        private BoardRow FindRow(int tier)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Tier == tier)
                    return _rows[i];
            }
            return null;
        }
    }
}
