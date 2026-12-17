using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>板子、卡格和挑卡页面共用的小型绘制工具，接口和 banlist 插件一致。</summary>
    internal static class TierListDraw
    {
        public static void FillRound(Graphics g, Color color, Rectangle bounds,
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

        /// <summary>直角矩形填充：等级行上下紧挨着时用，圆角会在行间露缝。</summary>
        public static void Fill(Graphics g, Color color, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            using (var brush = new SolidBrush(color))
                g.FillRectangle(brush, bounds);
        }

        public static void DrawRound(Graphics g, Color color, Rectangle bounds,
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

        /// <summary>虚线圆角框：卡池和空行用，表示“可以把卡放这里”。</summary>
        public static void DrawDashedRound(Graphics g, Color color,
            Rectangle bounds, int radius, float penWidth)
        {
            if (bounds.Width <= 2 || bounds.Height <= 2)
                return;

            using (GraphicsPath path = AppTheme.CreateRoundedRectangle(bounds, radius))
            using (var pen = new Pen(color, penWidth))
            {
                pen.DashStyle = DashStyle.Dash;
                pen.DashPattern = new[] { 4F, 3F };
                g.DrawPath(pen, path);
            }
        }

        public static int Measure(string text, Font font)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            return TextRenderer.MeasureText(text, font, new Size(4000, 200),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        }

        public static void DrawText(Graphics g, string text, Font font,
            Color color, int x, int y)
        {
            if (string.IsNullOrEmpty(text))
                return;

            TextRenderer.DrawText(g, text, font, new Point(x, y), color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.Left | TextFormatFlags.Top);
        }

        public static void DrawClipped(Graphics g, string text, Font font,
            Color color, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0)
                return;

            TextRenderer.DrawText(g, text, font, bounds, color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
        }

        public static void DrawCentered(Graphics g, string text, Font font,
            Color color, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0)
                return;

            TextRenderer.DrawText(g, text, font, bounds, color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
        }

        /// <summary>多行文字：按字宽自动换行，放不下时最后一行加省略号。</summary>
        public static void DrawWrapped(Graphics g, string text, Font font,
            Color color, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0 ||
                bounds.Height <= 0)
            {
                return;
            }

            TextRenderer.DrawText(g, text, font, bounds, color,
                TextFormatFlags.NoPadding | TextFormatFlags.WordBreak |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
        }

        /// <summary>
        /// 把一行文字转成矢量路径。字体的字号就是路径的单位（像素单位的
        /// 字体得到像素大小的字形），调用方可以用 GetBounds 取墨迹范围再缩放。
        /// </summary>
        public static GraphicsPath CreateTextPath(string text, Font font)
        {
            if (string.IsNullOrEmpty(text) || font == null)
                return null;

            var path = new GraphicsPath();
            try
            {
                path.AddString(text, font.FontFamily, (int)font.Style,
                    font.Size, PointF.Empty, StringFormat.GenericTypographic);
                return path;
            }
            catch (Exception)
            {
                // 字体不吃这个字 / 不支持这个字重时宁可不画。
                path.Dispose();
                return null;
            }
        }

        /// <summary>
        /// 画“占满一栏”的大字（行首等级名之类）：按墨迹高度缩放到
        /// <paramref name="targetHeight"/> 像素、在 <paramref name="bounds"/> 里
        /// 垂直居中；太宽时按宽度收。<paramref name="centered"/> 为 true 时
        /// 水平居中，否则左对齐。用矢量路径缩放，占 70% 的框也不会被字号
        /// 取整影响。
        /// </summary>
        public static void DrawFitted(Graphics g, string text, Font font,
            Color color, Rectangle bounds, int targetHeight, bool centered)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 1 || targetHeight <= 0)
                return;

            using (GraphicsPath path = CreateTextPath(text, font))
            {
                if (path == null)
                    return;

                RectangleF ink = path.GetBounds();
                if (ink.Width <= 0.01F || ink.Height <= 0.01F)
                    return;

                float scale = targetHeight / ink.Height;
                float maxWidth = bounds.Width - 2;
                if (ink.Width * scale > maxWidth)
                    scale = maxWidth / ink.Width;
                if (scale <= 0)
                    return;

                float width = ink.Width * scale;
                float height = ink.Height * scale;
                float x = centered
                    ? bounds.X + (bounds.Width - width) / 2F
                    : bounds.X + 1;
                float y = bounds.Y + (bounds.Height - height) / 2F;

                using (var matrix = new Matrix())
                {
                    matrix.Translate(-ink.X, -ink.Y, MatrixOrder.Append);
                    matrix.Scale(scale, scale, MatrixOrder.Append);
                    matrix.Translate(x, y, MatrixOrder.Append);
                    path.Transform(matrix);
                }

                using (var brush = new SolidBrush(color))
                    g.FillPath(brush, path);
            }
        }

        public static Color Blend(Color color, Color back, double amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            int r = (int)Math.Round(color.R * amount + back.R * (1 - amount));
            int g = (int)Math.Round(color.G * amount + back.G * (1 - amount));
            int b = (int)Math.Round(color.B * amount + back.B * (1 - amount));
            return Color.FromArgb(r, g, b);
        }
    }
}
