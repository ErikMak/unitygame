#ifndef HANSEATIC_MAP_ATMOSPHERE
#define HANSEATIC_MAP_ATMOSPHERE

void MapAtmosphere_float(float2 UV, UnityTexture2D Art, UnityTexture2D Visibility, UnityTexture2D Clouds, UnityTexture2D Paper, out float3 Color)
{
    float t=_Time.y;
    float2 metricUV=UV*float2(8.192,6.5);
    // Repeat textures and continuous map coordinates: no camera or per-tile offsets.
    float2 wind=float2(t*.006,t*.0025);
    float shadowNoise=SAMPLE_TEXTURE2D(Clouds.tex,Clouds.samplerstate,metricUV*.38+wind).r;
    float cloudNoise=SAMPLE_TEXTURE2D(Clouds.tex,Clouds.samplerstate,metricUV*.38+wind+float2(-.028,.018)).r;
    float shadow=smoothstep(.36,.60,shadowNoise);
    float clouds=smoothstep(.53,.85,cloudNoise);
    float visibility=SAMPLE_TEXTURE2D(Visibility.tex,Visibility.samplerstate,UV).r;
    float boundary=4*visibility*(1-visibility);
    float drift=SAMPLE_TEXTURE2D(Clouds.tex,Clouds.samplerstate,metricUV*2.7+float2(t*.009,-t*.006)).r-.5;
    float fog=smoothstep(.08,.9,saturate(visibility+drift*.10*boundary));
    float grain=SAMPLE_TEXTURE2D(Paper.tex,Paper.samplerstate,metricUV*6).r-.5;
    float fibers=SAMPLE_TEXTURE2D(Paper.tex,Paper.samplerstate,metricUV*18).r-.5;
    float3 art=SAMPLE_TEXTURE2D(Art.tex,Art.samplerstate,UV).rgb;
    float3 sun=art*float3(1.12,1.065,.93);
    float sunWash=.025+.018*sin(metricUV.x*.55+metricUV.y*.38);
    sun=lerp(sun,float3(1,.84,.59),sunWash);
    sun*=1+grain*.085+fibers*.025;
    sun*=1-shadow*.60;
    sun=lerp(sun,float3(.96,.95,.89),clouds*.015);
    float3 unexplored=lerp(art*.64,float3(.09,.105,.12),.35);
    unexplored+=grain*.009;
    unexplored*=1-shadow*.64;
    Color=saturate(lerp(unexplored,sun,fog));
}
#endif

