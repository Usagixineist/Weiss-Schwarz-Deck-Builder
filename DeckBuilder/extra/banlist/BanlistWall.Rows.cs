using System;
using System.Collections.Generic;
using WeissDeckBuilder.Data;

namespace BanlistExtra
{
    /// <summary>
    /// 按系列切行：卡号先交给主程序的系列元数据换成系列名（DC/W01-091 →
    /// 约会大作战），每个系列一行，行内保持 Banlist.txt 里的卡片顺序。
    /// 同一个前缀同时挂在总括系列和单独系列时，用同一条规则里的其它卡确定
    /// 该规则的系列归属；元数据里查不到的名字直接当前缀用，所以新卡包不会漏卡。
    /// </summary>
    internal sealed partial class BanlistWall
    {
        private void BuildRows(BanlistSnapshot snapshot)
        {
            _rows.Clear();
            _tiles.Clear();
            _legend.Clear();
            if (snapshot == null || !snapshot.Exists)
                return;

            var byName = new Dictionary<string, WallRow>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < snapshot.Rules.Count; i++)
            {
                BanlistRule rule = snapshot.Rules[i];
                string[] ruleSeries = ResolveRuleSeries(rule);
                for (int c = 0; c < rule.Cards.Length; c++)
                {
                    string code = rule.Cards[c];
                    string series = ruleSeries[c];

                    WallRow row;
                    if (!byName.TryGetValue(series, out row))
                    {
                        row = new WallRow(series);
                        byName[series] = row;
                        _rows.Add(row);
                    }

                    string prefix = DeckDefinition.GetPrefix(code);
                    if (prefix.Length > 0 && !row.Prefixes.Contains(prefix))
                        row.Prefixes.Add(prefix);

                    var tile = new WallTile(code, rule.Kind, rule.Amount,
                        rule.ShortLabel, i);
                    row.Tiles.Add(tile);
                    _tiles.Add(tile);
                }
            }

            // 系列按名字排序，找某个系列时不用在文件顺序里翻。
            _rows.Sort(delegate (WallRow a, WallRow b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });

            for (int i = 0; i < _rows.Count; i++)
                FinishRow(_rows[i]);

            BuildLegend(snapshot);
        }

        /// <summary>
        /// 一条规则里的卡应该落到哪些系列行。元数据里同一个前缀可能同时挂在
        /// 总括系列和单独系列下（例如 Key 和 Summer Pockets 都声明了
        /// Ksm/W102），只按卡号解析会把同一张卡全都塞进排在前面的那个系列。
        /// 这里先用这条规则里只有唯一候选的卡确定“锚点系列”，有歧义的卡优先
        /// 跟着锚点走；只有一张卡的规则没有上下文，沿用候选列表的第一个。
        /// </summary>
        private string[] ResolveRuleSeries(BanlistRule rule)
        {
            int count = rule.Cards.Length;
            var candidates = new string[count][];
            for (int i = 0; i < count; i++)
                candidates[i] = _images.ResolveSeriesCandidates(rule.Cards[i]);

            string anchor = null;
            int bestCount = 0;
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < count; i++)
            {
                if (candidates[i].Length != 1)
                    continue;

                string name = candidates[i][0];
                int seen;
                counts.TryGetValue(name, out seen);
                seen++;
                counts[name] = seen;
                if (seen > bestCount)
                {
                    bestCount = seen;
                    anchor = name;
                }
            }

            // 整条规则都是重复前缀时退一步：看哪个候选在规则里出现得最多。
            if (anchor == null)
            {
                for (int i = 0; i < count; i++)
                {
                    for (int j = 0; j < candidates[i].Length; j++)
                    {
                        string name = candidates[i][j];
                        int seen;
                        counts.TryGetValue(name, out seen);
                        seen++;
                        counts[name] = seen;
                        if (seen > bestCount)
                        {
                            bestCount = seen;
                            anchor = name;
                        }
                    }
                }
            }

            var result = new string[count];
            for (int i = 0; i < count; i++)
            {
                string[] list = candidates[i];
                if (list.Length == 0)
                {
                    result[i] = "其它";
                    continue;
                }

                if (list.Length == 1)
                {
                    result[i] = list[0];
                    continue;
                }

                string chosen = list[0];
                if (!string.IsNullOrEmpty(anchor))
                {
                    for (int j = 0; j < list.Length; j++)
                    {
                        if (string.Equals(list[j], anchor,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            chosen = anchor;
                            break;
                        }
                    }
                }

                result[i] = chosen;
            }

            return result;
        }

        /// <summary>补齐一行的缩写、张数和规则分布，并挑出选拔组。</summary>
        private static void FinishRow(WallRow row)
        {
            row.Abbreviation = JoinPrefixes(row.Prefixes);
            row.Summary = row.Tiles.Count + " 张";
            row.RuleSummary = BuildRuleSummary(row.Tiles);
            BuildGroups(row);
        }

