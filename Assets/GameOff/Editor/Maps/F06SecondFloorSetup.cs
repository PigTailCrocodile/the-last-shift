using System;
using System.Globalization;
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
    public static class F06SecondFloorSetup
    {
        private const string Root = "Assets/GameOff";
        private const string ScenePath = Root + "/Scenes/RightWalkDemo.scene";
        private const string FirstPath = Root + "/Maps/Station/Rooms/F06.asset";
        private const string UpperPath = Root + "/Maps/Station/Rooms/F06_2F.asset";
        private const string DecorFolder = Root + "/Art/F06/AftermathDecor";
        private const string StairSprite = Root + "/Art/F06/StairFlight.png";
        private const string StairPrefab = Root + "/Prefabs/F06Equipment/After/StairFlight.prefab";
        private const string DecorPrefabs = Root + "/Prefabs/F06Equipment/After/Decor";
        private const string LinkName = "F06_StairLink";
        private static readonly Vector2 UpperOrigin = new Vector2(120, 10);

        [MenuItem("GameOff/F06/Install second floor")]
        public static void Install()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode first.");
            Scene scene = OpenScene();
            var room = FindInScene<MapLayoutRoot>(scene).Single(r => r.layout != null && r.layout.roomId == "F06");
            Transform facilities = room.transform.Find("Facilities");
            var lower = room.layout;
            var player = FindInScene<PlayerMoveRight>(scene).Single();
            var camera = FindInScene<PlayerCameraFollow>(scene).Single();
            var originalLog = FindInScene<F06LogTerminal>(scene).Single();
            var journal = FindInScene<JournalUIController>(scene).Single();
            var blocker = FindInScene<F06RobotProgrammingUI>(scene).Single();
            var floor = lower.tiles.First(c => c.layer == MapLayer.Floor && c.position == new Vector2Int(0, 0));
            var existing = scene.GetRootGameObjects().Any(g => g.name == LinkName || g.name == "Map_F06_2F");
            Require(!existing && AssetDatabase.LoadAssetAtPath<MapLayout>(UpperPath) == null &&
                !lower.facilities.Any(f => f.id == "F06-stair-lower"), "F06 stairs already installed or installation must be checked.");
            var before = Snapshot(room);
            Physics2D.SyncTransforms();
            var candidates = new[] { new Vector2(20, 13), new Vector2(21, 13), new Vector2(19, 13) };
            Vector2 lowerBase = candidates.FirstOrDefault(p => IsClear(room.transform.TransformPoint(p + new Vector2(0, 0.9f)), new Vector2(2, 3.7f)));
            Require(lowerBase != Vector2.zero, "All candidate stair footprints conflict with original geometry.");
            Debug.Log("F06_STAIR_BASE " + lowerBase);
            Require(IsClear(UpperOrigin + new Vector2(6, 3), new Vector2(12, 6)), "The proposed upper floor world slot is occupied.");
            Require(facilities != null && facilities.localPosition == Vector3.zero &&
                facilities.localRotation == Quaternion.identity && facilities.localScale == Vector3.one, "Unexpected Facilities transform.");

            Backup(scene, before);
            ImportDecor();
            var stair = BuildStairPrefab();
            var upperLayout = ScriptableObject.CreateInstance<MapLayout>();
            upperLayout.roomId = "F06_2F";
            upperLayout.size = new Vector2Int(12, 6);
            upperLayout.floorAppearance = lower.floorAppearance;
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 12; x++)
                {
                    var cell = new Vector2Int(x, y);
                    CopyTile(floor, upperLayout, cell);
                    if (x != 0 && x != 11 && y != 0 && y != 5) continue;
                    int sourceX = x == 0 ? 0 : x == 11 ? 23 : 2 + x;
                    int sourceY = y == 0 ? 0 : y == 5 ? 17 : 14;
                    var wall = lower.tiles.FirstOrDefault(c => c.layer == MapLayer.Walls && c.position == new Vector2Int(sourceX, sourceY));
                    if (wall == null)
                        wall = lower.tiles.First(c => c.layer == MapLayer.Walls && c.position.y == sourceY &&
                            (sourceX == 0 || sourceX == 23 ? c.position.x == sourceX : c.position.x > 0 && c.position.x < 23));
                    CopyTile(wall, upperLayout, cell);
                }

            var terminal = Load<GameObject>(Root + "/Prefabs/F06Equipment/After/terminal.prefab");
            var leftCabinet = Load<GameObject>(Root + "/Prefabs/Facilities/Z-B-E03_原始工单档案柜.prefab");
            var rightCabinet = Load<GameObject>(Root + "/Prefabs/Facilities/Z-A-E04_校验记录与备件柜.prefab");
            var stepUpstairs = Record(stair, "F06-stair-upper", new Vector2(3, 1), new Vector2(1, 2f / 3f));
            upperLayout.facilities.Add(stepUpstairs);
            upperLayout.facilities.Add(Record(leftCabinet, "F06-2F-cabinet-west", new Vector2(2.5f, 4.15f), Vector2.one));
            var terminalItem = Record(terminal, "F06-2F-logs", new Vector2(6, 4.15f), Vector2.one);
            upperLayout.facilities.Add(terminalItem);
            upperLayout.facilities.Add(Record(rightCabinet, "F06-2F-cabinet-east", new Vector2(9.5f, 4.15f), Vector2.one));
            upperLayout.ValidateData();
            AssetDatabase.CreateAsset(upperLayout, UpperPath);

            var upper = MapLayoutFactory.Create(upperLayout, null, (prefab, parent) =>
                (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));
            Undo.RegisterCreatedObjectUndo(upper, "Add F06 mezzanine");
            upper.transform.position = UpperOrigin;
            var upperStair = FindInRoom(upper, stepUpstairs);
            var treads = upperStair.GetComponent<SpriteRenderer>();
            treads.sortingOrder = -10;
            PrefabUtility.RecordPrefabInstancePropertyModifications(treads);
            var terminalObject = FindInRoom(upper, terminalItem);
            terminalObject.name = "LG-02_LogManagement";
            ConfigureLogs(terminalObject, originalLog);

            var lowerStair = (GameObject)PrefabUtility.InstantiatePrefab(stair, facilities);
            Undo.RegisterCreatedObjectUndo(lowerStair, "Place F06 stairs");
            lowerStair.name = "Stairs_Up";
            lowerStair.transform.localPosition = lowerBase;
            var lowerItem = Record(stair, "F06-stair-lower", lowerBase, Vector2.one);
            var placement = Undo.AddComponent<FacilityPlacement>(lowerStair);
            placement.Bind(lower, lowerItem.id, stair, SceneLayoutSync.ObjectId(lowerStair));
            PrefabUtility.RecordPrefabInstancePropertyModifications(lowerStair.transform);

            var link = new GameObject(LinkName);
            Undo.RegisterCreatedObjectUndo(link, "Connect F06 floors");
            var connector = link.AddComponent<WalkableStairPair>();
            var lowerCrossing = Marker("AscendingCrossing", lowerStair.transform, new Vector2(0, 2.5f), 0);
            var upperCrossing = Marker("DescendingCrossing", upperStair.transform, new Vector2(0, .52f), 180);
            var lowerLanding = Marker("GroundFloorLanding", lowerStair.transform, new Vector2(0, -.56f), 0);
            var upperLanding = Marker("UpperFloorLanding", upperStair.transform, new Vector2(0, 3.45f), 0);
            Stopper(lowerStair.transform, 2.97f);
            Stopper(upperStair.transform, .11f);
            var settings = new SerializedObject(connector);
            Set(settings, "player", player.GetComponent<Rigidbody2D>());
            Set(settings, "playerCamera", camera);
            Set(settings, "journal", journal);
            Set(settings, "interactionBlocker", blocker);
            Set(settings, "lowerCrossing", lowerCrossing);
            Set(settings, "upperCrossing", upperCrossing);
            Set(settings, "lowerLanding", lowerLanding);
            Set(settings, "upperLanding", upperLanding);
            settings.ApplyModifiedPropertiesWithoutUndo();

            Physics2D.SyncTransforms();
            Require(IsClear(lowerLanding.position + new Vector3(0, .14f), new Vector2(.65f, .28f)) &&
                IsClear(upperLanding.position + new Vector3(0, .14f), new Vector2(.65f, .28f)), "Invalid stair landing.");
            Require(Snapshot(room, lowerStair.transform) == before, "A pre-existing F06 object was modified.");
            VerifyCrossings();
            Undo.RecordObject(lower, "Add F06 stair layout record");
            lower.facilities.Add(lowerItem);
            lower.ValidateData();
            EditorUtility.SetDirty(lower);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssetIfDirty(lower);
            AssetDatabase.SaveAssetIfDirty(upperLayout);
            Require(EditorSceneManager.SaveScene(scene), "Could not save F06 stair connection.");
            Physics2D.SyncTransforms();
            Debug.Log("F06_SECOND_FLOOR_INSTALLED");
        }

        private static Scene OpenScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
            {
                Require(!Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.isDirty),
                    "Open RightWalkDemo before installing so other unsaved scenes stay open.");
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            SceneManager.SetActiveScene(scene);
            return scene;
        }

        private static T[] FindInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        private static bool IsClear(Vector2 center, Vector2 size) =>
            Physics2D.OverlapBoxAll(center, size, 0).All(c => c.isTrigger);

        private static void CopyTile(MapCell from, MapLayout to, Vector2Int cell) =>
            to.Paint(cell, from.layer, from.tile, from.rotation, from.flipX, from.flipY);

        private static MapFacility Record(GameObject prefab, string id, Vector2 point, Vector2 scale)
        {
            var cell = Vector2Int.FloorToInt(point);
            return new MapFacility { prefab = prefab, id = id, cell = cell, offset = point - (Vector2)cell - Vector2.one / 2, scale = scale };
        }

        private static GameObject FindInRoom(GameObject room, MapFacility facility) =>
            room.GetComponentsInChildren<FacilityPlacement>().Single(p => p.PlacementId == facility.id).gameObject;

        private static void ConfigureLogs(GameObject destination, F06LogTerminal original)
        {
            var source = new SerializedObject(original);
            var terminal = destination.AddComponent<F06LogTerminal>();
            var own = new SerializedObject(terminal);
            foreach (var name in new[] { "powerSource", "journalService", "journalUI" })
                Set(own, name, source.FindProperty(name).objectReferenceValue);
            var renderer = destination.GetComponent<SpriteRenderer>();
            Set(own, "displayRenderer", renderer);
            // Use the existing terminal artwork and the already wired DB-01 power dependency.
            Set(own, "poweredSprite", renderer.sprite);
            Set(own, "unpoweredSprite", source.FindProperty("unpoweredSprite").objectReferenceValue);
            own.FindProperty("chapterId").stringValue = "F06";
            own.FindProperty("displayName").stringValue = "LG-02 日志管理终端";
            own.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(SerializedObject target, string name, Object value) =>
            target.FindProperty(name).objectReferenceValue = value;

        private static Transform Marker(string name, Transform parent, Vector2 local, float rotation)
        {
            var marker = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(marker.gameObject, "Add stair marker");
            marker.SetParent(parent, false);
            marker.localPosition = local;
            marker.localRotation = Quaternion.Euler(0, 0, rotation);
            return marker;
        }

        private static void Stopper(Transform stair, float y)
        {
            var guard = Marker("EndGuard", stair, Vector2.up * y, 0);
            guard.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(1.95f, .12f);
        }

        private static string Snapshot(MapLayoutRoot room, Transform exclude = null) =>
            string.Join("\n", room.GetComponentsInChildren<Component>(true)
                .Where(c => c != null && (exclude == null || !c.transform.IsChildOf(exclude)))
                .Select(c => GlobalObjectId.GetGlobalObjectIdSlow(c) + " " + SnapshotComponent(c)));

        private static string SnapshotComponent(Component component)
        {
            if (component is not Transform t) return EditorJsonUtility.ToJson(component);
            return string.Join(" ", t.name, t.gameObject.activeSelf, GlobalObjectId.GetGlobalObjectIdSlow(t.parent),
                t.GetSiblingIndex(), t.localPosition.ToString("F6"), t.localRotation.ToString("F6"), t.localScale.ToString("F6"));
        }

        private static void Backup(Scene scene, string snapshot)
        {
            string directory = Path.GetFullPath("../design/recovery/" +
                DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_F06_stair_install");
            Directory.CreateDirectory(directory);
            foreach (string path in new[] { ScenePath, FirstPath, Root + "/Maps/Station/WhiteCapeStation.asset",
                         Root + "/Prefabs/Station/F06.prefab", Root + "/Prefabs/Station/WhiteCapeStation.prefab" })
                foreach (string suffix in new[] { "", ".meta" })
                    File.Copy(path + suffix, Path.Combine(directory, Path.GetFileName(path) + suffix));
            File.WriteAllText(Path.Combine(directory, "F06_scene_before.txt"),
                "Scene: " + scene.path + "\nDirty: " + scene.isDirty + "\n" + snapshot);
            if (scene.isDirty)
            {
                string temporary = "Assets/__F06SceneSnapshot_" + Guid.NewGuid().ToString("N") + ".scene";
                try
                {
                    Require(EditorSceneManager.SaveScene(scene, temporary, true), "Could not copy the current unsaved scene.");
                    File.Copy(temporary, Path.Combine(directory, "RightWalkDemo_unsaved_snapshot.scene"));
                    Debug.Log("F06_UNSAVED_SCENE_BACKUP " + directory);
                }
                finally
                {
                    if (File.Exists(temporary))
                    {
                        AssetDatabase.ImportAsset(temporary, ImportAssetOptions.ForceSynchronousImport);
                        AssetDatabase.DeleteAsset(temporary);
                    }
                }
            }
        }

        private static void VerifyCrossings()
        {
            Require(WalkableStairPair.CrossesStep(new Vector2(0, -2), new Vector2(.5f, 1), .65f), "Fast forward crossing failed.");
            Require(!WalkableStairPair.CrossesStep(new Vector2(0, -.1f), new Vector2(0, -1), .65f), "Retreat triggered stairs.");
            Require(!WalkableStairPair.CrossesStep(new Vector2(1.1f, -1), new Vector2(1, 1), .65f), "Outside lane triggered stairs.");
            Require(!WalkableStairPair.CrossesStep(new Vector2(0, 1), new Vector2(0, -1), .65f), "Wrong direction triggered stairs.");
        }

        private static void Require(bool valid, string error)
        {
            if (!valid) throw new InvalidOperationException(error);
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Unity asset missing", path);

        private static GameObject BuildStairPrefab()
        {
            var texture = new Texture2D(64, 96, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[64 * 96];
                for (int y = 0; y < 96; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        if (x < 2 || x >= 62 || y < 1 || y >= 95) continue;
                        var color = new Color32(37, 50, 52, 255);
                        if (x < 7 || x >= 57)
                            color = x == 3 || x == 58 ? new Color32(112, 121, 116, 255) : new Color32(24, 37, 40, 255);
                        else if (y % 12 >= 8) color = new Color32(59, 74, 73, 255);
                        else if (y % 12 == 7) color = new Color32(112, 123, 116, 255);
                        if (y is >= 4 and <= 6 && x is >= 12 and <= 51) color = new Color32(117, 96, 46, 255);
                        pixels[y * 64 + x] = color;
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                WriteSprite(StairSprite, texture, new Vector2(.5f, 0));
            }
            finally { Object.DestroyImmediate(texture); }

            var obj = new GameObject("StairFlight");
            try
            {
                var renderer = obj.AddComponent<SpriteRenderer>();
                renderer.sprite = Load<Sprite>(StairSprite);
                renderer.sortingOrder = -10;
                foreach (float x in new[] { -.91f, .91f })
                {
                    var collider = obj.AddComponent<BoxCollider2D>();
                    collider.offset = new Vector2(x, 1.5f);
                    collider.size = new Vector2(.16f, 2.9f);
                }
                return PrefabUtility.SaveAsPrefabAsset(obj, StairPrefab);
            }
            finally { Object.DestroyImmediate(obj); }
        }

        private static void ImportDecor()
        {
            string sourceFolder = "../design/f06_decor_preview/";
            Directory.CreateDirectory(DecorFolder);
            Directory.CreateDirectory(DecorPrefabs);
            AssetDatabase.Refresh();
            ImportDecorOne(sourceFolder + "F06_碎石_样图.png", "LooseRubble", 24, 16);
            ImportDecorOne(sourceFolder + "F06_坍塌板块_样图.png", "CollapsedConcrete", 48, 32);
            ImportDecorOne(sourceFolder + "F06_断管_样图.png", "BrokenPipe", 48, 24);
        }

        private static void ImportDecorOne(string source, string name, int width, int height)
        {
            var sourceTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Require(ImageConversion.LoadImage(sourceTexture, File.ReadAllBytes(source)), "Could not read " + source);
                Color32[] raw = sourceTexture.GetPixels32();
                int minX = sourceTexture.width, minY = sourceTexture.height, maxX = -1, maxY = -1;
                for (int y = 0; y < sourceTexture.height; y++)
                    for (int x = 0; x < sourceTexture.width; x++)
                    {
                        if (raw[y * sourceTexture.width + x].a < 220) continue;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                    }
                Require(maxX >= minX && maxY >= minY, "No dense silhouette in " + source);
                int inputWidth = maxX - minX + 1, inputHeight = maxY - minY + 1;
                float scale = Mathf.Min((width - 2f) / inputWidth, (height - 2f) / inputHeight);
                int fitWidth = Mathf.Max(1, Mathf.RoundToInt(inputWidth * scale));
                int fitHeight = Mathf.Max(1, Mathf.RoundToInt(inputHeight * scale));
                var result = new Color32[width * height];
                for (int y = 0; y < fitHeight; y++)
                    for (int x = 0; x < fitWidth; x++)
                    {
                        int sx = minX + Mathf.FloorToInt((x + .5f) * inputWidth / fitWidth);
                        int sy = minY + Mathf.FloorToInt((y + .5f) * inputHeight / fitHeight);
                        Color32 p = raw[sy * sourceTexture.width + sx];
                        if (p.a < 220) continue;
                        p.a = 255;
                        result[(y + 1) * width + x + (width - fitWidth) / 2] = p;
                    }
                output.SetPixels32(result);
                output.Apply();
                string path = DecorFolder + "/" + name + ".png";
                WriteSprite(path, output, new Vector2(.5f, 0));
                var obj = new GameObject(name);
                try
                {
                    var renderer = obj.AddComponent<SpriteRenderer>();
                    renderer.sprite = Load<Sprite>(path);
                    renderer.sortingOrder = -11;
                    PrefabUtility.SaveAsPrefabAsset(obj, DecorPrefabs + "/" + name + ".prefab");
                }
                finally { Object.DestroyImmediate(obj); }
            }
            finally
            {
                Object.DestroyImmediate(sourceTexture);
                Object.DestroyImmediate(output);
            }
        }

        private static void WriteSprite(string path, Texture2D texture, Vector2 pivot)
        {
            Require(!File.Exists(path), "Asset already exists: " + path);
            File.WriteAllBytes(path, texture.EncodeToPNG());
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
            settings.spritePivot = pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }
}
