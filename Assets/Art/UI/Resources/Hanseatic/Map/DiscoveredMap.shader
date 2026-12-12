Shader "Hanseatic/DiscoveredMap" {
Properties { _MainTex("Map",2D)="white"{} _Discovery("Discovery",2D)="black"{} _Tint("Tint",Color)=(1,1,1,1) _HideUnknown("Hide unknown",Float)=0 }
SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"} Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
sampler2D _MainTex,_Discovery;float4 _Tint;float _HideUnknown;
v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
fixed4 frag(v2f i):SV_Target {fixed4 c=tex2D(_MainTex,i.uv)*_Tint;float f=tex2D(_Discovery,i.uv).r;c.rgb*=lerp(.12,1,f);c.a*=lerp(1,f,_HideUnknown);return c;}
ENDCG }
}}
