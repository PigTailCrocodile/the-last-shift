using System.Linq;
using System;
using GameOff;
using SHIFT.Journal;
using Shift.Investigation;
using Shift.V52.P02;
using Shift.V52.P09;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P08
{
    public sealed class F01ReportDirectory : MonoBehaviour
    {
        private const string Evidence = "NOTE_F01_REPORT_DIR_GAP";
        private F01FacilityStatus terminal;
        private JournalService journal;
        private NativeRuleState rules;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => SceneManager.sceneLoaded -= OnSceneLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

        private static void Install(Scene scene)
        {
            if (!scene.isLoaded || scene.path != "Assets/GameOff/Scenes/RightWalkDemo.scene") return;
            var terminals = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<F01FacilityStatus>())
                .Where(item => item.DeviceId == "F01-MAINT-STATUS").ToArray();
            var store = JournalService.Instance;
            if (terminals.Length != 1 || store?.Database?.FindById(Evidence) == null)
            {
                Debug.LogWarning("[SHIFT V5.2] Formal report directory unavailable.");
                return;
            }
            var panel = terminals[0];
            if (panel.GetComponent<F01ReportDirectory>() != null) return;
            var directory = panel.gameObject.AddComponent<F01ReportDirectory>();
            directory.terminal = panel;
            directory.journal = store;
            directory.rules = new NativeRuleState(RulesRegistry.Load(), store);
            panel.StatusOpened += directory.Show;
        }

        private bool CanRead() => journal.HasEntry("NOTE_F01_APPROVAL") &&
            rules.ReadPuzzle("F01_DECODER").Unlocked == RuleState.Satisfied;

        private void Show(JournalUIController view, RectTransform page)
        {
            bool ready = CanRead();
            if (!ready) P0Panel.Text(page, view.WorkspaceFont, "需要先核实审批和那次历史交接。", .04f, .23f, .96f, .45f, 22);
            P0Panel.Button(page, view.WorkspaceFont, "查事故报告目录", .62f, .08f, .97f, .21f,
                () => Read(view)).interactable = ready;
        }

        private void Read(JournalUIController view)
        {
            if (!CanRead()) return;
            bool first = !journal.HasEntry(Evidence);
            var cue = first ? DecoderLessonText.Load()?.Find("C02") : null;
            var system = cue?.system ?? new[] { first ? journal.Database.FindById(Evidence).body : "再核对一下正式目录。" };
            var speech = cue?.speech ?? Array.Empty<string>();
            var player = FindObjectOfType<PlayerMoveRight>();
            var sprite = player?.GetComponent<SpriteRenderer>()?.sprite;
            view.Close();
            view.PlayChapterSpeech(system.Concat(speech).ToArray(),
                system.Select(_ => "维护终端").Concat(speech.Select(_ => "主角")).ToArray(),
                system.Select(_ => (Sprite)null).Concat(speech.Select(_ => sprite)).ToArray(), player, () =>
            {
                if (!CanRead()) return;
                journal.UnlockInvestigatedEntries(new[] { Evidence });
                view.OpenChapterAtEntry("F01", Evidence);
            }, null);
        }

        private void OnDestroy()
        {
            if (terminal != null) terminal.StatusOpened -= Show;
        }
    }
}
