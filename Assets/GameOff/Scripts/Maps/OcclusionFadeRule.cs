using UnityEngine;
namespace GameOff.Maps {
// Shared rule: tall enough to hide a person, behind its ground anchor, horizontally inside its silhouette.
public static class OcclusionFadeRule {
 public static Bounds ConnectedWallBounds(UnityEngine.Tilemaps.Tilemap map,Vector3Int cell,Bounds bounds){
  var min=bounds.min;var max=bounds.max;
  if(map.HasTile(cell+Vector3Int.left))min.x-=map.layoutGrid.cellSize.x;
  if(map.HasTile(cell+Vector3Int.right))max.x+=map.layoutGrid.cellSize.x;
  bounds.SetMinMax(min,max);return bounds;
 }
 public static bool ShouldFade(Bounds obstacle,Vector3 groundAnchor,SpriteRenderer player){
  if(player==null||!player.enabled||!player.gameObject.activeInHierarchy)return false;
  return ShouldFade(obstacle,groundAnchor,player.bounds,player.transform.position);
 }
 public static bool ShouldFade(Bounds obstacle,Vector3 groundAnchor,Bounds person,Vector3 feet){
  const float tolerance=.02f;
  return obstacle.size.y+tolerance>=person.size.y && obstacle.size.x+tolerance>=person.size.x
   && feet.y>groundAnchor.y+tolerance
   && person.min.x>=obstacle.min.x-tolerance && person.max.x<=obstacle.max.x+tolerance
   && obstacle.max.y>person.min.y && obstacle.min.y<person.max.y;
 }
}
}
