using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>
    /// 禁限表页面：顶部一行小字（规则条数 / 卡片张数）+ 右上角“重新读取”，
    /// 下面是自绘的卡图墙（按系列一行一行往下排）。卡图墙放在主界面的
    /// 主题滚动容器里，右侧是和设置页一样的细滚动条，窗口窄了自动换行。
    ///
    /// 首次打开读一次文件；<see cref="OnActivated"/> 里比较文件时间戳，
    /// 用户改过 Banlist.txt 再切回来就会自动重读，没改则保持原样。
    /// </summary>
    public sealed partial class BanlistPage : UserControl, IExtraPage
    {
        private const string BanlistFileName = "Banlist.txt";

        /// <summary>右侧细滚动条占的宽度：8 像素滑轨 + 3 像素边距。</summary>
        private const int ScrollbarReserve = 11;

        private readonly IExtraHost _host;
        private readonly Panel _toolbar;
        private readonly TableLayoutPanel _layout;
        private readonly Label _status;
        private readonly LinkLabel _reload;
        private readonly DarkScrollPanel _scroll;
        private readonly BanlistWall _wall;
        private BanlistSnapshot _snapshot;
        private bool _failureLogged;

        public BanlistPage(IExtraHost host)
        {
            _host = host;
            _wall = new BanlistWall(host);

            BackColor = AppTheme.MainBackground;
            Margin = new Padding(0);
            Padding = new Padding(0);
            DoubleBuffered = true;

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

            _reload = new LinkLabel();
            _reload.AutoSize = true;
            _reload.Text = "重新读取";
            _reload.BackColor = Color.Transparent;
            _reload.LinkBehavior = LinkBehavior.HoverUnderline;
            _reload.Font = new Font("Microsoft YaHei UI", 8.5F,
                FontStyle.Regular, GraphicsUnit.Point, 134);
            _reload.Margin = new Padding(0, 6, 2, 0);
            _reload.Cursor = Cursors.Hand;
            _reload.LinkClicked += delegate { Reload(); };
            ApplyLinkColors();

            var links = new FlowLayoutPanel();
            links.AutoSize = true;
            links.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            links.Dock = DockStyle.Right;
            links.FlowDirection = FlowDirection.LeftToRight;
            links.WrapContents = false;
            links.BackColor = Color.Transparent;
            links.Margin = new Padding(0);
            links.Padding = new Padding(0);
            links.Controls.Add(_reload);
            toolbar.Controls.Add(links);

            // 和设置页、附加功能页共用同一个滚动容器：右侧是主界面的细滚动条，
            // 内容高度由卡图墙自己算（宽度变了高度就会变）。
            var scroll = new DarkScrollPanel();
            _scroll = scroll;
            scroll.Dock = DockStyle.Fill;
            scroll.BackColor = AppTheme.MainBackground;
            scroll.Margin = new Padding(0);
            scroll.Padding = new Padding(0);
            scroll.ScrollbarReserve = ScrollbarReserve;
            scroll.Content = _wall;
            scroll.Resize += delegate { LayoutWall(); };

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
            layout.Controls.Add(_scroll, 0, 1);
            Controls.Add(layout);

            if (_host != null)
                _host.ThemeChanged += OnThemeChanged;

            Reload();
        }

        /// <summary>最近一次读到的数据；冒烟检查用它核对解析结果。</summary>
        public BanlistSnapshot Snapshot
        {
            get { return _snapshot; }
        }

        public void OnActivated()
        {
            if (_snapshot == null || !_snapshot.Exists)
            {
                Reload();
                return;
            }

            DateTime stamp = DateTime.MinValue;
            try
            {
                if (File.Exists(_snapshot.FilePath))
                    stamp = File.GetLastWriteTime(_snapshot.FilePath);
            }
            catch (Exception)
            {
                // 读时间戳失败就当作没变化，用户仍可以点“重新读取”。
            }

            if (stamp != _snapshot.FileStamp)
                Reload();
        }

        public void OnDeactivated()
        {
            // 页面切走时不需要做什么：数据留在内存里，切回来接着显示。
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _host != null)
                _host.ThemeChanged -= OnThemeChanged;
            base.Dispose(disposing);
        }
    }
}
