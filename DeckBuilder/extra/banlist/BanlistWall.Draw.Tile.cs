using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>单张卡图格的绘制：外框、卡图、左下角规则角标。</summary>
    internal sealed partial class BanlistWall
    {
        private void DrawTile(Graphics g, WallTile tile, Color color)
        {
            Rectangle bounds = tile.Bounds;
            if (bounds.Width <= 0)
                return;

            var frame = new Rectangle(bounds.X, bounds.Y, TileWidth,
                3 + ImageHeight + 3);
            var image = new Rectangle(bounds.X + 3, bounds.Y + 3,
                ImageWidth, ImageHeight);
            var caption = new Rectangle(bounds.X, frame.Bottom, TileWidth,
                CaptionHeight);

            // 外框就是规则色，卡图压在上面，图片之间靠颜色区分档位。
            FillRound(g, color, frame, 7);
            DrawArtwork(g, tile, image);
            FillRound(g, BadgeBackColor(color), caption, 6);
            DrawCentered(g, tile.RuleLabel, _fontBadge, Color.White, caption);

            if (tile == _hover)
                DrawRound(g, AppTheme.Text, bounds, 8, 1.6F);
        }

        /// <summary>有图就画缩略图，没图 / 解码失败时画一块占位说明。</summary>
        private void DrawArtwork(Graphics g, WallTile tile, Rectangle bounds)
        {
            Image image = tile.Image;
            if (image != null)
            {
                g.DrawImage(image, bounds);
                return;
            }

            Color back = AppTheme.IsDark
                ? Color.FromArgb(38, 40, 46)
                : Color.FromArgb(238, 240, 244);
            FillRound(g, back, bounds, 4);

            if (string.IsNullOrEmpty(tile.ImagePath))
            {
                DrawCentered(g, "没有卡图", _fontTiny, AppTheme.TextMuted, bounds);
                DrawCentered(g, tile.Code, _fontTiny, AppTheme.TextSoft,
                    new Rectangle(bounds.X, bounds.Y + bounds.Height / 2 + 12,
                        bounds.Width, 18));
                return;
            }

            DrawCentered(g, tile.LoadFailed ? "读取失败" : "载入中", _fontTiny,
                AppTheme.TextMuted, bounds);
            DrawCentered(g, tile.Code, _fontTiny, AppTheme.TextSoft,
                new Rectangle(bounds.X, bounds.Y + bounds.Height / 2 + 12,
                    bounds.Width, 18));
        }

        private static void DrawCentered(Graphics g, string text, Font font,
            Color color, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0)
                return;

            TextRenderer.DrawText(g, text, font, bounds, color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
        }
    }
}
