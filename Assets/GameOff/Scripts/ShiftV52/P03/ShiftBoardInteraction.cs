using System.Collections.Generic;
using System.Linq;
using GameOff;
using GameOff.Maps;
using SHIFT.Interaction;
using SHIFT.Journal;
using Shift.F15Audit;
using Shift.Investigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P03
{
    [DisallowMultipleComponent]
    public sealed class ShiftBoardInteraction : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        private const string ScenePath = "Assets/GameOff/Scenes/RightWalkDemo.scene";
        public const string BoardNote = RosterFlow.BoardNote;
        public const string ResultNote = RosterFlow.MismatchNote;
        private RosterFlow flow;

        public bool CanInteract(InvestigationContext context) =>
            isActiveAndEnabled && flow != null && context?.player != null;
        public string GetInteractPrompt() => "F 查阅考勤排班板";

        public ApproachStory GetApproachStory(InvestigationContext context) =>
            new("考勤排班板", "排班板上还夹着一张手写表。", "F15", "F15-E01");

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context) =>
            new[] { "这里贴的是现场工号。通讯终端也许还存着当时签发的那一份。" };

        public void Interact(InvestigationContext context)
        {
            if (!CanInteract(context)) return;
            var view = FindObjectOfType<JournalUIController>();
            if (view != null) flow.OpenBoard(view, context.player.GetComponent<PlayerMoveRight>());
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
            var boards = roots.SelectMany(root => root.GetComponentsInChildren<FacilityAssetInfo>())
                .Where(info => info.region == "F15" && info.facilityId == "F15-E01" &&
                    info.GetComponent<Collider2D>() != null).ToArray();
            var terminals = roots.SelectMany(root => root.GetComponentsInChildren<F01FacilityStatus>())
                .Where(device => device.DeviceId == "F01-COMM-STATUS").ToArray();
            var journal = JournalService.Instance;
            var data = RosterSources.Load();
            var catalog = RosterCatalog.Load();
            if (boards.Length != 1 || terminals.Length != 1 || journal == null || data == null ||
                !RosterScratchPanel.HasCatalog(catalog) ||
                new[] { BoardNote, ResultNote, RosterFlow.ConsistentNote, RosterFlow.CommNote,
                    RosterFlow.SignedNote, RosterFlow.PaperTraceNote }
                    .Any(id => journal.Database?.FindById(id) == null))
            {
                Debug.LogWarning($"[SHIFT S02] Roster binding unavailable. Boards: {boards.Length}, comm terminals: {terminals.Length}.");
                return;
            }
            var board = boards[0];
            if (board.GetComponent<IPlayerInteractable>() != null) return;
            var bridge = board.gameObject.AddComponent<ShiftBoardInteraction>();
            bridge.flow = new RosterFlow(journal, data, catalog);
            terminals[0].BindSystem("排班数据存放系统", "这台终端显示着一份本机排班档案。", bridge.flow.OpenTerminal);
        }
    }
}
