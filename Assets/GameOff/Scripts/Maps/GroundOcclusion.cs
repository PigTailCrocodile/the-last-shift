using UnityEngine;
namespace GameOff.Maps {
/// <summary>All occluders compare ground anchors, never sprite centers or walking direction.</summary>
public static class GroundOcclusion {
 public static bool IsBehind(float playerGroundY,float objectGroundY){return playerGroundY>objectGroundY+.001f;}
 public static int DepthOrder(float groundY){return Mathf.Clamp(16000-Mathf.RoundToInt(groundY*64),-30000,30000);}
 public static int ObjectOrder(int playerOrder,float playerGroundY,float objectGroundY){return DepthOrder(objectGroundY);}
 public static void Sort(SpriteRenderer visual,SpriteRenderer player,Vector3 objectGround){
  if(visual==null||player==null)return;
  player.sortingOrder=DepthOrder(player.transform.position.y);
  visual.sortingLayerID=player.sortingLayerID;
  visual.sortingOrder=ObjectOrder(player.sortingOrder,player.transform.position.y,objectGround.y);
 }
}
}
