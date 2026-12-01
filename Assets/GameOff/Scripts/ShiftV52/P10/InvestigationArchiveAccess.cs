using System.Linq;
using GameOff;
using SHIFT.Journal;
using Shift.Investigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P10
{
    [DisallowMultipleComponent]
    public sealed class InvestigationArchiveAccess : MonoBehaviour
    {
        private const string Pump = "NOTE_ZA_BPUMP_TECH";
        private const string Fuse = "NOTE_ZA_PHASE_FUSE";
        private const string Part = "NOTE_F04_PART_A";
        private const string DieselVisits = "NOTE_F04_DAY_VISITS";
        private ArchiveRoomDevice cabinet;
        private P0InvestigationCarrier blackBox;
        private JournalService journal;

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
            var roots = scene.GetRootGameObjects();
            var store = JournalService.Instance;
            if (store?.Database == null || new[] { Pump, Fuse, Part, DieselVisits }
                .Any(id => store.Database.FindById(id) == null)) return;

            var cabinets = roots.SelectMany(root => root.GetComponentsInChildren<ArchiveRoomDevice>())
                .Where(device => device.DeviceId == "ZA_DISPATCH_BLUEPRINT").ToArray();
            if (cabinets.Length == 1 && !cabinets[0].TryGetComponent<InvestigationArchiveAccess>(out _))
            {
                var access = cabinets[0].gameObject.AddComponent<InvestigationArchiveAccess>();
                access.journal = store;
                access.cabinet = cabinets[0];
                access.cabinet.StorageWorkspaceOpened += access.ShowCatalogEntry;
            }

            var recorders = roots.SelectMany(root => root.GetComponentsInChildren<P0InvestigationCarrier>())
                .Where(device => device.CarrierId == "F04-BB-01").ToArray();
            if (recorders.Length == 1 && !recorders[0].TryGetComponent<InvestigationArchiveAccess>(out _))
            {
                var access = recorders[0].gameObject.AddComponent<InvestigationArchiveAccess>();
                access.journal = store;
                access.blackBox = recorders[0];
                access.blackBox.WorkspaceOpened += access.ShowDieselVisits;
            }

        }

        private void ShowCatalogEntry(JournalUIController view, RectTransform page) =>
            P0Panel.Button(page, view.WorkspaceFont, "查设备技术档案", .04f, .035f, .70f, .145f, () => ShowCatalog(view));

        private void ShowCatalog(JournalUIController view)
        {
            var page = view.OpenWorkspace("Z-A", "设备技术档案", "调度档案室 · 工程图纸柜", lockMovement: true);
            if (page == null) return;
            AddRecord(view, page, Pump, .06f, .59f, .94f, .77f);
            if (journal.HasEntry(Part))
                AddRecord(view, page, Fuse, .06f, .35f, .94f, .53f, Part);
            else
                P0Panel.Text(page, view.WorkspaceFont, "部件型号索引需要现场识别特征。", .06f, .35f, .94f, .53f, 24);
        }

        private void ShowDieselVisits(JournalUIController view, RectTransform page) =>
            AddRecord(view, page, DieselVisits, .035f, .17f, .55f, .285f);

        private void AddRecord(JournalUIController view, RectTransform page, string id, float left, float bottom,
            float right, float top, string prerequisite = null)
        {
            var record = journal.Database.FindById(id);
            P0Panel.Button(page, view.WorkspaceFont, record.title, left, bottom, right, top, () =>
            {
                if (prerequisite != null && !journal.HasEntry(prerequisite)) return;
                view.PresentInteractionLines(new[] { record.body }, FindObjectOfType<PlayerMoveRight>(), () =>
                {
                    journal.UnlockInvestigatedEntries(new[] { id });
                    view.OpenChapterAtEntry(record.chapterId, id);
                });
            });
        }

        private void OnDestroy()
        {
            if (cabinet != null) cabinet.StorageWorkspaceOpened -= ShowCatalogEntry;
            if (blackBox != null) blackBox.WorkspaceOpened -= ShowDieselVisits;
        }
    }
}
