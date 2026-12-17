using System;
using System.Collections.Generic;
using System.Drawing;

namespace BanlistExtra
{
    /// <summary>墙上一张卡：卡号、所属规则、卡图路径和它自己的位置。</summary>
    internal sealed class WallTile
    {
        public WallTile(string code, string kind, int amount, string ruleLabel,
            int ruleIndex)
        {
            Code = code ?? string.Empty;
            Kind = kind ?? string.Empty;
            Amount = amount;
            RuleLabel = ruleLabel ?? string.Empty;
            RuleIndex = ruleIndex;
            Bounds = Rectangle.Empty;
        }

        /// <summary>卡号，例如 DC/W01-091。</summary>
        public string Code { get; private set; }

        /// <summary>这条规则在 Banlist.txt 里的序号，用来认出同一组选拔卡。</summary>
        public int RuleIndex { get; private set; }

        /// <summary>Banned / Limit / Choose，画外框时用来取颜色。</summary>
        public string Kind { get; private set; }

        /// <summary>Limit N / Choose N 里的 N；Banned 为 0。</summary>
        public int Amount { get; private set; }

        /// <summary>角标文字：禁 / 限 1 / 选 3。</summary>
        public string RuleLabel { get; private set; }

        /// <summary>解析到的图片文件；没有图时是 null。</summary>
        public string ImagePath { get; set; }

        /// <summary>后台线程解码出来的缩略图。</summary>
        public Image Image;

        /// <summary>是否已经排进解码队列，避免重读文件时重复解码。</summary>
        public bool LoadTried;

        /// <summary>解码失败，界面显示“读取失败”。</summary>
        public bool LoadFailed;

        /// <summary>整格（卡图 + 外框 + 角标）在控件里的位置。</summary>
        public Rectangle Bounds { get; set; }
    }

    /// <summary>
    /// 一个系列在墙上占的一行：左边是系列名、缩写和张数，右边这一系列下
    /// 所有受限卡排成一条。卡片多到一行放不下时在同一个框里换行，
    /// 但仍属于同一个系列行。
    /// </summary>
    internal sealed class WallRow
    {
        public WallRow(string name)
        {
            Name = name ?? string.Empty;
            Abbreviation = string.Empty;
            Summary = string.Empty;
            RuleSummary = string.Empty;
            Tiles = new List<WallTile>();
            Prefixes = new List<string>();
            Groups = new List<WallGroup>();
            Bounds = Rectangle.Empty;
            LabelBounds = Rectangle.Empty;
        }

        /// <summary>系列名，例如“约会大作战”；元数据里没有时就是卡号前缀。</summary>
        public string Name { get; private set; }

        /// <summary>这一行涉及的卡号前缀，用 / 连接，例如 Kcl/Kta。</summary>
        public string Abbreviation { get; set; }

        /// <summary>张数说明，例如“4 张”。</summary>
        public string Summary { get; set; }

        /// <summary>规则分布，例如“禁 1 · 限 2 · 选 3”。</summary>
        public string RuleSummary { get; set; }

        public List<WallTile> Tiles { get; private set; }

        /// <summary>这一行出现的所有前缀，按首次出现排序。</summary>
        public List<string> Prefixes { get; private set; }

        /// <summary>
        /// 这一行里的选拔组：同一组“从这几张里选 N 张”的卡围在同一个大框里。
        /// 别的规则（禁 / 限 N）不分组。
        /// </summary>
        public List<WallGroup> Groups { get; private set; }

        /// <summary>整个系列行（含左边标签）的位置。</summary>
        public Rectangle Bounds { get; set; }

        /// <summary>左侧系列名那一段的位置。</summary>
        public Rectangle LabelBounds { get; set; }
    }

    /// <summary>
    /// 一组选拔卡：Banlist.txt 里一条 Choose N 规则在本系列行内的那几张卡。
    /// <see cref="Frames"/> 是围住它们的大框；窗口太窄、一组被拆到两行时会有两个。
    /// </summary>
    internal sealed class WallGroup
    {
        public WallGroup(int start, int ruleIndex, string kind, int amount)
        {
            Start = start;
            RuleIndex = ruleIndex;
            Kind = kind ?? string.Empty;
            Amount = amount;
            Tiles = new List<WallTile>();
            Frames = new List<Rectangle>();
        }

        /// <summary>这一组的第一张卡在本行 <see cref="WallRow.Tiles"/> 里的位置。</summary>
        public int Start { get; private set; }

        /// <summary>所属规则的序号，和 <see cref="WallTile.RuleIndex"/> 对应。</summary>
        public int RuleIndex { get; private set; }

        /// <summary>Choose；画大框时按档位取颜色。</summary>
        public string Kind { get; private set; }

        /// <summary>Choose N 里的 N。</summary>
        public int Amount { get; private set; }

        /// <summary>组里的卡，顺序和文件里一致。</summary>
        public List<WallTile> Tiles { get; private set; }

        /// <summary>大框的位置（含框内留白），排版时算好。</summary>
        public List<Rectangle> Frames { get; private set; }
    }

    /// <summary>图例的一项：一条规则的短标签；颜色绘制时按当前主题现取。</summary>
    internal sealed class WallLegendItem
    {
        public WallLegendItem(string label, string kind, int amount)
        {
            Label = label ?? string.Empty;
            Kind = kind ?? string.Empty;
            Amount = amount;
        }

        /// <summary>禁 / 限 1 / 选 3。</summary>
        public string Label { get; private set; }

        public string Kind { get; private set; }

        public int Amount { get; private set; }
    }
}
