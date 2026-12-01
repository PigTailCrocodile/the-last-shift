using System.Collections.Generic;
using UnityEngine;
namespace GameOff.Maps
{
    [CreateAssetMenu(menuName="GameOff/Station Tile Library")]
    public sealed class StationTileLibrary:ScriptableObject
    {
        public List<StationTileStyle> styles=new List<StationTileStyle>();
    }
}
