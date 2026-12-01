#if UNITY_EDITOR
using Shift.Investigation;
using UnityEditor;
using UnityEngine;

namespace Shift.TacticalDuty
{
    public static class TacticalDutyDeveloperPreview
    {
        private const string PendingKey = "TheLastSHIFT.TacticalDuty.PreviewOnPlay";

        public static void QueueForPlay() => SessionState.SetBool(PendingKey, true);

        public static void CancelQueuedPlay() => SessionState.EraseBool(PendingKey);

        public static bool TryOpen()
        {
            var review = Object.FindObjectOfType<P0CaseReview>();
            return review != null && review.TryOpenDeveloperPreview();
        }

        internal static void OpenQueuedPreview(P0CaseReview review)
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            CancelQueuedPlay();
            if (!review.TryOpenDeveloperPreview())
                Debug.LogWarning("[SHIFT] 战棋试玩未能打开。退出当前剧情或界面后再试。");
        }
    }
}
#endif
