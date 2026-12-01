using UnityEngine;

namespace GameOff.Maps
{
    /// <summary>Keep equipment above the player; fade only tall objects approached from behind.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(9100)]
    public sealed class FacilityProximityFade : MonoBehaviour
    {
        [SerializeField, Range(.05f, .95f)] private float nearbyAlpha = .35f;
        public enum FadeMode { AutoTallObject, Disabled }
        [SerializeField] private FadeMode fadeMode = FadeMode.AutoTallObject;
        [SerializeField, Min(.1f)] private float fadeSpeed = 5f;
        private SpriteRenderer[] visuals;
        [Tooltip("Ground contact anchor relative to the prefab root. Not the sprite center.")]
        public Vector2 groundAnchorOffset;
        [Tooltip("Use the footprint collider's center, including per-instance overrides.")]
        [SerializeField] private bool useColliderGroundAnchor;
        private BoxCollider2D footprint;
        public Vector3 GroundAnchor =>
            transform.TransformPoint(footprint != null ? footprint.offset : groundAnchorOffset);
        private Color[] colors;
        [SerializeField] private int minimumSortingOrder;
        public int MinimumSortingOrder { get => minimumSortingOrder; set => minimumSortingOrder=value; }
        private static SpriteRenderer cachedPlayer;
        private static int searchedFrame = -1;
        public float CurrentAlpha { get; private set; } = 1;
        public float NearbyAlpha => nearbyAlpha;

        private void OnEnable() { Cache(); }
        private void Cache()
        {
            if (visuals != null) return;
            if (useColliderGroundAnchor) footprint = GetComponent<BoxCollider2D>();
            visuals = GetComponentsInChildren<SpriteRenderer>();
            colors = new Color[visuals.Length];
            for (int i = 0; i < visuals.Length; i++) colors[i] = visuals[i].color;
        }
        private void LateUpdate()
        {
            // Many pipe pieces share the same player lookup, including after scene reloads.
            if (cachedPlayer == null && searchedFrame != Time.frameCount)
            {
                searchedFrame = Time.frameCount;
                var actor = FindObjectOfType<PlayerMoveRight>();
                if (actor != null) cachedPlayer = actor.GetComponent<SpriteRenderer>();
            }
            UpdateForPlayer(cachedPlayer, Time.unscaledDeltaTime);
        }
        public void UpdateForPlayer(SpriteRenderer player, float deltaTime)
        {
            Cache();
            bool near = false;
            var info=GetComponent<FacilityAssetInfo>();
            string type=info!=null?info.facilityId.ToLowerInvariant():"";
            bool small=type.Contains("pipe")||type.Contains("pump")||type.Contains("filter")||type.Contains("valve")||type.Contains("flow")||type.Contains("pressure")||type.Contains("elbow")||type.Contains("tee");
            if(player!=null&&GroundOcclusion.IsBehind(player.transform.position.y,GroundAnchor.y)&&fadeMode!=FadeMode.Disabled&&!small)
                foreach(var visual in visuals)
                    if(visual!=null&&visual.enabled&&OcclusionFadeRule.ShouldFade(visual.bounds,GroundAnchor,player))near=true;
            CurrentAlpha = Mathf.MoveTowards(CurrentAlpha, near ? nearbyAlpha : 1,
                Mathf.Max(0, deltaTime) * fadeSpeed);
            if(player!=null&&!GroundOcclusion.IsBehind(player.transform.position.y,GroundAnchor.y))CurrentAlpha=1;
            for (int i = 0; i < visuals.Length; i++)
            {
                if (visuals[i] == null) continue;
                if (player != null)
                {
                    GroundOcclusion.Sort(visuals[i],player,GroundAnchor);
                }
                Color color = colors[i]; color.a *= CurrentAlpha; visuals[i].color = color;
            }
        }
        private void OnDisable()
        {
            if (visuals != null) for (int i = 0; i < visuals.Length; i++)
                if (visuals[i] != null) visuals[i].color = colors[i];
            CurrentAlpha = 1;
        }
    }
}
