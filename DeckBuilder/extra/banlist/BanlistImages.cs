using System;
using System.Collections.Generic;
using System.Drawing;
using WeissDeckBuilder.Data;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>
    /// 卡号到卡图的查找与缩略图缓存。卡图路径走主程序公开的
    /// <see cref="DeckCoverLocator"/>：它只用 SingleSetData.txt 的元数据，
    /// 不会为了找一张图去解析整份 CardData.txt；缩略图交给
    /// <see cref="ThumbnailCache"/> 解码，只保留小图。
    /// </summary>
    internal sealed class BanlistImages : IDisposable
    {
        /// <summary>卡图显示区的像素尺寸，和 BanlistWall 的外框内沿一致。</summary>
        internal const int ThumbnailWidth = BanlistWall.ImageWidth;
        internal const int ThumbnailHeight = BanlistWall.ImageHeight;

        private readonly ThumbnailCache _cache;
        private readonly Dictionary<string, string> _paths;
        private readonly Dictionary<string, string[]> _seriesCandidates;
        private readonly CardDatabase _database;
        private readonly DeckCoverLocator _locator;
        private bool _disposed;

        public BanlistImages(IExtraHost host)
        {
            _paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _seriesCandidates = new Dictionary<string, string[]>(
                StringComparer.OrdinalIgnoreCase);
            _cache = new ThumbnailCache(160);

            // 没有任何数据根（比如测试宿主编译时）就只显示占位块，
            // 而不是让整个页面构造失败。
            CardDatabase database = OpenDatabase(host);
            _database = database;
            _locator = database == null ? null : new DeckCoverLocator(database);
        }

        /// <summary>
        /// 主程序启动时就建好了 CardDatabase，插件直接借用；测试宿主没有数据库
        /// 时按数据根自己建一份元数据（只读 SingleSetData.txt，几十毫秒）。
        /// </summary>
        private static CardDatabase OpenDatabase(IExtraHost host)
        {
            if (host == null)
                return null;

            if (host.Database != null)
                return host.Database;

            if (string.IsNullOrEmpty(host.DataRoot))
                return null;

            try
            {
                return CardDatabase.Load(host.DataRoot);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>卡号对应的图片文件；找不到时返回 null（界面画“无卡图”）。</summary>
        public string Resolve(string cardCode)
        {
            if (string.IsNullOrEmpty(cardCode))
                return null;

            string cached;
            if (_paths.TryGetValue(cardCode, out cached))
                return cached;

            string path = null;
            if (_locator != null)
            {
                try
                {
                    path = _locator.GetCardImagePath(cardCode);
                }
                catch (Exception)
                {
                    // 路径非法等个别情况只影响这一张卡，界面继续显示其余卡图。
                    path = null;
                }
            }

            _paths[cardCode] = path;
            return path;
        }

        /// <summary>
        /// 卡号可能同时属于多个系列：总括系列和单独系列都会在 SingleSetData
        /// 里声明同一个前缀（例如 Key 和 Summer Pockets 都有 Ksm/W102）。
        /// 这里返回全部候选，顺序和 SeriesNames 一致，由调用方结合规则上下文
        /// 挑选；没有数据库或查不到时退回卡号斜杠前的前缀，分组照样能用。
        /// </summary>
        public string[] ResolveSeriesCandidates(string cardCode)
        {
            if (string.IsNullOrEmpty(cardCode))
                return new string[] { "其它" };

            string[] cached;
            if (_seriesCandidates.TryGetValue(cardCode, out cached))
                return cached;

            string code = cardCode.Trim();
            var exact = new List<string>();
            var loose = new List<string>();
            if (_database != null && code.Length > 0)
            {
                IList<string> names = _database.SeriesNames;
                for (int i = 0; i < names.Count; i++)
                {
                    SeriesDefinition series = _database.GetSeriesMetadata(names[i]);
                    if (series == null)
                        continue;

                    bool exactMatch = false;
                    bool looseMatch = false;
                    for (int f = 0; f < series.Folders.Count; f++)
                    {
                        foreach (string prefix in series.Folders[f].EnumeratePrefixes())
                        {
                            if (string.IsNullOrEmpty(prefix))
                                continue;

                            string trimmed = prefix.Trim();
                            if (trimmed.Length == 0)
                                continue;

                            if (code.StartsWith(trimmed + "-",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                exactMatch = true;
                                break;
                            }

                            string head = PrefixHead(trimmed);
                            if (head.Length > 0 && code.StartsWith(head + "/",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                looseMatch = true;
                            }
                        }

                        if (exactMatch)
                            break;
                    }

                    if (exactMatch)
                        AddSeries(exact, series.Name);
                    else if (looseMatch)
                        AddSeries(loose, series.Name);
                }
            }

            List<string> selected = exact.Count > 0 ? exact : loose;
            string[] result;
            if (selected.Count > 0)
            {
                result = selected.ToArray();
            }
            else
            {
                string fallback = DeckDefinition.GetPrefix(code);
                if (string.IsNullOrEmpty(fallback))
                    fallback = "其它";
                result = new string[] { fallback };
            }

            _seriesCandidates[cardCode] = result;
            return result;
        }

        /// <summary>取候选列表的第一个系列，保持旧调用方的行为。</summary>
        public string ResolveSeries(string cardCode)
        {
            string[] candidates = ResolveSeriesCandidates(cardCode);
            return candidates.Length > 0 ? candidates[0] : "其它";
        }

        /// <summary>按名字去重后加进候选列表，保持 SeriesNames 的顺序。</summary>
        private static void AddSeries(List<string> list, string name)
        {
            if (string.IsNullOrEmpty(name))
                return;

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], name, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            list.Add(name);
        }

        /// <summary>卡号前缀里斜杠前的那一段，例如 Ksm/W102 → Ksm。</summary>
        private static string PrefixHead(string prefix)
        {
            int slash = prefix.IndexOf('/');
            return (slash > 0 ? prefix.Substring(0, slash) : prefix).Trim();
        }

        /// <summary>取缩略图；解码失败返回 null。可以安全地在后台线程调用。</summary>
        public Image Load(string path)
        {
            if (string.IsNullOrEmpty(path) || _disposed)
                return null;

            return _cache.GetOrLoad(path, ThumbnailWidth, ThumbnailHeight, false);
        }

        public void Dispose()
        {
            _disposed = true;
            _cache.Dispose();
        }
    }
}