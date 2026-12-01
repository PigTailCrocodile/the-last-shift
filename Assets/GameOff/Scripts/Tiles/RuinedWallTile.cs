using UnityEngine;
using UnityEngine.Tilemaps;
using GameOff.Maps;

namespace GameOff.Tiles
{
    [CreateAssetMenu(menuName="GameOff/Ruined Wall Tile")]
    public sealed class RuinedWallTile : Tile
    {
        public bool autoConnect;
        public string family="ruined_concrete_v01";
        public Sprite[] variants=new Sprite[16];
        public Material wallMaterial;
        [Tooltip("Fixed oblique camera: changing direction selects a variant rather than rotating the facade.")]
        public bool fixedPerspective;
        public Sprite[] facadeVariations=new Sprite[0];

        // Cardinal bit order is shared by the generated atlas, editor preview and runtime.
        public int Mask(TileBase north,TileBase east,TileBase south,TileBase west)
        {return (Connects(north)?1:0)|(Connects(east)?2:0)|(Connects(south)?4:0)|(Connects(west)?8:0);}
        private bool Connects(TileBase other)
        {return other is RuinedWallTile wall&&wall.family==family;}
        public Sprite SpriteForMask(int mask)
        {return autoConnect&&variants!=null&&variants.Length==16&&variants[mask&15]!=null?variants[mask&15]:sprite;}
        // Four consecutive material strips make one continuous 128px wall painting.
        // Position selects its strip deterministically, so save/load and editor agree.
        public Sprite SpriteForMaskAt(int mask,int column)
        {
            if(autoConnect&&facadeVariations!=null&&facadeVariations.Length==64)
            {
                var selected=facadeVariations[(column&3)*16+(mask&15)];
                if(selected!=null)return selected;
            }
            return SpriteForMask(mask);
        }

        public override void GetTileData(Vector3Int position,ITilemap tilemap,ref TileData tileData)
        {
            base.GetTileData(position,tilemap,ref tileData);
            if(!autoConnect)return;
            var map=tilemap.GetComponent<Tilemap>();
            int mask=map!=null?ConnectedMask(map,position):Mask(tilemap.GetTile(position+Vector3Int.up),tilemap.GetTile(position+Vector3Int.right),
                tilemap.GetTile(position+Vector3Int.down),tilemap.GetTile(position+Vector3Int.left));
            tileData.sprite=SpriteForMaskAt(mask,position.x);
            tileData.transform=Matrix4x4.identity;
        }
        public int ConnectedMask(Tilemap map,Vector3Int position)
        {
            var station=map.GetComponentInParent<StationAssemblyRoot>();
            return Mask(Neighbor(map,station,position+Vector3Int.up),Neighbor(map,station,position+Vector3Int.right),
                Neighbor(map,station,position+Vector3Int.down),Neighbor(map,station,position+Vector3Int.left));
        }
        private static TileBase Neighbor(Tilemap map,StationAssemblyRoot station,Vector3Int cell)
        {var local=map.GetTile(cell);return local!=null?local:station!=null?station.WallAt(map,cell):null;}

        public override void RefreshTile(Vector3Int position,ITilemap tilemap)
        {
            var map=tilemap.GetComponent<Tilemap>();
            var station=map!=null?map.GetComponentInParent<StationAssemblyRoot>():null;
            if(station!=null)station.MarkWallsDirty();
            // Replacing/erasing one wall can change the shape of all four adjacent walls.
            tilemap.RefreshTile(position);
            tilemap.RefreshTile(position+Vector3Int.up);tilemap.RefreshTile(position+Vector3Int.right);
            tilemap.RefreshTile(position+Vector3Int.down);tilemap.RefreshTile(position+Vector3Int.left);
        }
    }
}
