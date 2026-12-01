using UnityEngine;
using UnityEngine.Tilemaps;
namespace GameOff.Maps {
// Render the southern boundary in front without moving logical wall tiles or colliders.
[ExecuteAlways,DefaultExecutionOrder(9200)]
public sealed class RoomFrontWalls:MonoBehaviour {
public Tilemap walls;
public Color tint=Color.white;
private void LateUpdate(){RefreshVisuals();}
public void RefreshVisuals(){
 if(walls==null)return;
 var actor=Application.isPlaying?FindObjectOfType<PlayerMoveRight>():null;
 var player=actor!=null?actor.GetComponent<SpriteRenderer>():null;
 foreach(Transform child in transform){
  var sr=child.GetComponent<SpriteRenderer>();if(sr==null)continue;
  int x;if(!int.TryParse(child.name.Replace("Wall_",""),out x))continue;
  var cell=new Vector3Int(x,0,0);
  child.position=walls.GetCellCenterWorld(cell);
  sr.sprite=walls.GetSprite(cell);
  walls.SetTileFlags(cell,TileFlags.None);walls.SetColor(cell,Color.clear);
  bool overlap=player!=null&&sr.bounds.Intersects(player.bounds)&&OcclusionFadeRule.ShouldFade(OcclusionFadeRule.ConnectedWallBounds(walls,cell,sr.bounds),child.position,player);
  var color=tint;color.a*=overlap?.35f:1f;sr.color=color;
  if(player!=null)GroundOcclusion.Sort(sr,player,child.position);
  else sr.sortingOrder=GroundOcclusion.DepthOrder(child.position.y);
 }
}
public static void Apply(GameObject room,Tilemap walls,Color tint){
 var existing=room.transform.Find("FrontWalls");var group=existing!=null?existing.gameObject:new GameObject("FrontWalls");group.transform.SetParent(room.transform,false);
 var controller=group.GetComponent<RoomFrontWalls>();if(controller==null)controller=group.AddComponent<RoomFrontWalls>();controller.walls=walls;controller.tint=tint;
 foreach(var p in walls.cellBounds.allPositionsWithin){
  if(p.y!=0||!walls.HasTile(p))continue;
  string name="Wall_"+p.x;var old=group.transform.Find(name);var obj=old!=null?old.gameObject:new GameObject(name);obj.transform.SetParent(group.transform,false);
  obj.transform.position=walls.GetCellCenterWorld(p);
  var sr=obj.GetComponent<SpriteRenderer>();if(sr==null)sr=obj.AddComponent<SpriteRenderer>();sr.sprite=walls.GetSprite(p);sr.color=tint;sr.sortingLayerID=walls.GetComponent<TilemapRenderer>().sortingLayerID;sr.sortingOrder=GroundOcclusion.DepthOrder(obj.transform.position.y);
  walls.SetTileFlags(p,TileFlags.None);walls.SetColor(p,Color.clear);
 }
}
}}
