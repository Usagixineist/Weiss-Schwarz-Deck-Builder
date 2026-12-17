using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>
    /// 一行文字的输入框：改 T 表标题、改等级行名用。主程序没有公开的输入框，
    /// 这里做一个和主题一致的小对话框，确定返回文字，取消返回 null。
    /// </summary>
    internal sealed class TierListTextPrompt : Form
    {
        private readonly TextBox _input;

        private TierListTextPrompt(string title, string label, string value)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(392, 154);
            BackColor = AppTheme.MainBackground;
            ForeColor = AppTheme.Text;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular,
                GraphicsUnit.Point, 134);

            var caption = new Label();
            caption.AutoSize = false;
            caption.Location = new Point(18, 16);
            caption.Size = new Size(356, 22);
            caption.Text = label;
            caption.ForeColor = AppTheme.TextMuted;
            Controls.Add(caption);

            _input = new TextBox();
            _input.Location = new Point(18, 44);
            _input.Size = new Size(356, 26);
            _input.Text = value ?? string.Empty;
            _input.BackColor = AppTheme.InputBackground;
            _input.ForeColor = AppTheme.Text;
            _input.BorderStyle = BorderStyle.FixedSingle;
            _input.SelectAll();
            Controls.Add(_input);

            var ok = new Button();
            ok.Text = "确定";
            ok.DialogResult = DialogResult.OK;
            ok.Location = new Point(206, 106);
            ok.Size = new Size(80, 30);
            Style(ok, true);
            Controls.Add(ok);

            var cancel = new Button();
            cancel.Text = "取消";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(294, 106);
            cancel.Size = new Size(80, 30);
            Style(cancel, false);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        /// <summary>弹出输入框；取消时返回 null。</summary>
        public static string Ask(IWin32Window owner, string title, string label,
            string value)
        {
            using (var dialog = new TierListTextPrompt(title, label, value))
            {
                DialogResult result = owner == null
                    ? dialog.ShowDialog()
                    : dialog.ShowDialog(owner);
                return result == DialogResult.OK ? dialog._input.Text : null;
            }
        }

        /// <summary>扁平按钮：主按钮用强调色，次按钮用磁贴底色。</summary>
        private static void Style(Button button, bool accent)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = accent
                ? AppTheme.AccentHover
                : AppTheme.Border;
            button.BackColor = accent ? AppTheme.Accent : AppTheme.TileBackground;
            button.ForeColor = accent ? Color.White : AppTheme.Text;
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
        }
    }
}
