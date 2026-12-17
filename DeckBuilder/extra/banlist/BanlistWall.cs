using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace BanlistExtra
{
    /// <summary>
    /// 禁限表卡图墙：按系列分行，一行就是一个系列——左边写系列名、卡号前缀
    /// 和这一系列的张数，右边把这个系列下的受限卡平铺开。每张卡的外框颜色和
    /// 底部角标标明它自己属于哪一档规则（禁 / 限 N / 选 N），所以按系列分组
    /// 不会丢掉规则信息。同一组“从这几张里选 N 张”的选拔卡还会用一个大框
    /// 圈在一起，一眼能看出这几张是一组里互相替代的。
    ///
    /// 每张卡都能点：点下去交给主程序打开它的详情层（大图、信息、效果），
    /// 插件自己不用重新解析 CardData.txt。
    ///
    /// 页面按宽度调用 <see cref="MeasureHeight"/> 拿到整墙高度，再放进可滚动面板；
    /// 卡图在后台线程批量解码，解码完成一张就重绘一次，打开页面时不会卡住。
    /// 颜色每次绘制时从 <see cref="AppTheme"/> 现取，换主题只要重绘。
    /// </summary>
    internal sealed partial class BanlistWall : Control
    {
        internal const int ImageWidth = 106;
        internal const int ImageHeight = 148;
        internal const int CaptionHeight = 18;

        /// <summary>卡图 + 上下各 3 像素外框 + 底部角标。</summary>
        internal const int TileWidth = ImageWidth + 6;
        internal const int TileHeight = ImageHeight + 6 + CaptionHeight;

        private const int Pad = 2;
        private const int TileGap = 10;
        private const int RowGap = 10;

        /// <summary>系列行内部的留白、系列名栏与卡图之间的距离、行与行之间。</summary>
        private const int RowPadding = 10;
        private const int LabelGap = 14;
        private const int RowSpacing = 10;

        /// <summary>
        /// 系列名栏的基准宽度。名字最多排两行，所以这一栏比原来窄一截，
        /// 右边能多放一张卡；窗口更窄时再按比例收。
        /// </summary>
        private const int SeriesColumnWidth = 120;

        /// <summary>选拔组大框与卡图之间留的空白（左右 / 上下）。</summary>
        private const int GroupPadX = 9;
        private const int GroupPadY = 7;

        /// <summary>选拔组大框的框线粗细：比单张卡的外框粗，一眼能认出这是一组。</summary>
        private const float GroupLineWidth = 2.4F;

        private readonly List<Font> _fonts = new List<Font>();
        private readonly Font _fontSection;
        private readonly Font _fontRow;
        private readonly Font _fontBody;
        private readonly Font _fontSmall;
        private readonly Font _fontTiny;
        private readonly Font _fontBadge;
        private readonly Font _fontMono;
        private readonly List<WallRow> _rows = new List<WallRow>();
        private readonly List<WallLegendItem> _legend = new List<WallLegendItem>();
        private readonly List<WallTile> _tiles = new List<WallTile>();
        private readonly object _sync = new object();
        private readonly BanlistImages _images;
        private readonly IExtraHost _host;
        private readonly ToolTip _toolTip;

        private BanlistSnapshot _snapshot;
        private Rectangle _legendBounds;
        private int _contentHeight = Pad;
        private int _layoutWidth = -1;
        private WallTile _hover;
        private WallTile _pressTile;
        private Point _pressPoint;
        private Thread _loader;
        private int _loadGeneration;
        private int _repaintQueued;
        private volatile bool _disposed;

        public BanlistWall(IExtraHost host)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw, true);
            BackColor = AppTheme.MainBackground;

            _images = new BanlistImages(host);
            _host = host;
            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 400;
            _toolTip.ReshowDelay = 100;

            _fontSection = AddFont(new Font("Microsoft YaHei UI", 11F,
                FontStyle.Bold, GraphicsUnit.Point, 134));
            _fontRow = AddFont(new Font("Microsoft YaHei UI", 9.5F,
                FontStyle.Bold, GraphicsUnit.Point, 134));
            _fontBody = AddFont(new Font("Microsoft YaHei UI", 9F,
                FontStyle.Regular, GraphicsUnit.Point, 134));
            _fontSmall = AddFont(new Font("Microsoft YaHei UI", 8F,
                FontStyle.Regular, GraphicsUnit.Point, 134));
            _fontTiny = AddFont(new Font("Microsoft YaHei UI", 7F,
                FontStyle.Regular, GraphicsUnit.Point, 134));
            _fontBadge = AddFont(new Font("Microsoft YaHei UI", 7.5F,
                FontStyle.Bold, GraphicsUnit.Point, 134));
            _fontMono = AddFont(new Font("Consolas", 8.5F,
                FontStyle.Regular, GraphicsUnit.Point, 134));
        }

        /// <summary>当前显示的数据。</summary>
        public BanlistSnapshot Snapshot
        {
            get { return _snapshot; }
        }

        /// <summary>墙上的卡图格数，等于 Banlist.txt 里的卡片数。</summary>
        public int TileCount
        {
            get { return _tiles.Count; }
        }

        /// <summary>墙上的系列行数：文件里出现的每个系列算一行。</summary>
        public int RowCount
        {
            get { return _rows.Count; }
        }

        /// <summary>顶部图例的项数：出现过的每一档规则一项。</summary>
        public int LegendCount
        {
            get { return _legend.Count; }
        }

        /// <summary>墙上的选拔组数：每一组“从这几张里选 N 张”的卡一个框。</summary>
        public int GroupCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _rows.Count; i++)
                    count += _rows[i].Groups.Count;
                return count;
            }
        }

        /// <summary>找到图片文件的卡数，冒烟检查用它核对卡图解析。</summary>
        public int ResolvedImageCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _tiles.Count; i++)
                {
                    if (!string.IsNullOrEmpty(_tiles[i].ImagePath))
                        count++;
                }
                return count;
            }
        }

        /// <summary>已经解码完成的缩略图数。</summary>
        public int LoadedImageCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _tiles.Count; i++)
                {
                    if (_tiles[i].Image != null)
                        count++;
                }
                return count;
            }
        }

        public void SetSnapshot(BanlistSnapshot snapshot)
        {
            _snapshot = snapshot;
            _hover = null;
            BuildRows(snapshot);
            ResolveImages();
            _layoutWidth = -1;
            LayoutWall(Width > 0 ? Width : 900);
            Invalidate();
            StartImageLoading();
        }

        /// <summary>给定宽度算出整墙需要的高度；顺带把每格的位置算好。</summary>
        public int MeasureHeight(int width)
        {
            LayoutWall(width);
            return _contentHeight;
        }

        /// <summary>等后台解码结束，冒烟检查截图前会调用。</summary>
        public void WaitForImages(int milliseconds)
        {
            Thread loader = _loader;
            if (loader != null)
                loader.Join(Math.Max(0, milliseconds));
            _loader = null;
        }

        private void ResolveImages()
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                WallTile tile = _tiles[i];
                tile.ImagePath = _images.Resolve(tile.Code);
            }
        }

        private void StartImageLoading()
        {
            int generation = ++_loadGeneration;
            var pending = new List<WallTile>();
            for (int i = 0; i < _tiles.Count; i++)
            {
                WallTile tile = _tiles[i];
                if (string.IsNullOrEmpty(tile.ImagePath) || tile.LoadTried)
                    continue;

                tile.LoadTried = true;
                pending.Add(tile);
            }

            if (pending.Count == 0)
                return;

            var thread = new Thread(new ThreadStart(
                delegate { LoadImages(generation, pending); }));
            thread.IsBackground = true;
            thread.Name = "BanlistCardImages";
            _loader = thread;
            thread.Start();
        }

        /// <summary>
        /// 后台逐张解码；每解出一张就申请一次重绘。用 generation 判断这次加载
        /// 是否已经被新的快照取代，避免旧线程把图写进新的一批格子里。
        /// </summary>
        private void LoadImages(int generation, List<WallTile> pending)
        {
            for (int i = 0; i < pending.Count; i++)
            {
                if (_disposed || generation != _loadGeneration)
                    return;

                WallTile tile = pending[i];
                Image image = null;
                try
                {
                    image = _images.Load(tile.ImagePath);
                }
                catch (Exception)
                {
                    image = null;
                }

                lock (_sync)
                {
                    tile.Image = image;
                    tile.LoadFailed = image == null;
                }
                PostRepaint();
            }
        }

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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(BackColor);

            if (_layoutWidth != Width)
                LayoutWall(Width);

            if (_snapshot == null)
                return;

            if (!_snapshot.Exists)
            {
                DrawMissingPage(graphics);
                return;
            }

            if (_rows.Count == 0)
            {
                DrawEmpty(graphics);
                return;
            }

            DrawLegend(graphics);
            for (int i = 0; i < _rows.Count; i++)
                DrawRow(graphics, _rows[i]);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            WallTile hit = HitTest(e.Location);
            if (hit == _hover)
                return;

            _hover = hit;
            Cursor = hit != null ? Cursors.Hand : Cursors.Default;
            _toolTip.SetToolTip(this, hit == null
                ? null
                : hit.Code + " · " + hit.RuleLabel + "\n点击查看卡片信息");
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            _pressTile = e.Button == MouseButtons.Left ? HitTest(e.Location) : null;
            _pressPoint = e.Location;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            WallTile pressed = _pressTile;
            _pressTile = null;
            if (pressed == null || e.Button != MouseButtons.Left)
                return;

            // 按下和抬起在同一张卡、且没有拖动过，才算“点了这张卡”；
            // 拖过一小段距离当作误触，不弹详情，免得滚动时一直弹窗。
            int dx = e.X - _pressPoint.X;
            int dy = e.Y - _pressPoint.Y;
            if (dx * dx + dy * dy > 9 || HitTest(e.Location) != pressed)
                return;

            OpenCardDetails(pressed);
        }

        /// <summary>
        /// 点了某张卡：交给主程序打开它自己的详情层（大图 + 信息 + 效果）。
        /// 卡表里没有这张卡（或宿主不支持）时在卡片下面提示一句，不影响页面。
        /// </summary>
        private void OpenCardDetails(WallTile tile)
        {
            if (tile == null || tile.Code.Length == 0 || _host == null)
                return;

            bool shown;
            try
            {
                shown = _host.ShowCard(tile.Code);
            }
            catch (Exception ex)
            {
                shown = false;
                try
                {
                    _host.Log("禁限表：打开 " + tile.Code + " 的卡片信息失败（" +
                        ex.Message + "）");
                }
                catch (Exception)
                {
                    // 写日志失败也不能影响页面。
                }
            }

            if (!shown)
            {
                _toolTip.SetToolTip(this, null);
                _toolTip.Show("卡表里没有找到 " + tile.Code, this,
                    tile.Bounds.Left, tile.Bounds.Bottom + 4, 2600);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover == null)
                return;

            _hover = null;
            Cursor = Cursors.Default;
            _toolTip.SetToolTip(this, null);
            Invalidate();
        }

        private WallTile HitTest(Point point)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                WallTile tile = _tiles[i];
                if (tile.Bounds.Contains(point))
                    return tile;
            }
            return null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                _loadGeneration++;

                Thread loader = _loader;
                if (loader != null && loader.IsAlive)
                    loader.Join(500);
                _loader = null;

                _toolTip.Dispose();

                // 缩略图缓存归 _images 所有，先松开引用再释放，避免重绘撞上已释放的位图。
                for (int i = 0; i < _tiles.Count; i++)
                    _tiles[i].Image = null;
                _images.Dispose();

                for (int i = 0; i < _fonts.Count; i++)
                    _fonts[i].Dispose();
                _fonts.Clear();
            }

            base.Dispose(disposing);
        }

        private Font AddFont(Font font)
        {
            _fonts.Add(font);
            return font;
        }
    }
}
