using UnityEngine;

namespace Shift.F06
{
    /// <summary>
    /// 机器人动画资源集：每种状态一组帧与帧率。
    /// 更新模型时替换本资产的帧引用即可（或整体替换资产），无需改动画代码。
    /// 当前使用 64×64 素材：Damaged 4 / Ready 2 / WalkRight 6 / WalkDown 6 / Repair 6。
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT/F06 Robot Animation Set", fileName = "F06RobotAnimationSet")]
    public sealed class F06RobotAnimationSet : ScriptableObject
    {
        [Header("Damaged / Dormant")]
        [SerializeField] private Sprite[] damagedFrames;
        [SerializeField, Min(0.1f)] private float damagedFps = 3f;

        [Header("Ready")]
        [SerializeField] private Sprite[] readyFrames;
        [SerializeField, Min(0.1f)] private float readyFps = 2f;

        [Header("Walk Right (flipX for left)")]
        [SerializeField] private Sprite[] walkRightFrames;
        [SerializeField, Min(0.1f)] private float walkRightFps = 8f;

        [Header("Walk Down")]
        [SerializeField] private Sprite[] walkDownFrames;
        [SerializeField, Min(0.1f)] private float walkDownFps = 8f;

        [Header("Repair (single shot, claw reaches right)")]
        [SerializeField] private Sprite[] repairFrames;
        [SerializeField, Min(0.1f)] private float repairFps = 7f;

        public Sprite[] GetFrames(F06RobotAnimState state)
        {
            switch (state)
            {
                case F06RobotAnimState.Damaged: return damagedFrames;
                case F06RobotAnimState.Ready: return readyFrames;
                case F06RobotAnimState.WalkRight: return walkRightFrames;
                case F06RobotAnimState.WalkDown: return walkDownFrames;
                case F06RobotAnimState.Repair: return repairFrames;
                default: return null;
            }
        }

        public float GetFps(F06RobotAnimState state)
        {
            switch (state)
            {
                case F06RobotAnimState.Damaged: return damagedFps;
                case F06RobotAnimState.Ready: return readyFps;
                case F06RobotAnimState.WalkRight: return walkRightFps;
                case F06RobotAnimState.WalkDown: return walkDownFps;
                case F06RobotAnimState.Repair: return repairFps;
                default: return 8f;
            }
        }

        public bool HasFrames(F06RobotAnimState state)
        {
            var frames = GetFrames(state);
            return frames != null && frames.Length > 0;
        }
    }
}
