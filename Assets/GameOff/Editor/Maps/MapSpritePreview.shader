Shader "Hidden/GameOff/Map Sprite Preview"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Color ("Color", Color) = (1,1,1,1) _Cutoff ("Cutoff", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Color; float _Cutoff;
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                if(c.a<max(_Cutoff,0.001))return fixed4(0,0,0,0);
                if (_Cutoff > 0) c.a=1;
                return c*_Color;
            }
            ENDCG
        }
    }
}
