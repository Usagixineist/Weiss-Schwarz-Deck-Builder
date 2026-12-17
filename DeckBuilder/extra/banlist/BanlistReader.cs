using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BanlistExtra
{
    /// <summary>
    /// Banlist.txt 的读取器。文件每行一条规则：
    /// <c>Banned 卡号</c>、<c>Limit 1 卡号</c>、<c>Choose 3 卡号 卡号 卡号</c>，
    /// 另有 <c>Format Mixed</c> 这样的说明行；<c>#</c>、<c>;</c>、<c>//</c>
    /// 开头是注释。看不懂的行不抛异常，记进
    /// <see cref="BanlistSnapshot.UnknownLines"/>，页面会提示忽略了几行。
    /// </summary>
    public static class BanlistReader
    {
        private static readonly char[] Separators = new char[] { ' ', '\t' };

        /// <summary>
        /// 按顺序试 <paramref name="candidates"/>，用第一个存在的文件；都找不到时
        /// 返回带 <see cref="BanlistSnapshot.Error"/> 的空快照，由页面画错误说明。
        /// </summary>
        public static BanlistSnapshot Load(IList<string> candidates)
        {
            var snapshot = new BanlistSnapshot();
            string path = null;
            if (candidates != null)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    string candidate = candidates[i];
                    if (string.IsNullOrEmpty(candidate))
                        continue;

                    snapshot.TriedPaths.Add(candidate);
                    if (path == null && File.Exists(candidate))
                        path = candidate;
                }
            }

            if (path == null)
            {
                snapshot.Error = "没有找到 Banlist.txt。";
                return snapshot;
            }

            string[] lines;
            try
            {
                snapshot.FileStamp = File.GetLastWriteTime(path);
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                snapshot.Error = "读取 Banlist.txt 失败：" + ex.Message;
                return snapshot;
            }

            snapshot.FilePath = path;
            snapshot.LoadedAt = DateTime.Now;
            Parse(snapshot, lines);
            return snapshot;
        }

        private static void Parse(BanlistSnapshot snapshot, string[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i] == null ? string.Empty : lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' ||
                    line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                string[] tokens = line.Split(Separators,
                    StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length == 0)
                    continue;

                string keyword = tokens[0];
                if (string.Equals(keyword, "Format", StringComparison.OrdinalIgnoreCase))
                {
                    snapshot.Format = tokens.Length > 1
                        ? string.Join(" ", tokens, 1, tokens.Length - 1)
                        : string.Empty;
                    continue;
                }

                if (string.Equals(keyword, "Banned", StringComparison.OrdinalIgnoreCase))
                {
                    if (tokens.Length < 2)
                    {
                        snapshot.UnknownLines.Add(line);
                        continue;
                    }

                    snapshot.Rules.Add(new BanlistRule("Banned", 0, Tail(tokens, 1)));
                    continue;
                }

                if (string.Equals(keyword, "Limit", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(keyword, "Choose", StringComparison.OrdinalIgnoreCase))
                {
                    int amount;
                    if (tokens.Length < 3 ||
                        !int.TryParse(tokens[1], NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out amount) ||
                        amount <= 0)
                    {
                        snapshot.UnknownLines.Add(line);
                        continue;
                    }

                    string kind = string.Equals(keyword, "Limit",
                        StringComparison.OrdinalIgnoreCase) ? "Limit" : "Choose";
                    snapshot.Rules.Add(new BanlistRule(kind, amount, Tail(tokens, 2)));
                    continue;
                }

                snapshot.UnknownLines.Add(line);
            }
        }

        /// <summary>取 <paramref name="tokens"/> 从 <paramref name="start"/> 开始的副本。</summary>
        private static string[] Tail(string[] tokens, int start)
        {
            int count = tokens.Length - start;
            if (count <= 0)
                return new string[0];

            var result = new string[count];
            Array.Copy(tokens, start, result, 0, count);
            return result;
        }
    }
}
