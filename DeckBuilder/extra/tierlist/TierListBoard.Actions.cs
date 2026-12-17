using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>拖动开始 / 结束、改名和重排等级行。</summary>
    internal sealed partial class TierListBoard
    {
        private void StartDrag(Point point)
        {
            _dragging = true;
            _dragCard = _pressed;
            _dragPoint = point;
            _dragScreenPoint = PointToScreen(point);
            _hover = null;
            Cursor = Cursors.Hand;
            _toolTip.SetToolTip(this, null);
            UpdateDropTarget(point);
        }

        /// <summary>松手：落到插入点；落回原位时不留撤销记录。</summary>
        private void FinishDrag()
        {
            TierListCard card = _dragCard;
            _dragging = false;
            _dragCard = null;
            _scrollTimer.Stop();
            _scrollDirection = 0;
            Cursor = Cursors.Default;

            int tier = _dropTier;
            int index = _dropIndex;
            bool visible = _dropVisible;
            _dropVisible = false;
            _pressed = null;

            // -1 是卡池、-2 才是文档里没有这张卡；卡池里的卡也要能拖进等级行。
            int sourceTier = _document.TierIndexOf(card);
            if (card != null && visible && sourceTier != -2)
            {
                BeginEdit();
                bool moved;
                try
                {
                    moved = _document.Move(card, tier, index);
                }
                catch (Exception)
                {
                    moved = false;
                }

                if (moved)
                    EndEdit("把 " + card.Code + " 移到" + TierNameAt(tier));
                else
                    CancelEdit();
            }

            Invalidate();
        }

        private void CancelDrag()
        {
            _dragging = false;
            _dragCard = null;
            _pressed = null;
            _dropVisible = false;
            _scrollDirection = 0;
            _scrollTimer.Stop();
            Cursor = Cursors.Default;
            Invalidate();
        }

        private string TierNameAt(int tier)
        {
            if (tier == -1)
                return "未分配";
            if (tier >= 0 && tier < _document.Tiers.Count)
                return " " + _document.Tiers[tier].Name + " 行";
            return "别的行";
        }

        /// <summary>点行名栏：改名。</summary>
        private void RenameTier(int index)
        {
            if (index < 0 || index >= _document.Tiers.Count)
                return;

            TierListTier tier = _document.Tiers[index];
            string name = TierListTextPrompt.Ask(FindForm(), "重命名等级行",
                "行名（例如 S、A、神）", tier.Name);
            if (name == null)
                return;

            name = name.Trim();
            if (name.Length == 0 || string.Equals(name, tier.Name,
                StringComparison.Ordinal))
            {
                return;
            }

            BeginEdit();
            tier.Name = name;
            EndEdit("等级行改名为 " + name);
        }

        /// <summary>
        /// 改卡图右下角的说明（右键菜单）。留空就回到默认的作品缩写，
        /// 说明属于文档内容：会计入撤销栈，也会存进 TierList.txt。
        /// </summary>
        private void EditCaption(TierListCard card)
        {
            if (card == null)
                return;

            string current = card.CaptionText;
            string label = card.DefaultCaption.Length == 0
                ? "卡上写的说明（留空则不显示）"
                : "卡上写的说明（留空恢复默认：" + card.DefaultCaption + "）";
            string text = TierListTextPrompt.Ask(FindForm(), "修改卡上说明",
                label, current);
            if (text == null)
                return;

            if (string.Equals(text.Trim(), current, StringComparison.Ordinal))
                return;

            BeginEdit();
            card.SetCaption(text);
            EndEdit("改了 " + card.Code + " 的说明：" + card.CaptionText);
        }

        /// <summary>在末尾加一行；新行颜色按默认色表循环取。</summary>
        public void AddTier()
        {
            int index = _document.Tiers.Count;
            Color color = TierListDocument.DefaultTierColors[
                index % TierListDocument.DefaultTierColors.Length];

            BeginEdit();
            TierListTier tier = _document.AddTier("新等级", color);
            EndEdit("加了等级行 " + tier.Name);
        }

        /// <summary>删掉第 <paramref name="index"/> 行，卡回到卡池。</summary>
        public void RemoveTier(int index)
        {
            if (index < 0 || index >= _document.Tiers.Count)
                return;

            BeginEdit();
            string name = _document.Tiers[index].Name;
            if (_document.RemoveTier(index))
            {
                // 行号整体前移了：指针下面、行名栏上按着的旧行号都不能再用。
                ForgetInteraction();
                EndEdit("删掉了等级行 " + name + "，卡已回到未分配");
            }
            else
            {
                CancelEdit();
            }
        }

        /// <summary>把第 <paramref name="index"/> 行上移 / 下移。</summary>
        public void MoveTier(int index, int delta)
        {
            if (_document.Tiers.Count < 2)
                return;

            BeginEdit();
            if (_document.MoveTier(index, delta))
            {
                _pressLabelTier = -2;
                EndEdit("调整了等级行顺序");
            }
            else
            {
                CancelEdit();
            }
        }
    }
}
