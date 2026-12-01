using System;
using System.Collections.Generic;
using GameOff;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class F01FacilityStatus : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        [SerializeField] private string deviceId, displayName, approachHint;
        [SerializeField, TextArea] private string status;

        public string DeviceId => deviceId;
        public event Action<JournalUIController, RectTransform> StatusOpened;
        private Action<JournalUIController, PlayerMoveRight> openSystem;

        internal void BindSystem(string title, string hint, Action<JournalUIController, PlayerMoveRight> open)
        {
            displayName = title;
            approachHint = hint;
            openSystem = open;
        }

        public void Configure(string id, string title, string hint, string description)
        {
            deviceId = id;
            displayName = title;
            approachHint = hint;
            status = description;
        }

        public bool CanInteract(InvestigationContext context) => isActiveAndEnabled;
        public string GetInteractPrompt() => "F 查看 " + displayName;

        public ApproachStory GetApproachStory(InvestigationContext context) =>
            new ApproachStory(displayName, approachHint, "F01", deviceId);

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context) =>
            openSystem != null ? Array.Empty<string>() : string.IsNullOrWhiteSpace(status) ? null : new[] { status };

        public void Interact(InvestigationContext context)
        {
            var notebook = FindObjectOfType<JournalUIController>();
            if (notebook == null) return;
            if (openSystem != null)
            {
                openSystem(notebook, context?.player?.GetComponent<PlayerMoveRight>());
                return;
            }
            var page = notebook.OpenWorkspace("F01", displayName, "设备状态");
            if (page == null) return;
            P0Panel.Text(page, notebook.WorkspaceFont, status, .04f, .48f, .95f, .90f, 28);
            P0Panel.Button(page, notebook.WorkspaceFont, "返回", .04f, .08f, .29f, .21f, notebook.Close);
            StatusOpened?.Invoke(notebook, page);
        }
    }
}
