using System;
using System.Collections;
using System.Linq;
using GameOff.Cutscenes;
using Shift.F06;
using Shift.Investigation;
using Shift.TacticalDuty;
using SHIFT.Journal;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameOff.Menus
{
    [DefaultExecutionOrder(-200)]
    public sealed class ShiftMenuRuntime : MonoBehaviour
    {
        public const string GameplayScene = "Assets/GameOff/Scenes/RightWalkDemo.scene";
        internal const string CheckpointKey = "SHIFT_FIELD_CHECKPOINT_V1";
        [Serializable]
        private sealed class Checkpoint
        {
            public Vector2 position;
            public float radiation;
        }
        private enum Mode { Field, Title, Pause, TitleSettings }
        private static ShiftMenuRuntime active;
        private static bool skipBootTitle;
        internal static bool BlocksGameplay => CutscenePlayer.IsPlaying || (active != null && active.mode != Mode.Field);
        private ShiftMenuRegistry registry;
        private JournalUIController journal;
        private PlayerMoveRight player;
        private PlayerShiftState shift;
        private ShiftMenuScreen screen, titleUnderlay;
        private GameObject message, confirmation;
        private Mode mode;
        private float priorTimeScale;
        private bool priorSelectionLock, restoreCheckpointOnContinue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            active = null;
            skipBootTitle = false;
            SceneManager.sceneLoaded -= SceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            SceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            if (scene.path != GameplayScene || active != null) return;
            var registry = Resources.Load<ShiftMenuRegistry>("ShiftMenuRegistry");
            if (registry == null || registry.title == null || registry.pause == null) return;
            var root = new GameObject("ShiftMenuRuntime");
            SceneManager.MoveGameObjectToScene(root, scene);
            active = root.AddComponent<ShiftMenuRuntime>();
            active.registry = registry;
            active.journal = FindObjectOfType<JournalUIController>();
            active.player = FindObjectOfType<PlayerMoveRight>();
            active.shift = active.player != null ? active.player.GetComponent<PlayerShiftState>() : null;
            AudioListener.volume = ShiftMenuAudio.Volume;
            if (!skipBootTitle && !Application.isEditor)
            {
                active.restoreCheckpointOnContinue = true;
                active.ShowTitle();
            }
            skipBootTitle = false;
        }

        public static void ShowTitleInPlayMode()
        {
            if (active != null && active.CanPause()) active.ShowTitle();
        }

        internal static void ShowTitleAfterEnding() => active?.ShowTitle();

        private bool CanPause() => mode == Mode.Field && player != null && !player.HasWorldInputLock &&
            shift != null && !shift.SelectionLocked && journal != null && !journal.IsOpen && !journal.IsReadingDialogue &&
            journal.Chapter?.IsReturning != true && !ScratchWorkbench.AnyOpen && !TimelineCinematicReplay.IsPlaying;

        private void Update()
        {
            if (CutscenePlayer.IsPlaying || !Input.GetKeyDown(KeyCode.Escape)) return;
            if (confirmation != null)
            {
                CloseConfirmation();
                return;
            }
            if (mode == Mode.Pause || mode == Mode.TitleSettings) Resume();
            else if (CanPause()) ShowPause();
        }

        private void ShowTitle()
        {
            if (!ShowScreen(registry.title, Mode.Title)) return;
            screen.SetContinueAvailable(HasCampaign);
            screen.StartRequested.AddListener(RequestNewShift);
            screen.ContinueRequested.AddListener(ContinueShift);
            screen.SettingsRequested.AddListener(ShowTitleSettings);
            screen.QuitRequested.AddListener(Quit);
        }

        private void ShowPause()
        {
            if (!CanPause() || !ShowScreen(registry.pause, Mode.Pause)) return;
            screen.ResumeRequested.AddListener(Resume);
            screen.SaveRequested.AddListener(SaveLog);
            screen.SettingsRequested.AddListener(screen.FocusAudio);
            screen.TitleRequested.AddListener(() =>
            {
                StoreCheckpoint();
                JournalService.Instance?.SaveCurrentLog();
                ShowTitle();
            });
        }

        private void ShowTitleSettings()
        {
            if (CutscenePlayer.IsPlaying) return;
            titleUnderlay = screen;
            var interaction = titleUnderlay.gameObject.AddComponent<CanvasGroup>();
            interaction.interactable = interaction.blocksRaycasts = false;
            screen = null;
            if (!ShowScreen(registry.pause, Mode.TitleSettings)) return;
            screen.DisplaySettingsOnly();
            screen.ResumeRequested.AddListener(Resume);
        }

        private bool ShowScreen(ShiftMenuScreen prefab, Mode next)
        {
            if (prefab == null) return false;
            if (mode == Mode.Field)
            {
                priorTimeScale = Time.timeScale;
                priorSelectionLock = shift?.SelectionLocked == true;
                player?.SetTimelineLocked(true);
                shift?.SetSelectionLocked(true);
                Time.timeScale = 0;
            }
            RemoveScreen(screen);
            confirmation = message = null;
            mode = next;
            screen = Instantiate(prefab);
            screen.name = prefab.name;
            screen.ConfigureLanguage(journal?.WorkspaceFont);
            screen.SetAudio(ShiftMenuAudio.Volume, ShiftMenuAudio.AmbientEnabled);
            screen.FocusDefault();
            return true;
        }

        private void Resume()
        {
            if (mode != Mode.TitleSettings)
            {
                ExitMenus();
                return;
            }
            RemoveScreen(screen);
            screen = titleUnderlay;
            titleUnderlay = null;
            var interaction = screen.GetComponent<CanvasGroup>();
            interaction.interactable = interaction.blocksRaycasts = true;
            Destroy(interaction);
            mode = Mode.Title;
            screen.FocusDefault();
            ShiftSave.Save();
        }

        private void SaveLog()
        {
            if (JournalService.Instance == null) return;
            StoreCheckpoint();
            JournalService.Instance.SaveCurrentLog();
            bool saved = ShiftSave.Save();
            if (message != null) Destroy(message);
            var toast = P0Panel.Rect(screen.transform, "SaveFeedback", .5f, .5f, .5f, .5f);
            toast.anchoredPosition = new Vector2(205, -145);
            toast.sizeDelta = new Vector2(180, 21);
            F06ProgrammingStyle.Image(toast, new Color32(25, 45, 50, 255));
            P0Panel.Text(toast, journal.WorkspaceFont, saved ? "调查进度已保存" : "游戏目录无法写入存档",
                .05f, 0, .95f, 1, 16).alignment =
                TMPro.TextAlignmentOptions.Center;
            message = toast.gameObject;
        }

        private void RequestNewShift()
        {
            if (CutscenePlayer.IsPlaying) return;
            if (!HasCampaign)
            {
                NewShift();
                return;
            }
            if (confirmation != null) return;
            foreach (var button in screen.GetComponentsInChildren<Button>()) button.interactable = false;
            var shield = P0Panel.Rect(screen.transform, "NewShiftConfirmation", 0, 0, 1, 1);
            F06ProgrammingStyle.Image(shield, new Color32(9, 15, 20, 215), true);
            var panel = P0Panel.Rect(shield, "ConfirmationPanel", .5f, .5f, .5f, .5f);
            panel.sizeDelta = new Vector2(260, 104);
            F06ProgrammingStyle.Image(panel, new Color32(33, 56, 62, 255));
            P0Panel.Text(panel, journal.WorkspaceFont, "开始新换班将覆盖当前调查进度。", .06f, .59f, .94f, .91f, 16);
            var cancel = P0Panel.Button(panel, journal.WorkspaceFont, "取消", .06f, .12f, .44f, .47f,  CloseConfirmation);
            P0Panel.Button(panel, journal.WorkspaceFont, "开始换班", .52f, .12f, .94f, .47f, NewShift);
            confirmation = shield.gameObject;
            cancel.Select();
        }

        private void CloseConfirmation()
        {
            if (confirmation == null) return;
            confirmation.SetActive(false);
            Destroy(confirmation);
            confirmation = null;
            foreach (var button in screen.GetComponentsInChildren<Button>()) button.interactable = true;
            screen.SetContinueAvailable(HasCampaign);
            screen.FocusDefault();
        }

        private void NewShift()
        {
            if (CutscenePlayer.IsPlaying) return;
            int buildIndex = SceneUtility.GetBuildIndexByScenePath(GameplayScene);
            if (buildIndex < 0)
            {
                Debug.LogError("[The Last SHIFT] Add the gameplay scene to Build Settings before starting a new shift.");
                return;
            }
            if (CutscenePlayer.PlayIntro(() => EnterNewShift(buildIndex)))
                ExplorationAudio.StopEndingMusic();
            else
                Debug.LogError("[The Last SHIFT] Missing intro frames or CutsceneCanvas. Rebuild the cutscene canvas.");
        }

        private static IEnumerator EnterNewShift(int buildIndex)
        {
            ShiftCampaignProgress.Reset();
            skipBootTitle = true;
            yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
            var recovery = FindObjectOfType<PlayerRadiationCollapse>();
            if (recovery == null || !recovery.TryMoveToMedicalFloor())
                Debug.LogError("[The Last SHIFT] No clear starting tile in the F15 infirmary.");
            Camera.main?.GetComponent<PlayerCameraFollow>()?.SnapToTarget();
            active?.StoreCheckpoint();
            ShiftSave.Save();
        }

        private static bool HasCampaign => JournalService.Instance?.HasSavedProgress == true ||
            (!Application.isEditor && ShiftSave.HasKey(CheckpointKey));

        private void StoreCheckpoint()
        {
            if (Application.isEditor || player == null || shift == null || player.IsRecoveringFromRadiation) return;
            var checkpoint = new Checkpoint { position = player.transform.position, radiation = shift.Radiation };
            ShiftSave.SetString(CheckpointKey, JsonUtility.ToJson(checkpoint));
        }

        private void ContinueShift()
        {
            if (CutscenePlayer.IsPlaying) return;
            if (restoreCheckpointOnContinue)
            {
                restoreCheckpointOnContinue = false;
                var recovery = player?.GetComponent<PlayerRadiationCollapse>();
                string raw = ShiftSave.GetString(CheckpointKey, "");
                Checkpoint checkpoint = null;
                try
                {
                    if (!string.IsNullOrEmpty(raw)) checkpoint = JsonUtility.FromJson<Checkpoint>(raw);
                }
                catch (ArgumentException error)
                {
                    Debug.LogWarning("[SHIFT] Could not read the exploration checkpoint: " + error.Message);
                }
                if (recovery != null && (checkpoint == null || !recovery.TryMoveToCheckpoint(checkpoint.position)))
                    recovery.TryMoveToMedicalFloor();
                else if (checkpoint != null)
                    shift?.SetRadiation(Mathf.Clamp(checkpoint.radiation, 0, PlayerShiftState.MaximumRadiation - 1));
                Camera.main?.GetComponent<PlayerCameraFollow>()?.SnapToTarget();
            }
            ExitMenus();
        }

        private void OnApplicationQuit()
        {
            if (mode != Mode.Field && mode != Mode.Pause) return;
            StoreCheckpoint();
            ShiftSave.Save();
        }

        private void ExitMenus()
        {
            RemoveScreen(screen);
            RemoveScreen(titleUnderlay);
            screen = titleUnderlay = null;
            confirmation = message = null;
            if (mode == Mode.Field) return;
            mode = Mode.Field;
            Time.timeScale = priorTimeScale;
            player?.SetTimelineLocked(false);
            shift?.SetSelectionLocked(priorSelectionLock);
            ShiftSave.Save();
        }

        private static void RemoveScreen(ShiftMenuScreen menu)
        {
            if (menu == null) return;
            menu.gameObject.SetActive(false);
            Destroy(menu.gameObject);
        }

        private static void Quit()
        {
            if (CutscenePlayer.IsPlaying) return;
            ExplorationAudio.StopEndingMusic();
            ShiftSave.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            ExitMenus();
            if (active == this) active = null;
        }
    }

    internal static class ShiftCampaignProgress
    {
        [Serializable] private sealed class LegacyPuzzles { public P0Puzzle[] puzzles; }

        internal static void Reset()
        {
            var keys = new[]
            {
                F06ProgrammingProgress.SaveKey, "SHIFT_P0_F04_ANOMALY_V1", "SHIFT_P0_PUZZLE_F01_decoder_v52",
                "SHIFT_P0_PUZZLE_F04_power_v52", "SHIFT_P0_PUZZLE_F06_checked", "SHIFT_P0_PUZZLE_F15_roster_v1",
                "SHIFT_P0_PUZZLE_F15_shift", "F06_LIVE_FAULT", "F06_MAIN_BOX_REPAIRED_V1", "F06_BOX_REPAIRED_V1"
            };
            var definition = Resources.Load<TextAsset>("Story/P0Puzzles");
            var puzzleKeys = definition == null ? Array.Empty<string>() :
                JsonUtility.FromJson<LegacyPuzzles>(definition.text).puzzles.Select(puzzle => "SHIFT_P0_PUZZLE_" + puzzle.id);
            var carrierKeys = UnityEngine.Object.FindObjectsOfType<P0InvestigationCarrier>(true)
                .Select(carrier => "SHIFT_P0_CARRIER_" + carrier.CarrierId);
            F06ProgrammingProgress.ResetSavedShift(keys.Concat(puzzleKeys).Concat(carrierKeys));
            TacticalDutyBoard.ResetSavedShift();
            if (!Application.isEditor) ShiftSave.DeleteKey(ShiftMenuRuntime.CheckpointKey);
            JournalService.Instance?.BeginNewShift();
            ShiftSave.Save();
        }
    }
}
