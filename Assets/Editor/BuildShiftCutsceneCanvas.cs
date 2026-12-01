using System;
using System.IO;
using System.Linq;
using GameOff.Cutscenes;
using GameOff.Menus;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

internal static class BuildShiftCutsceneCanvas
{
    private const string ArtPath = "Assets/Art/Cutscenes/TheLastSHIFT_Cutscenes/";
    private const string PrefabPath = "Assets/Prefabs/UI/CutsceneCanvas.prefab";
    private const string FontPath = "Assets/GameOff/Art/UI/Journal/Fonts/SimHei SDF.asset";
    private const string Menu = "Tools/TheLastSHIFT/";

    [MenuItem(Menu + "Build Cutscene Canvas")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play before building the cutscene prefab.");
        var script = CutsceneScript.Load();
        var registry = AssetDatabase.LoadAssetAtPath<ShiftMenuRegistry>("Assets/GameOff/Resources/ShiftMenuRegistry.asset");
        if (script == null || registry == null || script.ui_sprites == null ||
            script.canvas_reference_resolution?.Length != 2 || (script.intro?.Length ?? 0) == 0 ||
            (script.ending?.Length ?? 0) == 0)
            throw new InvalidDataException("Missing cutscene script or menu registry.");
        var reference = new Vector2(script.canvas_reference_resolution[0], script.canvas_reference_resolution[1]);
        var frames = script.intro.Concat(script.ending).Select(frame => Load("CG", frame.cg_sprite)).ToArray();
        var boxArt = Load("UI", script.ui_sprites.subtitle_box);
        var nextArt = Load("UI", script.ui_sprites.next_prompt);
        var skipNormal = Load("UI", script.ui_sprites.skip_normal);
        var skipHover = Load("UI", script.ui_sprites.skip_hover);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) throw new InvalidDataException("Missing the project's Chinese subtitle font.");

        var root = new GameObject("CutsceneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CutscenePlayer));
        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 32200;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            var shield = MakeImage(root.transform, "InputShield", null);
            shield.color = Color.clear;
            shield.raycastTarget = true;
            Stretch(shield.rectTransform);
            var content = Rect(root.transform, "CutsceneContent");
            Stretch(content);
            MakeImage(content, "Letterbox", null).color = Color.black;
            Stretch((RectTransform)content.Find("Letterbox"));
            var frame = Rect(content, "PixelFrame");
            Stretch(frame);
            var aspect = frame.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = reference.x / reference.y;
            var picture = MakeImage(frame, "CurrentCG", frames[0]);
            picture.preserveAspect = true;
            Stretch(picture.rectTransform);

            var box = MakeImage(frame, "SubtitleBox", boxArt);
            Place(box.rectTransform, new Vector2(.5f, 0f), boxArt.rect.size,
                new Vector2(0, 10 + boxArt.rect.height * .5f));
            var captionRect = Rect(box.transform, "Subtitle");
            Stretch(captionRect, new Vector2(18, 9), new Vector2(-37, -9));
            var subtitle = captionRect.gameObject.AddComponent<TextMeshProUGUI>();
            subtitle.font = font;
            subtitle.fontSize = 16;
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 14;
            subtitle.fontSizeMax = 16;
            subtitle.alignment = TextAlignmentOptions.MidlineLeft;
            subtitle.color = new Color32(225, 237, 225, 255);
            subtitle.richText = false;
            subtitle.raycastTarget = false;
            var next = MakeImage(box.transform, "NextPrompt", nextArt);
            Place(next.rectTransform, new Vector2(1, 0), nextArt.rect.size, new Vector2(-17, 17));
            next.enabled = false;

            var skipImage = MakeImage(frame, "Btn_SkipCutscene", skipNormal);
            Place(skipImage.rectTransform, Vector2.one, skipNormal.rect.size,
                new Vector2(-12 - skipNormal.rect.width * .5f, -12 - skipNormal.rect.height * .5f));
            skipImage.raycastTarget = true;
            var skip = skipImage.gameObject.AddComponent<Button>();
            skip.targetGraphic = skipImage;
            skip.transition = Selectable.Transition.SpriteSwap;
            skip.spriteState = new SpriteState
                { highlightedSprite = skipHover, pressedSprite = skipHover, selectedSprite = skipHover };
            skip.navigation = new Navigation { mode = Navigation.Mode.None };

            var black = MakeImage(root.transform, "Blackout", null);
            black.color = Color.black;
            Stretch(black.rectTransform);
            var blackout = black.gameObject.AddComponent<CanvasGroup>();
            blackout.alpha = 1;
            blackout.interactable = blackout.blocksRaycasts = false;
            var player = root.GetComponent<CutscenePlayer>();
            player.Configure(content.gameObject, picture, subtitle, next, skip, blackout, frames);
            UnityEventTools.AddPersistentListener(skip.onClick, player.Skip);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (prefab == null) throw new IOException("Could not save CutsceneCanvas.");
            registry.cutscene = prefab.GetComponent<CutscenePlayer>();
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssetIfDirty(registry);

            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            Debug.Log("[The Last SHIFT] 过场 Prefab 已构建并绑定。进入 Play 后，可用 Preview Intro / Preview Ending 预览。", prefab);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [MenuItem(Menu + "Build Cutscene Canvas", true)]
    private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Menu + "Preview Intro")]
    private static void PreviewIntro()
    {
        if (!CutscenePlayer.PlayIntro(null)) ReportPreviewFailure();
    }

    [MenuItem(Menu + "Preview Ending")]
    private static void PreviewEnding()
    {
        if (!CutscenePlayer.PlayEnding(null)) ReportPreviewFailure();
    }

    [MenuItem(Menu + "Preview Intro", true)]
    private static bool CanPreviewIntro() => CanPreview();

    [MenuItem(Menu + "Preview Ending", true)]
    private static bool CanPreviewEnding() => CanPreview();

    private static bool CanPreview() => EditorApplication.isPlaying && !CutscenePlayer.IsPlaying;

    private static void ReportPreviewFailure() =>
        Debug.LogError("[The Last SHIFT] 无法预览过场。请检查原始台词、CG 与 CutsceneCanvas 的绑定。");

    private static RectTransform Rect(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image MakeImage(Transform parent, string name, Sprite sprite)
    {
        var image = Rect(parent, name).gameObject.AddComponent<Image>();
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

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static Sprite Load(string folder, string file)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + folder + "/" + file);
        if (sprite == null) throw new InvalidDataException("Missing imported sprite: " + file);
        return sprite;
    }
}
