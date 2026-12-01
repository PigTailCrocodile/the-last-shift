using GameOff.Maps;
using UnityEngine;

namespace Shift.F06
{
    /// <summary>
    /// 机器人深度排序：使用与设施/玩家相同的 GroundOcclusion 规则，
    /// 按落脚点 Y 设置 sortingOrder，避免固定 Sorting Order 被系统覆盖。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class F06RobotDepthSort : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [Tooltip("默认使用自身坐标（帧图底部中心轴即脚底）。")]
        [SerializeField] private Transform groundAnchor;

        private SpriteRenderer playerRenderer;
        private int searchTick;

        private void LateUpdate()
        {
            if (visual == null) return;
            if (playerRenderer == null && (searchTick++ & 31) == 0)
            {
                var player = FindObjectOfType<GameOff.PlayerMoveRight>();
                if (player != null) playerRenderer = player.GetComponent<SpriteRenderer>();
            }
            if (playerRenderer == null) return;
            Vector3 anchor = groundAnchor != null ? groundAnchor.position : transform.position;
            GroundOcclusion.Sort(visual, playerRenderer, anchor);
        }
    }
}
