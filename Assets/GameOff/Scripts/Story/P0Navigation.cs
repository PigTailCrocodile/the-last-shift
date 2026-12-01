using System.Collections.Generic;
using System.Linq;
using GameOff;
using GameOff.Maps;
using Shift.F06;
using SHIFT.Journal;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Shift.Investigation
{
    internal sealed class P0Navigation
    {
        private readonly MapLayoutRoot[] rooms;
        private readonly Dictionary<Vector2Int, List<MapLayoutRoot>> floor = new();

        internal P0Navigation()
        {
            rooms = Object.FindObjectsOfType<MapLayoutRoot>().Where(root => root.layout != null).ToArray();
            foreach (var root in rooms.Where(r => r.layout.roomId != "F06_2F"))
            {
                var tiles = root.transform.Find("Floor")?.GetComponent<Tilemap>();
                var wall = root.transform.Find("Walls")?.GetComponent<Tilemap>();
                if (tiles == null) continue;
                foreach (var cell in tiles.cellBounds.allPositionsWithin)
                {
                    if (!tiles.HasTile(cell)) continue;
                    var point = tiles.GetCellCenterWorld(cell);
                    if (wall != null && wall.HasTile(wall.WorldToCell(point))) continue;
                    var stamp = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
                    if (!floor.TryGetValue(stamp, out var owners)) floor.Add(stamp, owners = new List<MapLayoutRoot>(1));
                    owners.Add(root);
                }
            }
        }

        internal bool IsInTarget(P0Story.Quest quest, PlayerMoveRight player)
        {
            if (quest == null || player == null) return false;
            Vector2 point = PositionOf(player);
            return rooms.Any(root => InArea(quest, root, point));
        }

        private static Vector2 PositionOf(PlayerMoveRight player) =>
            player.GetComponent<PlayerShiftState>()?.InteractionPosition ?? (Vector2)player.transform.position;

        private static bool Inside(MapLayoutRoot root, Vector2 world)
        {
            Vector2 point = root.transform.InverseTransformPoint(world);
            Vector2 size = Vector2.Scale(root.layout.size, root.layout.cellSize);
            return new Rect(Vector2.zero, size).Contains(point);
        }

        private static bool InArea(P0Story.Quest quest, MapLayoutRoot root, Vector2 world) =>
            quest != null && root.layout.roomId == quest.room && Inside(root, world) &&
            (quest.min == quest.max || new Rect(quest.min, quest.max - quest.min).Contains(
                (Vector2)root.transform.InverseTransformPoint(world)));

        internal void Draw(RectTransform panel, JournalUIController view, PlayerMoveRight player, P0Story.Quest quest)
        {
            if (floor.Count == 0) return;
            var lower = new Vector2Int(floor.Keys.Min(p => p.x) - 4, floor.Keys.Min(p => p.y) - 4);
            var upper = new Vector2Int(floor.Keys.Max(p => p.x) + 5, floor.Keys.Max(p => p.y) + 5);
            var size = upper - lower;
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = Enumerable.Repeat((Color32)new Color32(22, 34, 38, 255), size.x * size.y).ToArray();
            foreach (var cell in floor)
            {
                Vector2 center = (Vector2)cell.Key + Vector2.one * .5f;
                bool target = cell.Value.Any(root => InArea(quest, root, center) ||
                    quest?.room == "F06_2F" && root.layout.roomId == "F06");
                Vector2Int offset = cell.Key - lower;
                pixels[offset.y * size.x + offset.x] = target ? new Color32(135, 113, 63, 255) : new Color32(56, 79, 80, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var bounds = P0Panel.Rect(panel, "Map bounds", .02f, .14f, .98f, .98f);
            var graphic = F06ProgrammingStyle.Rect(bounds, "Playable floors");
            var align = graphic.gameObject.AddComponent<AspectRatioFitter>();
            align.aspectRatio = (float)size.x / size.y;
            align.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            graphic.gameObject.AddComponent<RawImage>().texture = texture;
            graphic.gameObject.AddComponent<P0MapTexture>().Texture = texture;
            Vector2 Project(Vector2 world) => new Vector2((world.x - lower.x) / size.x, (world.y - lower.y) / size.y);
            foreach (var room in rooms.Where(r => r.layout.roomId != "F06_2F"))
            {
                Vector2 point = (Vector2)room.transform.position + Vector2.Scale(room.layout.size, room.layout.cellSize) * .5f;
                var cells = floor.Where(cell => cell.Value.Contains(room))
                    .Select(cell => (Vector2)cell.Key + Vector2.one * .5f).ToArray();
                if (cells.Length > 0) point = cells.OrderBy(cell => (cell - point).sqrMagnitude).First();
                Vector2 anchor = Project(point);
                var text = P0Panel.Text(graphic, view.WorkspaceFont, room.layout.roomId, anchor.x - .055f, anchor.y - .048f,
                    anchor.x + .055f, anchor.y + .048f, 17);
                text.alignment = TMPro.TextAlignmentOptions.Center;
            }
            if (player != null)
            {
                Vector2 location = PositionOf(player);
                if (rooms.Any(r => r.layout.roomId == "F06_2F" && Inside(r, location)))
                {
                    var room = rooms.FirstOrDefault(r => r.layout.roomId == "F06");
                    if (room != null) location = (Vector2)room.transform.position + new Vector2(12f, 6f);
                }
                var point = Project(location);
                F06ProgrammingStyle.Image(P0Panel.Rect(graphic, "Player position", point.x - .007f, point.y - .012f,
                    point.x + .007f, point.y + .012f), new Color32(185, 244, 218, 255));
            }
            P0Panel.Text(panel, view.WorkspaceFont, "金色  目标区域     青白  所在位置", .03f, .025f, .7f, .125f, 20);
            P0Panel.Button(panel, view.WorkspaceFont, "关闭地图", .77f, .02f, .98f, .12f, view.Close);
        }
    }

    internal sealed class P0MapTexture : MonoBehaviour
    {
        internal Texture2D Texture { get; set; }
        private void OnDestroy() { if (Texture != null) Destroy(Texture); }
    }
}
