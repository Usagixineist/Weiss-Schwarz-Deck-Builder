using System;
using System.Drawing;
using System.Windows.Forms;
using WeissDeckBuilder.UI;

namespace TierListExtra
{
    /// <summary>鼠标：悬停提示、拖动换位、点击改名、右键菜单和自动滚动。</summary>
    internal sealed partial class TierListBoard
    {
        /// <summary>自动滚动的方向：-1 往上，1 往下，0 停。</summary>
        private int _scrollDirection;
        private Point _dragScreenPoint;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            // 标题框的圆角边距也算点标题：光标直接放进输入框。
            if (e.Button == MouseButtons.Left && _titleBox != null &&
                _titleInputBounds.Contains(e.Location))
            {
                _titleBox.Focus();
                return;
            }

            Focus();

            if (e.Button == MouseButtons.Right)
            {
                ShowContextMenu(e.Location);
                return;
            }

            if (e.Button != MouseButtons.Left)
                return;

            BoardCard pressCard = HitCard(e.Location);
            _pressed = pressCard == null ? null : pressCard.Card;
            _pressPoint = e.Location;
            _pressLabelTier = HitRowLabel(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_pressed != null && e.Button == MouseButtons.Left && !_dragging)
            {
                Size dragSize = SystemInformation.DragSize;
                if (Math.Abs(e.X - _pressPoint.X) > dragSize.Width / 2 ||
                    Math.Abs(e.Y - _pressPoint.Y) > dragSize.Height / 2)
                {
                    StartDrag(e.Location);
                }
            }

            if (_dragging)
            {
                _dragPoint = e.Location;
                _dragScreenPoint = PointToScreen(e.Location);
                UpdateDropTarget(e.Location);
                UpdateDragScroll();
                Invalidate();
                return;
            }

            BoardCard hit = HitCard(e.Location);
            TierListCard card = hit == null ? null : hit.Card;
            if (ReferenceEquals(card, _hover))
                return;

            _hover = card;
            Cursor = card != null || HitRowLabel(e.Location) >= 0
                ? Cursors.Hand
                : Cursors.Default;
            _toolTip.SetToolTip(this, card == null
                ? null
                : card.ToolTipText + "\n拖动可换行，双击看卡片信息");
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _scrollTimer.Stop();
            _scrollDirection = 0;

            if (e.Button != MouseButtons.Left)
                return;

            if (_dragging)
            {
                FinishDrag();
                return;
            }

            TierListCard pressed = _pressed;
            _pressed = null;
            int label = _pressLabelTier;
            _pressLabelTier = -2;

            if (label >= 0 && HitRowLabel(e.Location) == label)
            {
                RenameTier(label);
                return;
            }

            BoardCard hit = HitCard(e.Location);
            if (pressed != null && hit != null &&
                ReferenceEquals(hit.Card, pressed))
            {
                // 单击只做命中提示，详情交给双击，避免拖动时误弹窗。
                Cursor = Cursors.Hand;
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left)
                return;

            BoardCard hit = HitCard(e.Location);
            if (hit != null)
                OpenCard(hit.Card);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (_hover == null && !_dragging)
                return;

            _hover = null;
            if (!_dragging)
                Cursor = Cursors.Default;
            _toolTip.SetToolTip(this, null);
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.Control && e.KeyCode == Keys.Z)
            {
                if (Undo())
                    e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.Y)
            {
                if (Redo())
                    e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && _dragging)
            {
                CancelDrag();
                e.Handled = true;
            }
        }
        /// <summary>指针压在滚动容器上下边缘时打开自动滚动。</summary>
        private void UpdateDragScroll()
        {
            var panel = Parent as DarkScrollPanel;
            if (panel == null)
            {
                _scrollTimer.Stop();
                return;
            }

            Point local = panel.PointToClient(_dragScreenPoint);
            int height = panel.ClientSize.Height;
            if (local.Y < DragScrollMargin)
                _scrollDirection = -1;
            else if (local.Y > height - DragScrollMargin)
                _scrollDirection = 1;
            else
                _scrollDirection = 0;

            if (_scrollDirection == 0)
                _scrollTimer.Stop();
            else if (!_scrollTimer.Enabled)
                _scrollTimer.Start();
        }

        /// <summary>
        /// 定时器每 40 毫秒滚一点，并按滚动后的位置重算插入点：拖着卡往下走
        /// 时目标行会跟着内容一起移动，松手落点才是看到的那个位置。
        /// </summary>
        private void OnScrollTimerTick(object sender, EventArgs e)
        {
            if (!_dragging || _scrollDirection == 0)
            {
                _scrollTimer.Stop();
                return;
            }

            var panel = Parent as DarkScrollPanel;
            if (panel == null)
            {
                _scrollTimer.Stop();
                return;
            }

            bool moved = panel.ScrollByWheel(_scrollDirection > 0 ? -120 : 120);
            if (!moved)
            {
                _scrollTimer.Stop();
                return;
            }

            Point client = PointToClient(_dragScreenPoint);
            _dragPoint = client;
            UpdateDropTarget(client);
            Invalidate();
        }
    }
}
