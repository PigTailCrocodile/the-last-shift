using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Maps
{
    [CreateAssetMenu(menuName = "GameOff/Map Palette", fileName = "MapPalette")]
    public sealed class MapPalette : ScriptableObject
    {
        public List<TileBase> tiles = new List<TileBase>();
        public List<GameObject> facilities = new List<GameObject>();
    }
}
