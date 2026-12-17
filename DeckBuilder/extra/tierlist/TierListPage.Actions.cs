using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>顶部链接的动作：导入、加删等级行、撤销重做、导出 PNG。</summary>
    public sealed partial class TierListPage
    {
        /// <summary>切到页面内的“从卡表挑卡”一屏（不再是弹窗）。</summary>
        private void OnImportCatalog(object sender, EventArgs e)
        {
            if (_board.Images.Database == null)
            {
                _note = "没有可用的卡表数据，可以用“导入图片”。";
                UpdateStatus();
                return;
            }

            ShowPicker();
        }

        /// <summary>导入本地图片：文件名当卡号，全部进“未分配”。</summary>
        private void OnImportImages(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "导入卡图";
                dialog.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp" +
                    "|所有文件|*.*";
                dialog.Multiselect = true;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                    return;

                var cards = new List<TierListCard>();
                for (int i = 0; i < dialog.FileNames.Length; i++)
                {
                    TierListCard card = TierListCard.FromImage(dialog.FileNames[i]);
                    if (card != null)
                        cards.Add(card);
                }

                if (_board.AddCards(cards) == 0)
                {
                    _note = cards.Count == 0
                        ? "没有可导入的图片"
                        : "这些图片已经在 T 表里了";
                    UpdateStatus();
                }
            }
        }

        private void OnAddTier(object sender, EventArgs e)
        {
            _board.AddTier();
        }

        /// <summary>“删一行”先从菜单里选哪一行：删掉的行里的卡回到未分配。</summary>
        private void OnRemoveTier(object sender, EventArgs e)
        {
            IList<TierListTier> tiers = _board.Document.Tiers;
            if (tiers.Count == 0)
                return;

            ContextMenuStrip menu = PrepareRemoveTierMenu();
            for (int i = 0; i < tiers.Count; i++)
            {
                int index = i;
                TierListTier tier = tiers[i];
                var item = new ToolStripMenuItem("删除 “" + tier.Name + "”（" +
                    tier.Cards.Count + " 张）");
                item.ForeColor = AppTheme.Text;
                item.BackColor = AppTheme.TileBackground;
                item.Click += delegate { _board.RemoveTier(index); };
                menu.Items.Add(item);
            }

            menu.Show(_removeTier, new Point(0, _removeTier.Height + 2));
        }

        /// <summary>
        /// 下拉菜单只建一次、反复用。以前每次新建并在它自己的 <c>Closed</c>
        /// 里 Dispose，菜单项被点中时 ToolStripDropDown 先关闭（菜单被释放），
        /// 之后还要访问自己的 Handle，于是“删一行”会抛 ObjectDisposedException。
        /// </summary>
        private ContextMenuStrip PrepareRemoveTierMenu()
        {
            if (_removeTierMenu == null)
            {
                _removeTierMenu = new ContextMenuStrip();
                _removeTierMenu.ShowImageMargin = false;
            }

            _removeTierMenu.BackColor = AppTheme.TileBackground;
            _removeTierMenu.ForeColor = AppTheme.Text;
            _removeTierMenu.Items.Clear();
            return _removeTierMenu;
        }

        private void OnUndo(object sender, EventArgs e)
        {
            _board.Undo();
            UpdateLinks();
        }

        private void OnRedo(object sender, EventArgs e)
        {
            _board.Redo();
            UpdateLinks();
        }

        /// <summary>导出整张表为 PNG，宽度至少 1100 像素，窗口更宽时按窗口宽。</summary>
        private void OnExport(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "导出 T 表图片";
                dialog.Filter = "PNG 图片|*.png";
                dialog.OverwritePrompt = true;
                dialog.FileName = SafeFileName(_board.Document.Title) + ".png";

                string folder = string.Empty;
                try
                {
                    folder = Path.GetDirectoryName(_path);
                }
                catch (ArgumentException)
                {
                    folder = string.Empty;
                }
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    dialog.InitialDirectory = folder;

                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                    return;

                int width = Math.Max(1100, _board.Width);
                string error;
                if (_board.SavePng(dialog.FileName, width, out error))
                {
                    _note = "已导出 " + Path.GetFileName(dialog.FileName);
                    UpdateStatus();
                    Log("导出 T 表到 " + dialog.FileName);
                    return;
                }

                _note = "导出失败：" + error;
                UpdateStatus();
                Log("导出 " + dialog.FileName + " 失败：" + error);

                if (_host != null)
                {
                    try
                    {
                        _host.ShowError("导出图片失败：\n" + error);
                    }
                    catch (Exception)
                    {
                        // 提示框失败时状态栏仍然有原因。
                    }
                }
            }
        }

        /// <summary>标题当文件名：去掉 Windows 不允许的字符。</summary>
        private static string SafeFileName(string title)
        {
            string name = (title ?? string.Empty).Trim();
            if (name.Length == 0)
                name = TierListDocument.DefaultTitle;

            char[] invalid = Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];
                builder.Append(Array.IndexOf(invalid, ch) >= 0 ? '_' : ch);
            }

            string result = builder.ToString().Trim();
            return result.Length == 0 ? "T表" : result;
        }
    }
}
