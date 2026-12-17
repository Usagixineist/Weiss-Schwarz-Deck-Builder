using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using WeissDeckBuilder.Data;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 卡图路径解析与缩略图缓存。和 banlist 插件一样借用主程序公开的
    /// <see cref="DeckCoverLocator"/> 找卡图、<see cref="ThumbnailCache"/>
    /// 解码：只有 SingleSetData 元数据参与查找，不会去解析整份 CardData.txt。
    ///
    /// T 表里同一张图会在等级行和卡池里出现，尺寸也只有两种（板和挑卡页面），
    /// 所以一份缓存就够，容量按卡数放宽一些。
    /// </summary>
    internal sealed class TierListImages : IDisposable
    {
        private readonly ThumbnailCache _cache;
        private readonly Dictionary<string, string> _paths;
        private readonly DeckCoverLocator _locator;
        private bool _disposed;

        public TierListImages(IExtraHost host)
        {
            _paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _cache = new ThumbnailCache(320);
            Database = OpenDatabase(host);
            _locator = Database == null ? null : new DeckCoverLocator(Database);
        }

        /// <summary>查找卡图用的数据库；测试宿主没有数据根时为 null。</summary>
        public CardDatabase Database { get; private set; }

        /// <summary>
        /// 找卡图：先看文档里存的路径，其次按卡号问主程序。本地图片
        /// 的“卡号”是文件名，不是卡号，只认第一条路径。
        /// </summary>
        public string Resolve(TierListCard card)
        {
            if (card == null)
                return null;

            string stored = card.ImagePath;
            if (!string.IsNullOrEmpty(stored))
                return stored;

            string code = card.Code;
            if (!LooksLikeCardCode(code))
                return null;

            string cached;
            if (_paths.TryGetValue(code, out cached))
            {
                if (!string.IsNullOrEmpty(cached))
                    card.ImagePath = cached;
                return cached;
            }

            string path = null;
            if (_locator != null)
            {
                try
                {
                    path = _locator.GetCardImagePath(code);
                }
                catch (Exception)
                {
                    // 个别卡号写法不规范只影响这一张，其余卡图继续显示。
                    path = null;
                }
            }

            if (!string.IsNullOrEmpty(path) && !File.Exists(path))
                path = null;
            _paths[code] = path;
            if (!string.IsNullOrEmpty(path))
                card.ImagePath = path;
            return path;
        }

        /// <summary>取缩略图；解码失败返回 null。可以安全地在后台线程调用。</summary>
        public Image Load(string path, int width, int height)
        {
            return Load(path, width, height, false);
        }

        /// <summary>
        /// 取缩略图。<paramref name="cropFromTop"/> 为真时按“填满”裁切，并且从
        /// 图片最上方开始裁：T 表的卡图是正方形，人物脸在卡面上半部，居中裁
        /// 会把头切掉。尺寸相同的结果共用一份缓存。
        /// </summary>
        public Image Load(string path, int width, int height, bool cropFromTop)
        {
            if (string.IsNullOrEmpty(path) || _disposed || width <= 0 || height <= 0)
                return null;

            try
            {
                return _cache.GetOrLoad(path, width, height, cropFromTop,
                    cropFromTop);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>卡号的系列名，找得到就补到卡上，供悬停提示使用。</summary>
        public string ResolveSeriesName(string code)
        {
            if (_locator == null || string.IsNullOrEmpty(code))
                return null;

            try
            {
                return _locator.GetSeriesName(code);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 卡号长这样：BD/W125-001、W125-001。带空格或盘符的是文件路径，
        /// 本地图片没有卡表数据，不必去查。
        /// </summary>
        private static bool LooksLikeCardCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code.IndexOf(' ') >= 0)
                return false;

            if (code.IndexOf('/') >= 0 || code.IndexOf('-') >= 0)
                return !Path.IsPathRooted(code);

            return false;
        }

        /// <summary>
        /// 主程序启动时已经建好 CardDatabase，插件直接借用；测试宿主没有
        /// 数据库时按数据根自己建一份元数据（几十毫秒）。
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

        public void Dispose()
        {
            _disposed = true;
            _cache.Dispose();
            _paths.Clear();
        }
    }
}
