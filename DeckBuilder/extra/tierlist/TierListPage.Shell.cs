using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>页面外壳：排版、状态栏、顶部链接、保存与主题跟随。</summary>
    public sealed partial class TierListPage
    {
        /// <summary>
        /// 板子宽度跟滚动容器的可视宽度走（扣掉细滚动条那一列），高度由板子
        /// 按宽度重新算；滚动位置由 <see cref="DarkScrollPanel"/> 自己保存。
        /// </summary>
        private void LayoutBoard()
        {
            if (_scroll == null || _board == null || _disposed)
                return;

            int width = _scroll.ClientSize.Width - ScrollbarReserve;
            if (width < 240)
                width = 240;

            int height = _board.MeasureHeight(width);
            if (_board.Width != width || _board.Height != height)
                _board.Size = new Size(width, height);
        }

        private void UpdateStatus()
        {
            if (_disposed)
                return;

            if (!string.IsNullOrEmpty(_note))
            {
                _status.ForeColor = AppTheme.Text;
                _status.Text = _note;
                return;
            }

            if (_saveFailed)
            {
                _status.ForeColor = AppTheme.Danger;
                _status.Text = "没能写入 " + Path.GetFileName(_path) +
                    "（改动只在内存里，下次改动会再试）";
                return;
            }

            TierListDocument document = _board.Document;
            _status.ForeColor = AppTheme.TextMuted;
            _status.Text = document.CardCount + " 张卡 · " +
                document.Tiers.Count + " 个等级 · 自动保存到 " +
                Path.GetFileName(_path);
        }

        private void UpdateLinks()
        {
            if (_disposed)
                return;

            _undo.Enabled = _board.CanUndo;
            _redo.Enabled = _board.CanRedo;
            _removeTier.Enabled = _board.Document.Tiers.Count > 0;
            _importCatalog.Enabled = _board.Images.Database != null;
        }

        /// <summary>板子改完数据：立刻存盘，重算高度，刷新状态和按钮。</summary>
        private void OnBoardChanged(object sender, EventArgs e)
        {
            _note = null;
            Save();
            LayoutBoard();
            UpdateLinks();
            UpdateStatus();
        }

        private void OnBoardNote(string message)
        {
            _note = message;
            UpdateStatus();
        }

        /// <summary>
        /// 切到“从卡表挑卡”这一屏：顶栏收起来，整个内容区让给挑卡页面，
        /// 和卡牌信息页一样铺满版面。第一次打开时才创建（读系列列表也在那时）。
        /// </summary>
        private void ShowPicker()
        {
            if (_disposed)
                return;

            if (_picker == null)
            {
                _picker = new TierListPickerPage(_board.Images);
                _picker.Dock = DockStyle.Fill;
                _picker.Margin = new Padding(0);
                _picker.CloseRequested += delegate { ShowBoard(); };
                _picker.AddCards = OnCardsPicked;
                _layout.Controls.Add(_picker, 0, 1);
            }

            _picker.Visible = true;
            _scroll.Visible = false;
            _toolbar.Visible = false;
            _layout.RowStyles[0].Height = 0F;
            _picker.Activate();
        }

        /// <summary>从挑卡那一屏回到 T 表板子：恢复顶栏和滚动区，重新排版。</summary>
        private void ShowBoard()
        {
            if (_disposed)
                return;

            if (_picker != null)
                _picker.Visible = false;

            _toolbar.Visible = true;
            _scroll.Visible = true;
            _layout.RowStyles[0].Height = 34F;

            LayoutBoard();
            UpdateLinks();
            UpdateStatus();
        }

        /// <summary>
        /// 挑卡页面交来的一批卡：进“未分配”，但**不**离开挑卡那一屏——双击
        /// 一张加一张，接着挑。返回真正加进去的张数，挑卡页面据此写状态栏。
        /// </summary>
        private int OnCardsPicked(IList<TierListCard> cards)
        {
            if (_disposed)
                return 0;

            int added = _board.AddCards(cards);
            if (added == 0)
            {
                _note = "这些卡已经在 T 表里了";
                UpdateStatus();
            }

            return added;
        }

        private LinkLabel AddLink(FlowLayoutPanel parent, string text,
            LinkLabelLinkClickedEventHandler handler)
        {
            var link = new LinkLabel();
            link.AutoSize = true;
            link.Text = text;
            link.BackColor = Color.Transparent;
            link.LinkBehavior = LinkBehavior.HoverUnderline;
            link.Font = new Font("Microsoft YaHei UI", 8.5F,
                FontStyle.Regular, GraphicsUnit.Point, 134);
            link.Margin = new Padding(0, 6, 2, 0);
            link.Cursor = Cursors.Hand;
            link.LinkClicked += handler;
            parent.Controls.Add(link);
            return link;
        }

        private static void AddSeparator(FlowLayoutPanel parent)
        {
            var dot = new Label();
            dot.AutoSize = true;
            dot.Text = "·";
            dot.BackColor = Color.Transparent;
            dot.ForeColor = AppTheme.TextMuted;
            dot.Font = new Font("Microsoft YaHei UI", 8.5F,
                FontStyle.Regular, GraphicsUnit.Point, 134);
            dot.Margin = new Padding(7, 6, 7, 0);
            parent.Controls.Add(dot);
        }

        private void ApplyLinkColors()
        {
            for (int i = 0; i < _links.Controls.Count; i++)
            {
                var link = _links.Controls[i] as LinkLabel;
                if (link == null)
                    continue;

                link.LinkColor = AppTheme.TextSoft;
                link.ActiveLinkColor = AppTheme.Text;
                link.VisitedLinkColor = AppTheme.TextSoft;
                link.DisabledLinkColor = AppTheme.TextMuted;
                link.ForeColor = AppTheme.TextSoft;
            }
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            if (_disposed)
                return;

            BackColor = AppTheme.MainBackground;
            _layout.BackColor = AppTheme.MainBackground;
            _toolbar.BackColor = AppTheme.MainBackground;
            _scroll.BackColor = AppTheme.MainBackground;

            ApplyLinkColors();
            for (int i = 0; i < _links.Controls.Count; i++)
            {
                var dot = _links.Controls[i] as Label;
                if (dot != null)
                    dot.ForeColor = AppTheme.TextMuted;
            }

            _board.ApplyTheme();
            if (_picker != null)
                _picker.ApplyTheme();
            _status.ForeColor = AppTheme.TextMuted;
            UpdateStatus();
            // 细滚动条的轨道 / 滑块颜色每次绘制现取，重绘一次就会跟着换。
            _scroll.Invalidate();
        }

        public void OnActivated()
        {
            LayoutBoard();
        }

        public void OnDeactivated()
        {
            // 每次改动都已经写盘，切走时不需要再做什么。
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                if (_host != null)
                    _host.ThemeChanged -= OnThemeChanged;

                if (_removeTierMenu != null)
                {
                    _removeTierMenu.Dispose();
                    _removeTierMenu = null;
                }
            }

            base.Dispose(disposing);
        }

        /// <summary>写 TierList.txt；失败时状态栏标红并写日志，下次改动还会重试。</summary>
        private void Save()
        {
            string error;
            if (TierListStore.Save(_path, _board.Document, out error))
            {
                _saveFailed = false;
                return;
            }

            _saveFailed = true;
            Log("保存 " + _path + " 失败：" + error);

            if (_host != null)
            {
                try
                {
                    _host.ShowError("保存 TierList.txt 失败：\n" + _path +
                        "\n\n" + error);
                }
                catch (Exception)
                {
                    // 提示框失败时状态栏仍然标红。
                }
            }
        }

        private void Log(string message)
        {
            if (_host == null)
                return;

            try
            {
                _host.Log(message);
            }
            catch (Exception)
            {
                // 写日志失败不能影响页面。
            }
        }
    }
}
