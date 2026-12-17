using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace TierListExtra
{
    /// <summary>
    /// 导出 PNG：按给定宽度重新排一次版，把整块内容画到 Bitmap 上。
    /// 排版是临时的，导出完标记重新排版，控件本身的滚动位置不变。
    /// </summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>按 <paramref name="width"/> 画一张整图；调用方负责 Dispose。</summary>
        public Bitmap Render(int width)
        {
            int safeWidth = Math.Max(320, width);
            Arrange(safeWidth);
            int height = Math.Max(1, _contentHeight);

            var bitmap = new Bitmap(safeWidth, height,
                PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                    using (var brush = new SolidBrush(BackColor))
                        g.FillRectangle(brush, 0, 0, safeWidth, height);

                    DrawContent(g, true);
                }
            }
            catch (Exception)
            {
                bitmap.Dispose();
                throw;
            }
            finally
            {
                // 导出用的排版不该影响控件自己的显示。
                InvalidateLayout();
            }

            return bitmap;
        }

        /// <summary>导出成 PNG 文件；失败时把原因写进 <paramref name="error"/>。</summary>
        public bool SavePng(string path, int width, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path))
            {
                error = "没有导出路径。";
                return false;
            }

            try
            {
                using (Bitmap bitmap = Render(width))
                    bitmap.Save(path, ImageFormat.Png);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
