using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TierListExtra
{
    /// <summary>撤销恢复与事件派发：两个 partial 共用的小工具。</summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>用快照恢复文档；解析失败时保持现状并返回 false。</summary>
        private bool Restore(string snapshot)
        {
            string error;
            TierListDocument parsed = TierListStore.Parse(SplitLines(snapshot),
                out error);
            if (parsed == null)
                return false;

            _document.CopyFrom(parsed);

            // 撤销 / 重做可能换了标题：输入框跟着文档走。
            SyncTitleBox();

            // 恢复出来的是一批新的卡对象，排版里留着旧的会让命中测试认错卡。
            ForgetInteraction();
            lock (_sync)
            {
                _cards.Clear();
                _rows.Clear();
            }

            InvalidateLayout();
            Invalidate();
            OnChanged();
            return true;
        }

        /// <summary>
        /// 删卡 / 删行之后调用：清掉悬停、按下、拖动这些还指着已经不在表里的
        /// 卡的状态，并把提示气泡收起来，免得删完还挂着旧卡的信息。
        /// </summary>
        private void ForgetInteraction()
        {
            _hover = null;
            _pressed = null;
            _dragCard = null;
            _dragging = false;
            _pressLabelTier = -2;
            _dropVisible = false;
            _dropTier = -2;
            _dropIndex = 0;
            _scrollDirection = 0;
            _scrollTimer.Stop();
            Cursor = Cursors.Default;
            _toolTip.SetToolTip(this, null);
        }

        private static string[] SplitLines(string text)
        {
            if (string.IsNullOrEmpty(text))
                return new string[0];

            return text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        }

        private static void CollectKeys(List<TierListCard> cards,
            HashSet<string> keys)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null)
                    keys.Add(cards[i].Key);
            }
        }

        /// <summary>文档变了：页面据此保存并重算滚动高度。</summary>
        private void OnChanged()
        {
            EventHandler handler = Changed;
            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        /// <summary>一句状态提示。</summary>
        private void OnNote(string message)
        {
            Action<string> handler = Note;
            if (handler != null)
                handler(message);
        }
    }
}
