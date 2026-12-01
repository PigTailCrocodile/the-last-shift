using UnityEngine;
using UnityEngine.UI;
namespace GameOff {
[DisallowMultipleComponent,DefaultExecutionOrder(10000)]
public sealed class PlayerCircularVision:MonoBehaviour {
 [Tooltip("Outer radius in world units. Everything beyond this distance is black."),Min(.1f)] public float visionRadius=6f;
 [Tooltip("Width of the fade band inside the outer radius, in world units."),Min(.01f)] public float featherWidth=2f;
 [Tooltip("Offset from the player's feet to the visual center.")] public Vector2 centerOffset=new Vector2(0,.8f);
 public Camera viewCamera;
 public Shader visionShader;
 internal Transform ProjectionFocus { get; set; }
 private GameObject overlay;private Material material;
 public void SetVisionRadius(float radius){visionRadius=Mathf.Max(.1f,radius);}
 public void SetFeatherWidth(float width){featherWidth=Mathf.Max(.01f,width);}
 private void OnEnable(){
  if(visionShader==null)visionShader=Shader.Find("GameOff/CircularVision");
  if(visionShader==null){Debug.LogError("Circular vision shader missing",this);return;}
  overlay=new GameObject("PlayerVisionOverlay",typeof(RectTransform),typeof(Canvas));
  var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-100;
  var imageObject=new GameObject("Darkness",typeof(RectTransform),typeof(RawImage));imageObject.transform.SetParent(overlay.transform,false);
  var rect=(RectTransform)imageObject.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
  material=new Material(visionShader);var image=imageObject.GetComponent<RawImage>();image.material=material;image.raycastTarget=false;
 }
 private void LateUpdate(){
  if(material==null)return;if(viewCamera==null)viewCamera=Camera.main;if(viewCamera==null)return;
  Vector3 center=(ProjectionFocus!=null?ProjectionFocus.position:transform.position)+(Vector3)centerOffset;
  Vector3 screen=viewCamera.WorldToScreenPoint(center);
  // Projection-derived scale keeps the circle round across aspect ratios and camera zoom.
  float pixelsPerUnit=(viewCamera.WorldToScreenPoint(center+viewCamera.transform.up)-screen).magnitude;
  float height=Mathf.Max(1,Screen.height);
  material.SetVector("_Center",new Vector4(screen.x/Mathf.Max(1,Screen.width),screen.y/height,0,0));
  material.SetFloat("_Aspect",Screen.width/height);
  material.SetFloat("_Radius",Mathf.Max(.1f,visionRadius)*pixelsPerUnit/height);
  material.SetFloat("_Feather",Mathf.Clamp(featherWidth,.01f,visionRadius)*pixelsPerUnit/height);
 }
 private void OnDisable(){if(overlay!=null)Destroy(overlay);if(material!=null)Destroy(material);}
}
}
