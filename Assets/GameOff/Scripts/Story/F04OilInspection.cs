using System;
using GameOff.Maps;
using SHIFT.Interaction;
using SHIFT.Journal;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class F04OilInspection : MonoBehaviour, IPlayerInteractable, IApproachStory
    {
        [SerializeField] private string inspectionId, displayName, approach;
        [SerializeField, TextArea(2, 4)] private string observation;
        [SerializeField] private Sprite equipment;
        [SerializeField] private F04FuelUnit fuelUnit;
        [SerializeField] private string areaId = "F04";

        public string InspectionId => inspectionId;
        public event Action<F04OilInspection> Inspected;
        public event Action<InvestigationContext, JournalUIController, RectTransform> WorkspaceOpened;
        private string AreaId => GetComponentInParent<MapLayoutRoot>()?.layout?.roomId ?? areaId;

        public void Configure(string id, string title, string cue, string condition, Sprite sprite,
            string area = "F04", F04FuelUnit unit = null)
        {
            inspectionId = id;
            displayName = title;
            approach = cue;
            observation = condition;
            equipment = sprite;
            areaId = area;
            fuelUnit = unit;
        }

        public bool CanInteract(InvestigationContext context) => isActiveAndEnabled;
        public string GetInteractPrompt() => "F 检查 " + displayName;
        public ApproachStory GetApproachStory(InvestigationContext context) =>
            new(displayName, approach, AreaId, inspectionId);

        public void Interact(InvestigationContext context)
        {
            if (!CanInteract(context)) return;
            var notebook = FindObjectOfType<JournalUIController>();
            var panel = notebook != null ? notebook.OpenWorkspace(AreaId, displayName, "现场检查",
                lockMovement: true) : null;
            if (panel == null) return;

            var image = P0Panel.Rect(panel, "EquipmentSprite", .04f, .24f, .36f, .85f).gameObject.AddComponent<Image>();
            image.sprite = fuelUnit != null ? fuelUnit.CurrentSprite : equipment;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var details = P0Panel.Text(panel, notebook.WorkspaceFont, observation, .40f, .32f, .95f, .81f, 27);
            details.alignment = TextAlignmentOptions.MidlineLeft;
            if (fuelUnit != null)
                P0Panel.Text(panel, notebook.WorkspaceFont, fuelUnit.StatusLabel, .40f, .77f, .95f, .87f, 20);
            P0Panel.Button(panel, notebook.WorkspaceFont, "返回现场", .70f, .055f, .95f, .19f, notebook.Close);
            Inspected?.Invoke(this);
            WorkspaceOpened?.Invoke(context, notebook, panel);
        }
    }
}
