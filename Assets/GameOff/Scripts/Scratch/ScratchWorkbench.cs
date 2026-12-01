using System;
using System.Collections.Generic;
using GameOff;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift.F06
{
    /// <summary>A programming surface with shared modal input, module discovery, and visual assets.</summary>
    internal sealed class ScratchWorkbench : MonoBehaviour
    {
        private static readonly HashSet<ScratchWorkbench> OpenSurfaces = new();
        internal static bool AnyOpen => OpenSurfaces.Count > 0;

        private CanvasGroup group;
        private PlayerMoveRight movement;
        private GameObject ownedCanvas;
        private bool closeOnEscape;
        private Action onClosed;
        private F06BubbleDiscovery discovery;
        private F06ProgrammingProgress discoverySave;

        internal bool IsOpen { get; private set; }
        internal bool DiscoveryOpen => discovery != null && discovery.gameObject.activeSelf;
        internal RectTransform Content { get; private set; }
        internal ScratchWorkbenchTheme Theme { get; private set; }
        internal TMP_FontAsset Font { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOpenSurfaces() => OpenSurfaces.Clear();

        // Existing scene panels keep their serialized controls and attach to the same lifecycle as standalone panels.
        internal static ScratchWorkbench Attach(CanvasGroup group, PlayerMoveRight movement, Action onClosed = null)
        {
            var workbench = group.gameObject.AddComponent<ScratchWorkbench>();
            workbench.group = group;
            workbench.movement = movement;
            workbench.onClosed = onClosed;
            workbench.Content = (RectTransform)group.transform;
            workbench.SetVisible(false);
            return workbench;
        }

        internal static ScratchWorkbench Create(string objectName, string title, PlayerMoveRight movement, TMP_FontAsset fallback)
        {
            var theme = Resources.Load<ScratchWorkbenchTheme>(ScratchWorkbenchTheme.ResourcePath);
            var canvasRoot = new GameObject(objectName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            var scale = canvasRoot.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920, 1080);
            scale.matchWidthOrHeight = .5f;

            var surface = F06ProgrammingStyle.Rect(canvasRoot.transform, "Workbench");
            F06ProgrammingStyle.Stretch(surface, Vector2.zero, Vector2.zero);
            var workbench = Attach(surface.gameObject.AddComponent<CanvasGroup>(), movement);
            workbench.ownedCanvas = canvasRoot;
            workbench.closeOnEscape = true;
            workbench.Theme = theme;
            workbench.Font = theme != null && theme.font != null ? theme.font : fallback;

            var dim = Region(surface, "DimBackground", Vector2.zero, Vector2.one);
            F06ProgrammingStyle.Image(dim, new Color(0, 0, 0, .6f), true);
            var frame = Region(surface, "FrameBackground", Vector2.zero, Vector2.one);
            var back = F06ProgrammingStyle.Image(frame, Color.white);
            if (theme != null && theme.frame != null) back.sprite = theme.frame;
            else
            {
                frame.anchorMin = new Vector2(.055f, .065f);
                frame.anchorMax = new Vector2(.945f, .94f);
                back.color = new Color32(31, 49, 52, 255);
            }

            F06ProgrammingStyle.Label(Region(surface, "HeaderTitle", new Vector2(.067f, .857f), new Vector2(.81f, .923f)),
                workbench.Font, title, 36, F06ProgrammingStyle.Ink);
            F06ProgrammingStyle.Button(Region(surface, "CloseWorkbench", new Vector2(.885f, .88f), new Vector2(.915f, .923f)),
                workbench.Font, "×", new Color32(61, 84, 90, 255), workbench.Close);
            workbench.Content = Region(surface, "ScratchContent", new Vector2(.052f, .078f), new Vector2(.948f, .84f));
            return workbench;
        }

        internal void ConfigureDiscovery(TMP_FontAsset font, F06ProgrammingProgress save,
            IReadOnlyList<F06DiscoveryModule> modules, PlayerShiftState shift, Action onCollected)
        {
            discoverySave = save;
            var surface = Region(transform, "BubbleDiscovery", Vector2.zero, Vector2.one);
            discovery = surface.gameObject.AddComponent<F06BubbleDiscovery>();
            discovery.Build(font, save, modules, shift, CloseDiscovery, onCollected);
        }

        internal void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            OpenSurfaces.Add(this);
            if (movement != null) movement.SetProgrammingLocked(true);
            SetVisible(true);
        }

        internal void Close()
        {
            if (!IsOpen) return;
            CloseDiscovery();
            ReleaseInput();
            SetVisible(false);
            onClosed?.Invoke();
            if (ownedCanvas != null)
            {
                ownedCanvas.SetActive(false);
                Destroy(ownedCanvas);
            }
        }

        internal void OpenDiscovery()
        {
            if (!IsOpen || DiscoveryOpen || discovery == null) return;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            discovery.transform.SetAsLastSibling();
            discovery.Open();
        }

        internal void CloseDiscovery()
        {
            if (!DiscoveryOpen) return;
            discovery.Close();
            discoverySave.Save(flush: true);
        }

        private void Update()
        {
            if (!IsOpen || !Input.GetKeyDown(KeyCode.Escape)) return;
            if (DiscoveryOpen) discovery.Back();
            else if (closeOnEscape) Close();
        }

        private void OnDisable() => ReleaseInput();

        private void ReleaseInput()
        {
            if (!IsOpen) return;
            IsOpen = false;
            OpenSurfaces.Remove(this);
            if (movement != null && !AnyOpen) movement.SetProgrammingLocked(false);
        }

        private void SetVisible(bool visible)
        {
            group.alpha = visible ? 1 : 0;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        private static RectTransform Region(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = F06ProgrammingStyle.Rect(parent, name);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
