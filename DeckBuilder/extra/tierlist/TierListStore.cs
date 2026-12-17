using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using WeissDeckBuilder.Data;
using WeissDeckBuilder.Extras;

namespace TierListExtra
{
    /// <summary>
    /// TierList.txt 的读写。格式是逐行的 key=value，方便用户直接手改，
    /// 也方便撤销栈保存整份文档的快照：
    ///
    /// <code>
    /// version=1
    /// title=我的 T 表
    /// tier=S|#e74c3c
    /// card=0|BD/W125-001|BD|W125-001|C:\...\a.png|BanG Dream!|BD
    /// card=-1|S83-001||S83-001||||
    /// </code>
    ///
    /// card 的第一个字段是行号（-1 = 卡池，其余对应 tier 的排列顺序），
    /// 后面依次是卡号、作品缩写、系列编号、卡图路径、系列名、卡图上的说明
    /// （说明留空表示按卡号自动取作品缩写，老文件没有最后这个字段）。
    /// </summary>
    internal static class TierListStore
    {
        /// <summary>插件目录里的数据文件名。</summary>
        public const string FileName = "TierList.txt";

        private const string Header =
            "# T表数据：每行 tier=行名|颜色，card=行号|卡号|作品缩写|系列编号|卡图|系列名（-1 是未分配）。";

        /// <summary>旧版本的默认行名；用来认出“一次都没改过的默认表”。</summary>
        private static readonly string[] LegacyTierNames =
            { "S", "A", "B", "C", "D" };

        /// <summary>
        /// 数据文件位置：插件目录（extras.log 的同级兄弟目录）里的 TierList.txt。
        /// 插件清单拿不到路径时退回程序旁边的 extra\tierlist。
        /// </summary>
        public static string DefaultPath(IExtraHost host)
        {
            string folder = host != null && host.Info != null
                ? host.Info.FolderPath
                : string.Empty;
            if (string.IsNullOrEmpty(folder))
            {
                string root = ExtraPaths.RootDirectory();
                folder = string.IsNullOrEmpty(root)
                    ? string.Empty
                    : Path.Combine(root, "tierlist");
            }

            return string.IsNullOrEmpty(folder)
                ? FileName
                : Path.Combine(folder, FileName);
        }

        /// <summary>读文件；不存在或读坏了返回 null，由调用方决定用默认文档。</summary>
        public static TierListDocument Load(string path, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;

            try
            {
                var lines = new List<string>();
                using (StreamReader reader = TextFileReader.Open(path))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        lines.Add(line);
                }

                TierListDocument document = Parse(lines, out error);
                return document;
            }
            catch (IOException ex)
            {
                error = ex.Message;
                return null;
            }
            catch (UnauthorizedAccessException ex)
            {
                error = ex.Message;
                return null;
            }
        }

