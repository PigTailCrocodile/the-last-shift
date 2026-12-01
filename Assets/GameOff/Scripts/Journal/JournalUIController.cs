using System;
using System.Collections.Generic;
using GameOff;
using SHIFT.Interaction;
using Shift.Investigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SHIFT.Journal
{
    /// <summary>
    /// 管理电子调查笔记、场景交互工作区与对白。
    /// 不处理场景内的 F 键调查；F 交互由 PlayerInvestigator2D 负责。
    /// </summary>
    public sealed class JournalUIController : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private JournalService service;

        [Header("Root")]
        [SerializeField] private CanvasGroup rootGroup;

        [Header("Header")]
        [SerializeField] private Button closeButton;

        [Header("Page")]
        [SerializeField] private TMP_Text pageTitle;
        [SerializeField] private TMP_Text pageSubtitle;
        [SerializeField] private RectTransform cardRow;
        [SerializeField] private TMP_Text emptyHint;

        [Header("Footer")]
        [SerializeField] private TMP_Text progressText;

        [Header("Input")]
        [SerializeField] private bool readKeyboard = true;

        private string currentChapterId;
        private RectTransform workspace;
        private GameOff.PlayerMoveRight workspaceMovement;
        private ProtagonistSpeech speech;
        private int chapterSpeechEndedFrame = -1;
        private JournalNotebookV2 notebook;
        internal P0Chapter Chapter { get; private set; }
        internal bool HasActiveProgramming { get; private set; }

        private bool journalVisible;
        internal P0Timeline Timeline { get; private set; }
        public bool IsOpen => journalVisible || IsNotebookOrTimelineOpen;
        internal bool IsElectronicNotebookOpen => notebook != null;
        internal bool IsNotebookOrTimelineOpen => IsElectronicNotebookOpen ||
            (Timeline != null && Timeline.isActiveAndEnabled);

        public void OpenTimeline() => Chapter?.OpenTimeline();
        internal void SetTimeline(P0Timeline timeline) => Timeline = timeline;
        public bool IsReadingDialogue => speech != null && speech.IsReading;
        public string CurrentChapterId => currentChapterId;
        public TMP_FontAsset WorkspaceFont => pageSubtitle != null ? pageSubtitle.font : null;
        internal RectTransform DialogueHost => rootGroup != null ? rootGroup.transform.parent as RectTransform : null;

        private ProtagonistSpeech GetSpeech()
        {
            if (speech != null) return speech;
            if (DialogueHost == null) return null;
            speech = gameObject.AddComponent<ProtagonistSpeech>();
            speech.Initialize(DialogueHost, WorkspaceFont);
            return speech;
        }

        internal void PlayApproachStory(IReadOnlyList<string> lines, Sprite portrait, GameOff.PlayerMoveRight movement,
            Action closed)
        {
            GetSpeech()?.Play(lines, portrait, movement, null, ended: closed);
        }

        internal bool PlayHistoricalSpeech(IReadOnlyList<string> lines, IReadOnlyList<string> speakers,
            IReadOnlyList<Sprite> portraits, RectTransform foreground, IReadOnlyList<Rect> portraitWindows,
            Action complete, Action ended)
        {
            var view = GetSpeech();
            if (view == null || view.IsReading) return false;
            view.Play(lines, null, null, complete, speakers, portraits, ended,
                foreground: foreground, portraitWindows: portraitWindows);
            return true;
        }

        internal bool PlayChapterSpeech(IReadOnlyList<string> lines, IReadOnlyList<string> speakers,
            IReadOnlyList<Sprite> portraits, GameOff.PlayerMoveRight movement, Action complete, Action closed)
        {
            var dialogue = GetSpeech();
            if (dialogue == null || dialogue.IsReading || lines.Count == 0) return false;
            rootGroup.interactable = false;
            var readingNotebook = notebook;
            readingNotebook?.SetDialogueBlocked(true);
            dialogue.Play(lines, null, movement, complete, speakers, portraits, ended: () =>
            {
                chapterSpeechEndedFrame = Time.frameCount;
                rootGroup.interactable = journalVisible;
                if (readingNotebook != null) readingNotebook.SetDialogueBlocked(false);
                closed?.Invoke();
            });
            return true;
        }

        internal void EndObservation()
        {
            if (IsReadingDialogue) speech.EndObservation();
        }

        public bool PresentInteraction(IPlayerInteractable target, InvestigationContext context)
        {
            if (IsReadingDialogue || target is not MonoBehaviour behaviour || !behaviour || context?.player == null ||
                !target.CanInteract(context))
                return false;

            var lines = (target as IInteractionNarration)?.GetInteractionLines(context);
            if (lines == null)
            {
                string hint = (target as IApproachStory)?.GetApproachStory(context)?.Text;
                lines = new[] { string.IsNullOrWhiteSpace(hint) ? "先看看这里留下了什么。" : hint };
            }

            return PresentInteractionLines(lines, context.player.GetComponent<PlayerMoveRight>(), () =>
            {
                if (behaviour && behaviour.isActiveAndEnabled && context.player && target.CanInteract(context))
                {
                    target.Interact(context);
                    ExplorationAudio.Play(ExplorationSound.Mechanical);
                    context.player.GetComponent<GearTwoFacilityHints>()?.RecordInteraction(behaviour);
                }
            });
        }

        internal bool PresentInteractionLines(IReadOnlyList<string> lines, PlayerMoveRight player, Action continued)
        {
            if (IsReadingDialogue) return false;
            if (lines == null || lines.Count == 0)
            {
                continued?.Invoke();
                return true;
            }

            if (IsOpen) Close();
            var portrait = player != null ? player.GetComponent<SpriteRenderer>()?.sprite : null;
            var portraits = new Sprite[lines.Count];
            Array.Fill(portraits, portrait);
            if (!PlayChapterSpeech(lines, null, portraits, player, continued, null))
                continued?.Invoke();
            return true;
        }

        private void Awake()
        {
            ApplyVisibility(false);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (emptyHint != null) emptyHint.gameObject.SetActive(false);
            if (progressText != null) progressText.gameObject.SetActive(false);
            if (rootGroup == null) return;
            foreach (string name in new[] { "ChapterSidebarTitle", "F01_Button", "F06_Button", "R_Button", "F02_Button",
                         "JournalPreviousPage", "JournalNextPage", "JournalEvidenceBoard" })
                rootGroup.transform.Find(name)?.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (service?.Database?.FindById("NOTE_F01_APPROVAL") == null ||
                rootGroup == null || rootGroup.transform.parent is not RectTransform host) return;
            Chapter = gameObject.AddComponent<P0Chapter>();
            Chapter.Initialize(this, service, host);
        }

        private void Update()
        {
            if (GameOff.Menus.ShiftMenuRuntime.BlocksGameplay || !readKeyboard || Timeline != null || IsReadingDialogue ||
                chapterSpeechEndedFrame == Time.frameCount || TimelineCinematicReplay.IsPlaying ||
                Chapter?.IsRobotProgrammingOpen == true || Chapter?.IsPlayerRecovering == true ||
                Chapter?.IsReturning == true) return;
            if (Input.GetKeyDown(KeyCode.J)) Toggle();
            else if (notebook != null)
            {
                if (Input.GetKeyDown(KeyCode.Tab)) notebook.ToggleThinking();
                else if (Input.GetKeyDown(KeyCode.Escape)) notebook.Back();
                else if (Input.GetKeyDown(KeyCode.PageUp)) notebook.ScrollDirectory(-1);
                else if (Input.GetKeyDown(KeyCode.PageDown)) notebook.ScrollDirectory(1);
            }
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (!IsOpen) OpenChapterAtEntry(null, null);
        }

        public void OpenChapter(string chapterId) => OpenChapterAtEntry(chapterId, null);

        public void OpenChapterAtEntry(string chapterId, string entryId)
        {
            if (!ShowNotebook()) return;
            currentChapterId = chapterId;
            if (entryId == null && !string.IsNullOrEmpty(chapterId))
                entryId = service.GetUnlockedEntries(chapterId).Find(entry => entry.evidenceKind ==
                    JournalEvidenceKind.Observation)?.entryId;
            notebook.ShowEntry(entryId, chapterId);
        }

        internal void OpenNotebookMystery(string mysteryId = null)
        {
            if (!ShowNotebook()) return;
            currentChapterId = null;
            notebook.ShowMystery(mysteryId);
        }

        private bool ShowNotebook()
        {
            if (DialogueHost is not RectTransform host || service == null) return false;
            ClearWorkspace();
            ApplyVisibility(false);
            if (notebook == null)
            {
                notebook = JournalNotebookV2.Open(host, this, service);
                ExplorationAudio.Play(ExplorationSound.NotebookOpen);
            }
            return true;
        }

        private void CloseElectronicNotebook()
        {
            if (notebook == null) return;
            ExplorationAudio.Play(ExplorationSound.NotebookClose);
            notebook.gameObject.SetActive(false);
            Destroy(notebook.gameObject);
            notebook = null;
        }

        public RectTransform OpenWorkspace(string chapterId, string title, string subtitle,
            bool programming = false, bool lockMovement = false)
        {
            if (cardRow == null) return null;
            CloseElectronicNotebook();
            ClearWorkspace();
            HasActiveProgramming = programming;
            currentChapterId = chapterId;
            ApplyVisibility(true);
            if (pageTitle != null) ShiftLanguage.Set(pageTitle, title);
            if (pageSubtitle != null) ShiftLanguage.Set(pageSubtitle, subtitle);
            cardRow.gameObject.SetActive(false);

            workspace = new GameObject("JournalWorkspace", typeof(RectTransform)).GetComponent<RectTransform>();
            workspace.SetParent(cardRow.parent, false);
            workspace.anchorMin = cardRow.anchorMin;
            workspace.anchorMax = cardRow.anchorMax;
            workspace.pivot = cardRow.pivot;
            workspace.sizeDelta = cardRow.sizeDelta;
            workspace.anchoredPosition = cardRow.anchoredPosition;
            if (lockMovement)
            {
                workspaceMovement = FindObjectOfType<GameOff.PlayerMoveRight>();
                if (workspaceMovement != null) workspaceMovement.SetJournalLocked(true);
            }
            return workspace;
        }

        private void ClearWorkspace()
        {
            HasActiveProgramming = false;
            if (workspaceMovement != null)
            {
                workspaceMovement.SetJournalLocked(false);
                workspaceMovement = null;
            }
            if (workspace == null) return;
            workspace.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(workspace.gameObject);
            else DestroyImmediate(workspace.gameObject);
            workspace = null;
            cardRow.gameObject.SetActive(true);
        }

        public void Close()
        {
            if (Timeline != null) Timeline.Close();
            CloseElectronicNotebook();
            if (!journalVisible) return;
            ClearWorkspace();
            ApplyVisibility(false);
        }

        private void ApplyVisibility(bool visible)
        {
            journalVisible = visible;
            if (rootGroup == null) return;
            rootGroup.alpha = visible ? 1f : 0f;
            rootGroup.interactable = visible;
            rootGroup.blocksRaycasts = visible;
        }
    }
}
