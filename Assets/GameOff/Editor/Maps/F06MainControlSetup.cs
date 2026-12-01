using System;
using System.IO;
using System.Linq;
using GameOff.Maps;
using SHIFT.Journal;
using Shift.F06;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class F06MainControlSetup
    {
        private const string Root = "Assets/GameOff";
        private const string ScenePath = Root + "/Scenes/RightWalkDemo.scene";
        private const string OldPrefab = Root + "/Prefabs/F06NewLayout/distributionBox.prefab";
        private const string Art = Root + "/Art/F06/MainControl";
        private const string Prefabs = Root + "/Prefabs/F06Equipment/After/MainControl";
        private const string SaveKey = "F06_MAIN_BOX_REPAIRED_V1";
        private static readonly string[] Logs = { "F06_LOG_1110_B_STOP", "F06_LOG_1110_BACKUP_POWER" };

        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode first.");
            if (scene.path != ScenePath)
            {
                Check(Application.isBatchMode &&
                    !Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.isDirty),
                    "Open RightWalkDemo in Edit Mode.");
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            var first = Room(scene, "F06");
            var upper = Room(scene, "F06_2F");
            var old = Components<RepairableDistributionBox>(scene).Single();
            var oldPlacement = old.GetComponent<FacilityPlacement>();
            Check(old.transform.parent == first.transform.Find("Facilities") && old.name == "distributionBox" &&
                oldPlacement != null && AssetDatabase.GetAssetPath(oldPlacement.SourcePrefab) == OldPrefab, "Unexpected old box identity.");
            var oldRecord = first.layout.facilities.Single(f => f.id == oldPlacement.PlacementId && f.prefab == oldPlacement.SourcePrefab);
            var previousConsole = upper.GetComponentsInChildren<FacilityPlacement>().Single(f => f.PlacementId == "F06-2F-logs");
            var consoleRecord = upper.layout.facilities.Single(f => f.id == previousConsole.PlacementId);
            var dependencies = Components<MonoBehaviour>(scene).Where(c => c != null && c != old)
                .SelectMany(c => new[] { "powerSource", "repairableBox" }.Select(n => (Component: c, Field: n)))
                .Where(p => new SerializedObject(p.Component).FindProperty(p.Field)?.objectReferenceValue == old)
                .ToArray();
            Check(dependencies.Any(d => d.Component is F06RobotRepairCoordinator) &&
                dependencies.Any(d => d.Component is F06LogTerminal), "Missing F06 repair or power references.");
            var robot = Components<RobotInteractableF06>(scene).Single().transform;
            var route = first.transform.Find("Facilities/F06_RobotWaypoints");
            var waypoints = new[] { "WP_01", "WP_02", "WorkPoint" }.Select(n => route.Find(n)).ToArray();
            Check(waypoints.All(w => w != null), "Existing robot route is incomplete.");
            var journal = Components<JournalService>(scene).Single();
            Check(Logs.All(id => journal.Database.FindById(id) == null), "This control room pass is already installed.");
            var boxInvestigation = old.GetComponent<JournalInvestigable>();
            Check(boxInvestigation != null, "Old box is missing its wire investigation.");
            var wireIds = boxInvestigation.DefaultEntryIds.ToArray();

            Directory.CreateDirectory(Art);
            Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh();
            var damaged = MakeSprite("MainBox_Damaged", 44, 62, DrawBox, false);
            var repaired = MakeSprite("MainBox_Repaired", 44, 62, DrawBox, true);
            var screenOff = MakeSprite("WallDisplay_Off", 74, 30, DrawDisplay, false);
            var screenOn = MakeSprite("WallDisplay_On", 74, 30, DrawDisplay, true);
            var consoleOff = MakeSprite("ControlDesk_Off", 64, 56, DrawConsole, false);
            var consoleOn = MakeSprite("ControlDesk_On", 64, 56, DrawConsole, true);
            var boxPrefab = MakePrefab("MainDistributionBox", damaged, new Vector2(1.22f, .53f), g =>
            {
                var repair = g.AddComponent<RepairableDistributionBox>();
                var so = new SerializedObject(repair);
                Set(so, "targetRenderer", g.GetComponent<SpriteRenderer>());
                Set(so, "brokenSprite", damaged);
                Set(so, "repairedSprite", repaired);
                so.FindProperty("saveKey").stringValue = SaveKey;
                so.ApplyModifiedPropertiesWithoutUndo();
                var investigation = new SerializedObject(g.AddComponent<JournalInvestigable>());
                investigation.FindProperty("displayName").stringValue = "总配电箱";
                WriteIds(investigation, "defaultEntryIds", wireIds);
                investigation.ApplyModifiedPropertiesWithoutUndo();
            });
            var screenPrefab = MakePrefab("ControlRoomDisplay", screenOff, Vector2.zero, g => ConfigureSprites(
                g.AddComponent<F06PoweredSprite>(), "targetRenderer", screenOff, screenOn));
            var consolePrefab = MakePrefab("CentralControlDesk", consoleOff, new Vector2(1.76f, .66f), g =>
            {
                var component = g.AddComponent<F06LogTerminal>();
                ConfigureSprites(component, "displayRenderer", consoleOff, consoleOn);
                var so = new SerializedObject(component);
                so.FindProperty("displayName").stringValue = "中控台";
                WriteIds(so, "entryIds", Logs);
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            Vector2 boxPosition = SceneFacilityPlacement.Snap(new Vector3(4.1f, 4.15f), Vector2.one, FacilitySnap.Pixel);
            Vector2 screenPosition = SceneFacilityPlacement.Snap(new Vector3(8.35f, 5.625f), Vector2.one, FacilitySnap.Pixel);
            var box = Place(upper, boxPrefab, boxPosition, "F06-2F-main-box", "MainDistributionBox", null)
                .GetComponent<RepairableDistributionBox>();
            var display = Place(upper, screenPrefab, screenPosition, "F06-2F-main-display", "MainControlDisplay", null);
            var desk = Place(upper, consolePrefab, previousConsole.transform.localPosition, consoleRecord.id, "CentralControlDesk", consoleRecord);
            Connect(display.GetComponent<F06PoweredSprite>(), "powerSource", box);
            Connect(desk.GetComponent<F06LogTerminal>(), "powerSource", box);
            Undo.RecordObject(display.GetComponent<SpriteRenderer>(), "Mount the display against the north wall");
            var displayRenderer = display.GetComponent<SpriteRenderer>();
            displayRenderer.sortingOrder = GroundOcclusion.DepthOrder(display.transform.position.y - .34f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(displayRenderer);
            var displayFade = display.GetComponent<FacilityProximityFade>();
            Undo.RecordObject(displayFade, "Set wall display depth and fade");
            displayFade.groundAnchorOffset = new Vector2(0f, -.34f);
            var fadeSettings = new SerializedObject(displayFade);
            fadeSettings.FindProperty("fadeMode").enumValueIndex = (int)FacilityProximityFade.FadeMode.Disabled;
            fadeSettings.ApplyModifiedProperties();

            foreach (var dep in dependencies)
                if (dep.Component.gameObject != previousConsole.gameObject) Connect(dep.Component, dep.Field, box);
            var upperFacilities = upper.transform.Find("Facilities");
            Undo.SetTransformParent(robot, upperFacilities, "Move repair robot to main control");
            SetLocal(robot, new Vector2(6.65f, 2f));
            var visual = robot.GetComponentInChildren<SpriteRenderer>().transform;
            if (visual != robot) SetLocal(visual, Vector2.zero);
            Undo.SetTransformParent(route, upperFacilities, "Move robot repair path upstairs");
            SetLocal(route, Vector2.zero);
            SetLocal(waypoints[0], new Vector2(5.75f, 2.45f));
            SetLocal(waypoints[1], new Vector2(4.8f, 2.8f));
            SetLocal(waypoints[2], new Vector2(4.1f, 3.25f));

            AppendJournal(journal.Database, wireIds, screenOn);
            Undo.DestroyObjectImmediate(previousConsole.gameObject);
            Undo.RecordObject(first.layout, "Remove only the old F06 distribution box record");
            first.layout.facilities.Remove(oldRecord);
            EditorUtility.SetDirty(first.layout);

            // Remove the old embedded prefab instance in the two historical station outputs as well.
            // Do this after rewiring every scene consumer, so the prefab update cannot break references.
            RemoveLegacyBox(Root + "/Prefabs/Station/F06.prefab");
            RemoveLegacyBox(Root + "/Prefabs/Station/WhiteCapeStation.prefab");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            Check(Components<RepairableDistributionBox>(scene).Single() == box &&
                robot.parent == upperFacilities && route.parent == upperFacilities, "Removal or upstairs robot move failed.");
            foreach (var dependency in dependencies.Where(d => d.Component != null))
                Check(new SerializedObject(dependency.Component).FindProperty(dependency.Field).objectReferenceValue == box,
                    "A power or repair consumer lost its main box.");
            first.layout.ValidateData();
            upper.layout.ValidateData();
            AssetDatabase.SaveAssetIfDirty(first.layout);
            AssetDatabase.SaveAssetIfDirty(upper.layout);
            AssetDatabase.SaveAssetIfDirty(journal.Database);
            EditorSceneManager.MarkSceneDirty(scene);
            Check(EditorSceneManager.SaveScene(scene), "Saving the main control room failed.");
            Debug.Log("F06_MAIN_CONTROL_READY paths=" + string.Join(",", waypoints.Select(w => w.position)) +
                " wired=" + (dependencies.Length + 1));
        }

        private static T[] Components<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        private static MapLayoutRoot Room(Scene scene, string id) =>
            Components<MapLayoutRoot>(scene).Single(r => r.layout != null && r.layout.roomId == id);

        private static void Set(SerializedObject so, string field, Object value) =>
            so.FindProperty(field).objectReferenceValue = value;

        private static void Connect(MonoBehaviour component, string field, Object value)
        {
            var so = new SerializedObject(component);
            Set(so, field, value);
            so.ApplyModifiedProperties();
            if (PrefabUtility.IsPartOfPrefabInstance(component))
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        private static void SetLocal(Transform transform, Vector2 position)
        {
            Undo.RecordObject(transform, "Set upstairs repair position");
            transform.localPosition = position;
            if (PrefabUtility.IsPartOfPrefabInstance(transform))
                PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
        }

        private static void WriteIds(SerializedObject so, string field, string[] ids)
        {
            var array = so.FindProperty(field);
            array.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++) array.GetArrayElementAtIndex(i).stringValue = ids[i];
        }

        private static void ConfigureSprites(MonoBehaviour component, string renderer, Sprite off, Sprite on)
        {
            var so = new SerializedObject(component);
            Set(so, renderer, component.GetComponent<SpriteRenderer>());
            Set(so, "unpoweredSprite", off);
            Set(so, "poweredSprite", on);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Place(MapLayoutRoot room, GameObject prefab, Vector2 point, string id, string name, MapFacility existing)
        {
            var instance = SceneFacilityPlacement.Place(room, prefab, point, 0, Vector2.one);
            instance.name = name;
            var marker = instance.GetComponent<FacilityPlacement>();
            marker.Bind(room.layout, id, prefab, SceneLayoutSync.ObjectId(instance));
            PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
            Undo.RecordObject(room.layout, "Update main control facilities");
            var record = existing ?? new MapFacility { id = id };
            record.prefab = prefab;
            record.cell = Vector2Int.FloorToInt(point);
            record.offset = point - (Vector2)record.cell - Vector2.one / 2;
            record.scale = Vector2.one;
            record.rotation = 0;
            if (existing == null) room.layout.facilities.Add(record);
            EditorUtility.SetDirty(room.layout);
            return instance;
        }

        private static void RemoveLegacyBox(string path)
        {
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var f06 = prefab.GetComponentsInChildren<MapLayoutRoot>(true).SingleOrDefault(r => r.layout != null && r.layout.roomId == "F06");
                if (f06 == null) return;
                var old = f06.transform.Find("Facilities").Cast<Transform>()
                    .SingleOrDefault(t => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == OldPrefab);
                if (old == null) return;
                Object.DestroyImmediate(old.gameObject);
                PrefabUtility.SaveAsPrefabAsset(prefab, path, out bool success);
                Check(success, "Could not remove the legacy box from " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static void AppendJournal(JournalDatabase database, string[] wireIds, Sprite image)
        {
            Undo.RecordObject(database, "Add main control event logs");
            foreach (string id in wireIds)
            {
                var entry = database.FindById(id);
                if (entry != null) entry.sourceLabel = "F06 总配电箱";
            }
            var so = new SerializedObject(database);
            var list = so.FindProperty("entries");
            AddEntry(list, Logs[0], "11月10日 10:00｜B 泵供剂中断",
                "根据流量计记录，11月10日上午10:00，B 泵的相位缓冲剂停止供应。", 40, image);
            AddEntry(list, Logs[1], "11月10日 13:30｜备用能源启动",
                "同日13:30，总供电被切断，系统启动备用能源。", 50, image);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(database);
        }

        private static void AddEntry(SerializedProperty list, string id, string heading, string text, int order, Sprite image)
        {
            int index = list.arraySize;
            list.arraySize++;
            var entry = list.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("entryId").stringValue = id;
            entry.FindPropertyRelative("chapterId").stringValue = "F06";
            entry.FindPropertyRelative("title").stringValue = heading;
            entry.FindPropertyRelative("body").stringValue = text;
            entry.FindPropertyRelative("displayOrder").intValue = order;
            entry.FindPropertyRelative("image").objectReferenceValue = image;
            entry.FindPropertyRelative("sourceLabel").stringValue = "F06 二层主控室 · 中控台";
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static GameObject MakePrefab(string name, Sprite sprite, Vector2 footprint, Action<GameObject> configure)
        {
            var instance = new GameObject(name);
            try
            {
                instance.AddComponent<SpriteRenderer>().sprite = sprite;
                if (footprint.x > 0f)
                {
                    var collider = instance.AddComponent<BoxCollider2D>();
                    collider.size = footprint;
                    collider.offset = Vector2.up * (footprint.y * .5f);
                }
                configure(instance);
                string path = Prefabs + "/" + name + ".prefab";
                var asset = PrefabUtility.SaveAsPrefabAsset(instance, path);
                Check(asset != null, "Could not save " + path);
                return asset;
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private static Sprite MakeSprite(string name, int width, int height, Action<Pixels, bool> draw, bool powered)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            string path = Art + "/" + name + ".png";
            try
            {
                var pixels = new Pixels(width, height);
                draw(pixels, powered);
                texture.SetPixels32(pixels.Data);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(texture); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(.5f, 0);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private sealed class Pixels
        {
            public readonly Color32[] Data;
            private readonly int width;
            private readonly int height;
            public Pixels(int width, int height)
            {
                this.width = width;
                this.height = height;
                Data = new Color32[width * height];
            }
            public void Block(int x, int y, int w, int h, uint rgb)
            {
                var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                for (int py = Mathf.Max(0, y); py < Mathf.Min(height, y + h); py++)
                    for (int px = Mathf.Max(0, x); px < Mathf.Min(width, x + w); px++)
                        Data[py * width + px] = color;
            }
            public void Line(int x1, int y1, int x2, int y2, uint color)
            {
                int distance = Mathf.Max(Mathf.Abs(x2 - x1), Mathf.Abs(y2 - y1));
                for (int t = 0; t <= distance; t++)
                {
                    float fraction = distance == 0 ? 0f : (float)t / distance;
                    Block(Mathf.RoundToInt(Mathf.Lerp(x1, x2, fraction)),
                        Mathf.RoundToInt(Mathf.Lerp(y1, y2, fraction)), 1, 1, color);
                }
            }
        }

        private const uint Outline = 0x172729, Edge = 0x78877B, Metal = 0x485B57, Shadow = 0x2E413F;
        private const uint Glass = 0x192F31, Rust = 0x86563C, DarkRust = 0x5C4336, Signal = 0x75A492;

        private static void DrawBox(Pixels p, bool repaired)
        {
            p.Block(3, 0, 38, 6, Outline);
            p.Block(1, 5, 42, 53, Outline);
            p.Block(4, 57, 35, 5, Outline);
            p.Block(4, 9, 36, 48, Shadow);
            p.Block(4, 12, 32, 44, Metal);
            p.Block(4, 58, 33, 2, Edge);
            p.Block(4, 17, 2, 40, Edge);
            p.Block(7, 17, 28, 33, Outline);
            p.Block(10, 20, 23, 27, repaired ? Metal : 0x263432);
            p.Block(10, 45, 23, 2, Edge);
            p.Block(10, 52, 18, 2, 0x706341);
            p.Block(11, 12, 17, 2, 0x657574);
            for (int x = 12; x < 28; x += 4) p.Block(x, 13, 2, 2, Outline);
            p.Block(4, 51, 4, 6, Rust);
            p.Block(37, 8, 4, 8, Rust);
            p.Block(35, 10, 2, 5, DarkRust);
            if (repaired)
            {
                p.Block(14, 24, 15, 17, Shadow);
                p.Block(17, 27, 9, 2, Edge);
                p.Block(31, 52, 3, 3, Signal);
                p.Block(14, 6, 13, 4, Metal);
                return;
            }
            p.Block(12, 24, 5, 14, Rust);
            p.Block(18, 30, 11, 6, Outline);
            p.Line(14, 35, 20, 27, 0xB07A50);
            p.Line(20, 27, 21, 16, 0xB07A50);
            p.Line(26, 34, 29, 29, 0x805C53);
            p.Line(16, 20, 9, 4, 0x426668);
            p.Line(22, 20, 19, 2, 0xB07A50);
            p.Line(24, 18, 30, 3, 0x687E73);
            p.Block(29, 32, 3, 10, Rust);
        }

        private static void DrawDisplay(Pixels p, bool powered)
        {
            p.Block(4, 0, 6, 5, Outline);
            p.Block(64, 0, 6, 5, Outline);
            p.Block(0, 3, 74, 24, Outline);
            p.Block(3, 27, 68, 3, Outline);
            p.Block(2, 5, 70, 22, Shadow);
            p.Block(3, 26, 67, 2, Edge);
            p.Block(5, 8, 64, 16, Glass);
            p.Block(7, 21, 21, 1, 0x365052);
            p.Block(3, 23, 6, 4, Rust);
            p.Block(63, 5, 8, 4, Rust);
            p.Block(49, 28, 6, 1, DarkRust);
            p.Line(59, 23, 55, 18, 0x536D67);
            p.Line(55, 18, 60, 15, 0x536D67);
            p.Line(55, 18, 52, 14, 0x536D67);
            if (!powered) return;
            p.Block(8, 19, 11, 1, Signal);
            p.Line(11, 13, 30, 13, Signal);
            p.Line(30, 13, 30, 10, Signal);
            p.Line(30, 10, 49, 10, Signal);
            p.Block(65, 7, 3, 2, Signal);
        }

        private static void DrawConsole(Pixels p, bool powered)
        {
            p.Block(4, 0, 56, 31, Outline);
            p.Block(8, 30, 48, 23, Outline);
            p.Block(13, 52, 38, 3, Outline);
            p.Block(8, 3, 48, 22, Shadow);
            p.Block(10, 5, 43, 12, Metal);
            p.Block(11, 33, 42, 18, Metal);
            p.Block(12, 49, 38, 2, Edge);
            p.Block(16, 35, 32, 11, powered ? 0x254749 : Glass);
            p.Block(7, 20, 50, 11, Metal);
            p.Block(7, 29, 49, 2, Edge);
            p.Block(9, 20, 45, 2, Outline);
            p.Block(13, 24, 20, 3, Shadow);
            p.Block(39, 24, 4, 3, powered ? Signal : 0x52615A);
            p.Block(46, 24, 4, 3, 0x866A46);
            p.Block(15, 9, 21, 2, Outline);
            p.Block(7, 28, 6, 3, Rust);
            p.Block(49, 5, 7, 5, Rust);
            p.Block(54, 12, 3, 5, DarkRust);
            p.Line(15, 17, 24, 13, 0x829186);
            if (!powered) return;
            p.Block(19, 42, 22, 1, Signal);
            p.Block(19, 39, 15, 1, Signal);
        }
    }
}
