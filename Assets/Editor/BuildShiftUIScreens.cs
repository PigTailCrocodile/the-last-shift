using System;
using System.Collections.Generic;
using System.IO;
using GameOff.Menus;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class BuildShiftUIScreens
{
    private const string LayoutRoot = "Assets/Art/UI/TheLastSHIFT_UI/";
    private const string PrefabRoot = "Assets/Prefabs/UI/";
    private const string RegistryPath = "Assets/GameOff/Resources/ShiftMenuRegistry.asset";

    [Serializable] private sealed class Layout
    {
        public float[] canvas_reference_resolution;
        public Scaler unity_canvas_scaler;
        public Screen title_screen, pause_menu;
    }
    [Serializable] private sealed class Scaler { public float matchWidthOrHeight; }
    [Serializable] private sealed class Screen { public string background_sprite; public Element[] elements; }
    [Serializable] private sealed class Element
    {
        public string id, type, sprite, sprite_normal, sprite_hover, sprite_track, sprite_fill,
            sprite_handle_normal, sprite_handle_hover, sprite_off, sprite_on;
        public bool interactable;
        public float[] unity_anchored_pos, unity_size_delta;
    }

    [MenuItem("Tools/TheLastSHIFT/Build Title & Pause UI")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before rebuilding the UI prefabs.");
        var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(LayoutRoot + "ui_layout.json"));
        Validate(layout.title_screen);
        Validate(layout.pause_menu);
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        var registry = AssetDatabase.LoadAssetAtPath<ShiftMenuRegistry>(RegistryPath);
        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<ShiftMenuRegistry>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
        }
        registry.title = BuildScreen("TitleScreenCanvas", layout, layout.title_screen, true);
        registry.pause = BuildScreen("PauseMenuCanvas", layout, layout.pause_menu, false);
        EditorUtility.SetDirty(registry);
        AssetDatabase.SaveAssetIfDirty(registry);
        Debug.Log("Built TitleScreenCanvas and PauseMenuCanvas from ui_layout.json.");
    }

    [MenuItem("Tools/TheLastSHIFT/Open Title in Play Mode")]
    private static void PreviewTitle() => ShiftMenuRuntime.ShowTitleInPlayMode();

    [MenuItem("Tools/TheLastSHIFT/Open Title in Play Mode", true)]
    private static bool CanPreviewTitle() => EditorApplication.isPlaying;

    private static void Validate(Screen screen)
    {
        if (!string.IsNullOrEmpty(screen.background_sprite)) Load(screen.background_sprite);
        foreach (var item in screen.elements)
        {
            if (item.unity_anchored_pos?.Length != 2 || item.unity_size_delta?.Length != 2)
                throw new InvalidDataException("Invalid layout rect: " + item.id);
            string[] paths = item.type switch
            {
                "Image" => new[] { item.sprite },
                "Button" => new[] { item.sprite_normal, item.sprite_hover },
                "Slider" => new[] { item.sprite_track, item.sprite_fill, item.sprite_handle_normal, item.sprite_handle_hover },
                "Toggle" => new[] { item.sprite_off, item.sprite_on },
                _ => throw new InvalidDataException("Unsupported UI element: " + item.type)
            };
            foreach (string path in paths) Load(path);
        }
    }

    private static ShiftMenuScreen BuildScreen(string name, Layout layout, Screen screen, bool title)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(ShiftMenuScreen));
        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = title ? 32100 : 32101;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ToVector(layout.canvas_reference_resolution);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = layout.unity_canvas_scaler.matchWidthOrHeight;
            var component = root.GetComponent<ShiftMenuScreen>();
            if (!string.IsNullOrEmpty(screen.background_sprite))
            {
                var backdrop = Image(root.transform, "TitleBackdrop", null);
                Stretch(backdrop.rectTransform);
                backdrop.color = Color.black;
                var background = Image(root.transform, "TitleBackground", Load(screen.background_sprite));
                Stretch(background.rectTransform);
                background.preserveAspect = true;
            }

            var buttons = new Dictionary<string, Button>();
            RectTransform cursor = null;
            Slider slider = null;
            Toggle toggle = null;
            Image toggleArt = null;
            Sprite off = null, on = null;
            foreach (var element in screen.elements)
            {
                var image = Image(root.transform, element.id, null);
                var rect = image.rectTransform;
                rect.anchoredPosition = ToVector(element.unity_anchored_pos);
                rect.sizeDelta = ToVector(element.unity_size_delta);
                switch (element.type)
                {
                    case "Image":
                        image.sprite = Load(element.sprite);
                        if (element.id == "SelectorCursor") cursor = rect;
                        if (element.id == "PauseDimOverlay")
                        {
                            image.raycastTarget = true;
                            Stretch(rect);
                        }
                        break;
                    case "Button":
                        buttons.Add(element.id, AddButton(image, element, component));
                        break;
                    case "Slider":
                        slider = AddSlider(image, element, component);
                        break;
                    case "Toggle":
                        toggleArt = image;
                        off = Load(element.sprite_off);
                        on = Load(element.sprite_on);
                        toggle = AddToggle(image, element, component, on);
                        break;
                }
            }

            var first = buttons[title ? "Btn_Start" : "Btn_Resume"];
            if (!title)
            {
                // The preview depicts a cursor next to Resume. The layout JSON specifies only the title cursor.
                var pointer = Image(root.transform, "PauseSelectorCursor", Load("ui_cursor_arrow.png"));
                cursor = pointer.rectTransform;
                cursor.sizeDelta = new Vector2(14, 14);
                cursor.anchoredPosition = ((RectTransform)first.transform).anchoredPosition - Vector2.right * 111f;
            }
            float spacing = LeftEdge(first) - cursor.anchoredPosition.x;
            foreach (var button in buttons.Values)
                if (button.name != "Btn_CloseX")
                    button.gameObject.AddComponent<ShiftSelectorCursor>().Configure(cursor, spacing);
            component.Configure(title, first, title ? buttons["Btn_Continue"] : null, cursor.gameObject,
                slider, toggle, toggleArt, off, on);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + name + ".prefab");
            if (prefab == null) throw new IOException("Could not save " + name);
            return prefab.GetComponent<ShiftMenuScreen>();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static Button AddButton(Image art, Element spec, ShiftMenuScreen controller)
    {
        art.sprite = Load(spec.sprite_normal);
        art.raycastTarget = true;
        var button = art.gameObject.AddComponent<Button>();
        button.targetGraphic = art;
        button.interactable = spec.interactable;
        SpriteSwap(button, Load(spec.sprite_hover));
        UnityEngine.Events.UnityAction click = spec.id switch
        {
            "Btn_Start" => controller.StartShift,
            "Btn_Continue" => controller.ContinueShift,
            "Btn_Settings" => controller.Settings,
            "Btn_Quit" => controller.QuitShift,
            "Btn_Save" => controller.SaveLog,
            "Btn_Mainmenu" => controller.ReturnTitle,
            "Btn_CloseX" or "Btn_Resume" => controller.Resume,
            _ => throw new InvalidDataException("No button action for " + spec.id)
        };
        UnityEventTools.AddPersistentListener(button.onClick, click);
        return button;
    }

    private static Slider AddSlider(Image track, Element spec, ShiftMenuScreen controller)
    {
        track.sprite = Load(spec.sprite_track);
        track.raycastTarget = true;
        var slider = track.gameObject.AddComponent<Slider>();
        slider.interactable = spec.interactable;
        slider.direction = Slider.Direction.LeftToRight;
        var fill = Image(track.transform, "Fill", Load(spec.sprite_fill));
        Stretch(fill.rectTransform, new Vector2(3, 2), new Vector2(-3, -2));
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        slider.fillRect = fill.rectTransform;
        var area = new GameObject("HandleSlideArea", typeof(RectTransform)).GetComponent<RectTransform>();
        area.SetParent(track.transform, false);
        Stretch(area, new Vector2(3, 0), new Vector2(-3, 0));
        var handle = Image(area, "Handle", Load(spec.sprite_handle_normal));
        handle.rectTransform.anchorMin = new Vector2(.5f, 0f);
        handle.rectTransform.anchorMax = new Vector2(.5f, 1f);
        handle.rectTransform.sizeDelta = handle.sprite.rect.size - Vector2.up * spec.unity_size_delta[1];
        handle.raycastTarget = true;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        SpriteSwap(slider, Load(spec.sprite_handle_hover));
        slider.maxValue = 1;
        slider.SetValueWithoutNotify(ShiftMenuScreen.DefaultVolume);
        UnityEventTools.AddPersistentListener(slider.onValueChanged, controller.ChangeVolume);
        return slider;
    }

    private static Toggle AddToggle(Image image, Element spec, ShiftMenuScreen controller, Sprite on)
    {
        image.sprite = on;
        image.raycastTarget = true;
        var toggle = image.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = image;
        toggle.interactable = spec.interactable;
        toggle.transition = Selectable.Transition.None;
        toggle.toggleTransition = Toggle.ToggleTransition.None;
        toggle.SetIsOnWithoutNotify(true);
        UnityEventTools.AddPersistentListener(toggle.onValueChanged, controller.ChangeAmbient);
        return toggle;
    }

    private static void SpriteSwap(Selectable control, Sprite hover)
    {
        control.transition = Selectable.Transition.SpriteSwap;
        control.spriteState = new SpriteState { highlightedSprite = hover, selectedSprite = hover, pressedSprite = hover };
    }

    private static Image Image(Transform parent, string name, Sprite sprite)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(Image));
        item.transform.SetParent(parent, false);
        var image = item.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect, Vector2 min = default, Vector2 max = default)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private static float LeftEdge(Button button)
    {
        var rect = (RectTransform)button.transform;
        return rect.anchoredPosition.x - rect.sizeDelta.x * .5f;
    }

    private static Vector2 ToVector(float[] value) => new(value[0], value[1]);

    private static Sprite Load(string filename)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LayoutRoot + "Sprites/" + filename);
        if (sprite == null) throw new InvalidDataException("Missing imported Sprite: " + filename);
        return sprite;
    }
}
