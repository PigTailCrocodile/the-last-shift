using GameOff;
using UnityEngine;
using UnityEngine.Events;

namespace Shift.F06
{
    /// <summary>
    /// 配电箱维修出口：在同一个 SpriteRenderer 上切换破损/修复 Sprite。
    /// 幂等：重复调用不会再次切换或再次广播 OnRepaired。
    /// </summary>
    public sealed class RepairableDistributionBox : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Sprite brokenSprite;
        [SerializeField] private Sprite repairedSprite;
        [SerializeField] private bool isRepaired;

        [Tooltip("维修完成状态持久化键。")]
        [SerializeField] private string saveKey = "F06_BOX_REPAIRED_V1";
        [Tooltip("关闭时，编辑器每次 Play 都从破损状态开始，且本次维修不写入该进度键。")]
        [SerializeField] private bool persistRepairInEditor = true;

        public UnityEvent OnRepaired = new UnityEvent();
        public bool IsRepaired => isRepaired;

        private bool UsesPersistentRepair => !string.IsNullOrEmpty(saveKey) &&
            (!Application.isEditor || persistRepairInEditor);

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
            if (UsesPersistentRepair) isRepaired = ShiftSave.GetInt(saveKey, 0) == 1;
            else if (Application.isEditor && !persistRepairInEditor) isRepaired = false;
            ApplySprite();
        }

        /// <summary>维修成功提交；只对第一次调用生效。</summary>
        public void HandleRepairCompleted(RepairFunction function)
        {
            if (isRepaired) return;
            isRepaired = true;
            ApplySprite();
            if (UsesPersistentRepair)
            {
                ShiftSave.SetInt(saveKey, 1);
                ShiftSave.Save();
            }
            OnRepaired?.Invoke();
            Debug.Log("[RepairableDistributionBox] Repair completed: " + function);
        }

        /// <summary>调试：清除修复状态并恢复破损外观（不用于正式流程）。</summary>
        [ContextMenu("Debug/Reset Repair State")]
        public void ResetRepairState()
        {
            isRepaired = false;
            if (!string.IsNullOrEmpty(saveKey))
            {
                ShiftSave.DeleteKey(saveKey);
                ShiftSave.Save();
            }
            ApplySprite();
        }

        private void ApplySprite()
        {
            if (targetRenderer == null) return;
            var sprite = isRepaired ? repairedSprite : brokenSprite;
            if (sprite != null) targetRenderer.sprite = sprite;
        }
    }
}
