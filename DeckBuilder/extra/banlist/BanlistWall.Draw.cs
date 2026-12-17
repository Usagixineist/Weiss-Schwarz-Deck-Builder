using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>共用的画图工具：圆角块、文字、图例。</summary>
    internal sealed partial class BanlistWall
    {
        private static void FillRound(Graphics g, Color color, Rectangle bounds,
            int radius)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            using (GraphicsPath path = AppTheme.CreateRoundedRectangle(bounds, radius))
            using (var brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        private static void DrawRound(Graphics g, Color color, Rectangle bounds,
            int radius, float penWidth)
        {
            if (bounds.Width <= 1 || bounds.Height <= 1)
                return;

            using (GraphicsPath path = AppTheme.CreateRoundedRectangle(bounds, radius))
            using (var pen = new Pen(color, penWidth))
            {
                g.DrawPath(pen, path);
            }
        }

        private static int Measure(string text, Font font)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            return TextRenderer.MeasureText(text, font, new Size(4000, 200),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        }

        private static void DrawText(Graphics g, string text, Font font,
            Color color, int x, int y)
        {
            if (string.IsNullOrEmpty(text))
                return;

            TextRenderer.DrawText(g, text, font, new Point(x, y), color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.Left | TextFormatFlags.Top);
        }

        private static void DrawClipped(Graphics g, string text, Font font,
            Color color, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0)
                return;

            TextRenderer.DrawText(g, text, font, bounds, color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
        }

        /// <summary>
        /// 多行文字：按字宽自动换行，放不下时在最后一行加省略号。左侧系列名
        /// 栏用它把名字排成最多两行（矩形高度就是两行的高度）。
        /// </summary>
        private static void DrawWrapped(Graphics g, string text, Font font,
            Color color, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0 ||
                bounds.Height <= 0)
            {
                return;
            }

            TextRenderer.DrawText(g, text, font, bounds, color,
                TextFormatFlags.NoPadding | TextFormatFlags.WordBreak |
                TextFormatFlags.WordEllipsis | TextFormatFlags.Left |
                TextFormatFlags.Top | TextFormatFlags.NoPrefix);
        }

        /// <summary>一行能放几张卡图，图例的每一项也按同样的方式估宽。</summary>
        private int LegendItemWidth(string text)
        {
            return 12 + 6 + Measure(text, _fontSmall) + 18;
        }

        /// <summary>顶部图例：每种规则一个小色块 + 标签，宽度不够就换行。</summary>
        private void DrawLegend(Graphics g)
        {
            if (_legendBounds.Width <= 0)
                return;

            int x = _legendBounds.X;
            int y = _legendBounds.Y;
            int rowHeight = 22;
            int right = _legendBounds.Right;

            for (int i = 0; i < _legend.Count; i++)
            {
                WallLegendItem item = _legend[i];
                int width = LegendItemWidth(item.Label);
                if (x > _legendBounds.X && x + width > right)
                {
                    x = _legendBounds.X;
                    y += rowHeight;
                }

                var swatch = new Rectangle(x, y + 6, 12, 12);
                FillRound(g, RuleColor(item.Kind, item.Amount), swatch, 3);
                DrawText(g, item.Label, _fontSmall, AppTheme.TextSoft,
                    swatch.Right + 6, y + 5);
                x += width;
            }
        }
    }
}
