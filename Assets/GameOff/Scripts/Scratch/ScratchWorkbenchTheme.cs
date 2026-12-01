using TMPro;
using UnityEngine;

namespace Shift.F06
{
    internal sealed class ScratchWorkbenchTheme : ScriptableObject
    {
        internal const string ResourcePath = "Scratch/WorkbenchTheme";

        [SerializeField] internal TMP_FontAsset font;
        [SerializeField] internal Sprite frame;
        [SerializeField] internal Sprite eventBlock, statement, reporter, boolean, assignment, container, emptySlot;

        internal Sprite Block(F06BlockType type) => type switch
        {
            F06BlockType.Event => eventBlock,
            F06BlockType.Assignment => assignment,
            F06BlockType.Reporter => reporter,
            F06BlockType.Condition => boolean,
            F06BlockType.Container => container,
            _ => statement
        };
    }
}