        /// <summary>
        /// 把这一行里同一组选拔卡挑出来：一条 Choose N 规则的那几张卡在行内
        /// 是连着的，交给排版画成一个大框；只有一张的不算组。
        /// </summary>
        private static void BuildGroups(WallRow row)
        {
            row.Groups.Clear();
            int i = 0;
            while (i < row.Tiles.Count)
            {
                WallTile tile = row.Tiles[i];
                if (!IsChoose(tile.Kind))
                {
                    i++;
                    continue;
                }

                int end = i + 1;
                while (end < row.Tiles.Count &&
                    row.Tiles[end].RuleIndex == tile.RuleIndex)
                {
                    end++;
                }

                if (end - i > 1)
                {
                    var group = new WallGroup(i, tile.RuleIndex, tile.Kind,
                        tile.Amount);
                    for (int t = i; t < end; t++)
                        group.Tiles.Add(row.Tiles[t]);
                    row.Groups.Add(group);
                }

                i = end;
            }
        }

        private static bool IsChoose(string kind)
        {
            return string.Equals(kind, "Choose", StringComparison.Ordinal);
        }

        /// <summary>卡号前缀用 / 连接；太长的只列前三个，后面写“等”。</summary>
        private static string JoinPrefixes(List<string> prefixes)
        {
            if (prefixes.Count == 0)
                return string.Empty;

            const int max = 3;
            int take = Math.Min(prefixes.Count, max);
            var parts = new string[take];
            for (int i = 0; i < take; i++)
                parts[i] = prefixes[i];

            return string.Join("/", parts) +
                (take < prefixes.Count ? " 等" : string.Empty);
        }

        /// <summary>这一行里各档规则各有多少张，例如“禁 1 · 限 2 · 选 3”。</summary>
        private static string BuildRuleSummary(List<WallTile> tiles)
        {
            var ranks = new List<int>();
            var labels = new List<string>();
            var counts = new List<int>();

            for (int i = 0; i < tiles.Count; i++)
            {
                WallTile tile = tiles[i];
                int rank = RuleRank(tile.Kind, tile.Amount);
                int index = ranks.IndexOf(rank);
                if (index < 0)
                {
                    ranks.Add(rank);
                    labels.Add(RuleLabel(tile.Kind, tile.Amount));
                    counts.Add(1);
                }
                else
                {
                    counts[index] = counts[index] + 1;
                }
            }

            // 固定成 禁 → 限 1 → 限 2 → 选 2 …，不受文件书写顺序影响。
            for (int i = 1; i < ranks.Count; i++)
            {
                int rank = ranks[i];
                string label = labels[i];
                int count = counts[i];
                int j = i - 1;
                while (j >= 0 && ranks[j] > rank)
                {
                    ranks[j + 1] = ranks[j];
                    labels[j + 1] = labels[j];
                    counts[j + 1] = counts[j];
                    j--;
                }

                ranks[j + 1] = rank;
                labels[j + 1] = label;
                counts[j + 1] = count;
            }

            var parts = new string[labels.Count];
            for (int i = 0; i < labels.Count; i++)
                parts[i] = labels[i] + "×" + counts[i];
            return string.Join(" · ", parts);
        }

        /// <summary>排序用的权值：禁 0、限 N 10+N、选 N 100+N。</summary>
        private static int RuleRank(string kind, int amount)
        {
            if (string.Equals(kind, "Banned", StringComparison.Ordinal))
                return 0;
            if (string.Equals(kind, "Limit", StringComparison.Ordinal))
                return 10 + amount;
            if (string.Equals(kind, "Choose", StringComparison.Ordinal))
                return 100 + amount;
            return 200;
        }

        /// <summary>图例和角标上的短标签：禁 / 限 1 / 选 3。</summary>
        private static string RuleLabel(string kind, int amount)
        {
            if (string.Equals(kind, "Banned", StringComparison.Ordinal))
                return "禁";
            return (string.Equals(kind, "Limit", StringComparison.Ordinal)
                ? "限 " : "选 ") + amount;
        }

        /// <summary>顶部图例：文件里出现过的每一档规则一条，按档位排序。</summary>
        private void BuildLegend(BanlistSnapshot snapshot)
        {
            for (int i = 0; i < snapshot.Rules.Count; i++)
            {
                BanlistRule rule = snapshot.Rules[i];
                int rank = RuleRank(rule.Kind, rule.Amount);
                bool seen = false;
                for (int j = 0; j < _legend.Count; j++)
                {
                    if (RuleRank(_legend[j].Kind, _legend[j].Amount) == rank)
                    {
                        seen = true;
                        break;
                    }
                }

                if (seen)
                    continue;

                _legend.Add(new WallLegendItem(rule.ShortLabel, rule.Kind,
                    rule.Amount));
            }

            for (int i = 1; i < _legend.Count; i++)
            {
                WallLegendItem item = _legend[i];
                int rank = RuleRank(item.Kind, item.Amount);
                int j = i - 1;
                while (j >= 0 &&
                    RuleRank(_legend[j].Kind, _legend[j].Amount) > rank)
                {
                    _legend[j + 1] = _legend[j];
                    j--;
                }

                _legend[j + 1] = item;
            }
        }
    }
}
