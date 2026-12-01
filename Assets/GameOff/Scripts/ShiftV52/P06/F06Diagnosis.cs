using System.Collections.Generic;
using System.Linq;
using GameOff;
using GameOff.Maps;
using SHIFT.Interaction;
using SHIFT.Journal;
using Shift.F06;
using Shift.V52.P02;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P06
{
    public sealed class F06Diagnosis : InvestigationResultHook, IInteractionNarration
    {
        private const string ScenePath = "Assets/GameOff/Scenes/RightWalkDemo.scene";
        public const string TierTwoNote = "NOTE_F06_DB01_TIER2";
        public const string ProgressKey = "SHIFT_P0_PUZZLE_F06_checked";
        private static readonly Dictionary<FaultKind, string> FaultNotes = new()
        {
            [FaultKind.ConnectorDetached] = "NOTE_F06_FAULT_CONNECTOR",
            [FaultKind.CableSevered] = "NOTE_F06_FAULT_HARNESS",
            [FaultKind.TerminalBridgeBroken] = "NOTE_F06_FAULT_TERMINAL"
        };
        private F06RobotRepairCoordinator coordinator;
        private RobotInteractableF06 robot;
        private JournalInvestigable box;
        private JournalService journal;
        private NativeRuleState rules;
        private System.Func<bool> gate;

        public override List<string> GetEntryIds(InvestigationContext context)
        {
            if (!CanObserveFault(context) || !FaultNotes.TryGetValue(coordinator.LiveFault, out string fault))
                return null;
            return new[] { fault, TierTwoNote }.Concat(box.DefaultEntryIds).ToList();
        }

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context)
        {
            if (!CanObserveFault(context)) return new[] { "外壳有破损，里面的故障还看不清。" };
            return FaultNotes.TryGetValue(coordinator.LiveFault, out string id)
                ? new[] { journal.Database.FindById(id).body } :
                new[] { "诊断读数不完整，暂时无法识别故障。" };
        }

        private static bool CanObserveFault(InvestigationContext context) =>
            context?.player != null && context.player.TryGetComponent<PlayerShiftState>(out var shift) &&
            shift.CurrentGear == ShiftGear.Two;

        private bool ReadyToProgram() => rules.ReadPuzzle("F06_REPAIR").Unlocked == RuleState.Satisfied;

        private void RecordPass()
        {
            var progress = F06ProgrammingProgress.Load(ProgressKey);
            if (progress.passed) return;
            progress.passed = true;
            progress.Save(flush: true);
        }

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
            if (!scene.isLoaded || scene.path != ScenePath) return;
            var roots = scene.GetRootGameObjects();
            var boxes = roots.SelectMany(root => root.GetComponentsInChildren<RepairableDistributionBox>())
                .Where(box => box.name == "MainDistributionBox" && box.GetComponent<JournalInvestigable>() != null).ToArray();
            var coordinators = roots.SelectMany(root => root.GetComponentsInChildren<F06RobotRepairCoordinator>(true)).ToArray();
            var robots = roots.SelectMany(root => root.GetComponentsInChildren<RobotInteractableF06>()).ToArray();
            var store = JournalService.Instance;
            if (boxes.Length != 1 || coordinators.Length != 1 || robots.Length != 1 || store == null ||
                FaultNotes.Values.Append(TierTwoNote).Any(id => store.Database?.FindById(id) == null))
            {
                Debug.LogWarning("[SHIFT V5.2] F06 diagnosis binding unavailable.");
                return;
            }
            var target = boxes[0].GetComponent<JournalInvestigable>();
            if (target.ResultHook != null) return;
            var diagnosis = target.gameObject.AddComponent<F06Diagnosis>();
            diagnosis.box = target;
            diagnosis.journal = store;
            diagnosis.coordinator = coordinators[0];
            diagnosis.robot = robots[0];
            diagnosis.rules = new NativeRuleState(RulesRegistry.Load(), store, boxes[0]);
            if (!target.TryBindResultHook(diagnosis))
            {
                Destroy(diagnosis);
                return;
            }
            diagnosis.gate = diagnosis.ReadyToProgram;
            diagnosis.coordinator.ProgrammingGate = diagnosis.gate;
            diagnosis.robot.ProgrammingGate = diagnosis.gate;
            diagnosis.coordinator.ProgramPassed += diagnosis.RecordPass;
            BindValve(roots, store);
        }

        private static void BindValve(GameObject[] roots, JournalService store)
        {
            var valves = roots.SelectMany(root => root.GetComponentsInChildren<MapLayoutRoot>())
                .Where(layout => layout.layout?.roomId == "F06")
                .Select(layout => layout.transform.Find("Facilities/MV-01"))
                .Where(valve => valve != null && valve.GetComponentInChildren<Collider2D>() != null).ToArray();
            if (valves.Length != 1 || store.Database?.FindById(F06ValveInspection.Note) == null)
            {
                Debug.LogWarning("[SHIFT V5.2] MV-01 observation binding unavailable.");
                return;
            }
            if (valves[0].GetComponent<IPlayerInteractable>() == null)
                valves[0].gameObject.AddComponent<F06ValveInspection>();
        }

        private void OnDestroy()
        {
            if (coordinator != null && gate != null)
            {
                coordinator.ProgramPassed -= RecordPass;
                if (coordinator.ProgrammingGate == gate) coordinator.ProgrammingGate = null;
            }
            if (robot != null && gate != null && robot.ProgrammingGate == gate) robot.ProgrammingGate = null;
        }
    }
}
