using UnityEngine;

namespace GameOff.Maps
{
    // Identity belongs to a placed instance, never to its reusable prefab asset.
    [DisallowMultipleComponent]
    public sealed class FacilityPlacement : MonoBehaviour
    {
        [SerializeField] private MapLayout layout;
        [SerializeField] private string placementId;
        [SerializeField] private GameObject sourcePrefab;
        [SerializeField, HideInInspector] private string sceneObjectId;
        public MapLayout Layout => layout;
        public string PlacementId => placementId;
        public GameObject SourcePrefab => sourcePrefab;
        public string SceneObjectId => sceneObjectId;
        public void Bind(MapLayout owner, string id, GameObject source, string objectId = "")
        { layout = owner; placementId = id; sourcePrefab = source; sceneObjectId = objectId; }
    }
}
