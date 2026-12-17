using System;
using System.Collections.Generic;

namespace TierListExtra
{
    /// <summary>
    /// 修改入口与撤销栈。快照就是整份文档序列化后的文本：撤销直接重新解析，
    /// 所以拖动、导入、加删等级用的都是同一条路径。
    /// </summary>
    internal sealed partial class TierListBoard
    {
        private readonly List<string> _redo = new List<string>();
        private bool _editOpen;

        /// <summary>可以撤销 / 重做的步数（工具栏据此决定按钮是否可用）。</summary>
        public bool CanUndo
        {
            get { return _undo.Count > 0; }
        }

        public bool CanRedo
        {
            get { return _redo.Count > 0; }
        }

        /// <summary>
        /// 改数据前先存一份快照；连续调用只记第一次。标题输入框里还没收尾
        /// 的那次编辑会先结束（否则它的快照会跟接下来的修改混在一起）。
        /// </summary>
        public void BeginEdit()
        {
            if (_titleEditing)
                CommitTitleEdit(false);

            if (_editOpen)
                return;

            _editOpen = true;
            _undo.Add(TierListStore.Serialize(_document));
            if (_undo.Count > UndoLimit)
                _undo.RemoveAt(0);
            _redo.Clear();
        }

        /// <summary>改完了：重排、重绘、通知页面保存。</summary>
        public void EndEdit(string note)
        {
            bool opened = _editOpen;
            _editOpen = false;

            if (opened)
            {
                InvalidateLayout();
                Invalidate();
                OnChanged();
            }

            if (!string.IsNullOrEmpty(note))
                OnNote(note);
        }

        /// <summary>打开快照后什么都没变（例如拖回原位）：丢掉这份快照。</summary>
        public void CancelEdit()
        {
            if (!_editOpen)
                return;

            _editOpen = false;
            if (_undo.Count > 0)
                _undo.RemoveAt(_undo.Count - 1);
        }

        /// <summary>撤销一步；没有可撤销的返回 false。</summary>
        public bool Undo()
        {
            if (_titleEditing)
                CommitTitleEdit(false);

            if (_editOpen || _undo.Count == 0)
                return false;

            string snapshot = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(TierListStore.Serialize(_document));
            if (_redo.Count > UndoLimit)
                _redo.RemoveAt(0);

            if (!Restore(snapshot))
                return false;

            OnNote("撤销了一步");
            return true;
        }

        /// <summary>重做一步；没有可重做的返回 false。</summary>
        public bool Redo()
        {
            if (_titleEditing)
                CommitTitleEdit(false);

            if (_editOpen || _redo.Count == 0)
                return false;

            string snapshot = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(TierListStore.Serialize(_document));
            if (_undo.Count > UndoLimit)
                _undo.RemoveAt(0);

            if (!Restore(snapshot))
                return false;

            OnNote("重做了一步");
            return true;
        }
    }
}
