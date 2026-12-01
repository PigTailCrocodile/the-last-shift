using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using GameOff.Tiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    // One-time authored composition. Everyday edits belong in the existing Map Editor.
    // Import/rebake is separate from layout application so replacing art never resets placements.
    public static class F06AftermathDesigner
    {
        const string Art = "Assets/GameOff/Art/F06/灾后";
        const string CompositeArt = "Assets/GameOff/Art/F06/AssembledAftermathWalls";
        const string Tiles = StationLayoutBuilder.Root + "/Tiles/F06Aftermath";
        static string Report => Path.GetFullPath("../design/station_layouts/F06_redesign");
        static StationTileLibrary Library => AssetDatabase.LoadAssetAtPath<StationTileLibrary>(StationLayoutBuilder.LibraryPath);
        static StationDefinition Station => AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
        static string FloorKey(string stem) => "Floor_F06_Post_" + (stem == "完好" ? "Base" : stem);
        static string WallKey(int column) => "Wall_F06_Post_C" + column.ToString("D2");

        public static string ImportArt()
        {
            Directory.CreateDirectory(Tiles);
            Directory.CreateDirectory(CompositeArt);
            Directory.CreateDirectory(Report);
            AssetDatabase.Refresh();
            var library = Library;
            foreach (string path in Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories)) ImportSprite(path.Replace('\\', '/'));
            string[] floors = Directory.GetFiles(Art + "/floor", "*.png").OrderBy(p => p).ToArray();
            foreach (string path in floors)
                Register(library, FloorKey(Path.GetFileNameWithoutExtension(path)), ImportSprite(path.Replace('\\', '/')), false);

            // Each original wall column has an upper and lower 32px slice. Assemble
            // them vertically; never stretch a single slice into a complete facade.
            // The extra top slice supplies the existing 2.5D wall cap geometry.
            var cap = ReadPng(Art + "/floor/完好.png");
            try
            {
                for (int column = 1; column <= 9; column++)
                {
                    var upper = ReadPng(Art + "/wall/r01c" + column.ToString("D2") + ".png");
                    var lower = ReadPng(Art + "/wall/r02c" + column.ToString("D2") + ".png");
                    var composite = new Texture2D(32, 96, TextureFormat.RGBA32, false);
                    try
                    {
                        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                        {
                            composite.SetPixel(x, y, lower.GetPixel(x, y));
                            composite.SetPixel(x, y + 32, upper.GetPixel(x, y));
                            Color top = cap.GetPixel(x, y) * .72f; top.a = 1;
                            composite.SetPixel(x, y + 64, top);
                        }
                        composite.Apply();
                        string path = CompositeArt + "/Column" + column.ToString("D2") + ".png";
                        File.WriteAllBytes(path, composite.EncodeToPNG());
                        Register(library, WallKey(column), ImportSprite(path), true);
                    }
                    finally { Object.DestroyImmediate(upper); Object.DestroyImmediate(lower); Object.DestroyImmediate(composite); }
                }
                // A quiet field for long side/front walls. Repeating the cracked
                // second column all around the room produces a distracting zigzag.
                var plainUpper = ReadPng(Art + "/wall/r01c02.png");
                var plainLower = ReadPng(Art + "/wall/r02c05.png");
                var plain = new Texture2D(32, 96, TextureFormat.RGBA32, false);
                try
                {
                    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                    {
                        plain.SetPixel(x,y,plainLower.GetPixel(x,y));
                        plain.SetPixel(x,y+32,plainUpper.GetPixel(x,y));
                        Color top=cap.GetPixel(x,y)*.72f;top.a=1;plain.SetPixel(x,y+64,top);
                    }
                    plain.Apply();string path=CompositeArt+"/Plain.png";
                    File.WriteAllBytes(path,plain.EncodeToPNG());
                    Register(library,"Wall_F06_Post_Plain",ImportSprite(path),true);
                }
                finally { Object.DestroyImmediate(plainUpper);Object.DestroyImmediate(plainLower);Object.DestroyImmediate(plain); }
            }
            finally { Object.DestroyImmediate(cap); }
            var palette = AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset");
            foreach (var style in library.styles.Where(s => s.key.Contains("F06_Post_")))
                if (!palette.tiles.Contains(style.tile)) palette.tiles.Add(style.tile);
            EditorUtility.SetDirty(palette); EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
            File.WriteAllText(Report + "/素材清单.txt", string.Join("\n", Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories).OrderBy(p => p)));
            return "Imported " + floors.Length + " floor tiles and 18 wall slices; registered 9 assembled wall columns and 1 quiet wall. No pre-accident art used.";
        }

        static Texture2D ReadPng(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(texture); throw new Exception("Invalid PNG: " + path); }
            if (texture.width != 32 || texture.height != 32) { Object.DestroyImmediate(texture); throw new Exception("Expected 32px source: " + path); }
            return texture;
        }

        static Sprite ImportSprite(string path)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32; importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None; importer.alphaIsTransparency = true;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center; settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void Register(StationTileLibrary library, string key, Sprite source, bool wall)
        {
            var style = library.styles.Find(s => s.key == key);
            if (style == null)
            {
                Tile tile = wall ? (Tile)ScriptableObject.CreateInstance<RuinedWallTile>() : ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, Tiles + "/" + key + ".asset");
                style = new StationTileStyle { key = key, tile = tile, wall = wall };
                library.styles.Add(style);
            }
            style.source = source; style.tint = wall ? new Color(.82f, .90f, .95f, 1) : Color.white;
        }

        // Small batches keep the local editor command responsive during texture imports.
        public static void BakeArtBatch(int firstWall, int count, bool floors)
        {
            var temporary = ScriptableObject.CreateInstance<StationTileLibrary>();
            temporary.styles = Library.styles.Where(s => floors ? s.key.StartsWith("Floor_F06_Post_") :
                Enumerable.Range(firstWall, count).Any(c => s.key == WallKey(c))).ToList();
            try { StationSkinEditor.Apply(temporary); }
            finally { Object.DestroyImmediate(temporary); }
        }

        public static void BakeQuietWall()
        {
            var temporary=ScriptableObject.CreateInstance<StationTileLibrary>();
            temporary.styles.Add(Library.styles.Single(s=>s.key=="Wall_F06_Post_Plain"));
            try{StationSkinEditor.Apply(temporary);}finally{Object.DestroyImmediate(temporary);}
        }

        public static void ApplyAuthoredLayout()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Exit Play mode first");
            var part = Station.parts.Single(p => p.id == "F06"); var layout = part.layout;
            if(F06FacilityDesigner.IsRebuilt(layout))throw new Exception("F06 now uses the new reservoir facilities. Edit its saved layout; this legacy initializer will not restore removed equipment.");
            Directory.CreateDirectory(Report);
            if (!File.Exists(Report + "/F06_before.json")) File.WriteAllText(Report + "/F06_before.json", MapLayoutJson.Export(layout));
            string oldPreview = Path.GetFullPath("../design/station_layouts/previews/F06.png");
            if (File.Exists(oldPreview) && !File.Exists(Report + "/F06_before.png")) File.Copy(oldPreview, Report + "/F06_before.png");
            Undo.RecordObject(layout, "Redesign F06 aftermath"); Undo.RecordObject(Station, "Describe F06 aftermath");
            var wallPositions = layout.tiles.Where(c => c.layer == MapLayer.Walls).Select(c => c.position).ToArray();
            layout.tiles.Clear();
            for (int x = 0; x < layout.size.x; x++) for (int y = 0; y < layout.size.y; y++) Paint(layout, x, y, "完好");
            // Quiet worn border; the central two/three-cell route is kept free of clutter.
            string[] mild = { "r03c01", "r05c02", "r06c12", "r07c01", "r08c01", "r09c17", "r10c11", "r11c02", "r12c12" };
            for (int x = 1; x <= 22; x++)
            {
                Paint(layout, x, 16, mild[(x * 5) % mild.Length]);
                Paint(layout, x, 2, mild[(x * 7) % mild.Length]);
            }
            for (int y = 3; y <= 15; y++)
            { if (y < 5 || y > 7) Paint(layout, 1, y, mild[y % mild.Length]); if (y < 9 || y > 11) Paint(layout, 22, y, mild[(y + 3) % mild.Length]); }
            // One continuous 12-cell trench; the requested broken triple stays adjacent.
            string[] trench = { "r04c06", "r04c03", "r04c04", "r04c05", "r04c06", "r04c06", "r04c03", "r04c06", "r04c06", "r04c03", "r04c06", "r04c06" };
            for (int i = 0; i < trench.Length; i++) Paint(layout, 3 + i, 10, trench[i]);
            // Continuous caution line separates the pump bay from the central route.
            string[] line = { "r08c05", "r08c06", "r08c07", "r08c08", "r08c09", "r08c10" };
            for (int i = 0; i < 12; i++) Paint(layout, 3 + i, 9, line[i % 6]);
            Paint(layout, 5, 11, "r07c03"); Paint(layout, 6, 11, "r07c04");
            // Individual service covers have closed borders: do not misread their names
            // as four quarters of one large cover. Place sparingly beside work bays.
            Paint(layout, 3, 13, "r05c16"); Paint(layout, 14, 14, "r06c17");
            Paint(layout, 3, 3, "r09c06"); Paint(layout, 20, 4, "r11c13");
            var wear = new Dictionary<Vector2Int, string> {
                {new Vector2Int(4,14),"r05c13"}, {new Vector2Int(4,15),"r07c11"},
                {new Vector2Int(8,12),"r07c07"}, {new Vector2Int(8,13),"r06c05"},
                {new Vector2Int(9,13),"r06c06"}, {new Vector2Int(14,12),"r05c09"},
                {new Vector2Int(15,15),"r09c01"}, {new Vector2Int(19,15),"r10c16"},
                {new Vector2Int(20,12),"r12c08"}, {new Vector2Int(21,12),"r07c18"},
                {new Vector2Int(2,4),"r03c14"}, {new Vector2Int(4,3),"r10c03"},
                {new Vector2Int(16,4),"r11c05"}, {new Vector2Int(20,3),"r11c12"},
                {new Vector2Int(21,4),"r12c01"}, {new Vector2Int(2,12),"r09c04"}
            };
            foreach (var item in wear) Paint(layout, item.Key.x, item.Key.y, item.Value);
            // 6-7-8 are kept adjacent twice: connected wall services and lower panels.
            int[] north = {2,1,2,3,4,2,5,6,7,8,2,3,2,2,9,2,1,4,2,6,7,8,2,2};
            foreach (var position in wallPositions)
                layout.Paint(position, MapLayer.Walls, Shared(position.y == 17 ? WallKey(north[position.x]) : "Wall_F06_Post_Plain"), 0, false, false);
            Move(layout, "F06-E01", 6, 11); Move(layout, "F06-E02", 11, 11); Move(layout, "F06-E04", 14, 11);
            Move(layout, "F06-E03", 5, 3); Move(layout, "F06-E05A", 15, 3); Move(layout, "F06-E05B", 18, 3);
            Move(layout, "BG-E01", 17, 13); Move(layout, "BG-E02", 12, 14); Move(layout, "BG-E03", 21, 13);
            layout.facilities.Single(f => f.prefab.GetComponent<FacilityAssetInfo>().facilityId == "BG-E01").offset = new Vector2(0, -.25f);
            part.purpose = "灾后注水设备间：北侧泵组—路径阀—流量反馈，东北为背景设施边界；中部检修通路与连续破损排水沟，南侧供水核对、工具和规程。西接F16、南接K2、东接K1。B04/B11证据位置保留，未实现交互。";
            layout.ValidateData(); EditorUtility.SetDirty(layout); EditorUtility.SetDirty(Station); AssetDatabase.SaveAssets();
        }

        static Tile Shared(string key) => Library.styles.Single(s => s.key == key).tile;
        static void Paint(MapLayout layout, int x, int y, string stem) => layout.Paint(new Vector2Int(x, y), MapLayer.Floor, Shared(FloorKey(stem)), 0, false, false);
        static void Move(MapLayout layout, string id, int x, int y)
        {
            var item = layout.facilities.Single(f => f.prefab.GetComponent<FacilityAssetInfo>().facilityId == id);
            item.cell = new Vector2Int(x, y); item.offset = Vector2.zero; item.rotation = 0; item.scale = Vector2.one;
        }

        public static void RefreshSceneAndValidate()
        {
            StationLayoutBuilder.RebuildOutputs();
            // Replace only the F06 instance: leave the player's spawn, camera, HUD,
            // other scene rooms and the assembly's fade settings exactly as edited.
            foreach (var station in Object.FindObjectsOfType<StationAssemblyRoot>())
            {
                var previous = station.GetComponentsInChildren<MapLayoutRoot>().Single(r => r.layout.roomId == "F06");
                // A connected station prefab receives the freshly saved child data
                // automatically. Do not destroy immutable children of that instance.
                if (!PrefabUtility.IsPartOfPrefabInstance(station.gameObject))
                {
                    var next = MapLayoutFactory.Create(previous.layout, previous.transform.parent,
                        (prefab, parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));
                    next.transform.localPosition = previous.transform.localPosition;
                    next.transform.localRotation = previous.transform.localRotation; next.transform.localScale = previous.transform.localScale;
                    Undo.RegisterCreatedObjectUndo(next, "Refresh F06 aftermath"); Undo.DestroyObjectImmediate(previous.gameObject);
                }
                var actualFloor=station.transform.Find("Map_F06/Floor").GetComponent<Tilemap>();
                Require(actualFloor.GetTile(new Vector3Int(4,10,0))==Shared(FloorKey("r04c03")), "Saved scene has stale F06 geometry");
                station.RefreshWalls(); EditorSceneManager.MarkSceneDirty(station.gameObject.scene);
                EditorSceneManager.SaveScene(station.gameObject.scene);
            }
            Validate(); StationWallValidation.Validate();
        }

        [MenuItem("GameOff/Station/Validate F06 Aftermath Layout")]
        public static void Validate()
        {
            var layout = Station.parts.Single(p => p.id == "F06").layout;
            if(F06FacilityDesigner.IsRebuilt(layout)){F06FacilityDesigner.Validate();return;}
            Require(layout.size == new Vector2Int(24, 18) && layout.facilities.Count == 9, "Room extent or fixture count changed");
            Require(layout.tiles.All(c => AssetDatabase.GetAssetPath(c.tile).StartsWith(Tiles + "/")), "Non-F06 surface in aftermath room");
            var rawSources = Library.styles.Where(s => s.key.StartsWith("Floor_F06_Post_")).ToArray();
            Require(rawSources.Length == 56 && rawSources.All(s => AssetDatabase.GetAssetPath(s.source).StartsWith(Art + "/floor/")), "Floor art source changed");
            var floor = layout.tiles.Where(c => c.layer == MapLayer.Floor).ToDictionary(c => c.position, c => c.tile);
            for (int i = 0; i < 3; i++) Require(floor[new Vector2Int(4 + i, 10)] == Shared(FloorKey("r04c0" + (3 + i))), "Broken drain triple separated");
            for (int x = 3; x <= 14; x++) Require(floor[new Vector2Int(x, 10)].name.Contains("r04c"), "Trench interrupted");
            for (int x = 3; x <= 14; x++) Require(floor[new Vector2Int(x, 9)].name.Contains("r08c"), "Caution line interrupted");
            var walls = new HashSet<Vector2Int>(layout.tiles.Where(c => c.layer == MapLayer.Walls).Select(c => c.position));
            foreach (var cell in layout.tiles.Where(c => c.layer == MapLayer.Walls))
            {
                var tile = (RuinedWallTile)cell.tile;
                Require(tile.family == "station_shared_walls" && tile.colliderType == Tile.ColliderType.Grid && tile.variants.Length == 16, "Wall join/collision configuration");
                Require(tile.variants.All(s => s != null && s.rect.size == new Vector2(32,96) && s.pixelsPerUnit == 32 && Vector2.Distance(s.pivot,new Vector2(16,16))<.01f), "Wall projection dimensions");
            }
            var bounds = layout.facilities.Select(f => MapFacilityGeometry.BoundsOf(f, layout.cellSize)).ToArray();
            for (int i = 0; i < bounds.Length; i++)
            {
                Require(bounds[i].xMin >= 1 && bounds[i].xMax <= 23 && bounds[i].yMin >= 2 && bounds[i].yMax <= 17.05f, "Fixture intrudes into wall");
                for (int j = i + 1; j < bounds.Length; j++) Require(!bounds[i].Overlaps(bounds[j]), "Overlapping fixture visuals");
            }
            var root = MapLayoutFactory.Create(layout);
            try
            {
                Physics2D.SyncTransforms();
                var blocked = new HashSet<Vector2Int>(walls);
                foreach (var collider in root.GetComponentsInChildren<BoxCollider2D>())
                {
                    var area = collider.bounds; area.Expand(new Vector3(.65f, .28f, 0));
                    foreach (var cell in floor.Keys) if (area.Contains(new Vector3(cell.x+.5f,cell.y+.5f,0))) blocked.Add(cell);
                }
                var available = new HashSet<Vector2Int>(floor.Keys.Where(p => !blocked.Contains(p)));
                var reached = new HashSet<Vector2Int>{new Vector2Int(10,0)}; var queue = new Queue<Vector2Int>(reached);
                while(queue.Count>0)
                {
                    var p = queue.Dequeue();
                    foreach(var dir in new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left})
                    {var next=p+dir;if(available.Contains(next)&&reached.Add(next))queue.Enqueue(next);}
                }
                Require(available.SetEquals(reached), "Isolated floor pocket");
                foreach (var door in new[]{new Vector2Int(0,6),new Vector2Int(10,0),new Vector2Int(23,10)})
                    Require(reached.Contains(door), "Door blocked");
                foreach (var fixture in layout.facilities)
                {
                    var foot = new Vector2(fixture.cell.x+.5f+fixture.offset.x,fixture.cell.y+.5f+fixture.offset.y);
                    Require(reached.Any(p=>p.y+.5f<foot.y && Vector2.Distance(new Vector2(p.x+.5f,p.y+.5f),foot)<1.6f), "No front approach: "+fixture.id);
                }
                StationLayoutValidation.Capture(root, Report+"/F06_after.png", new Rect(0,0,24,20), 1152);
                // A nearest-neighbour 3x preview for checking actual pixel geometry.
                StationLayoutValidation.Capture(root, Report+"/F06_native.png", new Rect(0,0,24,20), 768);
                File.WriteAllText(Report+"/validation.txt", "PASS: 56 post-accident floor sources + 18 wall slices reviewed/imported; 9 paired wall columns and 1 quiet wall; unchanged 24x18 extent, 3 doors and 9 fixture IDs; no facility visual overlap; complete drainage/caution strips; every free cell reachable with player clearance, all 9 fixtures approachable; same shared Tile identity, wall family, full-grid collisions, PPU32 and wall pivot(16,16). Reachable room cells="+reached.Count+". Station-wide validation and wall seam/fade checks run separately. Art/placement only; accident gameplay is not implemented.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Require(bool condition, string message) { if (!condition) throw new Exception("F06: " + message); }
    }
}
