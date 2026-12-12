Shader "Hidden/Hanseatic/VisibilityBlur"
{
 Properties { _MainTex("Mask",2D)="black"{} }
 SubShader { Cull Off ZWrite Off ZTest Always
 Pass { HLSLPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex; float4 _MainTex_TexelSize; float2 _Direction;
 float frag(v2f_img i):SV_Target
 {
   float2 stepUV=_MainTex_TexelSize.xy*_Direction*2;
   float v=tex2D(_MainTex,i.uv).r*.227027;
   v+=(tex2D(_MainTex,i.uv+stepUV*1.384615).r+tex2D(_MainTex,i.uv-stepUV*1.384615).r)*.316216;
   v+=(tex2D(_MainTex,i.uv+stepUV*3.230769).r+tex2D(_MainTex,i.uv-stepUV*3.230769).r)*.070270;
   return v;
 }
 ENDHLSL }
 }
}
