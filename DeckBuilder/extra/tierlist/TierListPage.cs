using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// T 表页面：顶栏（状态文字 + 导入 / 加删行 / 导出 / 撤销重做）+ 自绘的
    /// T 表板子。板子放在主界面的细滚动条容器里，窗口窄了自动换行。
    ///
    /// 第一次打开读一次 TierList.txt；之后每次改动立刻写回磁盘（文件很小），
    /// 所以关掉程序、切走页面都不会丢。数据格式见 <see cref="TierListStore"/>。
    /// </summary>
    public sealed partial class TierListPage : UserControl, IExtraPage
    {
        /// <summary>滚动条那一列要留出的宽度（与设置页、禁限表页一致）。</summary>
        private const int ScrollbarReserve = 11;

        private readonly IExtraHost _host;
        private readonly string _path;
        private readonly Panel _toolbar;
        private readonly TableLayoutPanel _layout;
        private readonly Label _status;
        private readonly DarkScrollPanel _scroll;
        private readonly TierListBoard _board;
        private readonly FlowLayoutPanel _links;

        /// <summary>“从卡表挑卡”那一屏；第一次点“导入卡表”时才创建。</summary>
        private TierListPickerPage _picker;

        private LinkLabel _importCatalog;
        private LinkLabel _importImages;
        private LinkLabel _addTier;
        private LinkLabel _removeTier;
        private LinkLabel _export;
        private LinkLabel _undo;
        private LinkLabel _redo;

        /// <summary>“删一行”的下拉菜单，复用同一个实例（见 PrepareRemoveTierMenu）。</summary>
        private ContextMenuStrip _removeTierMenu;

        private string _note;
        private bool _saveFailed;
        private bool _disposed;

        public TierListPage(IExtraHost host)
        {
            _host = host;
            _path = TierListStore.DefaultPath(host);

            BackColor = AppTheme.MainBackground;
            Margin = new Padding(0);
            Padding = new Padding(0);
            DoubleBuffered = true;

            string loadError;
            TierListDocument document = TierListStore.Load(_path, out loadError);
            if (document == null)
                document = TierListDocument.CreateDefault();

            _board = new TierListBoard(host, document);
            _board.Changed += OnBoardChanged;
            _board.Note += OnBoardNote;

            var toolbar = new Panel();
            _toolbar = toolbar;
            toolbar.Dock = DockStyle.Fill;
            toolbar.BackColor = AppTheme.MainBackground;
            toolbar.Margin = new Padding(0, 0, 0, 4);

            _status = new Label();
            _status.AutoSize = false;
            _status.AutoEllipsis = true;
            _status.Dock = DockStyle.Fill;
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.BackColor = Color.Transparent;
            _status.ForeColor = AppTheme.TextMuted;
            _status.Font = new Font("Microsoft YaHei UI", 8F,
                FontStyle.Regular, GraphicsUnit.Point, 134);
            _status.Padding = new Padding(2, 0, 0, 0);
            toolbar.Controls.Add(_status);

            var links = new FlowLayoutPanel();
            _links = links;
            links.AutoSize = true;
            links.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            links.Dock = DockStyle.Right;
            links.FlowDirection = FlowDirection.LeftToRight;
            links.WrapContents = false;
            links.BackColor = Color.Transparent;
            links.Margin = new Padding(0);
            links.Padding = new Padding(0);
            toolbar.Controls.Add(links);

            _importCatalog = AddLink(links, "导入卡表", OnImportCatalog);
            _importImages = AddLink(links, "导入图片", OnImportImages);
            AddSeparator(links);
            _addTier = AddLink(links, "加一行", OnAddTier);
            _removeTier = AddLink(links, "删一行", OnRemoveTier);
            AddSeparator(links);
            _undo = AddLink(links, "撤销", OnUndo);
            _redo = AddLink(links, "重做", OnRedo);
            AddSeparator(links);
            _export = AddLink(links, "导出 PNG", OnExport);

            var scroll = new DarkScrollPanel();
            _scroll = scroll;
            scroll.Dock = DockStyle.Fill;
            scroll.BackColor = AppTheme.MainBackground;
            scroll.Margin = new Padding(0);
            scroll.Padding = new Padding(0);
            scroll.ScrollbarReserve = ScrollbarReserve;
            scroll.Content = _board;
            scroll.Resize += delegate { LayoutBoard(); };

            var layout = new TableLayoutPanel();
            _layout = layout;
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.BackColor = AppTheme.MainBackground;
            layout.Margin = new Padding(0);
            layout.Padding = new Padding(0);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.Controls.Add(toolbar, 0, 0);
            layout.Controls.Add(scroll, 0, 1);
            Controls.Add(layout);

            if (_host != null)
                _host.ThemeChanged += OnThemeChanged;

            LayoutBoard();
            UpdateLinks();
            UpdateStatus();

            if (!string.IsNullOrEmpty(loadError))
            {
                _note = "读取 TierList.txt 时：" + loadError;
                UpdateStatus();
                Log("读取 " + _path + " 时：" + loadError);
            }
        }
    }
}
