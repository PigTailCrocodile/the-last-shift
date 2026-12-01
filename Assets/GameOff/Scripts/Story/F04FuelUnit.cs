using UnityEngine;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class F04FuelUnit : MonoBehaviour
    {
        public enum VisualState { Idle, Powered, Damaged }

        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Sprite idle, powered, damaged;
        [SerializeField] private VisualState initialState;

        public VisualState CurrentState { get; private set; }
        public Sprite CurrentSprite => visual != null ? visual.sprite : null;

        public string StatusLabel => CurrentState switch
        {
            VisualState.Powered => "运行指示亮起",
            VisualState.Damaged => "外壳和线路可见破损",
            _ => "待机"
        };

        public void Configure(SpriteRenderer renderer, Sprite idleSprite, Sprite poweredSprite, Sprite damagedSprite)
        {
            visual = renderer;
            idle = idleSprite;
            powered = poweredSprite;
            damaged = damagedSprite;
            SetVisualState(initialState);
        }

        private void Awake() => SetVisualState(initialState);

        public void SetVisualState(VisualState state)
        {
            Sprite next = state switch
            {
                VisualState.Idle => idle,
                VisualState.Powered => powered,
                VisualState.Damaged => damaged,
                _ => null
            };
            if (visual == null || next == null) return;
            visual.sprite = next;
            CurrentState = state;
        }
    }
}
