using System;
using System.Collections.Generic;
using System.Drawing;

namespace TierListExtra
{
    /// <summary>
    /// T 表的一个等级行（S / A / B / C / D，或用户自己加的行）。
    /// 名字和颜色都保存在 TierList.txt 里，所以下次打开还是同一套。
    /// </summary>
    internal sealed class TierListTier
    {
        public TierListTier(string name, Color color)
        {
            Name = string.IsNullOrEmpty(name) ? "新等级" : name;
            Color = color;
            Cards = new List<TierListCard>();
        }

        /// <summary>行名，例如 S。</summary>
        public string Name { get; set; }

        /// <summary>行标签的底色。</summary>
        public Color Color { get; set; }

        /// <summary>这一行里的卡，顺序就是显示顺序。</summary>
        public List<TierListCard> Cards { get; private set; }
    }

    /// <summary>
    /// 一整张 T 表：标题 + 若干等级行 + 一行“未分配”的卡池。
    /// 卡池里的卡是刚从卡表 / 图片导入、还没拖进等级行的。
    ///
    /// 这里只负责数据操作，不认识控件和文件格式；界面改完数据后由页面
    /// 负责保存。
    /// </summary>
    internal sealed class TierListDocument
    {
        /// <summary>默认标题，第一次打开插件时显示。</summary>
        public const string DefaultTitle = "我的 T 表";

        /// <summary>默认六行的颜色，新增行时按顺序循环使用。</summary>
        internal static readonly Color[] DefaultTierColors =
        {
            Color.FromArgb(231, 76, 60),    // 6 红
            Color.FromArgb(243, 156, 18),   // 5 橙
            Color.FromArgb(241, 196, 15),   // 4 黄
            Color.FromArgb(46, 204, 113),   // 3 绿
            Color.FromArgb(52, 152, 219),   // 2 蓝
            Color.FromArgb(155, 89, 182)    // 1 紫
        };

        /// <summary>默认的等级行名，从上到下 6 到 1。</summary>
        internal static readonly string[] DefaultTierNames =
            { "6", "5", "4", "3", "2", "1" };

        public TierListDocument()
        {
            Title = DefaultTitle;
            Tiers = new List<TierListTier>();
            Pool = new List<TierListCard>();
        }

        /// <summary>T 表标题，显示在板子顶部，也写进导出的图片。</summary>
        public string Title { get; set; }

        /// <summary>等级行，从上到下就是这里的顺序。</summary>
        public List<TierListTier> Tiers { get; private set; }

        /// <summary>还没分配等级的卡。</summary>
        public List<TierListCard> Pool { get; private set; }

        /// <summary>卡池 + 所有等级行的卡片总数。</summary>
        public int CardCount
        {
            get
            {
                int count = Pool.Count;
                for (int i = 0; i < Tiers.Count; i++)
                    count += Tiers[i].Cards.Count;
                return count;
            }
        }

        /// <summary>新建一份带 6/5/4/3/2/1 六行、空卡池的 T 表。</summary>
        public static TierListDocument CreateDefault()
        {
            var document = new TierListDocument();
            AddDefaultTiers(document);
            return document;
        }

        /// <summary>按默认名字和颜色把六行加满（读文件时一行等级都没有也走这里）。</summary>
        public static void AddDefaultTiers(TierListDocument document)
        {
            if (document == null)
                return;

            for (int i = 0; i < DefaultTierNames.Length; i++)
            {
                document.Tiers.Add(new TierListTier(DefaultTierNames[i],
                    DefaultTierColors[i]));
            }
        }

        /// <summary>
        /// 卡所在的行号：-1 表示卡池，-2 表示文档里没有这张卡。
        /// 先按对象引用找，找不到再按 <see cref="TierListCard.Key"/> 兜底：
        /// 撤销会把整份文档换成新的卡对象，界面上还拿着旧引用时也能找到。
        /// </summary>
        public int TierIndexOf(TierListCard card)
        {
            if (card == null)
                return -2;

            if (IndexOf(Pool, card) >= 0)
                return -1;

            for (int i = 0; i < Tiers.Count; i++)
            {
                if (IndexOf(Tiers[i].Cards, card) >= 0)
                    return i;
            }

            return -2;
        }

