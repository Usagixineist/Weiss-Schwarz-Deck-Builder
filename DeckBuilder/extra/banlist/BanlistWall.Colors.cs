using System;
using System.Drawing;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>规则档位到颜色的映射：越严格越红，选卡组沿用界面的强调色。</summary>
    internal sealed partial class BanlistWall
    {
        private static readonly Color TierOrange = Color.FromArgb(251, 146, 60);
        private static readonly Color TierAmber = Color.FromArgb(250, 204, 21);
        private static readonly Color TierLime = Color.FromArgb(163, 230, 53);

        /// <summary>规则对应的框线颜色，深浅主题里分别取对比度足够的一档。</summary>
        private static Color RuleColor(string kind, int amount)
        {
            if (string.Equals(kind, "Banned", StringComparison.Ordinal))
                return AppTheme.IsDark ? AppTheme.Danger : Color.FromArgb(185, 28, 28);
            if (string.Equals(kind, "Limit", StringComparison.Ordinal))
                return LimitColor(amount);
            return AppTheme.IsDark ? AppTheme.Accent : Color.FromArgb(29, 78, 216);
        }

        private static Color LimitColor(int amount)
        {
            if (AppTheme.IsDark)
            {
                if (amount >= 3) return TierLime;
                return amount == 2 ? TierAmber : TierOrange;
            }

            if (amount >= 3) return Color.FromArgb(77, 124, 15);
            return amount == 2 ? Color.FromArgb(161, 98, 7) : Color.FromArgb(194, 65, 12);
        }

        /// <summary>
        /// 角标底色：用规则色的深色版本填满，保证白字在浅色主题里也读得清。
        /// 返回 null 表示规则色本身已经足够深，直接用规则色。
        /// </summary>
        private static Color BadgeBackColor(Color rule)
        {
            int luminance = (rule.R * 299 + rule.G * 587 + rule.B * 114) / 1000;
            if (luminance <= 130)
                return rule;

            return Color.FromArgb(
                (int)Math.Round(rule.R * 0.55),
                (int)Math.Round(rule.G * 0.55),
                (int)Math.Round(rule.B * 0.55));
        }
    }
}
