using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Maps
{
    // One geometry calculation drives both canvas rendering and picking, using scene units.
    public static class MapFacilityGeometry
    {
        public struct SpritePart
        {
            public Sprite sprite;
            public Matrix4x4 localToMap;
            public Color color;
            public Material material;
        }

        public static Matrix4x4 PlacementMatrix(MapFacility item, Vector2 cellSize)
        {
            return Matrix4x4.TRS(new Vector3((item.cell.x + .5f + item.offset.x) * cellSize.x,
                (item.cell.y + .5f + item.offset.y) * cellSize.y, 0),
                Quaternion.Euler(0, 0, item.rotation), new Vector3(item.scale.x, item.scale.y, 1));
        }

        public static List<SpritePart> GetParts(MapFacility item, Vector2 cellSize)
        {
            var parts = new List<SpritePart>();
            if (item == null || item.prefab == null) return parts;
            var renderers = item.prefab.GetComponentsInChildren<SpriteRenderer>();
            System.Array.Sort(renderers, (a,b) =>
            {
                int layer = SortingLayer.GetLayerValueFromID(a.sortingLayerID).CompareTo(SortingLayer.GetLayerValueFromID(b.sortingLayerID));
                return layer != 0 ? layer : a.sortingOrder.CompareTo(b.sortingOrder);
            });
            Matrix4x4 placement = PlacementMatrix(item, cellSize);
            foreach (var renderer in renderers)
            {
                if (!renderer.enabled || renderer.sprite == null) continue;
                // Cancel the prefab root transform: the factory replaces it with placement values.
                var relative = item.prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var flip = Matrix4x4.Scale(new Vector3(renderer.flipX ? -1 : 1, renderer.flipY ? -1 : 1, 1));
                parts.Add(new SpritePart { sprite = renderer.sprite, localToMap = placement * relative * flip,
                    color = renderer.color, material = renderer.sharedMaterial });
            }
            return parts;
        }

        public static Rect BoundsOf(SpritePart part)
        {
            var bounds = part.sprite.bounds;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++)
            {
                Vector2 point = part.localToMap.MultiplyPoint3x4(new Vector3(x == 0 ? bounds.min.x : bounds.max.x,
                    y == 0 ? bounds.min.y : bounds.max.y, 0));
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public static Rect BoundsOf(MapFacility item, Vector2 cellSize)
        {
            var parts = GetParts(item, cellSize);
            if (parts.Count == 0)
            {
                Vector2 anchor = PlacementMatrix(item, cellSize).MultiplyPoint3x4(Vector3.zero);
                return new Rect(anchor - cellSize * .5f, cellSize);
            }
            Rect total = BoundsOf(parts[0]);
            for (int i = 1; i < parts.Count; i++)
            {
                Rect next = BoundsOf(parts[i]);
                total = Rect.MinMaxRect(Mathf.Min(total.xMin, next.xMin), Mathf.Min(total.yMin, next.yMin),
                    Mathf.Max(total.xMax, next.xMax), Mathf.Max(total.yMax, next.yMax));
            }
            return total;
        }

        public static bool ContainsPoint(MapFacility item, Vector2 cellSize, Vector2 mapPoint)
        {
            var parts = GetParts(item, cellSize);
            if (parts.Count == 0) return BoundsOf(item, cellSize).Contains(mapPoint);
            foreach (var part in parts)
            {
                Vector3 local = part.localToMap.inverse.MultiplyPoint3x4(mapPoint);
                var bounds = part.sprite.bounds;
                if (local.x >= bounds.min.x && local.x <= bounds.max.x && local.y >= bounds.min.y && local.y <= bounds.max.y)
                    return true;
            }
            return false;
        }
    }
}
