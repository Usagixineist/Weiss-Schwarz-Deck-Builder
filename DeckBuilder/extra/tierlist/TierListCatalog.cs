using System;
using System.Collections.Generic;
using System.Drawing;
using WeissDeckBuilder.Data;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.Models;

namespace TierListExtra
{
    /// <summary>
    /// 从卡表里挑卡的目录：按系列列出所有卡号，转成 <see cref="TierListCard"/>。
    /// 只读主程序已经加载的 <see cref="CardDatabase"/>，不碰文件。
    /// </summary>
    internal static class TierListCatalog
    {
        /// <summary>侧栏里的系列名列表；没有数据库时返回空列表。</summary>
        public static IList<string> SeriesNames(CardDatabase database)
        {
            var names = new List<string>();
            if (database == null)
                return names;

            try
            {
                IList<string> source = database.SeriesNames;
                for (int i = 0; i < source.Count; i++)
                {
                    string name = source[i];
                    if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                        names.Add(name);
                }
            }
            catch (Exception)
            {
                // 卡表元数据损坏时只显示空列表，挑卡页面仍然可以打开。
            }

            names.Sort(StringComparer.CurrentCulture);
            return names;
        }

        /// <summary>
        /// 某个系列的全部卡，按卡号排序。系列不存在或解析失败返回空列表，
        /// 错误写进 <paramref name="error"/>，界面可以提示但不用中断。
        /// </summary>
        public static IList<TierListCard> LoadSeries(CardDatabase database,
            string seriesName, out string error)
        {
            error = string.Empty;
            var cards = new List<TierListCard>();
            if (database == null || string.IsNullOrEmpty(seriesName))
            {
                if (database == null)
                    error = "没有可用的卡表数据。";
                return cards;
            }

            SeriesDefinition series = null;
            try
            {
                series = database.GetSeries(seriesName);
            }
            catch (Exception ex)
            {
                error = "读取系列失败：" + ex.Message;
                return cards;
            }

            if (series == null)
            {
                error = "卡表里没有系列“" + seriesName + "”。";
                return cards;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (WeissCard card in series.EnumerateCards())
                {
                    if (card == null || string.IsNullOrEmpty(card.Id))
                        continue;
                    if (!seen.Add(card.Id))
                        continue;

                    TierListCard entry = TierListCard.FromCard(card);
                    if (entry != null)
                        cards.Add(entry);
                }
            }
            catch (Exception ex)
            {
                error = "读取系列“" + seriesName + "”失败：" + ex.Message;
            }

            cards.Sort(delegate(TierListCard left, TierListCard right)
            {
                return string.Compare(left.Code, right.Code,
                    StringComparison.OrdinalIgnoreCase);
            });
            return cards;
        }
    }
}
