using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>禁限表页面的文件定位、状态栏和主题跟随。</summary>
    public sealed partial class BanlistPage
    {
        /// <summary>重读文件、刷新卡图墙并重算滚动范围。</summary>
        private void Reload()
        {
            _snapshot = BanlistReader.Load(BuildCandidates());
            _wall.SetSnapshot(_snapshot);
            UpdateStatus();
            LayoutWall();

            if (!_snapshot.Exists && !_failureLogged && _host != null)
            {
                _failureLogged = true;
                try
                {
                    _host.Log("禁限表：读取失败（" + _snapshot.Error + "）尝试过：" +
                        string.Join(" | ", ToArray(_snapshot.TriedPaths)));
                }
                catch (Exception)
                {
                    // 写日志失败不能影响页面显示。
                }
            }
        }

        /// <summary>
        /// 卡图墙的宽度跟滚动容器的可视宽度走（扣掉细滚动条那一列），高度由
        /// 卡图墙按宽度重新算；滚动位置由 <see cref="DarkScrollPanel"/> 自己保存，
        /// 这里只改尺寸，不动 Top，免得翻页后被拉回顶端。
        /// </summary>
        private void LayoutWall()
        {
            if (_scroll == null || _wall == null)
                return;

            int width = _scroll.ClientSize.Width - ScrollbarReserve;
            if (width < 120)
                width = 120;

            int height = _wall.MeasureHeight(width);
            if (_wall.Width != width || _wall.Height != height)
                _wall.Size = new Size(width, height);
        }

        private void UpdateStatus()
        {
            if (!_snapshot.Exists)
            {
                _status.ForeColor = AppTheme.Danger;
                _status.Text = "没有读到 " + BanlistFileName +
                    " · 把它放进 StreamingAssets 后点右上角“重新读取”";
                return;
            }

            _status.ForeColor = AppTheme.TextMuted;
            _status.Text = _snapshot.RuleCount + " 条规则 / " +
                _snapshot.CardCount + " 张卡";
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            BackColor = AppTheme.MainBackground;
            _layout.BackColor = AppTheme.MainBackground;
            _toolbar.BackColor = AppTheme.MainBackground;
            _scroll.BackColor = AppTheme.MainBackground;
            _wall.BackColor = AppTheme.MainBackground;
            _status.ForeColor = _snapshot != null && !_snapshot.Exists
                ? AppTheme.Danger
                : AppTheme.TextMuted;
            ApplyLinkColors();
            _wall.Invalidate();
            // 细滚动条的轨道 / 滑块颜色是每次绘制现取的，重绘一次就会跟着换。
            _scroll.Invalidate();
        }

        private void ApplyLinkColors()
        {
            _reload.LinkColor = AppTheme.TextSoft;
            _reload.ActiveLinkColor = AppTheme.Text;
            _reload.VisitedLinkColor = AppTheme.TextSoft;
            _reload.DisabledLinkColor = AppTheme.TextMuted;
            _reload.ForeColor = AppTheme.TextSoft;
        }

        /// <summary>
        /// 候选文件位置：主程序给的 StreamingAssets 优先；万一数据根没取到，
        /// 再按 dist / DeckBuilder / 游戏根目录三种启动位置兜底。
        /// 路径都规范化，错误页显示的是用户能直接找过去的完整路径。
        /// </summary>
        private IList<string> BuildCandidates()
        {
            var candidates = new List<string>();
            if (_host != null && !string.IsNullOrEmpty(_host.DataRoot))
                AddCandidate(candidates, Path.Combine(_host.DataRoot, BanlistFileName));

            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            AddCandidate(candidates, Path.Combine(baseDirectory,
                "Weiss Schwarz_Data", "StreamingAssets", BanlistFileName));
            AddCandidate(candidates, Path.Combine(baseDirectory, "..",
                "Weiss Schwarz_Data", "StreamingAssets", BanlistFileName));
            AddCandidate(candidates, Path.Combine(baseDirectory, "..", "..",
                "Weiss Schwarz_Data", "StreamingAssets", BanlistFileName));
            AddCandidate(candidates, Path.Combine(baseDirectory, "..", "..", "..",
                "Weiss Schwarz_Data", "StreamingAssets", BanlistFileName));
            return candidates;
        }

        private static void AddCandidate(IList<string> candidates, string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (string.Equals(candidates[i], full,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }

                candidates.Add(full);
            }
            catch (Exception)
            {
                // 路径本身不合法时跳过，错误页会把能用的候选都列出来。
            }
        }

        private static string[] ToArray(IList<string> values)
        {
            var result = new string[values.Count];
            for (int i = 0; i < values.Count; i++)
                result[i] = values[i];
            return result;
        }
    }
}
