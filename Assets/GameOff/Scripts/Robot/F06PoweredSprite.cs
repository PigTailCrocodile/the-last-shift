using UnityEngine;

namespace Shift.F06
{
    /// <summary>由 DB-01 供电状态驱动的 Sprite 切换（监测屏等无交互设备）。</summary>
    public sealed class F06PoweredSprite : MonoBehaviour
    {
        [SerializeField] private RepairableDistributionBox powerSource;
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Sprite poweredSprite;
        [SerializeField] private Sprite unpoweredSprite;

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
            if (powerSource == null) powerSource = FindObjectOfType<RepairableDistributionBox>();
        }

        private void Update()
        {
            if (targetRenderer == null) return;
            var sprite = powerSource != null && powerSource.IsRepaired ? poweredSprite : unpoweredSprite;
            if (sprite != null && targetRenderer.sprite != sprite) targetRenderer.sprite = sprite;
        }
    }
}