        /// <summary>写文件；先写临时文件再替换，写一半断电不会毁掉原数据。</summary>
        public static bool Save(string path, TierListDocument document,
            out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path) || document == null)
            {
                error = "没有可保存的路径或数据。";
                return false;
            }

            string temp = path + ".tmp";
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                    Directory.CreateDirectory(folder);

                File.WriteAllText(temp, Serialize(document),
                    new UTF8Encoding(false));

                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
                return true;
            }
            catch (IOException ex)
            {
                error = ex.Message;
            }
            catch (UnauthorizedAccessException ex)
            {
                error = ex.Message;
            }
            catch (NotSupportedException ex)
            {
                error = ex.Message;
            }

            try
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return false;
        }

        /// <summary>把文档写成文本，撤销栈也复用这份快照。</summary>
        public static string Serialize(TierListDocument document)
        {
            var text = new StringBuilder();
            text.AppendLine(Header);
            text.AppendLine("version=1");
            text.AppendLine("title=" + Escape(document.Title));

            for (int i = 0; i < document.Tiers.Count; i++)
            {
                TierListTier tier = document.Tiers[i];
                text.AppendLine("tier=" + Escape(tier.Name) + "|" +
                    ColorText(tier.Color));
            }

            for (int i = 0; i < document.Tiers.Count; i++)
            {
                List<TierListCard> cards = document.Tiers[i].Cards;
                for (int j = 0; j < cards.Count; j++)
                    text.AppendLine(CardLine(i, cards[j]));
            }

            for (int i = 0; i < document.Pool.Count; i++)
                text.AppendLine(CardLine(-1, document.Pool[i]));

            return text.ToString();
        }
        /// <summary>
        /// 解析文本。坏行直接跳过（用户手改出错时不至于整张表打不开），
        /// 只要有一行能用就算读成功。
        /// </summary>
        public static TierListDocument Parse(IList<string> lines, out string error)
        {
            error = string.Empty;
            var document = new TierListDocument();
            document.Title = TierListDocument.DefaultTitle;

            var records = new List<CardRecord>();
            int badLines = 0;

            for (int i = 0; i < lines.Count; i++)
            {
                string line = (lines[i] ?? string.Empty).Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;

                int equal = line.IndexOf('=');
                if (equal <= 0)
                {
                    badLines++;
                    continue;
                }

                string key = line.Substring(0, equal).Trim().ToLowerInvariant();
                string value = line.Substring(equal + 1);

                if (key == "title")
                {
                    document.Title = value.Trim();
                }
                else if (key == "tier")
                {
                    string[] fields = value.Split(new[] { '|' }, 2);
                    string name = fields.Length > 0 ? fields[0].Trim() : string.Empty;
                    Color color = fields.Length > 1
                        ? ParseColor(fields[1], Color.Gray)
                        : Color.Gray;
                    document.Tiers.Add(new TierListTier(name, color));
                }
                else if (key == "card")
                {
                    CardRecord record;
                    if (CardRecord.TryParse(value, out record))
                        records.Add(record);
                    else
                        badLines++;
                }
                // version 之类的未知键直接忽略，便于以后加字段。
            }

            if (document.Tiers.Count == 0)
                TierListDocument.AddDefaultTiers(document);

            for (int i = 0; i < records.Count; i++)
            {
                CardRecord record = records[i];
                TierListCard card = record.CreateCard();
                if (card == null)
                    continue;

                if (record.Tier >= 0 && record.Tier < document.Tiers.Count)
                    document.Tiers[record.Tier].Cards.Add(card);
                else
                    document.Pool.Add(card);
            }

            // 卡都分好行以后再改名 / 补行：等级行对象带着自己的卡一起换位置，
            // 文件里的行号不会被插入的空行弄乱。
            UpgradeLegacyTierNames(document);

            if (badLines > 0)
                error = "跳过了 " + badLines + " 行无法识别的数据。";

            return document;
        }

        /// <summary>
        /// 旧版本的默认行名是 S/A/B/C/D。前五行还是“没动过的默认行”时按新默认
        /// 改成 6/5/4/3/2，缺的行（1）补在它们后面；用户自己加的行顺序不动。
        /// 名字或颜色被改过的行一律原样保留。
        /// </summary>
        private static void UpgradeLegacyTierNames(TierListDocument document)
        {
            IList<TierListTier> tiers = document.Tiers;
            int legacy = LegacyTierNames.Length;
            if (tiers.Count < legacy)
                return;

            for (int i = 0; i < legacy; i++)
            {
                if (!string.Equals(tiers[i].Name, LegacyTierNames[i],
                        StringComparison.Ordinal) ||
                    tiers[i].Color.ToArgb() !=
                        TierListDocument.DefaultTierColors[i].ToArgb())
                {
                    return;
                }
            }

            for (int i = 0; i < legacy; i++)
                tiers[i].Name = TierListDocument.DefaultTierNames[i];

            for (int i = legacy; i < TierListDocument.DefaultTierNames.Length; i++)
            {
                tiers.Insert(i, new TierListTier(
                    TierListDocument.DefaultTierNames[i],
                    TierListDocument.DefaultTierColors[i]));
            }
        }

        private static string CardLine(int tier, TierListCard card)
        {
            return "card=" + tier.ToString() + "|" + Escape(card.Code) + "|" +
                Escape(card.WorkAbbr) + "|" + Escape(card.SeriesNumber) + "|" +
                Escape(card.ImagePath) + "|" + Escape(card.SeriesName) + "|" +
                Escape(card.Caption);
        }

        /// <summary>字段里不能出现 '|' 和换行，换成全角竖线和空格。</summary>
        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value.Replace('|', '｜').Replace('\r', ' ').Replace('\n', ' ');
        }

        private static string ColorText(Color color)
        {
            return "#" + color.R.ToString("X2") + color.G.ToString("X2") +
                color.B.ToString("X2");
        }

        /// <summary>解析 #RRGGBB；格式不对时用后备色，不抛异常。</summary>
        public static Color ParseColor(string text, Color fallback)
        {
            if (string.IsNullOrEmpty(text))
                return fallback;

            text = text.Trim();
            try
            {
                return ColorTranslator.FromHtml(text);
            }
            catch (ArgumentException)
            {
                return fallback;
            }
        }

        /// <summary>TierList.txt 里的一行 card=。</summary>
        private struct CardRecord
        {
            public int Tier;
            public string Code;
            public string WorkAbbr;
            public string SeriesNumber;
            public string ImagePath;
            public string SeriesName;
            public string Caption;

            public static bool TryParse(string value, out CardRecord record)
            {
                record = new CardRecord();
                if (string.IsNullOrEmpty(value))
                    return false;

                string[] fields = value.Split(new[] { '|' }, 7);
                if (fields.Length < 2 || fields[1].Trim().Length == 0)
                    return false;

                int tier;
                int.TryParse(fields[0].Trim(), out tier);

                record.Tier = tier;
                record.Code = fields[1].Trim();
                record.WorkAbbr = fields.Length > 2 ? fields[2].Trim() : string.Empty;
                record.SeriesNumber = fields.Length > 3 ? fields[3].Trim() : string.Empty;
                record.ImagePath = fields.Length > 4 ? fields[4].Trim() : string.Empty;
                record.SeriesName = fields.Length > 5 ? fields[5].Trim() : string.Empty;
                // 第 7 个字段是卡图右下角的说明，老文件没有这个字段。
                record.Caption = fields.Length > 6 ? fields[6].Trim() : string.Empty;
                return true;
            }

            public TierListCard CreateCard()
            {
                return TierListCard.FromStored(Code, WorkAbbr, SeriesNumber,
                    ImagePath, SeriesName, null, Caption);
            }
        }
    }
}
