using System;
using System.Collections;
using GameOff;
using GameOff.Cutscenes;
using GameOff.Menus;
using SHIFT.Journal;
using Shift.F06;
using Shift.TacticalDuty;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.Investigation
{
    internal sealed class P0CaseReview : MonoBehaviour
    {
        [Serializable]
        private sealed class Question
        {
            public string prompt;
            public string[] choices;
        }

        [Serializable]
        private sealed class Copy
        {
            public Question[] questions;
            public string[] returnDialogue;
            public string returnHint;
            public float fadeSeconds, endingFadeSeconds;
        }

        private const string Reviewed = "P0_CASE_REVIEWED";
        private const string EndingViewed = "P0_SHIFT_ENDING_VIEWED";
        private const float EndingBlackHoldSeconds = .4f;
        private JournalUIController view;
        private JournalService journal;
        private PlayerMoveRight player;
        private PlayerShiftState shift;
        private RectTransform host, page;
        private TimelineDatabase timeline;
        private Copy copy;
        private CanvasGroup blackout;
        private bool offered, eventsKnown;
        private int nextQuestion;

        internal bool IsReviewOpen => page != null && page.gameObject.activeInHierarchy;
        internal bool IsReturning => blackout != null
#if UNITY_EDITOR
            || previewOpen
#endif
            ;
        internal bool CanResume => offered && !IsReviewOpen && CanReview;
        private bool ReviewFinished => journal.TryGetDialogue(Reviewed, out _);
        internal bool EndingSeen => journal.TryGetDialogue(EndingViewed, out _);
        internal bool FieldReturnReady => ReviewFinished && !EndingSeen;
        private bool CanReview => copy != null && eventsKnown && !ReviewFinished &&
            journal.TryGetDialogue(P0Story.Current.introduction.id, out _);
        internal string FieldHint => FieldReturnReady ? copy?.returnHint : null;

#if UNITY_EDITOR
        private bool previewOpen;
        private float previewTimeScale;
        internal bool TryOpenDeveloperPreview()
        {
            if (IsReturning || !CanInterruptField() || shift == null || shift.SelectionLocked ||
                GameOff.Menus.ShiftMenuRuntime.BlocksGameplay) return false;
            var portrait = player.GetComponent<SpriteRenderer>()?.sprite;
            if (!TacticalDutyBoard.TryOpen(view.WorkspaceFont, portrait, CloseDeveloperPreview, developerPreview: true))
                return false;
            previewOpen = true;
            previewTimeScale = Time.timeScale;
            player.SetTimelineLocked(true);
            shift.SetSelectionLocked(true);
            Time.timeScale = 0;
            return true;
        }

        private void CloseDeveloperPreview()
        {
            if (!previewOpen) return;
            previewOpen = false;
            Time.timeScale = previewTimeScale;
            if (player != null) player.SetTimelineLocked(false);
            if (shift != null) shift.SetSelectionLocked(false);
        }
#endif

        // Subscribers can load the next level here while the screen is fully covered.
        internal event Action Returned;

        internal void Initialize(JournalUIController notebook, JournalService store, PlayerMoveRight movement, RectTransform canvasHost)
        {
            view = notebook;
            journal = store;
            player = movement;
            host = canvasHost;
            shift = player != null ? player.GetComponent<PlayerShiftState>() : null;
            timeline = Resources.Load<TimelineDatabase>("Story/Timeline/TimelineDatabase");
            var resource = Resources.Load<TextAsset>("Story/CaseReturn/Review");
            if (resource == null || timeline == null) return;
            copy = JsonUtility.FromJson<Copy>(resource.text);
            RefreshEvents();
            journal.EntriesChanged += RefreshEvents;
            if (shift != null) shift.TryHandleFieldRewind = BeginReturn;
        }

        private void RefreshEvents() => eventsKnown = P0Timeline.AllEventsKnown(timeline, journal);

        internal bool TryOffer() => !offered && OpenReview();

        internal bool OpenReview()
        {
            if (!CanReview || !CanInterruptField()) return false;
            if (nextQuestion == copy.questions.Length) return PresentReturn();
            var question = copy.questions[nextQuestion];
            page = view.OpenWorkspace("结案", "梳理调查", $"第 {nextQuestion + 1} / {copy.questions.Length} 题", lockMovement: true);
            if (page == null) return false;
            offered = true;
            P0Panel.Text(page, view.WorkspaceFont, question.prompt, .105f, .77f, .94f, .96f, 36);
            for (int i = 0; i < question.choices.Length; i++)
            {
                float top = .71f - i * .172f;
                P0Panel.Button(page, view.WorkspaceFont, question.choices[i], .105f, top - .137f, .90f, top, Continue);
            }
            P0Panel.Button(page, view.WorkspaceFont, "回看时间线", .105f, .05f, .42f, .171f, () =>
            {
                view.Close();
                view.OpenTimeline();
            });
            return true;
        }

        private void Continue()
        {
            if (!IsReviewOpen) return;
            nextQuestion++;
            view.Close();
            OpenReview();
        }

        private bool PresentReturn()
        {
            if (shift?.CurrentGear == ShiftGear.R) shift.TrySelectSilently(ShiftGear.N);
            var portrait = player != null ? player.GetComponent<SpriteRenderer>()?.sprite : null;
            var portraits = new Sprite[copy.returnDialogue.Length];
            Array.Fill(portraits, portrait);
            return view.PlayChapterSpeech(copy.returnDialogue, null, portraits, player, null, () =>
                journal.ArchiveDialogues(new[] { new StoryDialogueRecord { id = Reviewed } }));
        }

        private bool CanInterruptField() => player != null && !player.HasWorldInputLock && !view.IsOpen &&
            !view.IsReadingDialogue && !ScratchWorkbench.AnyOpen && !TimelineCinematicReplay.IsPlaying &&
            !CutscenePlayer.IsPlaying &&
            (shift == null || !shift.IsProjected);

        private bool BeginReturn()
        {
            if (copy == null || !ReviewFinished || IsReturning || !CanInterruptField()) return false;
            var canvasObject = new GameObject("CaseReturnFade", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasGroup), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingLayerID = host.GetComponentInParent<Canvas>().sortingLayerID;
            canvas.sortingOrder = 32000;
            blackout = canvasObject.GetComponent<CanvasGroup>();
            blackout.alpha = 0;
            P0Panel.Rect(canvasObject.transform, "Black", 0, 0, 1, 1).gameObject.AddComponent<Image>().color = Color.black;
            player.SetTimelineLocked(true);
            shift.SetSelectionLocked(true);
            ExplorationAudio.SilenceForCaseReturn();
            StartCoroutine(FadeToBlack());
            return true;
        }

        private IEnumerator FadeToBlack()
        {
            yield return Fade(0, 1, Mathf.Max(.1f, copy.fadeSeconds));
            if (CutscenePlayer.PlayCaseReturn(CompleteReturnCutscene)) yield break;

            Debug.LogError("[The Last SHIFT] Missing return cutscene frames or CutsceneCanvas.");
            yield return new WaitForSecondsRealtime(.35f);
            if (!OpenTacticalDuty()) yield break;
            yield return Fade(1, 0, .45f);
            blackout.gameObject.SetActive(false);
        }

        private IEnumerator CompleteReturnCutscene()
        {
            // The cutscene holds its own blackout while the board and its music start.
            if (this != null && blackout != null && OpenTacticalDuty()) blackout.gameObject.SetActive(false);
            yield break;
        }

        private bool OpenTacticalDuty()
        {
            Returned?.Invoke();
            var protagonist = player != null ? player.GetComponent<SpriteRenderer>()?.sprite : null;
            Action<Action> ending = EndingSeen ? null : PlayVictoryEnding;
            if (TacticalDutyBoard.TryOpen(view.WorkspaceFont, protagonist, EndReturn, won: ending)) return true;
            Debug.LogError("[SHIFT] Tactical duty configuration is missing.");
            EndReturn();
            return false;
        }

        private void PlayVictoryEnding(Action closeBoard) => StartCoroutine(FadeToEnding(closeBoard));

        private IEnumerator FadeToEnding(Action closeBoard)
        {
            while (blackout != null && blackout.gameObject.activeSelf) yield return null;
            if (blackout == null)
            {
                closeBoard();
                yield break;
            }

            blackout.alpha = 0f;
            blackout.gameObject.SetActive(true);
            float fadeSeconds = copy.endingFadeSeconds > 0f ? copy.endingFadeSeconds : 5f;
            yield return Fade(0f, 1f, fadeSeconds, opacity => ExplorationAudio.SetTacticalMusicGain(1f - opacity));
            // Switch under full black before closing the board, so its exit never resumes exploration music.
            ExplorationAudio.PlayEndingMusic();
            closeBoard();
            yield return new WaitForSecondsRealtime(EndingBlackHoldSeconds);
            if (CutscenePlayer.PlayEnding(EndCampaign))
            {
                blackout.gameObject.SetActive(false);
                yield break;
            }
            Debug.LogError("[The Last SHIFT] Missing ending frames or CutsceneCanvas.");
            EndReturn();
        }

        private IEnumerator EndCampaign()
        {
            journal.ArchiveDialogues(new[] { new StoryDialogueRecord { id = EndingViewed } });
            EndReturn();
            ShiftMenuRuntime.ShowTitleAfterEnding();
            yield break;
        }

        private IEnumerator Fade(float from, float to, float duration, Action<float> onOpacityChanged = null)
        {
            float elapsed = 0;
            while (elapsed < duration)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                blackout.alpha = Mathf.SmoothStep(from, to, elapsed / duration);
                onOpacityChanged?.Invoke(blackout.alpha);
            }
            blackout.alpha = to;
            onOpacityChanged?.Invoke(to);
        }

        private void EndReturn()
        {
            if (blackout == null) return;
            Destroy(blackout.gameObject);
            blackout = null;
            ExplorationAudio.EndCaseReturnSilence();
            if (player != null) player.SetTimelineLocked(false);
            if (shift == null) return;
            shift.SetSelectionLocked(false);
            shift.TrySelectSilently(ShiftGear.N);
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR
            CloseDeveloperPreview();
#endif
            if (journal != null) journal.EntriesChanged -= RefreshEvents;
            if (shift != null && shift.TryHandleFieldRewind == BeginReturn) shift.TryHandleFieldRewind = null;
            EndReturn();
        }
    }
}
