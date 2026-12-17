using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>没有文件 / 文件里没有规则时的说明页。</summary>
    internal sealed partial class BanlistWall
    {
        /// <summary>找不到 Banlist.txt：写清原因，并把找过的路径逐条列出来。</summary>
        private void DrawMissingPage(Graphics g)
        {
            int x = Pad + 10;
            int width = Math.Max(200, Width - x - Pad - 16);
            int y = Pad + 10;

            DrawText(g, "没有找到禁限表", _fontSection,
                RuleColor("Banned", 0), x, y);
            y += 30;

            string reason = string.IsNullOrEmpty(_snapshot.Error)
                ? "Banlist.txt 读不到。" : _snapshot.Error;
            y = DrawWrapped(g, reason, _fontBody, AppTheme.Text, x, y, width) + 4;
            y = DrawWrapped(g, "把 Banlist.txt 放进下面任意一个位置，" +
                "再点右上角“重新读取”：", _fontSmall, AppTheme.TextSoft,
                x, y, width) + 4;

            for (int i = 0; i < _snapshot.TriedPaths.Count; i++)
            {
                DrawClipped(g, _snapshot.TriedPaths[i], _fontMono,
                    AppTheme.TextMuted, new Rectangle(x, y, width, 18));
                y += 19;
            }

            y += 8;
            DrawWrapped(g, "文件里每行留一条规则，例如 Banned DC/W01-091、" +
                "Limit 1 KC/S25-156、Choose 3 卡号 卡号 卡号。",
                _fontSmall, AppTheme.TextMuted, x, y, width);
        }

        /// <summary>文件读到了，但一条规则都没认出来。</summary>
        private void DrawEmpty(Graphics g)
        {
            int x = Pad + 10;
            int width = Math.Max(200, Width - x - Pad - 16);

            DrawText(g, "禁限表里还没有规则", _fontSection, AppTheme.Text, x, Pad + 10);
            DrawWrapped(g, "文件 " + _snapshot.FilePath + " 里没有可识别的行。" +
                "每行开头写 Banned、Limit N 或 Choose N，后面跟卡号。",
                _fontSmall, AppTheme.TextMuted, x, Pad + 44, width);
        }

        /// <summary>自动换行画一段话，返回下一行的 y。</summary>
        private static int DrawWrapped(Graphics g, string text, Font font,
            Color color, int x, int y, int width)
        {
            if (string.IsNullOrEmpty(text) || width <= 0)
                return y;

            Size size = TextRenderer.MeasureText(text, font,
                new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            TextRenderer.DrawText(g, text, font,
                new Rectangle(x, y, width, size.Height + 2), color,
                TextFormatFlags.WordBreak | TextFormatFlags.Left |
                TextFormatFlags.Top);
            return y + size.Height + 4;
        }
    }
}
