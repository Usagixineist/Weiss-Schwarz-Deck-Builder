using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace TierListExtra
{
    /// <summary>
    /// 卡图的后台解码：排版完成后把还没解过的卡排队，解出一张就重绘一次。
    /// 和 banlist 插件一样用后台线程 + BeginInvoke，界面打开时不会卡住。
    /// </summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>等后台解码结束（冒烟检查截图前用）。</summary>
        public void WaitForImages(int milliseconds)
        {
            Thread loader = _loader;
            if (loader != null)
                loader.Join(Math.Max(0, milliseconds));
            _loader = null;
        }

        private void StartImageLoading()
        {
            int generation = ++_loadGeneration;
            var pending = new List<TierListCard>();
            var queued = new HashSet<TierListCard>();
            for (int i = 0; i < _cards.Count; i++)
            {
                TierListCard card = _cards[i].Card;
                if (card == null || string.IsNullOrEmpty(card.ImagePath) ||
                    card.LoadTried || !queued.Add(card))
                {
                    continue;
                }

                card.LoadTried = true;
                pending.Add(card);
            }

            if (pending.Count == 0 || _disposed)
                return;

            var thread = new Thread(new ThreadStart(
                delegate { LoadImages(generation, pending); }));
            thread.IsBackground = true;
            thread.Name = "TierListCardImages";
            _loader = thread;
            thread.Start();
        }

        /// <summary>
        /// 后台逐张解码。排版又变过（generation 不同）就把还没轮到的卡放回
        /// “未尝试”，让下一次排版重新排队，免得拖动窗口时丢掉卡图。
        /// </summary>
        private void LoadImages(int generation, List<TierListCard> pending)
        {
            for (int i = 0; i < pending.Count; i++)
            {
                if (_disposed)
                    return;

                if (generation != _loadGeneration)
                {
                    lock (_sync)
                    {
                        for (int j = i; j < pending.Count; j++)
                            pending[j].LoadTried = false;
                    }
                    return;
                }

                TierListCard card = pending[i];
                Image image = null;
                try
                {
                    // 只要卡图：正方形，从最上方裁切（构图里人物的脸在上半部）。
                    image = _images.Load(card.ImagePath, ImageWidth, ImageHeight,
                        true);
                }
                catch (Exception)
                {
                    image = null;
                }

                lock (_sync)
                {
                    card.Thumbnail = image;
                    card.LoadFailed = image == null;

                    if (string.IsNullOrEmpty(card.SeriesName))
                    {
                        string name = _images.ResolveSeriesName(card.Code);
                        if (!string.IsNullOrEmpty(name))
                            card.SetSeriesName(name);
                    }
                }

                PostRepaint();
            }
        }

        /// <summary>合并重绘请求：解码很快时不会为每一张卡都排一次消息。</summary>
        private void PostRepaint()
        {
            if (_disposed || !IsHandleCreated)
                return;

            if (Interlocked.CompareExchange(ref _repaintQueued, 1, 0) != 0)
                return;

            try
            {
                BeginInvoke((Action)delegate
                {
                    Interlocked.Exchange(ref _repaintQueued, 0);
                    if (!_disposed)
                        Invalidate();
                });
            }
            catch (InvalidOperationException)
            {
                Interlocked.Exchange(ref _repaintQueued, 0);
            }
        }
    }
}
