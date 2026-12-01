using System.Collections.Generic;
using GameOff.Tiles;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Maps
{
    // Keep the collision Tilemap intact. Occluding cells are temporarily drawn as
    // transparent foreground sprites so the same opaque tile is not drawn underneath.
    [DefaultExecutionOrder(9000)]
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class PlayerWallOcclusion:MonoBehaviour
    {
        [SerializeField] private SpriteRenderer player;
        [SerializeField,Range(.05f,.95f)] private float occludedAlpha=.35f;
        [SerializeField,Min(.1f)] private float fadeSpeed=5f;
        [SerializeField,Min(0)] private float horizontalMargin=.12f;
        private sealed class Cell
        {
            public Tilemap map;
            public Vector3Int position;
            public SpriteRenderer overlay;
            public Color originalColor;
            public TileFlags originalFlags;
            public float alpha=1;
            public bool hidden;
        }
        private readonly List<Cell> walls=new List<Cell>();
        private Transform overlays;
        public int FadedCellCount{get{int count=0;foreach(var cell in walls)if(cell.hidden&&cell.alpha<.999f)count++;return count;}}
        public float OccludedAlpha=>occludedAlpha;
        private void OnEnable(){if(Application.isPlaying)RebuildWalls();}
        private void OnDisable(){RestoreAll();}
        private void OnDestroy(){RestoreAll();}
        private void LateUpdate()
        {
            if(!Application.isPlaying)return;
            if(player==null){var actor=FindObjectOfType<PlayerMoveRight>();if(actor!=null)player=actor.GetComponent<SpriteRenderer>();}
            if(player!=null)UpdateForPlayer(player,Time.unscaledDeltaTime);
        }
        public void RebuildWalls()
        {
            RestoreAll();walls.Clear();
            foreach(var map in GetComponentsInChildren<Tilemap>())
            {
                if(map.name!="Walls")continue;
                foreach(var position in map.cellBounds.allPositionsWithin)
                    if(!(position.y==0&&map.transform.parent.Find("FrontWalls")!=null)&&map.GetTile(position) is RuinedWallTile)walls.Add(new Cell{map=map,position=position});
            }
        }
        public void UpdateForPlayer(SpriteRenderer actor,float deltaTime)
        {
            if(actor==null)return;
            var actorBounds=actor.bounds;actorBounds.Expand(new Vector3(horizontalMargin*2,0,0));
            float feetY=actor.transform.position.y;
            foreach(var cell in walls)
            {
                if(cell.map==null)continue;
                var sprite=cell.map.GetSprite(cell.position);
                if(sprite==null){Restore(cell);continue;}
                Vector3 center=cell.map.GetCellCenterWorld(cell.position);
                var bounds=sprite.bounds;
                Vector3 minimum=cell.map.transform.TransformPoint(cell.map.GetCellCenterLocal(cell.position)+bounds.min);
                Vector3 maximum=cell.map.transform.TransformPoint(cell.map.GetCellCenterLocal(cell.position)+bounds.max);
                bool overlap=maximum.x>actorBounds.min.x&&minimum.x<actorBounds.max.x&&maximum.y>actorBounds.min.y&&minimum.y<actorBounds.max.y;
                var obstacle=new Bounds((minimum+maximum)*.5f,maximum-minimum);
                bool occluding=overlap&&OcclusionFadeRule.ShouldFade(OcclusionFadeRule.ConnectedWallBounds(cell.map,cell.position,obstacle),center,actor);
                // Ordering is independent of eligibility to fade (including short corner strips).
                // All wall cells participate in depth ordering, including walls behind facilities.
                if(!cell.hidden)
                {
                    cell.originalColor=cell.map.GetColor(cell.position);cell.originalFlags=cell.map.GetTileFlags(cell.position);
                    cell.map.SetTileFlags(cell.position,cell.originalFlags&~TileFlags.LockColor);
                    Color invisible=cell.originalColor;invisible.a=0;cell.map.SetColor(cell.position,invisible);cell.hidden=true;
                }
                cell.alpha=Mathf.MoveTowards(cell.alpha,occluding?occludedAlpha:1,Mathf.Max(0,deltaTime)*fadeSpeed);
                if(!GroundOcclusion.IsBehind(actor.transform.position.y,center.y))cell.alpha=1;
                if(cell.overlay==null)
                {
                    if(overlays==null){overlays=new GameObject("WallOcclusionOverlays").transform;overlays.SetParent(cell.map.transform,false);}
                    var obj=new GameObject("ForegroundWall_"+cell.position);obj.transform.SetParent(overlays,false);cell.overlay=obj.AddComponent<SpriteRenderer>();
                    // SpriteRenderer's default transparent sprite material deliberately allows alpha fading.
                }
                var overlay=cell.overlay;overlay.enabled=true;overlay.sprite=sprite;
                overlay.transform.position=center;overlay.transform.rotation=cell.map.transform.rotation;overlay.transform.localScale=Vector3.one;
                GroundOcclusion.Sort(overlay,actor,center);
                Color color=cell.originalColor*cell.map.color;color.a*=cell.alpha;overlay.color=color;
            }
        }
        private static void Restore(Cell cell)
        {
            if(cell.hidden&&cell.map!=null)
            {cell.map.SetColor(cell.position,cell.originalColor);cell.map.SetTileFlags(cell.position,cell.originalFlags);}
            cell.hidden=false;cell.alpha=1;
            if(cell.overlay!=null)cell.overlay.enabled=false;
        }
        private void RestoreAll()
        {
            foreach(var cell in walls)Restore(cell);
            if(overlays!=null)
            {
                if(Application.isPlaying)Destroy(overlays.gameObject);else DestroyImmediate(overlays.gameObject);
                overlays=null;
            }
            foreach(var cell in walls)cell.overlay=null;
        }
    }
}
