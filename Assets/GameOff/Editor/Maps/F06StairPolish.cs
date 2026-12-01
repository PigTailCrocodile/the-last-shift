using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class F06StairPolish
    {
        private const string ScenePath = "Assets/GameOff/Scenes/RightWalkDemo.scene";
        private const string Art = "Assets/GameOff/Art/F06/";
        private const string Assets = "Assets/GameOff/Prefabs/F06Equipment/After/";
        private const string DecorId = "F06-ambient-";

        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved RightWalkDemo scene in Edit Mode before applying.");
            var rooms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MapLayoutRoot>(true)).ToArray();
            var lower = rooms.Single(r => r.layout != null && r.layout.roomId == "F06");
            var upper = rooms.Single(r => r.layout != null && r.layout.roomId == "F06_2F");
            if (new[] { lower, upper }.Any(r => r.layout.facilities.Any(f => f.id.StartsWith(DecorId, StringComparison.Ordinal))))
                throw new InvalidOperationException("The F06 decoration pass is already installed.");
            var upperStair = upper.GetComponentsInChildren<FacilityPlacement>().Single(p => p.PlacementId == "F06-stair-upper");
            var stairPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Assets + "StairFlight.prefab");
            var rubble = LoadDecor("LooseRubble");
            var slab = LoadDecor("CollapsedConcrete");
            var pipe = LoadDecor("BrokenPipe");
            var before = new[] { lower, upper }.ToDictionary(r => r, r => r.transform.Find("Facilities")
                .Cast<Transform>().ToDictionary(t => t, t => (t.localPosition, t.localRotation, t.localScale)));

            Physics2D.SyncTransforms();
            var random = new System.Random(2206);
            var placements = new List<Placement>();
            Reserve(placements, random, lower, rubble, Pockets(1.9f, 9.7f, 11.5f, 13.2f, 14.8f));
            Reserve(placements, random, lower, slab, Pockets(2.7f, 2.2f, 3.2f, 3.9f));
            Reserve(placements, random, lower, pipe, new[] { new Vector2(12.9f, 2.1f), new Vector2(14.4f, 2f), new Vector2(16f, 2.15f) });
            Reserve(placements, random, lower, rubble, Pockets(21.85f, 2.5f, 3.5f, 4.2f, 5f));
            Reserve(placements, random, lower, slab, Pockets(21.75f, 12.2f, 13.55f, 14.75f, 15.7f));
            Reserve(placements, random, upper, rubble, Pockets(8.8f, 1.5f, 1.8f, 2.15f));
            Reserve(placements, random, upper, pipe, Pockets(10.1f, 1.55f, 1.85f, 2.15f));
            if (placements.Count < 5) throw new InvalidOperationException("Not enough safe decoration positions in the current rooms.");

            foreach (var prefab in new[] { rubble, slab, pipe, stairPrefab })
                MarkGroundVisual(prefab);
            UpdateStairArt(upperStair.GetComponent<SpriteRenderer>());
            foreach (var p in placements)
            {
                var instance = SceneFacilityPlacement.Place(p.Room, p.Prefab, p.Local, 0, Vector2.one);
                instance.name = p.Id;
                var marker = instance.GetComponent<FacilityPlacement>();
                marker.Bind(p.Room.layout, p.Id, p.Prefab, SceneLayoutSync.ObjectId(instance));
                PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                var cell = Vector2Int.FloorToInt(p.Local);
                Undo.RecordObject(p.Room.layout, "Add F06 ambient decoration");
                p.Room.layout.facilities.Add(new MapFacility
                {
                    id = p.Id, prefab = p.Prefab, cell = cell, offset = p.Local - (Vector2)cell - Vector2.one / 2
                });
                EditorUtility.SetDirty(p.Room.layout);
            }
            foreach (var room in before.Keys)
            {
                foreach (var item in before[room])
                    if (item.Key == null || (item.Key.localPosition, item.Key.localRotation, item.Key.localScale) != item.Value)
                        throw new InvalidOperationException("An existing facility moved during decoration placement.");
                room.layout.ValidateData();
                AssetDatabase.SaveAssetIfDirty(room.layout);
            }
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save F06 edits.");
            Debug.Log("F06_POLISH_APPLIED " + string.Join(", ", placements.Select(p =>
                p.Room.layout.roomId + "/" + p.Prefab.name + "@" + p.Local.ToString("F2"))));
        }

        private sealed class Placement
        {
            public MapLayoutRoot Room;
            public GameObject Prefab;
            public Vector2 Local;
            public Bounds WorldBounds;
            public string Id;
        }

        private static GameObject LoadDecor(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(Assets + "Decor/" + name + ".prefab");

        private static Vector2[] Pockets(float x, params float[] ys) => ys.Select(y => new Vector2(x, y)).ToArray();

        private static void Reserve(List<Placement> planned, System.Random random, MapLayoutRoot room, GameObject prefab, Vector2[] pockets)
        {
            var spriteBounds = prefab.GetComponent<SpriteRenderer>().sprite.bounds;
            var existing = room.transform.Find("Facilities").GetComponentsInChildren<SpriteRenderer>().Where(s => s.enabled).ToArray();
            foreach (Vector2 candidate in pockets.OrderBy(_ => random.Next()))
            {
                Vector2 local = SceneFacilityPlacement.Snap(candidate, room.layout.cellSize, FacilitySnap.Pixel);
                var bounds = new Bounds(room.transform.TransformPoint(local + (Vector2)spriteBounds.center), spriteBounds.size);
                bounds.Expand(new Vector3(.22f, .22f, 0));
                if (existing.Any(s => s.bounds.Intersects(bounds)) || planned.Any(p => p.WorldBounds.Intersects(bounds)))
                    continue;
                if (Physics2D.OverlapBoxAll(bounds.center, bounds.size, 0).Any(c => !c.isTrigger))
                    continue;
                var id = DecorId + prefab.name + "-" + (planned.Count + 1).ToString("00");
                planned.Add(new Placement { Room = room, Prefab = prefab, Local = local, WorldBounds = bounds, Id = id });
                break;
            }
        }

        private static void MarkGroundVisual(GameObject prefab)
        {
            if (prefab.TryGetComponent<GroundMapVisual>(out _)) return;
            string path = AssetDatabase.GetAssetPath(prefab);
            var editable = PrefabUtility.LoadPrefabContents(path);
            try
            {
                editable.AddComponent<GroundMapVisual>();
                PrefabUtility.SaveAsPrefabAsset(editable, path, out bool success);
                if (!success) throw new IOException("Could not update prefab: " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(editable); }
        }

        private static void UpdateStairArt(SpriteRenderer upstairs)
        {
            const string lowerPath = Art + "StairFlight.png";
            const string upperPath = Art + "StairFlightUpper.png";
            WriteStair(lowerPath, true);
            WriteStair(upperPath, false);
            Undo.RecordObject(upstairs, "Match the upstairs stair treads");
            upstairs.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(upperPath);
            PrefabUtility.RecordPrefabInstancePropertyModifications(upstairs);
        }

        private static void WriteStair(string path, bool lower)
        {
            int height = lower ? 128 : 96;
            var texture = new Texture2D(64, height, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[64 * height];
                int[] edges = { 5, 20, 34, 47, 59, 70, 80, 89, 96 };
                for (int y = 0; y < height; y++)
                {
                    int tread = Array.FindIndex(edges, edge => edge > y);
                    for (int x = 0; x < 64; x++)
                    {
                        Color32 color = y < 5 ? FootShadow(x, y) :
                            y < 96 ? TreadColor(x, y, edges, tread, lower) : UpperOpening(x, y);
                        pixels[y * 64 + x] = color;
                    }
                }
                texture.SetPixels32(pixels);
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
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(.5f, 0);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Color32 FootShadow(int x, int y) => x >= 3 - y / 2 && x < 61 + y / 2
            ? new Color32(11, 23, 24, (byte)(30 + y * 16)) : default;

        private static Color32 TreadColor(int x, int y, int[] edges, int tread, bool lower)
        {
            int inset = 3 + (y - 5) / 24;
            int side = Math.Min(x, 63 - x);
            if (side < inset - 2) return default;
            if (side < inset) return new Color32(12, 23, 24, 140);
            int age = lower ? tread : 9 - tread;
            int start = edges[tread - 1], end = edges[tread];
            if (side == inset) return new Color32(21, 34, 35, 255);
            if (side <= inset + 3)
                return side == inset + 1 || y == start ? new Color32(99, 115, 111, 255) : new Color32(46, 61, 61, 255);
            if (side == inset + 4) return new Color32(25, 38, 39, 255);
            if (tread == 1 && y == start + 2 && side > 12 && (x / 4) % 2 == 0)
                return new Color32(125, 103, 55, 255);
            if (y == end - 1)
                return new Color32((byte)(114 - age * 4), (byte)(125 - age * 4), (byte)(118 - age * 4), 255);
            if (y < start + 3) return new Color32((byte)(32 - age), (byte)(44 - age), (byte)(44 - age), 255);
            if ((tread == 3 && x >= 11 && x <= 17 && y == start + 4) ||
                (tread == 6 && x >= 46 && x <= 50 && y == end - 2))
                return new Color32(97, 69, 51, 255);
            return new Color32((byte)(65 - age * 3), (byte)(79 - age * 3), (byte)(76 - age * 3), 255);
        }

        private static Color32 UpperOpening(int x, int y)
        {
            if (x < 6 || x > 57) return default;
            if (y <= 104)
            {
                if (y == 96) return new Color32(68, 83, 80, 255);
                return new Color32(43, 58, 57, 255);
            }
            if (x < 12 || x > 51 || y == 123 || y == 124)
                return new Color32(81, 100, 94, 255);
            if (y >= 125) return new Color32(27, 42, 42, 255);
            return new Color32(15, 27, 29, 255);
        }
    }
}
