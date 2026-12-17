using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 一张卡的画法：卡图 + 右下角的一行说明。图片一律画成正方形，从原图最
    /// 上方裁切（人物的脸在卡面上半部），卡与卡之间只留 2px 空隙；说明文字
    /// 白字黑边、贴右下角，默认是作品缩写（BD/W125-001 写 BD）。
    /// 板子和拖动预览共用这份画法。
    /// </summary>
    internal static class TierListCardRenderer
    {
        /// <summary>板子上的卡图尺寸：正方形。</summary>
        internal const int BoardImageWidth = 96;
        internal const int BoardImageHeight = 96;

        /// <summary>
        /// 外框内边距。卡图之间只留 <see cref="TierListBoard"/> 的 2px 空隙，
        /// 所以这里不再额外留边，图片之间看起来就是 2px。
        /// </summary>
        internal const int Padding = 0;

        internal static int MeasureWidth(int imageWidth)
        {
            return imageWidth + Padding * 2;
        }

        internal static int MeasureHeight(int imageHeight)
        {
            return imageHeight + Padding * 2;
        }

        /// <summary>
        /// 在 <paramref name="origin"/> 左上角画一张卡，返回整张卡占用的矩形，
        /// 方便调用方做命中测试。
        /// </summary>
        public static Rectangle Draw(Graphics g, Point origin, TierListCard card,
            Image image, TierListFontSet fonts, TierListCaptions captions,
            int imageWidth, int imageHeight, bool hovered, bool selected)
        {
            int width = MeasureWidth(imageWidth);
            int height = MeasureHeight(imageHeight);
            var frame = new Rectangle(origin.X, origin.Y, width, height);
            var artwork = new Rectangle(origin.X + Padding, origin.Y + Padding,
                imageWidth, imageHeight);

            Color frameColor = AppTheme.IsDark
                ? Color.FromArgb(34, 36, 42)
                : Color.FromArgb(222, 226, 233);
            TierListDraw.FillRound(g, frameColor, frame, 7);
            DrawArtwork(g, card, image, artwork, fonts);
            DrawCaption(g, card, captions, fonts, artwork);

            if (selected)
                TierListDraw.DrawRound(g, AppTheme.Accent, frame, 8, 2.2F);
            else if (hovered)
                TierListDraw.DrawRound(g, AppTheme.Text, frame, 8, 1.6F);

            return frame;
        }

        /// <summary>
        /// 右下角的说明：贴在图的下沿、右侧留 <see cref="TierListCaptions.Margin"/>
        /// 像素。文字本身在缓存里已经带好黑边，这里只算位置。
        /// </summary>
        private static void DrawCaption(Graphics g, TierListCard card,
            TierListCaptions captions, TierListFontSet fonts, Rectangle artwork)
        {
            if (card == null || captions == null)
                return;

            string text = card.CaptionText;
            int maxWidth = artwork.Width - TierListCaptions.Margin * 2;
            Bitmap caption = captions.Get(text, fonts, maxWidth);
            if (caption == null)
                return;

            int x = artwork.Right - TierListCaptions.Margin - caption.Width;
            int y = artwork.Bottom - TierListCaptions.Margin - caption.Height;

            // 原尺寸贴图：插值方式临时设成最近邻，黑边不会被糊掉。
            InterpolationMode mode = g.InterpolationMode;
            PixelOffsetMode offset = g.PixelOffsetMode;
            try
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(caption,
                    new Rectangle(x, y, caption.Width, caption.Height), 0, 0,
                    caption.Width, caption.Height, GraphicsUnit.Pixel);
            }
            finally
            {
                g.InterpolationMode = mode;
                g.PixelOffsetMode = offset;
            }
        }

        /// <summary>
        /// 卡图：正方形，从图片最上方开始裁切；水平方向居中裁。原图本身就是
        /// 正方形时整张画满，不会变形。
        /// </summary>
        private static void DrawArtwork(Graphics g, TierListCard card, Image image,
            Rectangle bounds, TierListFontSet fonts)
        {
            if (image != null && TryDrawArtwork(g, image, bounds))
                return;

            Color back = AppTheme.IsDark
                ? Color.FromArgb(38, 40, 46)
                : Color.FromArgb(238, 240, 244);
            TierListDraw.FillRound(g, back, bounds, 4);

            string text;
            if (card == null || string.IsNullOrEmpty(card.ImagePath))
                text = "没有卡图";
            else if (card.LoadFailed)
                text = "读取失败";
            else
                text = "载入中";

            TierListDraw.DrawCentered(g, text, fonts.Tiny, AppTheme.TextMuted,
                bounds);
        }

        /// <summary>
        /// 真的把卡图画进 <paramref name="bounds"/>。缩略图的 GDI+ 句柄已经
        /// 失效时返回 false（下一帧会重新取图），不让一次重绘抛出去把整页
        /// 变成“未处理的错误”。
        /// </summary>
        private static bool TryDrawArtwork(Graphics g, Image image,
            Rectangle bounds)
        {
            int width;
            int height;
            try
            {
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

            int side = Math.Min(width, height);
            if (side <= 0)
                return false;

            var source = new Rectangle((width - side) / 2, 0, side, side);
            InterpolationMode mode = g.InterpolationMode;
            try
            {
                if (mode == InterpolationMode.Invalid ||
                    mode == InterpolationMode.Default)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                }
                g.DrawImage(image, bounds, source, GraphicsUnit.Pixel);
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
                g.InterpolationMode = mode;
            }
            return true;
        }
    }
}
