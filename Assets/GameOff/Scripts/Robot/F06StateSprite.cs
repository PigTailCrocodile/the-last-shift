using UnityEngine;

namespace Shift.F06
{
    /// <summary>通用设备多状态 Sprite 切换（阀/泵等静态设备）。初始状态由 Inspector 指定。</summary>
    public sealed class F06StateSprite : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Sprite[] sprites;
        [SerializeField] private int initialState;

        public int StateIndex { get; private set; }

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
            Apply(initialState);
        }

        /// <summary>切换状态；索引与 sprites 数组对应，越界或空图会被忽略。</summary>
        public void SetState(int index)
        {
            Apply(index);
        }

        private void Apply(int index)
        {
            StateIndex = index;
            if (targetRenderer == null || sprites == null) return;
            if (index < 0 || index >= sprites.Length || sprites[index] == null) return;
            targetRenderer.sprite = sprites[index];
        }
    }
}