        /// <summary>按卡号找卡；卡号重复时返回最先找到的那张。</summary>
        public TierListCard FindCard(string code)
        {
            if (string.IsNullOrEmpty(code))
                return null;

            for (int i = 0; i < Pool.Count; i++)
            {
                if (string.Equals(Pool[i].Code, code, StringComparison.OrdinalIgnoreCase))
                    return Pool[i];
            }

            for (int i = 0; i < Tiers.Count; i++)
            {
                List<TierListCard> cards = Tiers[i].Cards;
                for (int j = 0; j < cards.Count; j++)
                {
                    if (string.Equals(cards[j].Code, code,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return cards[j];
                    }
                }
            }

            return null;
        }

        /// <summary>文档里是否已经有这张卡（按 <see cref="TierListCard.Key"/>）。</summary>
        public bool Contains(TierListCard card)
        {
            if (card == null)
                return false;

            string key = card.Key;
            for (int i = 0; i < Pool.Count; i++)
            {
                if (string.Equals(Pool[i].Key, key, StringComparison.Ordinal))
                    return true;
            }

            for (int i = 0; i < Tiers.Count; i++)
            {
                List<TierListCard> cards = Tiers[i].Cards;
                for (int j = 0; j < cards.Count; j++)
                {
                    if (string.Equals(cards[j].Key, key, StringComparison.Ordinal))
                        return true;
                }
            }

            return false;
        }

        /// <summary>把卡加到卡池末尾；已经在文档里的卡跳过，返回是否加了新卡。</summary>
        public bool AddToPool(TierListCard card)
        {
            if (card == null || Contains(card))
                return false;

            Pool.Add(card);
            return true;
        }

        /// <summary>
        /// 把卡移到某一行（-1 是卡池）的第 <paramref name="index"/> 个位置。
        /// 同一行内移动时先去掉再插入，索引会自动修正，所以“拖回原位置”
        /// 返回 false（没有变化，界面也不必保存）。
        /// </summary>
        public bool Move(TierListCard card, int targetTier, int index)
        {
            if (card == null || targetTier < -1 || targetTier >= Tiers.Count)
                return false;

            int sourceTier = TierIndexOf(card);
            if (sourceTier == -2)
                return false;

            List<TierListCard> source = sourceTier == -1
                ? Pool
                : Tiers[sourceTier].Cards;
            List<TierListCard> target = targetTier == -1
                ? Pool
                : Tiers[targetTier].Cards;

            int sourceIndex = IndexOf(source, card);
            if (sourceIndex < 0)
                return false;

            if (ReferenceEquals(source, target) &&
                (index == sourceIndex || index == sourceIndex + 1))
            {
                return false;
            }

            // 按 Key 兜底找到的可能是另一份实例，移动的是文档里那一张。
            TierListCard moving = source[sourceIndex];
            source.RemoveAt(sourceIndex);
            if (ReferenceEquals(source, target) && index > sourceIndex)
                index--;
            if (index < 0)
                index = 0;
            if (index > target.Count)
                index = target.Count;
            target.Insert(index, moving);
            return true;
        }

        /// <summary>把卡从文档里拿掉（不删除卡图文件）。</summary>
        public bool Remove(TierListCard card)
        {
            if (card == null)
                return false;

            int index = IndexOf(Pool, card);
            if (index >= 0)
            {
                Pool.RemoveAt(index);
                return true;
            }

            for (int i = 0; i < Tiers.Count; i++)
            {
                index = IndexOf(Tiers[i].Cards, card);
                if (index >= 0)
                {
                    Tiers[i].Cards.RemoveAt(index);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 在末尾加一行；名字重复时自动加序号（S 已存在就是 S2）。
        /// </summary>
        public TierListTier AddTier(string name, Color color)
        {
            string unique = (name ?? string.Empty).Trim();
            if (unique.Length == 0)
                unique = "新等级";
            if (FindTierByName(unique) != null)
            {
                int suffix = 2;
                while (FindTierByName(unique + suffix) != null)
                    suffix++;
                unique += suffix.ToString();
            }

            var tier = new TierListTier(unique, color);
            Tiers.Add(tier);
            return tier;
        }

        /// <summary>删除一行，行里的卡回到卡池末尾，不会丢卡。</summary>
        public bool RemoveTier(int index)
        {
            if (index < 0 || index >= Tiers.Count)
                return false;

            List<TierListCard> cards = Tiers[index].Cards;
            for (int i = 0; i < cards.Count; i++)
                Pool.Add(cards[i]);
            cards.Clear();
            Tiers.RemoveAt(index);
            return true;
        }

        /// <summary>把一行上移 / 下移；越界时返回 false。</summary>
        public bool MoveTier(int index, int delta)
        {
            int target = index + delta;
            if (index < 0 || index >= Tiers.Count ||
                target < 0 || target >= Tiers.Count)
            {
                return false;
            }

            TierListTier tier = Tiers[index];
            Tiers.RemoveAt(index);
            Tiers.Insert(target, tier);
            return true;
        }

        /// <summary>清空所有卡（等级行本身保留）。</summary>
        public void ClearCards()
        {
            Pool.Clear();
            for (int i = 0; i < Tiers.Count; i++)
                Tiers[i].Cards.Clear();
        }

        /// <summary>用另一份文档替换标题、行和卡池（撤销时用）。</summary>
        public void CopyFrom(TierListDocument other)
        {
            if (other == null)
                return;

            Title = other.Title;
            Tiers.Clear();
            for (int i = 0; i < other.Tiers.Count; i++)
            {
                TierListTier source = other.Tiers[i];
                var tier = new TierListTier(source.Name, source.Color);
                tier.Cards.AddRange(source.Cards);
                Tiers.Add(tier);
            }

            Pool.Clear();
            Pool.AddRange(other.Pool);
        }

        private TierListTier FindTierByName(string name)
        {
            for (int i = 0; i < Tiers.Count; i++)
            {
                if (string.Equals(Tiers[i].Name, name,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return Tiers[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 卡在列表里的位置：先按对象引用找，找不到再按
        /// <see cref="TierListCard.Key"/> 找。撤销把整份文档换成新对象之后，
        /// 界面上还拿着旧引用，这时按 Key 兜底才不会“点了删除却什么都没发生”。
        /// </summary>
        private static int IndexOf(List<TierListCard> cards, TierListCard card)
        {
            if (cards == null || card == null)
                return -1;

            int index = IndexOfReference(cards, card);
            if (index >= 0)
                return index;

            string key = card.Key;
            for (int i = 0; i < cards.Count; i++)
            {
                if (string.Equals(cards[i].Key, key, StringComparison.Ordinal))
                    return i;
            }

            return -1;
        }

        private static int IndexOfReference(List<TierListCard> cards,
            TierListCard card)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (ReferenceEquals(cards[i], card))
                    return i;
            }
            return -1;
        }
    }
}

