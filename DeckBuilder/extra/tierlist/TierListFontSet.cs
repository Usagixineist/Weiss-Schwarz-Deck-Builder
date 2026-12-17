using System;
using System.Drawing;

namespace TierListExtra
{
    /// <summary>
    /// 板子、挑卡页面和导出图共用的一套字体。GDI+ 的 Font 创建一次就用到底，
    /// 由控件在 Dispose 时统一释放；和 banlist 插件的 AddFont 做法一致。
    /// 大标题和卡上说明都是按矢量路径缩放的，这里的字号只决定字形比例。
    /// </summary>
    internal sealed class TierListFontSet : IDisposable
    {
        public TierListFontSet()
        {
            Title = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold,
                GraphicsUnit.Point, 134);
            TierName = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold,
                GraphicsUnit.Point, 134);
            Body = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            Small = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            Tiny = new Font("Microsoft YaHei UI", 7F, FontStyle.Regular,
                GraphicsUnit.Point, 134);

            // 卡图右下角的说明：单位是像素，第一档约为卡图高度的 1/3；
            // 文字太宽时依次换下一档（板子上的卡是 96px 见方）。
            CaptionLarge = new Font(CaptionFamily, CaptionLargeSize,
                FontStyle.Bold, GraphicsUnit.Pixel, 134);
            CaptionMedium = new Font(CaptionFamily, 26F, FontStyle.Bold,
                GraphicsUnit.Pixel, 134);
            CaptionSmall = new Font(CaptionFamily, 21F, FontStyle.Bold,
                GraphicsUnit.Pixel, 134);
            CaptionTiny = new Font(CaptionFamily, 17F, FontStyle.Bold,
                GraphicsUnit.Pixel, 134);
            CaptionMicro = new Font(CaptionFamily, 14F, FontStyle.Bold,
                GraphicsUnit.Pixel, 134);
        }

        /// <summary>说明文字用的字体家族。</summary>
        private const string CaptionFamily = "Microsoft YaHei UI";

        /// <summary>说明文字最大的一档：约等于卡图高度的三分之一。</summary>
        public const float CaptionLargeSize = 32F;

        /// <summary>板子顶部的 T 表标题。</summary>
        public Font Title { get; private set; }

        /// <summary>行标签上的大字，例如 6 / 5 / 新等级。</summary>
        public Font TierName { get; private set; }

        public Font Body { get; private set; }

        public Font Small { get; private set; }

        public Font Tiny { get; private set; }

        /// <summary>卡图右下角的说明（最大一档，约占卡图高度的 1/3）。</summary>
        public Font CaptionLarge { get; private set; }

        /// <summary>说明文字第二档，放不下时用。</summary>
        public Font CaptionMedium { get; private set; }

        /// <summary>说明文字第三档。</summary>
        public Font CaptionSmall { get; private set; }

        /// <summary>说明文字第四档。</summary>
        public Font CaptionTiny { get; private set; }

        /// <summary>说明文字最小一档，长说明也能塞进一张卡的宽度。</summary>
        public Font CaptionMicro { get; private set; }

        /// <summary>说明文字由大到小的几档，选第一个放得下的。</summary>
        public Font[] CaptionLadder
        {
            get
            {
                return new[]
                {
                    CaptionLarge, CaptionMedium, CaptionSmall, CaptionTiny,
                    CaptionMicro
                };
            }
        }

        public void Dispose()
        {
            Dispose(Title);
            Dispose(TierName);
            Dispose(Body);
            Dispose(Small);
            Dispose(Tiny);
            Dispose(CaptionLarge);
            Dispose(CaptionMedium);
            Dispose(CaptionSmall);
            Dispose(CaptionTiny);
            Dispose(CaptionMicro);
        }

        private static void Dispose(Font font)
        {
            if (font != null)
                font.Dispose();
        }
    }
}
