Shader "GameOff/CircularVision" {
Properties {
// RawImage/CanvasRenderer always binds its UI texture, even for a procedural mask.
[PerRendererData] _MainTex("UI Texture", 2D) = "white" {}
_Center("Center",Vector)=(.5,.5,0,0) _Aspect("Aspect",Float)=1 _Radius("Radius",Float)=.3 _Feather("Feather",Float)=.1 }
SubShader { Tags { "Queue"="Overlay" "RenderType"="Transparent" } Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct appdata { float4 vertex:POSITION;float2 uv:TEXCOORD0; };
struct v2f { float4 vertex:SV_POSITION;float2 uv:TEXCOORD0; };
float4 _Center;float _Aspect,_Radius,_Feather;
v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
fixed4 frag(v2f i):SV_Target {float2 p=i.uv-_Center.xy;p.x*=_Aspect;float d=length(p);float a=smoothstep(max(0,_Radius-_Feather),_Radius,d);return fixed4(0,0,0,a);}
ENDCG } } }
