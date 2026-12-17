using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace TierListExtra
{
    /// <summary>
    /// 卡图右下角的说明文字：白色字 + 3px 黑边，一次画好存成小图，之后
    /// 每次绘制直接贴图。板子上几十张卡一起重绘时不必反复做路径描边；
    /// 缓存有上限，超过就整批丢掉（说明文字总共也就几十种）。
    /// </summary>
    internal sealed class TierListCaptions : IDisposable
    {
        /// <summary>字的黑边厚度：路径按双倍笔宽描边，看起来正好 3px。</summary>
        internal const int Outline = 3;

        /// <summary>说明文字离卡图右下角的距离。</summary>
        internal const int Margin = 4;

        /// <summary>缓存上限（张）。</summary>
        private const int Capacity = 256;

        /// <summary>缓存键：说明文字 + 可用的最大宽度（决定字号）。</summary>
        private readonly Dictionary<string, Bitmap> _cache =
            new Dictionary<string, Bitmap>(StringComparer.Ordinal);

        private bool _disposed;

        /// <summary>
        /// 取一行说明的小图（已含黑边），放不下或空文字返回 null。
        /// 返回的图归缓存所有，调用方不要 Dispose。
        /// </summary>
        public Bitmap Get(string text, TierListFontSet fonts, int maxWidth)
        {
            if (_disposed || fonts == null || string.IsNullOrEmpty(text) ||
                maxWidth <= Outline * 2 + 2)
            {
                return null;
            }

            string key = text + "\u001f" + maxWidth.ToString();
            Bitmap cached;
            if (_cache.TryGetValue(key, out cached))
                return cached;

            // 留给字形本身的宽度要去掉两侧描边的位置，贴图才不会超出 maxWidth。
            Bitmap bitmap = Render(text, fonts, maxWidth - Outline * 2);
            if (bitmap == null)
                return null;

            if (_cache.Count >= Capacity)
                Clear();
            _cache[key] = bitmap;
            return bitmap;
        }

        /// <summary>
        /// 字号由大到小挑第一个放得下的；都放不下就截断后加省略号。
        /// <paramref name="inkWidth"/> 是字形本身可用的宽度（不含描边）。
        /// </summary>
        private static Bitmap Render(string text, TierListFontSet fonts,
            int inkWidth)
        {
            Font smallest = null;
            Font[] ladder = fonts.CaptionLadder;
            for (int i = 0; i < ladder.Length; i++)
            {
                Font font = ladder[i];
                if (font == null)
                    continue;

                smallest = font;
                if (Fits(text, font, inkWidth))
                    return Compose(text, font);
            }

            if (smallest != null)
            {
                string trimmed = Trim(text, smallest, inkWidth);
                if (!string.IsNullOrEmpty(trimmed))
                    return Compose(trimmed, smallest);
            }

            return null;
        }

        private static bool Fits(string text, Font font, int inkWidth)
        {
            using (GraphicsPath path = TierListDraw.CreateTextPath(text, font))
            {
                return path != null && path.GetBounds().Width <= inkWidth;
            }
        }

        /// <summary>从尾部一个字一个字地删，直到“…”放得下。</summary>
        private static string Trim(string text, Font font, int inkWidth)
        {
            string candidate = text;
            while (candidate.Length > 1)
            {
                candidate = candidate.Substring(0, candidate.Length - 1).TrimEnd();
                string shown = candidate + "…";
                if (Fits(shown, font, inkWidth))
                    return shown;
            }

            return Fits("…", font, inkWidth) ? "…" : null;
        }

        /// <summary>把一行字画成带黑边的小图，四周各留 <see cref="Outline"/> 像素放描边。</summary>
        private static Bitmap Compose(string text, Font font)
        {
            using (GraphicsPath path = TierListDraw.CreateTextPath(text, font))
            {
                if (path == null)
                    return null;

                RectangleF ink = path.GetBounds();
                if (ink.Width <= 0.01F || ink.Height <= 0.01F)
                    return null;

                int width = (int)Math.Ceiling(ink.Width) + Outline * 2;
                int height = (int)Math.Ceiling(ink.Height) + Outline * 2;

                var bitmap = new Bitmap(Math.Max(1, width), Math.Max(1, height),
                    PixelFormat.Format32bppPArgb);
                try
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    using (var matrix = new Matrix())
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);

                        matrix.Translate(Outline - ink.X, Outline - ink.Y);
                        path.Transform(matrix);

                        using (var pen = new Pen(Color.Black, Outline * 2F))
                        {
                            pen.LineJoin = LineJoin.Round;
                            g.DrawPath(pen, path);
                        }
                        using (var brush = new SolidBrush(Color.White))
                            g.FillPath(brush, path);
                    }
                }
                catch (Exception)
                {
                    bitmap.Dispose();
                    throw;
                }

                return bitmap;
            }
        }

        private void Clear()
        {
            foreach (Bitmap bitmap in _cache.Values)
            {
                if (bitmap != null)
                    bitmap.Dispose();
            }
            _cache.Clear();
        }

        public void Dispose()
        {
            _disposed = true;
            Clear();
        }
    }
}
