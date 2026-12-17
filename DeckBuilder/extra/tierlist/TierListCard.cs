using System;
using System.IO;
using WeissDeckBuilder.Models;

namespace TierListExtra
{
    /// <summary>
    /// T 表里的一张卡。卡号（<see cref="Code"/>）既可能是卡表里的
    /// <c>BD/W125-001</c>，也可能是本地图片的文件名；两种情况都用
    /// <see cref="ParseCode"/> 拆出作品缩写和系列编号，供悬停提示使用。
    ///
    /// 一张卡在文档里只出现一次，移动时移动的是同一个对象；撤销之后文档里
    /// 换成了一批新对象，查找会按 <see cref="Key"/> 兜底。
    /// </summary>
    internal sealed class TierListCard
    {
        /// <summary>来自卡表的卡；点击可以交给主程序打开详情。</summary>
        internal const string SourceCard = "card";

        /// <summary>用户自己导入的图片；没有卡表数据可看。</summary>
        internal const string SourceFile = "file";

        /// <summary>用户改过的说明；null / 空表示用默认的作品缩写。</summary>
        private string _caption;

        public TierListCard(string code, string workAbbr, string seriesNumber,
            string imagePath, string seriesName, string source)
        {
            Code = string.IsNullOrEmpty(code) ? string.Empty : code.Trim();
            WorkAbbr = workAbbr ?? string.Empty;
            SeriesNumber = seriesNumber ?? string.Empty;
            ImagePath = imagePath ?? string.Empty;
            SeriesName = seriesName ?? string.Empty;
            Source = string.IsNullOrEmpty(source) ? SourceFile : source;
        }

        /// <summary>完整卡号，例如 BD/W125-001；本地图片是去掉扩展名的文件名。</summary>
        public string Code { get; private set; }

        /// <summary>作品缩写，例如 BD；卡号没有斜杠时为空。</summary>
        public string WorkAbbr { get; private set; }

        /// <summary>斜杠后面的编号部分，例如 W125-001。</summary>
        public string SeriesNumber { get; private set; }

        /// <summary>
        /// 卡图右下角写的一行说明。空字符串表示用
        /// <see cref="DefaultCaption"/>（作品缩写，如 BD），不单独存盘。
        /// </summary>
        public string Caption
        {
            get { return _caption ?? string.Empty; }
        }

        /// <summary>
        /// 默认说明：卡号斜杠前面的作品缩写。<c>BD/W125-001</c> 就是 BD；
        /// 没有斜杠的卡号（本地图片文件名）退而取编号前面的部分。
        /// </summary>
        public string DefaultCaption
        {
            get
            {
                if (!string.IsNullOrEmpty(WorkAbbr))
                    return WorkAbbr;

                string text = string.IsNullOrEmpty(SeriesNumber)
                    ? Code
                    : SeriesNumber;
                if (string.IsNullOrEmpty(text))
                    return string.Empty;

                // 没有斜杠时：S83-001 → S83，取不到 '-' 就原样保留。
                int dash = text.LastIndexOf('-');
                if (dash > 0)
                    text = text.Substring(0, dash);
                return text.Trim();
            }
        }

        /// <summary>实际画在卡图右下角的文字：改过的说明优先，否则用默认值。</summary>
        public string CaptionText
        {
            get
            {
                string caption = Caption;
                return caption.Length == 0 ? DefaultCaption : caption;
            }
        }

        /// <summary>
        /// 改说明。留空（或写回默认值）时清掉自定义值，下次还跟着卡号走，
        /// 这样换了一张同系列的卡不会留着旧文字。
        /// </summary>
        public void SetCaption(string text)
        {
            string value = (text ?? string.Empty).Trim();
            _caption = value.Length == 0 ||
                string.Equals(value, DefaultCaption, StringComparison.Ordinal)
                ? null
                : value;
        }

        /// <summary>卡图文件；解析完成前可能为空。</summary>
        public string ImagePath { get; set; }

        /// <summary>中文系列名，只用于悬停提示。</summary>
        public string SeriesName { get; private set; }

