using System;
using System.Collections.Generic;

namespace TierListExtra
{
    /// <summary>板子对外的几个数据操作：导入、送回卡池、删除、打开详情。</summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>
        /// 把卡加进卡池（挑卡页面、导入图片都走这里）。已经在表里的卡跳过，
        /// 返回真正加进来的张数。
        /// </summary>
        public int AddCards(IEnumerable<TierListCard> cards)
        {
            if (cards == null)
                return 0;

            var keys = new HashSet<string>(StringComparer.Ordinal);
            CollectKeys(_document.Pool, keys);
            for (int i = 0; i < _document.Tiers.Count; i++)
                CollectKeys(_document.Tiers[i].Cards, keys);

            var fresh = new List<TierListCard>();
            foreach (TierListCard card in cards)
            {
                if (card == null || !keys.Add(card.Key))
                    continue;
                fresh.Add(card);
            }

            if (fresh.Count == 0)
                return 0;

            BeginEdit();
            for (int i = 0; i < fresh.Count; i++)
                _document.Pool.Add(fresh[i]);
            EndEdit(fresh.Count == 1
                ? "加入了 " + fresh[0].Code
                : "加入了 " + fresh.Count + " 张卡");
            return fresh.Count;
        }

        /// <summary>把一张卡送回卡池末尾（右键菜单用）。</summary>
        public void SendToPool(TierListCard card)
        {
            if (card == null || _document.TierIndexOf(card) <= -1)
                return;

            BeginEdit();
            if (_document.Move(card, -1, _document.Pool.Count))
                EndEdit("把 " + card.Code + " 放回未分配");
            else
                CancelEdit();
        }

        /// <summary>把卡从 T 表里删掉（不动磁盘上的卡图文件）。</summary>
        public void RemoveCard(TierListCard card)
        {
            if (card == null || _document.TierIndexOf(card) == -2)
                return;

            BeginEdit();
            if (_document.Remove(card))
            {
                // 删掉的可能正是鼠标下面那张：先放掉引用，再让 EndEdit 重排。
                ForgetInteraction();
                EndEdit("移除了 " + card.Code);
            }
            else
            {
                CancelEdit();
            }
        }

        /// <summary>按卡号打开主程序的卡片详情层。</summary>
        public void OpenCard(TierListCard card)
        {
            if (card == null || _host == null)
                return;

            if (string.Equals(card.Source, TierListCard.SourceFile,
                StringComparison.Ordinal))
            {
                OnNote("“" + card.Code + "”是本地图片，卡表里没有这张卡");
                return;
            }

            bool shown;
            try
            {
                shown = _host.ShowCard(card.Code);
            }
            catch (Exception ex)
            {
                shown = false;
                try
                {
                    _host.Log("T表：打开 " + card.Code + " 的卡片信息失败（" +
                        ex.Message + "）");
                }
                catch (Exception)
                {
                    // 写日志失败不影响页面。
                }
            }

            if (!shown)
                OnNote("卡表里没有找到 " + card.Code);
        }
    }
}
