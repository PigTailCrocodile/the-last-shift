using GameOff.Maps;
using UnityEngine;

namespace GameOff.Editor.Maps
{
    public enum MapEraseTarget { FacilityFirst, CurrentTileLayer, FacilitiesOnly }

    // Shared by Erase and right-click: picking and mutation must not depend on the paint brush.
    public static class MapEditorOperations
    {
        public struct EraseResult
        {
            public bool changed;
            public string facilityId;
        }

        public static MapFacility PickFacility(MapLayout layout, Vector2 mapPoint)
        {
            for(int i=layout.facilities.Count-1;i>=0;i--)
            {
                var item=layout.facilities[i];
                if(item!=null&&item.prefab!=null&&MapFacilityGeometry.ContainsPoint(item,layout.cellSize,mapPoint))return item;
            }
            return null;
        }

        public static EraseResult Erase(MapLayout layout, Vector2 mapPoint, Vector2Int cell,
            MapLayer layer, MapEraseTarget target)
        {
            if(target!=MapEraseTarget.CurrentTileLayer)
            {
                var hit=PickFacility(layout,mapPoint);
                if(hit!=null)
                {
                    layout.facilities.Remove(hit);
                    return new EraseResult {changed=true,facilityId=hit.id};
                }
                if(target==MapEraseTarget.FacilitiesOnly)return default;
            }
            // A facility deletion returns above: never erase its underlying floor in the same click.
            int count=layout.tiles.Count;
            layout.Paint(cell,layer,null,0,false,false);
            return new EraseResult {changed=layout.tiles.Count!=count};
        }
    }
}
