using System.Linq;
using GameOff;
using SHIFT.Interaction;
using SHIFT.Journal;
using Shift.Investigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P05
{
    [DisallowMultipleComponent]
    public sealed class F04InvestigationExtension : MonoBehaviour
    {
        private const string ScenePath = "Assets/GameOff/Scenes/RightWalkDemo.scene";
        private const string Opened = "NOTE_F04_BLACKBOX_OPENED";
        private const string Maintenance = "NOTE_F04_MAINT_FLAG";
        private const string Part = "NOTE_F04_PART_A";
        private const string LocalFault = "NOTE_F04_LOCAL_FAULT";
        private F04OilInspection inspection;
        private P0InvestigationCarrier carrier;
        private JournalService journal;
        private F04AnomalyLesson anomaly;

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
            var carriers = roots.SelectMany(root => root.GetComponentsInChildren<P0InvestigationCarrier>())
                .Where(item => item.CarrierId == "F04-BB-01").ToArray();
            var inspections = roots.SelectMany(root => root.GetComponentsInChildren<F04OilInspection>())
                .Where(item => item.InspectionId == "FIU01_Filter").ToArray();
            var store = JournalService.Instance;
            if (carriers.Length != 1 || inspections.Length != 1 || store == null ||
                new[] { Opened, Maintenance, Part, LocalFault, F04AnomalyLesson.GridLoss, F04AnomalyLesson.DieselActive }
                    .Any(id => store.Database?.FindById(id) == null))
            {
                Debug.LogWarning("[SHIFT V5.2] F04 extension binding unavailable.");
                return;
            }
            var blackbox = carriers[0];
            if (blackbox.TryGetComponent<F04InvestigationExtension>(out _)) return;
            var extension = blackbox.gameObject.AddComponent<F04InvestigationExtension>();
            extension.journal = store;
            extension.carrier = blackbox;
            extension.inspection = inspections[0];
            extension.anomaly = F04AnomalyLesson.Load(store);
            blackbox.UseExtensionWorkspace = UseServiceCard;
            blackbox.WorkspaceOpened += extension.ShowServiceCard;
            extension.inspection.WorkspaceOpened += extension.ShowPart;
        }

        private static bool UseServiceCard() => true;

        private void ShowServiceCard(JournalUIController view, RectTransform page)
        {
            bool first = !journal.HasEntry(Opened);
            journal.UnlockInvestigatedEntries(new[] { Opened });
            P0Panel.Text(page, view.WorkspaceFont, first ? "机组已停转。黑匣子可尝试回放。" :
                "黑匣子已登记，可以重看或继续编程。", .035f, .73f, .959f, .94f, 25);
            P0Panel.Button(page, view.WorkspaceFont, "查看检修登记", .035f, .31f, .55f, .47f,
                () => Read(view, Maintenance));
            P0Panel.Button(page, view.WorkspaceFont, "查看供电切换记录", .58f, .31f, .96f, .47f,
                () => Read(view, F04AnomalyLesson.GridLoss, F04AnomalyLesson.DieselActive));
            if (anomaly != null)
                P0Panel.Button(page, view.WorkspaceFont, "异常值检测", .035f, .50f, .55f, .67f,
                    () => anomaly.Enter(view));
        }

        private void ShowPart(InvestigationContext context, JournalUIController view, RectTransform page)
        {
            bool identified = journal.HasEntry(Part);
            bool gearTwo = context?.player != null && context.player.TryGetComponent<PlayerShiftState>(out var shift) &&
                shift.CurrentGear == ShiftGear.Two;
            if (!identified && !gearTwo)
            {
                P0Panel.Text(page, view.WorkspaceFont, "油污下隐约有一处反光。", .04f, .035f, .62f, .17f, 19);
                return;
            }
            P0Panel.Button(page, view.WorkspaceFont, identified ? "复查零件 A" : "辨认油污中的条状件",
                .04f, .035f, .60f, .177f, () => Read(view, Part, LocalFault));
        }

        private void Read(JournalUIController view, params string[] ids)
        {
            var lines = ids.Select(id => journal.Database.FindById(id).body).ToArray();
            view.PresentInteractionLines(lines, FindObjectOfType<PlayerMoveRight>(), () =>
            {
                journal.UnlockInvestigatedEntries(ids);
                view.OpenChapterAtEntry("F04", ids[0]);
            });
        }

        private void OnDestroy()
        {
            if (carrier != null)
            {
                carrier.WorkspaceOpened -= ShowServiceCard;
                if (carrier.UseExtensionWorkspace == UseServiceCard) carrier.UseExtensionWorkspace = null;
            }
            if (inspection != null) inspection.WorkspaceOpened -= ShowPart;
        }
    }
}
