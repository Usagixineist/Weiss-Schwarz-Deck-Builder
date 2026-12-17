using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 标题那一行就是一个真正的输入框：点上去直接改，不再弹对话框。
    /// 一次编辑（从敲第一个字到失焦 / 回车）只记一步撤销；每敲一个字就写回
    /// 文档并通知页面保存，和拖动、导入这些改动走同一条路径。
    ///
    /// 导出 PNG 时 Bitmap 里没有子控件，所以 <see cref="DrawTitle"/> 导出时
    /// 自己把标题文字画一遍（屏幕上由输入框画）。
    /// </summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>标题最多写多少字，只是防止写出一个巨长的标题。</summary>
        private const int TitleMaxLength = 60;

        /// <summary>开始编辑前的标题：按 Esc 时恢复用。</summary>
        private string _titleBeforeEdit = string.Empty;

        /// <summary>标题框里的这次编辑是否已经开了撤销快照。</summary>
        private bool _titleEditing;

        private void CreateTitleBox()
        {
            var box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.Font = _fonts.Title;
            box.ForeColor = AppTheme.Text;
            box.BackColor = AppTheme.InputBackground;
            box.MaxLength = TitleMaxLength;
            box.TextChanged += OnTitleTextChanged;
            box.KeyDown += OnTitleKeyDown;
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate
            {
                CommitTitleEdit(false);
                Invalidate();
            };

            Controls.Add(box);
            _titleBox = box;
            SyncTitleBox();
        }

        /// <summary>把输入框摆到标题区里；导出用临时排版时不要调用。</summary>
        private void PlaceTitleBox()
        {
            if (_titleBox == null || _titleInputBounds.Width <= 0)
                return;

            // 用 PreferredHeight 而不是 Height：控件的句柄还没建好时 Height
            // 还是默认的 20，会比 22 点字的实际行高小。
            int height = _titleBox.PreferredHeight;
            var bounds = new Rectangle(
                _titleInputBounds.X + TitleInputPad,
                _titleInputBounds.Y + (_titleInputBounds.Height - height) / 2,
                Math.Max(60, _titleInputBounds.Width - TitleInputPad * 2),
                height);

            if (_titleBox.Bounds != bounds)
                _titleBox.SetBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }

        /// <summary>
        /// 文档标题变了（撤销、恢复之后）写回输入框；空标题显示默认名。
        /// </summary>
        private void SyncTitleBox()
        {
            if (_titleBox == null)
                return;

            string title = _document.Title;
            if (string.IsNullOrEmpty(title))
                title = TierListDocument.DefaultTitle;
            if (string.Equals(_titleBox.Text, title, StringComparison.Ordinal))
                return;

            // 这一句是自己写的，不能被当成用户输入。
            _syncingTitle = true;
            try
            {
                _titleBox.Text = title;
                _titleBox.SelectionStart = _titleBox.TextLength;
            }
            finally
            {
                _syncingTitle = false;
            }
        }

        private void OnTitleTextChanged(object sender, EventArgs e)
        {
            if (_syncingTitle)
                return;

            if (!_titleEditing)
            {
                _titleBeforeEdit = _document.Title ?? string.Empty;
                BeginEdit();
                _titleEditing = true;
            }

            // 马上写回文档并让页面存盘：标题只有一行，敲几下存几下也不慢，
            // 关窗口时不会留下没存的名字。
            _document.Title = _titleBox.Text;
            OnChanged();
            Invalidate();
        }

        private void OnTitleKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                CommitTitleEdit(true);
                Focus();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                CancelTitleEdit();
                Focus();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        /// <summary>
        /// 收尾这次标题编辑。改过就留一步撤销并提示，没改就把快照丢掉。
        /// </summary>
        private void CommitTitleEdit(bool announce)
        {
            if (!_titleEditing)
                return;

            _titleEditing = false;
            string title = (_titleBox.Text ?? string.Empty).Trim();
            _document.Title = title;

            if (string.Equals(title, _titleBeforeEdit, StringComparison.Ordinal))
            {
                CancelEdit();
                SyncTitleBox();
                Invalidate();
                return;
            }

            // 清空标题等于用回默认名字：文档里存空字符串，框里仍显示默认名。
            if (title.Length == 0)
                SyncTitleBox();

            EndEdit(announce
                ? "T 表改名为 " + (title.Length == 0
                    ? TierListDocument.DefaultTitle
                    : title)
                : null);
        }

        /// <summary>按 Esc：标题回到开始编辑前的样子。</summary>
        private void CancelTitleEdit()
        {
            if (!_titleEditing)
                return;

            _titleEditing = false;
            _document.Title = _titleBeforeEdit;
            CancelEdit();
            SyncTitleBox();
            OnChanged();
            Invalidate();
        }
    }
}
