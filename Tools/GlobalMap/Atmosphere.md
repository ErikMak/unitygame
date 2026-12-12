# Map atmosphere

The active map material is Resources/Hanseatic/Map/MapAtmosphere.shadergraph, using the URP Unlit target and a file-based Custom Function (MapAtmosphere.hlsl). This is simulated warm sunlight on an unlit illustrated map; scene lights are not required.

CloudNoise.png is periodic grayscale noise generated with wrapped Gaussian filtering. Both cloud highlights and offset soft shadows sample continuous, aspect-correct map UVs with the same wind vector. No camera/screen coordinates or per-tile phase are used. If splitting the mesh later, preserve the existing global 0..1 map UVs on every tile; do not reset UVs per tile.

PaperGrain.png is linear, repeating directional grain. Cloud/paper importers use Repeat, Bilinear, mipmaps, no compression, sRGB off.

Visibility: the existing persistent visited cells remain the source of discovery. A linear R8 Texture2D is uploaded only when discovery changes and blurred horizontally/vertically into R8 RenderTextures (512x406, Bilinear, Clamp). Gaussian blur is followed by Smoothstep in the map shader. Animated boundary noise is restricted by 4*v*(1-v), so it cannot change the fully explored/unexplored interiors. GPU masks are released on scene destruction.

Art tuning in MapAtmosphere.hlsl: wind .006/.0025 map-space UV per second; shadow attenuation .17; cloud highlight .045; warm light RGB multiplier 1.075/1.035/.94; paper grain .085/.025; edge distortion .10. Blur width is controlled by stepUV in VisibilityBlur.shader.

Validated in Play Mode: supported URP Unlit shader, no shader compiler messages, mask R8/Bilinear 512x406, smooth revealed trail during movement. Existing Unity AI NoSubscription service errors are unrelated. Use Hanseatic/Global Map/Configure Atmosphere after changing noise import settings. A restore point is in Temp/restore/MapAtmosphere.
`nMaterial textures are now explicit Shader Graph blackboard properties (_HanseArt/_HanseVisibility/_HanseClouds/_HansePaper), wired into version-1 Custom Function texture ports. Runtime bindings are per-material, retaining texture references across scene loads. Cloud time uses Unity _Time.y. Shadows darken explored and contextual terrain; amplitude .60/.64 and scale .38.
