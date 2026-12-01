using UnityEngine;

namespace GameOff.Maps
{
    [ExecuteAlways]
    public sealed class MapLayoutRoot : MonoBehaviour
    {
        public MapLayout layout;
        private void OnEnable()
        {
            if(Application.isPlaying)
                foreach(var info in GetComponentsInChildren<FacilityAssetInfo>())
                    if(!info.TryGetComponent<GroundMapVisual>(out _) && !info.TryGetComponent<FacilityProximityFade>(out _))
                        info.gameObject.AddComponent<FacilityProximityFade>();
            // Saved Tilemap render data must be refreshed after a shared Tile changes sprite.
            foreach(var map in GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>())map.RefreshAllTiles();
        }
    }
}
