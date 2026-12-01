using GameOff.Menus;
using Shift.TacticalDuty;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class TacticalDutyPreviewMenu
{
    private const string Path = "Tools/TheLastSHIFT/Play Tactical Duty";

    static TacticalDutyPreviewMenu()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) TacticalDutyDeveloperPreview.CancelQueuedPlay();
        };
    }

    [MenuItem(Path)]
    private static void PlayTacticalDuty()
    {
        if (SceneManager.GetActiveScene().path != ShiftMenuRuntime.GameplayScene)
        {
            Debug.LogWarning("[SHIFT] 请先打开正式场景 RightWalkDemo，再运行战棋试玩。");
            return;
        }
        if (EditorApplication.isPlaying)
        {
            if (!TacticalDutyDeveloperPreview.TryOpen())
                Debug.LogWarning("[SHIFT] 请先结束当前对白、关闭操作面板或回收感知体，再打开战棋试玩。");
            return;
        }

        TacticalDutyDeveloperPreview.QueueForPlay();
        EditorApplication.isPlaying = true;
    }

    [MenuItem(Path, true)]
    private static bool CanPlayTacticalDuty() => !EditorApplication.isCompiling &&
        (EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode);
}
