using System.Collections.Generic;
using GameOff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.F06
{
    internal sealed class F06BubbleDiscovery : MonoBehaviour
    {
        private const int Capacity = 9;
        private const float EmergeSeconds = 0.34f;
        private const float FadeSeconds = 0.58f;
        private static readonly Color Field = new Color32(23, 22, 44, 255);
        private static readonly Color Panel = new Color32(38, 36, 61, 255);
        private static readonly Color Lavender = new Color32(199, 181, 235, 255);

        private sealed class Bubble
        {
            internal RectTransform Rect;
            internal Image Rim;
            internal Image Icon;
            internal TMP_Text Title;
            internal Button Button;
            internal CanvasGroup Group;
            internal F06DiscoveryModule Module;
            internal Vector2 Position, Velocity;
            internal float Age, Lifetime, Diameter, Phase;
            internal bool Resonant;
        }

        private readonly System.Random random = new System.Random();
        private readonly Bubble[] bubbles = new Bubble[Capacity];
        private readonly List<F06DiscoveryModule> available = new List<F06DiscoveryModule>();
        private readonly List<F06DiscoveryModule> reference = new List<F06DiscoveryModule>();
        private F06ProgrammingProgress progress;
        private System.Action returnToProgram;
        private System.Action refreshLibrary;
        private PlayerShiftState shift;
        private RectTransform field;
        private TMP_Text countLabel, gearLabel, slowLabel, detailTitle, detailCopy, detailKind, collectLabel;
        private Image detailIcon;
        private Button collectButton;
        private GameObject inspection;
        private Bubble inspected;
        private Texture2D circleTexture;
        private Sprite circleSprite;
        private float spawnIn;
        private int spawnsSinceReference;
        private int requiredCount;

        internal void Build(TMP_FontAsset font, F06ProgrammingProgress save,
            IReadOnlyList<F06DiscoveryModule> modules, PlayerShiftState playerShift,
            System.Action onReturn, System.Action onCollected, bool compact = false)
        {
            returnToProgram = onReturn;
            refreshLibrary = onCollected;
            shift = playerShift;
            progress = save;
            foreach (var module in modules)
            {
                if (module.Required)
                {
                    requiredCount++;
                    if (module.Type != F06BlockType.Event) available.Add(module);
                }
                else reference.Add(module);
            }

            var root = (RectTransform)transform;
            F06ProgrammingStyle.Image(root, new Color32(10, 12, 22, 249), true);
            var frame = Region(root, "MindFrame", new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f));
            F06ProgrammingStyle.Image(frame, Panel);
            Rule(frame, "TopEdge", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -3), Vector2.zero, Lavender);
            Caption(frame, font, "思维回响", 40, 30, 600, 62, 43, F06ProgrammingStyle.Ink);
            Caption(frame, font, "点开气泡查看模块，收集后可带回程序。", 42, 101, 740, 34, 22, Lavender);

            var back = TopRight(frame, "ReturnToProgram", -40, -38, new Vector2(208, 53));
            F06ProgrammingStyle.Button(back, font, "返回编程", new Color32(69, 58, 94, 255), returnToProgram.Invoke);

            field = Region(frame, "BubbleField", new Vector2(0, 0), new Vector2(1, 1));
            field.offsetMin = new Vector2(38, compact ? 81 : 101);
            field.offsetMax = new Vector2(-38, compact ? -125 : -158);
            F06ProgrammingStyle.Image(field, Field);
            // Sparse lines and horizontal nodes sit behind interactive bubbles.
            for (int i = 0; i < 7; i++)
            {
                float x = 0.05f + i * 0.135f;
                float y = 0.11f + (i * 3 % 7) * 0.123f;
                var origin = new Vector2(x, y);
                var color = new Color32(48, 48, 79, 255);
                Rule(field, "Trace", origin, origin, Vector2.zero, new Vector2(108, 1), color);
                Rule(field, "Node", origin, origin, new Vector2(-4, -3), new Vector2(2, 3), color);
            }

            var footer = Region(frame, "DiscoveryFooter", Vector2.zero, new Vector2(1, 0));
            footer.offsetMin = new Vector2(42, 24);
            footer.offsetMax = new Vector2(-42, 79);
            countLabel = Caption(footer, font, "", 0, 0, 330, 50, 25, F06ProgrammingStyle.Ink);
            gearLabel = Caption(footer, font, "", 350, 0, compact ? 430 : 660, 50, 20, Lavender);
            var slow = TopRight(footer, "SlowBubbles", 0, 0, new Vector2(195, 50));
            var slowButton = F06ProgrammingStyle.Button(slow, font, "", new Color32(56, 51, 79, 255), ToggleSlow);
            slowLabel = slowButton.GetComponentInChildren<TMP_Text>();

            circleSprite = CreateCircle();
            for (int i = 0; i < bubbles.Length; i++) bubbles[i] = CreateBubble(font);
            BuildInspection(root, font);
            gameObject.SetActive(false);
        }

        internal void Open()
        {
            gameObject.SetActive(true);
            if (shift != null) shift.SetDiscoveryResonance(true);
            inspected = null;
            inspection.SetActive(false);
            spawnIn = 0.15f;
            Canvas.ForceUpdateCanvases();
            RefreshFooter();
        }

        internal void Close()
        {
            inspected = null;
            inspection.SetActive(false);
            foreach (var bubble in bubbles)
            {
                if (bubble.Module != null && bubble.Age < EmergeSeconds && bubble.Module.Required &&
                    !progress.collected.Contains(bubble.Module.Id) && !progress.pendingCycle.Contains(bubble.Module.Id))
                    progress.pendingCycle.Insert(0, bubble.Module.Id);
                Retire(bubble);
            }
            gameObject.SetActive(false);
        }

        internal void Back()
        {
            if (inspected != null) FinishInspection(false);
            else returnToProgram();
        }

        private void OnDisable()
        {
            if (shift != null) shift.SetDiscoveryResonance(false);
        }

        private void Update()
        {
            if (inspected != null) return;
            float dt = Time.unscaledDeltaTime;
            foreach (var bubble in bubbles)
                if (bubble.Module != null) AdvanceBubble(bubble, dt);

            spawnIn -= dt;
            if (spawnIn > 0) return;
            bool spawned = TrySpawn();
            spawnIn = spawned ? Range(0.65f, 1.12f) : 0.18f;
            RefreshFooter();
        }

        private bool TrySpawn()
        {
            Bubble free = null;
            foreach (var bubble in bubbles)
                if (bubble.Module == null) { free = bubble; break; }
            if (free == null) return false;

            float diameter = Mathf.Min(Range(146, 178), Mathf.Min(field.rect.width, field.rect.height) * 0.4f);
            if (diameter < 88 || !FindPosition(diameter, out var position)) return false;
            var module = NextModule();
            if (module == null) return false;
            bool resonant = module.Required && !progress.collected.Contains(module.Id) &&
                shift != null && shift.CurrentGear == ShiftGear.Three && random.NextDouble() < 0.34;

            free.Module = module;
            free.Diameter = diameter;
            free.Position = position;
            free.Age = 0;
            free.Phase = Range(0f, 6.28f);
            free.Resonant = resonant;
            free.Lifetime = Range(4.3f, 6.1f) * (resonant ? 1.45f : 1f) * (progress.slowBubbles ? 1.65f : 1f);
            free.Velocity = new Vector2(Mathf.Cos(free.Phase), Mathf.Sin(free.Phase)) * Range(9, 23) *
                (resonant ? 0.64f : 1f);
            free.Rect.sizeDelta = Vector2.one * diameter;
            free.Rect.anchoredPosition = position;
            free.Rect.localScale = Vector3.one * 0.6f;
            free.Button.interactable = true;
            free.Group.alpha = 0f;
            free.Group.blocksRaycasts = false;
            ShiftLanguage.Set(free.Title, BubbleTitle(module));
            free.Icon.sprite = module.Preview;
            free.Icon.enabled = module.Preview != null;
            free.Icon.color = F06ProgrammingStyle.Ink;
            free.Rect.gameObject.SetActive(true);
            return true;
        }

        private F06DiscoveryModule NextModule()
        {
            // Finish a shuffled cycle of all unseen modules before repeating; keep the queue when leaving.
            if (spawnsSinceReference >= 3 && reference.Count > 0)
            {
                spawnsSinceReference = 0;
                return reference[random.Next(reference.Count)];
            }
            if (progress.pendingCycle.Count == 0)
            {
                foreach (var module in available)
                    if (!progress.collected.Contains(module.Id)) progress.pendingCycle.Add(module.Id);
                for (int i = progress.pendingCycle.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    var id = progress.pendingCycle[i];
                    progress.pendingCycle[i] = progress.pendingCycle[j];
                    progress.pendingCycle[j] = id;
                }
            }
            while (progress.pendingCycle.Count > 0)
            {
                var id = progress.pendingCycle[0];
                progress.pendingCycle.RemoveAt(0);
                foreach (var module in available)
                {
                    if (module.Id != id || progress.collected.Contains(id)) continue;
                    spawnsSinceReference++;
                    return module;
                }
            }
            if (available.Count > 0)
            {
                spawnsSinceReference++;
                return available[random.Next(available.Count)];
            }
            return reference.Count == 0 ? null : reference[random.Next(reference.Count)];
        }

        private bool FindPosition(float diameter, out Vector2 position)
        {
            var limit = Bounds(diameter);
            for (int i = 0; i < 24; i++)
            {
                var sample = new Vector2(Range(limit.xMin, limit.xMax), Range(limit.yMin, limit.yMax));
                bool overlaps = false;
                foreach (var other in bubbles)
                {
                    float clearance = (diameter + other.Diameter) * 0.5f + 22f;
                    if (other.Module == null || (sample - other.Position).sqrMagnitude >= clearance * clearance) continue;
                    overlaps = true;
                    break;
                }
                if (overlaps) continue;
                position = sample;
                return true;
            }
            position = default;
            return false;
        }

        private Rect Bounds(float diameter)
        {
            var rect = field.rect;
            var padding = Vector2.one * (diameter * 0.56f + 12f);
            rect.min += padding;
            rect.max -= padding;
            return rect;
        }

        private void AdvanceBubble(Bubble bubble, float dt)
        {
            bubble.Age += dt;
            float fading = (bubble.Age - EmergeSeconds - bubble.Lifetime) / FadeSeconds;
            if (fading >= 1f) { Retire(bubble); return; }

            float emerge = Mathf.Clamp01(bubble.Age / EmergeSeconds);
            float fade = Mathf.Clamp01(fading);
            float pulse = Mathf.Sin(bubble.Age * 2.1f + bubble.Phase);
            var bounds = Bounds(bubble.Diameter);
            var position = bubble.Position + bubble.Velocity * dt * (progress.slowBubbles ? 0.55f : 1f);
            if (position.x < bounds.xMin || position.x > bounds.xMax) bubble.Velocity.x = -bubble.Velocity.x;
            if (position.y < bounds.yMin || position.y > bounds.yMax) bubble.Velocity.y = -bubble.Velocity.y;
            bubble.Position = new Vector2(Mathf.Clamp(position.x, bounds.xMin, bounds.xMax),
                Mathf.Clamp(position.y, bounds.yMin, bounds.yMax));
            bubble.Rect.anchoredPosition = bubble.Position;
            bubble.Rect.localScale = Vector3.one * (Mathf.Lerp(0.6f, 1f, emerge) * (1f - 0.19f * fade) + 0.018f * pulse);
            bubble.Group.alpha = emerge * (1f - fade);
            bubble.Group.blocksRaycasts = emerge >= 0.76f && fade == 0f;
            bubble.Rim.color = bubble.Resonant ? Color.Lerp(Lavender, Color.white, 0.24f * (pulse + 1f)) : Lavender;
        }

        private Bubble CreateBubble(TMP_FontAsset font)
        {
            var rect = F06ProgrammingStyle.Rect(field, "DriftingBubble");
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            var button = rect.gameObject.AddComponent<Button>();
            var rim = F06ProgrammingStyle.Image(rect, Lavender, true);
            rim.sprite = circleSprite;
            // A circular alpha test keeps transparent corners from stealing clicks.
            rim.alphaHitTestMinimumThreshold = 0.12f;
            button.targetGraphic = rim;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var iconRect = Region(rect, "BlockSilhouette", new Vector2(0.22f, 0.58f), new Vector2(0.78f, 0.78f));
            var icon = F06ProgrammingStyle.Image(iconRect, Color.white);
            icon.preserveAspect = true;
            var titleRect = Region(rect, "ModuleName", new Vector2(0.09f, 0.24f), new Vector2(0.91f, 0.56f));
            var title = F06ProgrammingStyle.Label(titleRect, font, "", 19, F06ProgrammingStyle.Ink, TextAlignmentOptions.Center);
            title.enableAutoSizing = true;
            title.fontSizeMin = 15;
            title.fontSizeMax = 21;
            var bubble = new Bubble { Rect = rect, Rim = rim, Icon = icon, Title = title, Button = button, Group = group };
            button.onClick.AddListener(() => Inspect(bubble));
            rect.gameObject.SetActive(false);
            return bubble;
        }

        private void Inspect(Bubble bubble)
        {
            if (inspected != null || bubble.Module == null || !bubble.Group.blocksRaycasts) return;
            inspected = bubble;
            RefreshInspection();
            inspection.SetActive(true);
            ExplorationAudio.Play(ExplorationSound.ThoughtBubbleClick);
        }

        private void RefreshInspection()
        {
            var module = inspected.Module;
            bool collected = progress.collected.Contains(module.Id);
            ShiftLanguage.Set(detailTitle, module.Title);
            ShiftLanguage.Set(detailCopy, module.Description);
            ShiftLanguage.Set(detailKind, F06DiscoveryModule.TypeName(module.Type));
            detailIcon.sprite = module.Preview;
            detailIcon.enabled = module.Preview != null;
            detailIcon.color = F06ProgrammingStyle.Ink;
            collectButton.interactable = !collected;
            ShiftLanguage.Set(collectLabel, collected ? "已收集" : "收集模块");
        }

        private void FinishInspection(bool collect)
        {
            if (inspected == null) return;
            var module = inspected.Module;
            if (collect && !progress.collected.Contains(module.Id))
            {
                progress.collected.Add(module.Id);
                refreshLibrary();
                progress.Save();
                RefreshFooter();
            }
            Retire(inspected);
            inspected = null;
            inspection.SetActive(false);
        }

        private static void Retire(Bubble bubble)
        {
            if (bubble.Module == null) return;
            bubble.Module = null;
            bubble.Group.blocksRaycasts = false;
            bubble.Rect.gameObject.SetActive(false);
        }

        private void ToggleSlow()
        {
            progress.slowBubbles = !progress.slowBubbles;
            if (progress.slowBubbles)
                foreach (var bubble in bubbles)
                    if (bubble.Module != null && bubble.Age < EmergeSeconds + bubble.Lifetime) bubble.Lifetime += 2.5f;
            progress.Save();
            RefreshFooter();
        }

        private void RefreshFooter()
        {
            int collected = requiredCount - available.Count; // Event caps are preloaded.
            foreach (var module in available)
                if (progress.collected.Contains(module.Id)) collected++;
            ShiftLanguage.Set(countLabel, $"积木模块   {collected} / {requiredCount}");
            ShiftLanguage.Set(gearLabel, shift != null && shift.CurrentGear == ShiftGear.Three
                ? "三档共鸣 · 部分气泡会停留更久" : "气泡消散后还会再次浮现");
            ShiftLanguage.Set(slowLabel, progress.slowBubbles ? "慢速气泡已开启" : "放慢气泡");
        }

        private void BuildInspection(RectTransform root, TMP_FontAsset font)
        {
            var shade = Region(root, "ModuleInspection", Vector2.zero, Vector2.one);
            inspection = shade.gameObject;
            F06ProgrammingStyle.Image(shade, new Color32(8, 9, 16, 199), true);
            var card = F06ProgrammingStyle.Rect(shade, "ModuleCard");
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(600, 312);
            F06ProgrammingStyle.Image(card, Panel);
            Rule(card, "CardEdge", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -3), Vector2.zero, Lavender);
            detailKind = Caption(card, font, "", 33, 22, 315, 30, 20, Lavender);
            detailTitle = Caption(card, font, "", 33, 57, 520, 47, 34, F06ProgrammingStyle.Ink);
            detailCopy = Caption(card, font, "", 33, 120, 532, 100, 24, F06ProgrammingStyle.Ink);
            detailCopy.alignment = TextAlignmentOptions.TopLeft;
            var icon = F06ProgrammingStyle.Rect(card, "ModuleImage");
            F06ProgrammingStyle.Place(icon, 429, 24, 133, 28);
            detailIcon = F06ProgrammingStyle.Image(icon, Color.white);
            detailIcon.preserveAspect = true;
            var skip = F06ProgrammingStyle.Rect(card, "Skip");
            F06ProgrammingStyle.Place(skip, 33, 238, 148, 49);
            F06ProgrammingStyle.Button(skip, font, "跳过", new Color32(63, 59, 84, 255), () => FinishInspection(false));
            var collect = F06ProgrammingStyle.Rect(card, "Collect");
            F06ProgrammingStyle.Place(collect, 392, 238, 174, 49);
            collectButton = F06ProgrammingStyle.Button(collect, font, "收集模块", new Color32(83, 71, 118, 255), () => FinishInspection(true));
            collectLabel = collectButton.GetComponentInChildren<TMP_Text>();
        }

        private Sprite CreateCircle()
        {
            const int size = 128;
            circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            circleTexture.wrapMode = TextureWrapMode.Clamp;
            circleTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2((x + 0.5f) * 2f / size - 1f, (y + 0.5f) * 2f / size - 1f);
                float radius = point.magnitude;
                float rim = Mathf.InverseLerp(0.87f, 0.955f, radius) * (1f - Mathf.InverseLerp(0.96f, 0.995f, radius));
                float center = 1f - Mathf.InverseLerp(0.15f, 0.99f, radius);
                float sheen = Mathf.Max(0, point.y - point.x) * rim;
                float fillAlpha = 0.17f * (1f - Mathf.InverseLerp(0.94f, 0.995f, radius));
                pixels[y * size + x] = new Color(0.29f + rim * 0.54f, 0.28f + rim * 0.51f,
                    0.57f + rim * 0.42f, Mathf.Clamp01(fillAlpha + center * 0.32f + rim * 0.65f + sheen * 0.17f));
            }
            circleTexture.SetPixels32(pixels);
            circleTexture.Apply();
            return Sprite.Create(circleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }

        private void OnDestroy()
        {
            if (circleSprite != null) Destroy(circleSprite);
            if (circleTexture != null) Destroy(circleTexture);
        }

        private float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

        private static string BubbleTitle(F06DiscoveryModule module)
        {
            if (module.Type == F06BlockType.Condition)
                return module.Title.Replace("故障 = ", "") + "？";
            if (module.Id == "reference.alarm") return "广播告警";
            if (module.Id == "repair.ReplaceTerminalModule") return "更换接线模块";
            return module.Title;
        }

        private static RectTransform Region(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = F06ProgrammingStyle.Rect(parent, name);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform TopRight(Transform parent, string name, float x, float y, Vector2 size)
        {
            var rect = Region(parent, name, Vector2.one, Vector2.one);
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = size;
            return rect;
        }

        private static TMP_Text Caption(RectTransform parent, TMP_FontAsset font, string text,
            float x, float y, float width, float height, float size, Color color)
        {
            var rect = F06ProgrammingStyle.Rect(parent, "Caption");
            F06ProgrammingStyle.Place(rect, x, y, width, height);
            return F06ProgrammingStyle.Label(rect, font, text, size, color);
        }

        private static void Rule(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var rect = Region(parent, name, anchorMin, anchorMax);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            F06ProgrammingStyle.Image(rect, color);
        }
    }
}
