using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using WeissDeckBuilder.Extras;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// T 表的主体：标题 + 每个等级一行（左边行名，右边平铺卡图）+ 底部
    /// “未分配”卡池。标题是一个输入框，点上去直接改；卡可以直接从等级行
    /// 拖到另一行、拖到卡池、或者在行内调整顺序；卡图是正方形，右下角写
    /// 一行说明（默认是作品缩写，例如 BD/W125-001 写 BD，右键可以改）。
    ///
    /// 数据改动都发生在 <see cref="TierListDocument"/> 上，改完触发
    /// <see cref="Changed"/>，由页面负责保存；撤销快照也存在这里，因为只有
    /// 板子知道一次拖动算“一次修改”。
    ///
    /// 卡图在后台线程解码，解到一张就重绘一次；所有颜色每次绘制从
    /// <see cref="AppTheme"/> 现取，换主题只需重绘。
    /// </summary>
    internal sealed partial class TierListBoard : Control
    {
        /// <summary>板子左右留白。</summary>
        private const int Pad = 8;

        /// <summary>
        /// 标题区高度（标题输入框 + 一行说明）。标题本身是一个真正的输入框，
        /// 见 <see cref="CreateTitleBox"/>；行首那串等级数字的字高按行名格宽度的
        /// 70% 画，与行高无关，见 <see cref="DrawTierLabel"/>。
        /// </summary>
        private const int TitleHeight = 74;

        /// <summary>等级行左侧行名栏的宽度。</summary>
        private const int RowLabelWidth = 96;

        /// <summary>标题输入框（圆角框）的高度，以及框内文字的左右内边距。</summary>
        private const int TitleInputHeight = 40;
        private const int TitleInputPad = 12;

        /// <summary>
        /// 行首大字的字高占行名格宽度的比例（约 70%）；按宽度而不是行高计算，
        /// 等级行卡片换行变高时行名不会跟着放大。
        /// </summary>
        private const int RowLabelTextPercent = 70;

        /// <summary>等级行之间不留缝；卡池和等级行之间留一点距离。</summary>
        private const int RowPadding = 6;
        private const int CardGap = 2;
        private const int RowGap = 0;
        private const int PoolGap = 10;

        /// <summary>空行也至少这么高，方便把卡拖进去。</summary>
        private const int MinRowHeight = 88;

        /// <summary>卡池标题条高度。</summary>
        private const int PoolHeaderHeight = 34;

        /// <summary>撤销栈保留的快照数量。</summary>
        private const int UndoLimit = 40;

        /// <summary>板子上卡图的尺寸（正方形，从原图最上方裁切）。</summary>
        internal const int ImageWidth = TierListCardRenderer.BoardImageWidth;
        internal const int ImageHeight = TierListCardRenderer.BoardImageHeight;

        /// <summary>一张卡占的尺寸：正方形卡图，卡片之间由 CardGap 留 2px。</summary>
        internal static readonly int CardWidth =
            TierListCardRenderer.MeasureWidth(ImageWidth);
        internal static readonly int CardHeight =
            TierListCardRenderer.MeasureHeight(ImageHeight);

        /// <summary>拖动时到滚动容器上下边缘多少像素开始自动滚动。</summary>
        private const int DragScrollMargin = 40;

        private readonly IExtraHost _host;
        private readonly TierListDocument _document;
        private readonly TierListImages _images;
        private readonly TierListFontSet _fonts;
        private readonly TierListCaptions _captions;
        private readonly List<BoardRow> _rows = new List<BoardRow>();
        private readonly List<BoardCard> _cards = new List<BoardCard>();
        private readonly List<string> _undo = new List<string>();
        private readonly object _sync = new object();
        private readonly ToolTip _toolTip;
        private readonly System.Windows.Forms.Timer _scrollTimer;

        /// <summary>
        /// 右键菜单实例。整块板子只有一个，右键时清空菜单项再填（见
        /// <see cref="PrepareMenu"/>）；在交互中释放它会让 WinForms 抛
        /// ObjectDisposedException，所以只在 Dispose 里释放。
        /// </summary>
        private ContextMenuStrip _menu;

        private int _layoutWidth = -1;
        private int _contentHeight = TitleHeight + Pad;
        private Rectangle _titleInputBounds;
        private Rectangle _poolBounds;
        private Rectangle _poolHeaderBounds;

        /// <summary>标题行上的输入框，见 <see cref="CreateTitleBox"/>。</summary>
        private TextBox _titleBox;

        /// <summary>把文档标题写进输入框时，别把它当成用户输入。</summary>
        private bool _syncingTitle;

        private TierListCard _hover;
        private TierListCard _pressed;
        private Point _pressPoint;
        private bool _dragging;
        private TierListCard _dragCard;
        private Point _dragPoint;
        private int _dropTier = -2;
        private int _dropIndex;
        private bool _dropVisible;
        private Rectangle _dropMarker;

        private int _pressLabelTier = -2;

        private Thread _loader;
        private int _loadGeneration;
        private int _repaintQueued;
        private volatile bool _disposed;

        public TierListBoard(IExtraHost host, TierListDocument document)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = AppTheme.MainBackground;
            ForeColor = AppTheme.Text;
            TabStop = true;

            _host = host;
            _document = document ?? TierListDocument.CreateDefault();
            _images = new TierListImages(host);
            _fonts = new TierListFontSet();
            _captions = new TierListCaptions();

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 450;
            _toolTip.ReshowDelay = 150;
            _toolTip.AutoPopDelay = 8000;

            _scrollTimer = new System.Windows.Forms.Timer();
            _scrollTimer.Interval = 40;
            _scrollTimer.Tick += OnScrollTimerTick;

            CreateTitleBox();

            ResolveImages();
            StartImageLoading();
        }
        /// <summary>正在编辑的文档。</summary>
        public TierListDocument Document
        {
            get { return _document; }
        }

        /// <summary>卡图查找与缓存；挑卡页面也借用同一份，避免重复解码。</summary>
        public TierListImages Images
        {
            get { return _images; }
        }

        /// <summary>数据改过了（页面据此保存并重算滚动高度）。</summary>
        public event EventHandler Changed;

        /// <summary>一句状态提示（页面状态栏显示）。</summary>
        public event Action<string> Note;

        /// <summary>整块内容按当前宽度需要的高度。</summary>
        public int ContentHeight
        {
            get { return _contentHeight; }
        }

        /// <summary>可以撤销的步数。</summary>
        public int UndoDepth
        {
            get { return _undo.Count; }
        }

        /// <summary>板子按 <paramref name="width"/> 排版后需要的高度。</summary>
        public int MeasureHeight(int width)
        {
            Arrange(width);
            return _contentHeight;
        }

        /// <summary>主题换了：底色和自绘颜色都现取，重绘一次即可。</summary>
        public void ApplyTheme()
        {
            BackColor = AppTheme.MainBackground;
            ForeColor = AppTheme.Text;

            // 输入框自己画自己，颜色要手动刷。
            if (_titleBox != null)
            {
                _titleBox.BackColor = AppTheme.InputBackground;
                _titleBox.ForeColor = AppTheme.Text;
            }

            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                _scrollTimer.Stop();
                _scrollTimer.Dispose();

                Thread loader = _loader;
                if (loader != null && loader.IsAlive)
                    loader.Join(600);
                _loader = null;

                _toolTip.Dispose();

                if (_menu != null)
                {
                    _menu.Dispose();
                    _menu = null;
                }

                lock (_sync)
                {
                    for (int i = 0; i < _cards.Count; i++)
                        _cards[i].Card.Thumbnail = null;
                    _cards.Clear();
                    _rows.Clear();
                }

                _images.Dispose();
                _fonts.Dispose();
                _captions.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>一行等级；卡池也是一行，只是 <see cref="Tier"/> 为 -1。</summary>
        private sealed class BoardRow
        {
            public int Tier;
            public Rectangle Bounds;
            public Rectangle LabelBounds;
            public List<BoardCard> Cards = new List<BoardCard>();
            public bool IsPool;
        }

        /// <summary>排版后的一张卡在板上的位置。</summary>
        private sealed class BoardCard
        {
            public TierListCard Card;
            public int Tier;
            public int Index;
            public Rectangle Bounds;
        }
    }
}
