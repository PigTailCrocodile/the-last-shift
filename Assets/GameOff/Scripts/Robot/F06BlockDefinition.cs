using UnityEngine;

namespace Shift.F06
{
    /// <summary>积木的视觉/语义类型；由 Workspace 的积木树保存，编译器据此生成 RepairProgram。</summary>
    public enum F06BlockType
    {
        Event = 0,        // 帽子：当点击运行
        Assignment = 1,   // 紫色：将 [故障类型] 设为 ( 值槽 )
        Reporter = 2,     // 绿色椭圆：检测断线类型()
        Condition = 3,    // 六边形：故障类型 = 某故障
        Container = 4,    // 橙色 C 形：三分支条件容器
        Action = 5        // 蓝色：维修函数
    }

    /// <summary>积木定义（供生成预制体与调色板使用）。</summary>
    [CreateAssetMenu(menuName = "SHIFT/F06 Block Definition", fileName = "BlockDefinition")]
    public sealed class F06BlockDefinition : ScriptableObject
    {
        public F06BlockType blockType;
        public FaultKind faultKind;
        public RepairFunction repairFunction;
        public string displayName;
        public Sprite sprite;
        [Tooltip("建议的像素尺寸（与形状 PNG 一致）。")]
        public Vector2 size;
    }
}
