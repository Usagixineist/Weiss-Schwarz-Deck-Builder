using System.Drawing;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>系列行的绘制：一行浅底、左侧系列信息、右侧这一系列的卡图。</summary>
    internal sealed partial class BanlistWall
    {
        private void DrawRow(Graphics g, WallRow row)
        {
            Rectangle bounds = row.Bounds;
            if (bounds.Width <= 0)
                return;

            FillRound(g, AppTheme.TileBackground, bounds, 10);

            Rectangle label = row.LabelBounds;

            // 系列名最多两行（放不下就用省略号），所以左边这一栏可以窄一些，
            // 右边能多放一张卡；两行的位置固定，短名字的行也不会跳。
            int nameHeight = _fontRow.Height * 2;
            DrawWrapped(g, row.Name, _fontRow, AppTheme.Text,
                new Rectangle(label.X, label.Y, label.Width, nameHeight));

            string subtitle = row.Abbreviation.Length == 0
                ? row.Summary
                : row.Abbreviation + " · " + row.Summary;
            int labelY = label.Y + nameHeight + 2;
            DrawClipped(g, subtitle, _fontSmall, AppTheme.TextMuted,
                new Rectangle(label.X, labelY, label.Width, 18));

            if (row.RuleSummary.Length > 0)
            {
                DrawClipped(g, row.RuleSummary, _fontTiny, AppTheme.TextSoft,
                    new Rectangle(label.X, labelY + 20, label.Width, 18));
            }

            for (int i = 0; i < row.Groups.Count; i++)
                DrawGroupFrame(g, row.Groups[i]);

            for (int i = 0; i < row.Tiles.Count; i++)
            {
                WallTile tile = row.Tiles[i];
                DrawTile(g, tile, RuleColor(tile.Kind, tile.Amount));
            }
        }

        /// <summary>
        /// 选拔组的大框：一组“从这几张里选 N 张”的卡围在同一个圆角框里，
        /// 和同系列的禁 / 限卡分开；框色跟着这组规则的档位走。
        /// </summary>
        private static void DrawGroupFrame(Graphics g, WallGroup group)
        {
            if (group.Frames.Count == 0)
                return;

            Color rule = RuleColor(group.Kind, group.Amount);
            Color fill = Color.FromArgb(AppTheme.IsDark ? 46 : 30, rule);
            Color line = Color.FromArgb(AppTheme.IsDark ? 210 : 195, rule);

            for (int i = 0; i < group.Frames.Count; i++)
            {
                Rectangle frame = group.Frames[i];
                FillRound(g, fill, frame, 13);
                DrawRound(g, line, frame, 13, GroupLineWidth);
            }
        }
    }
}
