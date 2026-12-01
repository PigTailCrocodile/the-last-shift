using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Maps
{
    [Serializable]
    public sealed class StationPart
    {
        public string id, displayName;
        [TextArea] public string purpose;
        public MapLayout layout;
        public Vector2Int origin;
        public bool corridor;
    }
    [CreateAssetMenu(menuName="GameOff/Station Definition")]
    public sealed class StationDefinition:ScriptableObject
    {
        public List<StationPart> parts=new List<StationPart>();
        public Vector2 playerStart=new Vector2(6.5f,52.5f);
    }
    [Serializable]
    public sealed class StationTileStyle
    {
        public string key;
        [Tooltip("地板使用方形素材；墙壁支持方形纹理或上方32×32墙顶+下方32×64立面的32×96素材。")]
        public Sprite source;
        public Color tint=Color.white;
        public bool wall;
        public Tile tile;
    }
}
