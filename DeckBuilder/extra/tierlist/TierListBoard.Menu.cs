using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>右键菜单：卡上可以送到卡池 / 删除 / 打开详情，行名栏可以改名和排序。</summary>
    internal sealed partial class TierListBoard
    {
        private void ShowContextMenu(Point point)
        {
            BoardCard hit = HitCard(point);
            int label = HitRowLabel(point);
            if (hit == null && label < 0)
                return;

            ContextMenuStrip menu = PrepareMenu();

            if (hit != null)
            {
                BuildCardMenu(menu, hit);
            }
            else
            {
                AddMenuItem(menu, "重命名等级行…",
                    delegate { RenameTier(label); });
                if (label > 0)
                {
                    AddMenuItem(menu, "上移",
                        delegate { MoveTier(label, -1); });
                }
                if (label < _document.Tiers.Count - 1)
                {
                    AddMenuItem(menu, "下移",
                        delegate { MoveTier(label, 1); });
                }
                menu.Items.Add(new ToolStripSeparator());
                AddMenuItem(menu, "删除这一行（卡回到未分配）",
                    delegate { RemoveTier(label); });
            }

            menu.Show(this, point);
        }

        /// <summary>
        /// 菜单实例只建一次、反复用，清空菜单项后重新填。
        /// 以前每次右键都新建一个、并在它自己的 <c>Closed</c> 里 Dispose：菜单项
        /// 被点中时 ToolStripDropDown 会先关闭（触发 Closed，于是菜单被释放），
        /// 之后它还要继续访问自己的 Handle（ReparentToDropDownOwnerWindow），
        /// 于是一点“从 T 表移除 / 删除这一行”就抛 ObjectDisposedException。
        /// 复用实例后菜单在交互过程中始终活着，只在板子 Dispose 时释放。
        /// </summary>
        private ContextMenuStrip PrepareMenu()
        {
            if (_menu == null)
            {
                _menu = new ContextMenuStrip();
                _menu.ShowImageMargin = false;
                _menu.Renderer =
                    new ToolStripProfessionalRenderer(new TierListMenuColors());
            }

            // 配色是每次绘制现取的，但菜单本体的底色是普通属性，开着菜单时
            // 换主题也要跟着变，所以每次弹出前刷一遍。
            _menu.BackColor = AppTheme.TileBackground;
            _menu.ForeColor = AppTheme.Text;
            _menu.Items.Clear();
            return _menu;
        }

        private void BuildCardMenu(ContextMenuStrip menu, BoardCard hit)
        {
            TierListCard card = hit.Card;
            if (!string.Equals(card.Source, TierListCard.SourceFile,
                StringComparison.Ordinal))
            {
                AddMenuItem(menu, "打开卡片信息",
                    delegate { OpenCard(card); });
            }

            AddMenuItem(menu, "复制卡号", delegate { CopyCode(card); });
            AddMenuItem(menu, "修改卡上说明…",
                delegate { EditCaption(card); });

            if (hit.Tier != -1)
            {
                AddMenuItem(menu, "放到未分配",
                    delegate { SendToPool(card); });
            }

            menu.Items.Add(new ToolStripSeparator());
            AddMenuItem(menu, "从 T 表移除",
                delegate { RemoveCard(card); });
        }

        private static void AddMenuItem(ContextMenuStrip menu, string text,
            EventHandler handler)
        {
            var item = new ToolStripMenuItem(text);
            item.ForeColor = AppTheme.Text;
            item.BackColor = AppTheme.TileBackground;
            item.Click += handler;
            menu.Items.Add(item);
        }

        private void CopyCode(TierListCard card)
        {
            try
            {
                Clipboard.SetText(card.Code);
                OnNote("已复制卡号 " + card.Code);
            }
            catch (Exception)
            {
                OnNote("复制失败：剪贴板被别的程序占用");
            }
        }

        /// <summary>右键菜单的配色：和主界面其他浮层一样用磁贴底色。</summary>
        private sealed class TierListMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground
            {
                get { return AppTheme.TileBackground; }
            }

            public override Color MenuBorder
            {
                get { return AppTheme.Border; }
            }

            public override Color MenuItemBorder
            {
                get { return AppTheme.Accent; }
            }

            public override Color MenuItemSelected
            {
                get { return AppTheme.InputBackground; }
            }

            public override Color ImageMarginGradientBegin
            {
                get { return AppTheme.TileBackground; }
            }

            public override Color ImageMarginGradientMiddle
            {
                get { return AppTheme.TileBackground; }
            }

            public override Color ImageMarginGradientEnd
            {
                get { return AppTheme.TileBackground; }
            }

            public override Color SeparatorDark
            {
                get { return AppTheme.Border; }
            }

            public override Color SeparatorLight
            {
                get { return AppTheme.Divider; }
            }
        }
    }
}
