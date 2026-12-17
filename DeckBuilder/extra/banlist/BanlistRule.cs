using System;

namespace BanlistExtra
{
    /// <summary>
    /// Banlist.txt 里的一条规则，对应一行：<c>Banned 卡号</c>、
    /// <c>Limit 1 卡号</c> 或 <c>Choose 3 卡号 卡号 卡号</c>。
    /// </summary>
    public sealed class BanlistRule
    {
        public BanlistRule(string kind, int amount, string[] cards)
        {
            Kind = kind;
            Amount = amount;
            Cards = cards ?? new string[0];
        }

        /// <summary>Banned / Limit / Choose，已经统一成文件里的写法。</summary>
        public string Kind { get; private set; }

        /// <summary>Limit N / Choose N 里的 N；Banned 固定为 0。</summary>
        public int Amount { get; private set; }

        /// <summary>这一行涉及的卡号。</summary>
        public string[] Cards { get; private set; }

        /// <summary>明细行左侧的短标签：禁 / 限 1 / 选 3。</summary>
        public string ShortLabel
        {
            get
            {
                if (string.Equals(Kind, "Banned", StringComparison.Ordinal))
                    return "禁";
                if (string.Equals(Kind, "Limit", StringComparison.Ordinal))
                    return "限 " + Amount;
                if (string.Equals(Kind, "Choose", StringComparison.Ordinal))
                    return "选 " + Amount;
                return Kind;
            }
        }
    }
}
