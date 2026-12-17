using System;
using System.Collections.Generic;
using System.Drawing;

namespace BanlistExtra
{
    /// <summary>卡图墙的排版：只算位置，不画任何东西。</summary>
    internal sealed partial class BanlistWall
    {
        /// <summary>
        /// 按控件宽度从上往下排：图例 → 每个系列一行。每行先留出左边的
        /// 系列名栏，剩下的宽度放这一系列的卡图；卡片多到一行放不下就在
        /// 同一个系列框里换行，行高随之增加。宽度变化、重读文件都直接复用。
        /// </summary>
        private void LayoutWall(int width)
        {
            _layoutWidth = width;
            int contentWidth = Math.Max(280, width - Pad * 2);
            int y = Pad;
            _legendBounds = Rectangle.Empty;
            _contentHeight = Pad * 2;

            if (_snapshot == null || !_snapshot.Exists || _rows.Count == 0)
            {
                if (_snapshot == null)
                    _contentHeight = 240;
                else if (!_snapshot.Exists)
                    _contentHeight = 190 + _snapshot.TriedPaths.Count * 19;
                else
                    _contentHeight = 140;
                return;
            }

            int legendHeight = MeasureLegend(contentWidth);
            _legendBounds = new Rectangle(Pad, y, contentWidth, legendHeight);
            y = _legendBounds.Bottom + 10;

            int labelWidth = LabelColumnWidth(contentWidth);
            for (int i = 0; i < _rows.Count; i++)
                y = LayoutRow(_rows[i], contentWidth, labelWidth, y);

            _contentHeight = y - RowSpacing + Pad;
        }

        /// <summary>
        /// 一个系列：左边标签，右边卡图；返回这一行下方第一个可用的 y。
        /// 卡图按“块”排：一张禁 / 限卡是一块，一组选拔卡是一整块（自带大框），
        /// 块放不下就换行，组的框始终跟着自己那几张卡。
        /// </summary>
        private static int LayoutRow(WallRow row, int contentWidth, int labelWidth,
            int top)
        {
            int innerLeft = Pad + RowPadding;
            int tilesLeft = innerLeft + labelWidth + LabelGap;
            int tilesWidth = Math.Max(TileWidth,
                Pad + contentWidth - RowPadding - tilesLeft);

            for (int i = 0; i < row.Groups.Count; i++)
                row.Groups[i].Frames.Clear();

            var blocks = new List<WallBlock>();
            int y = top + RowPadding;
            int index = 0;
            int lines = 0;
            while (index < row.Tiles.Count)
            {
                // 先挑出这一行放得下的块；第一块无论多宽都放下，免得死循环。
                blocks.Clear();
                int used = 0;
                while (index < row.Tiles.Count)
                {
                    WallBlock block = NextBlock(row, index, tilesWidth);
                    int gap = blocks.Count == 0 ? 0 : TileGap;
                    if (blocks.Count > 0 && used + gap + block.Width > tilesWidth)
                        break;

                    used += gap + block.Width;
                    blocks.Add(block);
                    index += block.Count;
                }

                bool hasGroup = false;
                for (int i = 0; i < blocks.Count; i++)
                {
                    if (blocks[i].Group != null)
                    {
                        hasGroup = true;
                        break;
                    }
                }

                // 有大框的行上下各留出框的空白，框就不会压到上一行 / 下一行。
                int padY = hasGroup ? GroupPadY : 0;
                int tileTop = y + padY;
                int x = tilesLeft;
                for (int i = 0; i < blocks.Count; i++)
                {
                    WallBlock block = blocks[i];
                    if (i > 0)
                        x += TileGap;

                    int left = x + (block.Group != null ? GroupPadX : 0);
                    int tileX = left;
                    for (int t = 0; t < block.Count; t++)
                    {
                        row.Tiles[block.Start + t].Bounds =
                            new Rectangle(tileX, tileTop, TileWidth, TileHeight);
                        tileX += TileWidth + TileGap;
                    }

                    int right = tileX - TileGap;
                    if (block.Group != null)
                    {
                        block.Group.Frames.Add(new Rectangle(
                            left - GroupPadX, tileTop - GroupPadY,
                            right - left + GroupPadX * 2,
                            TileHeight + GroupPadY * 2));
                    }

                    x = right;
                }

                y += TileHeight + padY * 2 + RowGap;
                lines++;
            }

            if (lines < 1)
                lines = 1;
            y -= RowGap;

            int height = y - top + RowPadding;
            row.Bounds = new Rectangle(Pad, top, contentWidth, height);
            row.LabelBounds = new Rectangle(innerLeft, top + RowPadding + 2,
                labelWidth, Math.Max(24, Math.Min(height - RowPadding * 2 - 4, 80)));
            return top + height + RowSpacing;
        }

        /// <summary>
        /// 从 index 开始取一块：普通卡是一张一块；选拔组是整组一块。
        /// 组比一整行还宽（窗口特别窄）时只取排得下的前几张，剩下的接着排，
        /// 一个组于是会有两段框——这是窄窗口下的兜底，正常宽度不会出现。
        /// </summary>
        private static WallBlock NextBlock(WallRow row, int index, int maxWidth)
        {
            WallTile tile = row.Tiles[index];
            WallGroup group = null;
            int remaining = 0;
            for (int i = 0; i < row.Groups.Count; i++)
            {
                WallGroup item = row.Groups[i];
                int offset = index - item.Start;
                if (offset < 0 || offset >= item.Tiles.Count)
                    continue;

                group = item;
                remaining = item.Tiles.Count - offset;
                break;
            }

            if (group == null)
                return new WallBlock(index, 1, TileWidth, null);

            int fit = (maxWidth - GroupPadX * 2 + TileGap) / (TileWidth + TileGap);
            if (fit < 1)
                fit = 1;
            if (fit > remaining)
                fit = remaining;

            return new WallBlock(index, fit,
                fit * TileWidth + (fit - 1) * TileGap + GroupPadX * 2, group);
        }

        /// <summary>排版用的一块：单张卡，或者一组带大框的选拔卡。</summary>
        private sealed class WallBlock
        {
            public WallBlock(int start, int count, int width, WallGroup group)
            {
                Start = start;
                Count = count;
                Width = width;
                Group = group;
            }

            /// <summary>这一块第一张卡在本行 <see cref="WallRow.Tiles"/> 里的位置。</summary>
            public int Start { get; private set; }

            /// <summary>这一块的卡数。</summary>
            public int Count { get; private set; }

            /// <summary>这一块占的宽度，组已经算进大框的左右留白。</summary>
            public int Width { get; private set; }

            /// <summary>所在选拔组；null 表示单张卡。</summary>
            public WallGroup Group { get; private set; }
        }

        /// <summary>
        /// 左侧系列名栏的宽度。名字最多两行，所以基准宽度只留 120 像素；
        /// 窗口很窄时按比例收，保证右边至少还放得下一张卡图，不至于整行
        /// 都留给系列名。
        /// </summary>
        private static int LabelColumnWidth(int contentWidth)
        {
            int room = contentWidth - RowPadding * 2 - LabelGap - TileWidth;
            int width = Math.Min(SeriesColumnWidth, room / 2);
            return Math.Max(88, width);
        }

        /// <summary>图例按宽度换行，返回它占的高度。</summary>
        private int MeasureLegend(int width)
        {
            int rows = 1;
            int used = 0;
            for (int i = 0; i < _legend.Count; i++)
            {
                int item = LegendItemWidth(_legend[i].Label);
                if (used > 0 && used + item > width)
                {
                    rows++;
                    used = 0;
                }

                used += item;
            }

            return rows * 22;
        }
    }
}
