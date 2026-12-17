using System;
using System.Collections.Generic;

namespace BanlistExtra
{
    /// <summary>
    /// 读一遍 Banlist.txt 得到的只读快照。插件只在文件真的变化时重读，
    /// 界面上的数字都从这里现算，避免解析和统计各存一份以后对不上。
    /// </summary>
    public sealed class BanlistSnapshot
    {
        public BanlistSnapshot()
        {
            FilePath = string.Empty;
            Format = string.Empty;
            Error = string.Empty;
            Rules = new List<BanlistRule>();
            TriedPaths = new List<string>();
            UnknownLines = new List<string>();
        }

        /// <summary>实际读到的文件；没读到时为空字符串。</summary>
        public string FilePath { get; set; }

        /// <summary>找不到 / 读不了的原因；正常显示时为空字符串。</summary>
        public string Error { get; set; }

        /// <summary>Banlist.txt 里的 Format 行（当前只有 Mixed）。</summary>
        public string Format { get; set; }

        /// <summary>文件里认出来的规则，顺序与文件一致。</summary>
        public IList<BanlistRule> Rules { get; private set; }

        /// <summary>找不到文件时尝试过的所有路径，错误页会逐条列出来。</summary>
        public IList<string> TriedPaths { get; private set; }

        /// <summary>看不懂、被跳过的原始行。</summary>
        public IList<string> UnknownLines { get; private set; }

        /// <summary>读取成功的时刻。</summary>
        public DateTime LoadedAt { get; set; }

        /// <summary>文件的最后写入时间；界面用它判断要不要重读。</summary>
        public DateTime FileStamp { get; set; }

        /// <summary>true 表示这次读取成功，界面可以画图。</summary>
        public bool Exists
        {
            get
            {
                return !string.IsNullOrEmpty(FilePath) &&
                    string.IsNullOrEmpty(Error);
            }
        }

        /// <summary>规则条数，即文件里的有效行数。</summary>
        public int RuleCount
        {
            get { return Rules.Count; }
        }

        /// <summary>所有规则涉及的卡片总数。</summary>
        public int CardCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Rules.Count; i++)
                    total += Rules[i].Cards.Length;
                return total;
            }
        }

        /// <summary>被禁止的卡片数（Banned 行）。</summary>
        public int BannedCards
        {
            get { return SumCards("Banned", -1); }
        }

        /// <summary>Limit N 的卡片数；<paramref name="amount"/> 传 -1 表示不限档位。</summary>
        public int LimitCards(int amount)
        {
            return SumCards("Limit", amount);
        }

        /// <summary>Choose 行的卡片数。</summary>
        public int ChooseCards
        {
            get { return SumCards("Choose", -1); }
        }

        /// <summary>Choose 行的条数（“几组里选 N 张”）。</summary>
        public int ChooseGroups
        {
            get { return CountRules("Choose", -1); }
        }

        /// <summary>Limit 行的条数。</summary>
        public int LimitGroups
        {
            get { return CountRules("Limit", -1); }
        }

        /// <summary>按规则种类和档位累加卡片数。</summary>
        public int SumCards(string kind, int amount)
        {
            int total = 0;
            for (int i = 0; i < Rules.Count; i++)
            {
                BanlistRule rule = Rules[i];
                if (!string.Equals(rule.Kind, kind, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (amount >= 0 && rule.Amount != amount)
                    continue;
                total += rule.Cards.Length;
            }
            return total;
        }

        /// <summary>按规则种类和档位数规则条数。</summary>
        public int CountRules(string kind, int amount)
        {
            int total = 0;
            for (int i = 0; i < Rules.Count; i++)
            {
                BanlistRule rule = Rules[i];
                if (!string.Equals(rule.Kind, kind, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (amount >= 0 && rule.Amount != amount)
                    continue;
                total++;
            }
            return total;
        }

        /// <summary>涉及多少个系列（只看卡号斜杠前面的名字）。</summary>
        public int SeriesCount
        {
            get
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < Rules.Count; i++)
                {
                    string[] cards = Rules[i].Cards;
                    for (int c = 0; c < cards.Length; c++)
                        seen.Add(SeriesOf(cards[c]));
                }

                return seen.Count;
            }
        }

        /// <summary>卡号里斜杠前面那段就是系列前缀，没有斜杠时归到“其它”。</summary>
        public static string SeriesOf(string card)
        {
            if (string.IsNullOrEmpty(card))
                return "其它";

            int slash = card.IndexOf('/');
            return slash > 0 ? card.Substring(0, slash) : "其它";
        }
    }
}
