using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using GameOff.Tiles;
namespace GameOff.Maps
{
    [ExecuteAlways]
    public sealed class StationAssemblyRoot:MonoBehaviour
    {
        public StationDefinition definition;
        private readonly Dictionary<Vector3Int,TileBase> wallIndex=new Dictionary<Vector3Int,TileBase>();
        private Tilemap[] maps;
        private bool indexDirty=true,refreshPending=true;
        private static Vector3Int Key(Vector3 world)=>Vector3Int.RoundToInt(world*1024f);
        private void OnEnable(){MarkWallsDirty();}
        private void OnTransformChildrenChanged(){MarkWallsDirty();}
        public void MarkWallsDirty(){indexDirty=true;refreshPending=true;}
        private void RebuildIndex()
        {
            wallIndex.Clear();maps=GetComponentsInChildren<Tilemap>();
            foreach(var map in maps)
            {
                map.transform.hasChanged=false;
                if(map.name!="Walls")continue;
                foreach(var cell in map.cellBounds.allPositionsWithin)
                {var tile=map.GetTile(cell);if(tile is RuinedWallTile)wallIndex[Key(map.CellToWorld(cell))]=tile;}
            }
            indexDirty=false;transform.hasChanged=false;
        }
        public TileBase WallAt(Tilemap map,Vector3Int cell)
        {if(indexDirty)RebuildIndex();return wallIndex.TryGetValue(Key(map.CellToWorld(cell)),out var tile)?tile:null;}
        public void RefreshWalls()
        {
            RebuildIndex();refreshPending=false;
            foreach(var map in maps)if(map.name=="Walls")map.RefreshAllTiles();
            var occlusion=GetComponent<PlayerWallOcclusion>();if(occlusion!=null)occlusion.RebuildWalls();
        }
        private void LateUpdate()
        {
            if(transform.hasChanged)MarkWallsDirty();
            if(maps!=null)foreach(var map in maps)if(map!=null&&map.transform.hasChanged){MarkWallsDirty();break;}
            if(refreshPending)RefreshWalls();
        }
    }
}
