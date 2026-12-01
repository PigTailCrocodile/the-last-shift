using System.Collections.Generic;
using UnityEngine;

namespace Shift.F06
{
    /// <summary>工作区：持有 Root 槽与当前拼装的积木树；不持有机器人或场景对象引用。</summary>
    public sealed class F06BlockWorkspace : MonoBehaviour
    {
        [SerializeField] private F06TypedSocket rootSocket;

        public F06TypedSocket RootSocket => rootSocket;

        public List<F06BlockDragView> GetRootBlocks()
        {
            var result = new List<F06BlockDragView>();
            if (rootSocket == null) return result;
            var content = rootSocket.Content;
            for (int i = 0; i < content.childCount; i++)
            {
                var block = content.GetChild(i).GetComponent<F06BlockDragView>();
                if (block != null) result.Add(block);
            }
            return result;
        }

        /// <summary>清空工作区所有积木（调试/重置用）。</summary>
        public void Clear()
        {
            if (rootSocket == null) return;
            var content = rootSocket.Content;
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                if (child.GetComponent<F06BlockDragView>() == null) continue;
#if UNITY_EDITOR
                if (!Application.isPlaying) { DestroyImmediate(child); continue; }
#endif
                child.transform.SetParent(null, false);
                child.SetActive(false);
                Destroy(child);
            }
        }
    }
}
