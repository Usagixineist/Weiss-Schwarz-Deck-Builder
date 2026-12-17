using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 从卡表挑卡改成页面内的一屏（不再是弹窗）：左边系列，右边这个系列的
    /// 所有卡图，一张挨一张平铺（卡与卡之间 2px），Ctrl / Shift 多选，双击
    /// 直接把这张卡加进 T 表，而且不退出这一屏，可以接着挑。
    /// 版面和其它页面一样：自绘的 8px 细滑条，没有方框边框。
    ///
    /// 这一屏只平铺整张卡：按卡面原比例缩到 140×196，不裁切、格子里不写
    /// 卡号（卡号放进悬停提示）。正方形裁切留到入板绘制时做，挑卡时不必为
    /// 每张卡再解一遍方图。
    ///
    /// 缩略图在后台线程解码，读完一个系列再一次性填进网格；换系列时
    /// generation 保证旧线程的结果不会混进新列表。
    /// </summary>
    internal sealed class TierListPickerPage : UserControl
    {
        /// <summary>滚动条那一列要留出的宽度（和其它页面一致）。</summary>
        private const int ScrollbarReserve = 11;

        /// <summary>左边系列栏的宽度。</summary>
        private const int SeriesColumnWidth = 240;

        private readonly TierListImages _images;
        private readonly DarkScrollPanel _seriesScroll;
        private readonly TierListPickerSeriesList _series;
        private readonly DarkScrollPanel _cardScroll;
        private readonly TierListPickerGrid _grid;
        private readonly Label _status;
        private readonly Label _hint;
        private readonly Label _title;
        private readonly LinkLabel _back;
        private readonly Button _add;
        private readonly Button _all;

        private int _generation;
        private bool _loading;
        private bool _seriesFilled;
        private bool _disposed;
        private int _addedTotal;

        public TierListPickerPage(TierListImages images)
        {
            _images = images;

            BackColor = AppTheme.MainBackground;
            ForeColor = AppTheme.Text;
            Margin = new Padding(0);
            Padding = new Padding(0);
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular,
                GraphicsUnit.Point, 134);

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.BackColor = AppTheme.MainBackground;
            layout.Margin = new Padding(0);
            layout.Padding = new Padding(0);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
            Controls.Add(layout);

            // ── 顶栏：返回 + 标题 + 操作提示 ──
            var header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = AppTheme.MainBackground;
            header.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(header, 0, 0);

            _hint = new Label();
            _hint.AutoSize = false;
            _hint.Dock = DockStyle.Right;
            _hint.Width = 380;
            _hint.TextAlign = ContentAlignment.MiddleRight;
            _hint.BackColor = Color.Transparent;
            _hint.ForeColor = AppTheme.TextMuted;
            _hint.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            _hint.Text = "单击选中 · Ctrl 加选 · Shift 连选 · 双击直接加入（不退出）";

            var headFlow = new FlowLayoutPanel();
            headFlow.Dock = DockStyle.Fill;
            headFlow.FlowDirection = FlowDirection.LeftToRight;
            headFlow.WrapContents = false;
            headFlow.BackColor = Color.Transparent;
            headFlow.Margin = new Padding(0);
            headFlow.Padding = new Padding(0, 12, 0, 0);
            // 先加填充区、再加右上角的提示：停靠是按相反的顺序算的，
            // 反过来的话 Fill 会把整条顶栏都占掉，提示文字就看不见了。
            header.Controls.Add(headFlow);
            header.Controls.Add(_hint);

            _back = new LinkLabel();
            _back.AutoSize = true;
            _back.Text = "← 返回 T 表";
            _back.BackColor = Color.Transparent;
            _back.LinkBehavior = LinkBehavior.HoverUnderline;
            _back.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            _back.Margin = new Padding(0, 3, 0, 0);
            _back.Cursor = Cursors.Hand;
            _back.Click += delegate { RaiseCloseRequested(); };
            headFlow.Controls.Add(_back);

            var dot = new Label();
            dot.AutoSize = true;
            dot.Text = "·";
            dot.BackColor = Color.Transparent;
            dot.ForeColor = AppTheme.TextMuted;
            dot.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular,
                GraphicsUnit.Point, 134);
            dot.Margin = new Padding(10, 3, 10, 0);
            headFlow.Controls.Add(dot);

            _title = new Label();
            _title.AutoSize = true;
            _title.Text = "从卡表挑卡";
            _title.BackColor = Color.Transparent;
            _title.ForeColor = AppTheme.Text;
            _title.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold,
                GraphicsUnit.Point, 134);
            _title.Margin = new Padding(0);
            headFlow.Controls.Add(_title);

            // ── 中间：系列列表 + 卡图 ──
            var body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.BackColor = AppTheme.MainBackground;
            body.Margin = new Padding(0);
            body.Padding = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,
                SeriesColumnWidth));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.Controls.Add(body, 0, 1);

            // 系列栏：小标题 + 圆角条目列表。条目样式照设置页侧栏（悬停 / 选中
            // 铺 Divider），没有 ListBox 的方框和系统滚动条。
            var left = new TableLayoutPanel();
            left.Dock = DockStyle.Fill;
            left.ColumnCount = 1;
            left.RowCount = 2;
            left.BackColor = AppTheme.MainBackground;
            left.Margin = new Padding(0, 0, 12, 0);
            left.Padding = new Padding(0);
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            body.Controls.Add(left, 0, 0);

            var caption = new Label();
            caption.AutoSize = false;
            caption.Dock = DockStyle.Fill;
            caption.Text = "系列";
            caption.BackColor = Color.Transparent;
            caption.ForeColor = AppTheme.Text;
            caption.Font = new Font("Microsoft YaHei UI", 10.5F,
                FontStyle.Bold, GraphicsUnit.Point, 134);
            caption.TextAlign = ContentAlignment.MiddleLeft;
            caption.Margin = new Padding(0, 0, 0, 4);
            left.Controls.Add(caption, 0, 0);

            _series = new TierListPickerSeriesList();
            _series.SelectedIndexChanged += delegate { LoadSelectedSeries(); };

            _seriesScroll = new DarkScrollPanel();
            _seriesScroll.Dock = DockStyle.Fill;
            _seriesScroll.BackColor = AppTheme.MainBackground;
            _seriesScroll.Margin = new Padding(0);
            _seriesScroll.Padding = new Padding(0);
            _seriesScroll.ScrollbarReserve = ScrollbarReserve;
            _seriesScroll.Content = _series;
            _seriesScroll.Resize += delegate { _series.FitToViewport(); };
            left.Controls.Add(_seriesScroll, 0, 1);

            // 卡图区：整张卡平铺（2px 空隙），滚动条和别的页面一样是 8px 细条。
            _grid = new TierListPickerGrid();
            _grid.CardActivated += OnCardActivated;
            _grid.SelectionActivated += delegate { AddSelection(); };
            _grid.SelectionChanged += delegate { UpdateFooter(); };

            _cardScroll = new DarkScrollPanel();
            _cardScroll.Dock = DockStyle.Fill;
            _cardScroll.BackColor = AppTheme.MainBackground;
            _cardScroll.Margin = new Padding(0);
            _cardScroll.Padding = new Padding(0);
            _cardScroll.ScrollbarReserve = ScrollbarReserve;
            _cardScroll.Content = _grid;
            _cardScroll.Resize += delegate { _grid.FitToViewport(); };
            body.Controls.Add(_cardScroll, 1, 0);

            // ── 底栏：状态 + 按钮 ──
            var footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.BackColor = AppTheme.MainBackground;
            footer.Margin = new Padding(0, 8, 0, 0);
            layout.Controls.Add(footer, 0, 2);

            _status = new Label();
            _status.AutoSize = false;
            _status.AutoEllipsis = true;
            _status.Dock = DockStyle.Fill;
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.BackColor = Color.Transparent;
            _status.ForeColor = AppTheme.TextMuted;
            _status.Font = new Font("Microsoft YaHei UI", 8.5F,
                FontStyle.Regular, GraphicsUnit.Point, 134);
            footer.Controls.Add(_status);

            var buttons = new FlowLayoutPanel();
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.WrapContents = false;
            buttons.Dock = DockStyle.Right;
            buttons.BackColor = Color.Transparent;
            buttons.Margin = new Padding(0);
            buttons.Padding = new Padding(0, 4, 0, 0);
            footer.Controls.Add(buttons);

            _add = MakeButton("加入选中的卡", true);
            _add.Enabled = false;
            _add.Click += delegate { AddSelection(); };
            buttons.Controls.Add(_add);

            _all = MakeButton("全选", false);
            _all.Click += delegate { _grid.SelectAll(); };
            buttons.Controls.Add(_all);

            UpdateFooter();
            ApplyTheme();
        }

        /// <summary>
        /// 把一批卡交给 T 表，返回真正加进去的张数（已经在表里的会跳过）。
        /// 加完停在原处不动，用户可以接着挑。
        /// </summary>
        public Func<IList<TierListCard>, int> AddCards { get; set; }

        /// <summary>用户点了“返回 T 表”。</summary>
        public event EventHandler CloseRequested;

        /// <summary>页面切到这一屏时调用：第一次进来才读系列列表。</summary>
        public void Activate()
        {
            if (_disposed)
                return;

            if (!_seriesFilled)
                FillSeries();

            if (!_loading)
                _grid.Focus();
        }

        /// <summary>换主题：WinForms 控件缓存了颜色，这里按 <see cref="AppTheme"/> 重刷一遍。</summary>
        public void ApplyTheme()
        {
            if (_disposed)
                return;

            BackColor = AppTheme.MainBackground;
            ForeColor = AppTheme.Text;

            _hint.ForeColor = AppTheme.TextMuted;
            _title.ForeColor = AppTheme.Text;

            _back.LinkColor = AppTheme.TextSoft;
            _back.ActiveLinkColor = AppTheme.Text;
            _back.VisitedLinkColor = AppTheme.TextSoft;
            _back.ForeColor = AppTheme.TextSoft;

            _status.ForeColor = AppTheme.TextMuted;
            _grid.ApplyTheme();
            _series.ApplyTheme();
            _cardScroll.Invalidate();
            _seriesScroll.Invalidate();

            Invalidate(true);
        }

        private void FillSeries()
        {
            _seriesFilled = true;

            // SetNames 会默认选中第一个系列，并通知页面去读它。
            _series.SetNames(TierListCatalog.SeriesNames(_images.Database));

            if (_series.Count == 0)
            {
                _grid.SetCards(null, "没有可用的卡表数据。");
                SetStatus("卡表是空的，可以改用“导入图片”。", AppTheme.Danger);
            }
        }

        private void LoadSelectedSeries()
        {
            if (_disposed)
                return;

            string name = _series.SelectedName;
            if (string.IsNullOrEmpty(name))
                return;

            int generation = ++_generation;
            _loading = true;
            _add.Enabled = false;

            _grid.SetCards(null, "正在读取 " + name + " …");
            _cardScroll.ScrollToTop();
            SetStatus("正在读取 " + name + " …", AppTheme.TextMuted);

            var thread = new Thread(new ThreadStart(
                delegate { LoadSeries(generation, name); }));
            thread.IsBackground = true;
            thread.Name = "TierListPicker";
            thread.Start();
        }

        /// <summary>后台读系列：卡表 → 卡图路径 → 缩略图。</summary>
        private void LoadSeries(int generation, string name)
        {
            string error;
            IList<TierListCard> cards = TierListCatalog.LoadSeries(_images.Database,
                name, out error);

            for (int i = 0; i < cards.Count; i++)
            {
                if (_disposed || generation != _generation)
                    return;

                TierListCard card = cards[i];
                string path = _images.Resolve(card);
                if (string.IsNullOrEmpty(path))
                    continue;

                try
                {
                    // 挑卡时只看整张卡：按原比例缩放，不裁切。
                    card.Thumbnail = _images.Load(path,
                        TierListPickerGrid.ThumbWidth,
                        TierListPickerGrid.ThumbHeight);
                }
                catch (Exception)
                {
                    card.Thumbnail = null;
                }

                // 这里已经解过图了，入板后不必再解一遍：板子的画法会自己从
                // 这张竖版图的上方裁出正方形（见 TierListCardRenderer）。
                card.LoadTried = true;
                card.LoadFailed = card.Thumbnail == null;
            }

            if (_disposed || !IsHandleCreated || generation != _generation)
                return;

            try
            {
                BeginInvoke((Action)delegate
                {
                    FillCards(generation, cards, error);
                });
            }
            catch (InvalidOperationException)
            {
                // 页面已经关掉了，这批结果直接丢掉。
            }
        }

        /// <summary>把一批卡填进网格：格子里只有卡图，卡号在悬停提示里。</summary>
        private void FillCards(int generation, IList<TierListCard> cards,
            string error)
        {
            if (generation != _generation || _disposed)
                return;

            _loading = false;

            if (cards.Count == 0)
            {
                bool failed = !string.IsNullOrEmpty(error);
                _grid.SetCards(null, failed
                    ? error
                    : "这个系列没有可以显示的卡图。");
                _add.Enabled = false;
                SetStatus(failed ? error : "这个系列没有卡。",
                    failed ? AppTheme.Danger : AppTheme.TextMuted);
                return;
            }

            _grid.SetCards(cards, string.Empty);
            _cardScroll.ScrollToTop();
            _add.Enabled = false;

            if (!string.IsNullOrEmpty(error))
            {
                SetStatus(error, AppTheme.Danger);
                return;
            }

            UpdateFooter();
        }

        /// <summary>页脚：这个系列多少张、选中多少张、本次已经加了多少张。</summary>
        private void UpdateFooter()
        {
            if (_disposed || _loading)
                return;

            _add.Enabled = _grid.SelectedCount > 0;

            int count = _grid.Cards.Count;
            if (count == 0)
                return;

            string text = count + " 张卡";
            if (_grid.SelectedCount > 0)
                text += " · 已选 " + _grid.SelectedCount + " 张";
            if (_addedTotal > 0)
                text += " · 本次已加入 " + _addedTotal + " 张";
            text += " · 双击卡图直接加入，加完留在这一屏接着挑";

            SetStatus(text, AppTheme.TextMuted);
        }

        private void SetStatus(string text, Color color)
        {
            _status.ForeColor = color;
            _status.Text = text;
        }

        /// <summary>“加入选中的卡” / 回车：把选中项交给 T 表，界面留在原处。</summary>
        private void AddSelection()
        {
            if (_loading || _disposed)
                return;

            IList<TierListCard> picked = _grid.GetSelected();
            if (picked.Count == 0)
            {
                SetStatus("先点几张卡（Ctrl 加选 / Shift 连选）。", AppTheme.Danger);
                return;
            }

            AddPicked(picked);
        }

        /// <summary>双击一张卡：只加这一张，加完继续挑。</summary>
        private void OnCardActivated(TierListCard card)
        {
            if (card == null)
                return;

            AddPicked(new List<TierListCard> { card });
        }

        /// <summary>
        /// 把卡交给 T 表，然后清掉选中、在卡图上打勾，状态栏说明加了几张。
        /// 重复的卡在 T 表那边会被跳过，这里仍然标“已在 T 表”，免得反复点。
        /// </summary>
        private void AddPicked(IList<TierListCard> picked)
        {
            if (_loading || _disposed || picked == null || picked.Count == 0)
                return;

            Func<IList<TierListCard>, int> handler = AddCards;
            if (handler == null)
            {
                SetStatus("这一屏还没有接到 T 表。", AppTheme.Danger);
                return;
            }

            int added;
            try
            {
                added = handler(picked);
            }
            catch (Exception ex)
            {
                SetStatus("加入 T 表失败：" + ex.Message, AppTheme.Danger);
                return;
            }

            _grid.MarkAdded(picked);
            _grid.ClearSelection();

            if (added <= 0)
            {
                SetStatus("这些卡已经在 T 表里了。", AppTheme.TextMuted);
                return;
            }

            _addedTotal += added;
            SetStatus("加入了 " + added + " 张 · 本次共 " + _addedTotal +
                " 张 · 接着点卡继续挑", AppTheme.Text);
        }

        private void RaiseCloseRequested()
        {
            EventHandler handler = CloseRequested;
            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        private static Button MakeButton(string text, bool accent)
        {
            var button = new Button();
            button.Text = text;
            button.AutoSize = false;
            button.Size = new Size(accent ? 118 : 78, 30);
            button.Margin = new Padding(8, 0, 0, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = accent
                ? AppTheme.AccentHover
                : AppTheme.Border;
            button.BackColor = accent ? AppTheme.Accent : AppTheme.TileBackground;
            button.ForeColor = accent ? Color.White : AppTheme.Text;
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            return button;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                // 还在后台读的系列回来时直接丢掉结果。
                _generation++;
            }

            base.Dispose(disposing);
        }
    }
}
