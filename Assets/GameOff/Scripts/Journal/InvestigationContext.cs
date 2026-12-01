using UnityEngine;
using GameOff;

namespace SHIFT.Journal
{
    /// <summary>
    /// player 是能力与进度所属的角色，ActorPosition 是当前进行调查的位置。
    /// shiftId / targetStateId 预留给未来的挡位与设备状态判断，当前保持为空。
    /// </summary>
    public sealed class InvestigationContext
    {
        public GameObject player;
        public GameObject target;
        public Vector2 ActorPosition => player != null
            ? player.GetComponent<PlayerShiftState>()?.InteractionPosition ?? (Vector2)player.transform.position
            : default;

        // Future extension: e.g. "Three" for the third shift gear, or a device state id.
        public string shiftId;
        public string targetStateId;
    }
}