        /// <summary>card / file。</summary>
        public string Source { get; private set; }

        /// <summary>后台线程解码出来的缩略图；绘制时可能已经被换成新的一张。</summary>
        public System.Drawing.Image Thumbnail;

        /// <summary>是否已经排进解码队列。</summary>
        public bool LoadTried;

        /// <summary>解码失败，卡位显示“读取失败”。</summary>
        public bool LoadFailed;

        /// <summary>
        /// 唯一标识：选择集合、撤销快照恢复后的去重都用它。路径参与比较，
        /// 这样同名不同图的两张本地图片不会被当成一张。
        /// </summary>
        public string Key
        {
            get { return Source + "\u001f" + Code + "\u001f" + ImagePath; }
        }

        /// <summary>悬停提示：卡号、作品缩写、系列编号和系列名。</summary>
        public string ToolTipText
        {
            get
            {
                var text = Code;
                if (!string.IsNullOrEmpty(WorkAbbr))
                    text += "\n作品缩写：" + WorkAbbr;
                if (!string.IsNullOrEmpty(SeriesNumber))
                    text += "\n系列编号：" + SeriesNumber;
                if (!string.IsNullOrEmpty(SeriesName))
                    text += "\n系列：" + SeriesName;
                if (string.Equals(Source, SourceFile, StringComparison.Ordinal))
                    text += "\n（本地图片）";
                return text;
            }
        }

        /// <summary>从已经解析好的卡表卡片生成。</summary>
        public static TierListCard FromCard(WeissCard card)
        {
            if (card == null)
                return null;

            string workAbbr;
            string seriesNumber;
            ParseCode(card.Id, out workAbbr, out seriesNumber);
            return new TierListCard(card.Id, workAbbr, seriesNumber,
                card.ImagePath, card.SeriesName, SourceCard);
        }

        /// <summary>从用户导入的图片文件生成，卡号用文件名（不含扩展名）。</summary>
        public static TierListCard FromImage(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            string code;
            try
            {
                code = Path.GetFileNameWithoutExtension(path);
            }
            catch (ArgumentException)
            {
                code = path;
            }

            string workAbbr;
            string seriesNumber;
            ParseCode(code, out workAbbr, out seriesNumber);
            return new TierListCard(code, workAbbr, seriesNumber, path,
                "本地图片", SourceFile);
        }

        /// <summary>从 TierList.txt 的一行还原；字段不全时尽量保留卡号。</summary>
        public static TierListCard FromStored(string code, string workAbbr,
            string seriesNumber, string imagePath, string seriesName,
            string source, string caption)
        {
            if (string.IsNullOrEmpty(workAbbr) && string.IsNullOrEmpty(seriesNumber))
            {
                ParseCode(code, out workAbbr, out seriesNumber);
            }

            if (string.IsNullOrEmpty(source))
                source = SourceCard;

            var card = new TierListCard(code, workAbbr, seriesNumber, imagePath,
                seriesName, source);
            card.SetCaption(caption);
            return card;
        }

        /// <summary>
        /// 拆卡号：<c>BD/W125-001</c> 的作品缩写是 BD、系列编号是 W125-001。
        /// 拆不出来时全部退回原文，至少不会显示成空白。
        /// </summary>
        public static void ParseCode(string code, out string workAbbr,
            out string seriesNumber)
        {
            string text = (code ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                workAbbr = string.Empty;
                seriesNumber = string.Empty;
                return;
            }

            int slash = text.IndexOf('/');
            if (slash > 0 && slash + 1 < text.Length)
            {
                workAbbr = text.Substring(0, slash).Trim();
                seriesNumber = text.Substring(slash + 1).Trim();
                return;
            }

            workAbbr = string.Empty;
            seriesNumber = text;
        }

        /// <summary>后台线程查到系列中文名后补上（只影响悬停提示）。</summary>
        internal void SetSeriesName(string name)
        {
            if (!string.IsNullOrEmpty(name))
                SeriesName = name;
        }

        public override string ToString()
        {
            return Code;
        }
    }
}
