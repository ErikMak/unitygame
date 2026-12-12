using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public static class MapAtmosphereSetup
{
    [MenuItem("Hanseatic/Global Map/Configure Atmosphere")]
    public static void Configure()
    {
        foreach(string name in new[]{"CloudNoise","PaperGrain"})
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/Resources/Hanseatic/Map/"+name+".png");
            importer.textureType=TextureImporterType.Default;importer.sRGBTexture=false;
            importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Bilinear;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=true;
            importer.SaveAndReimport();
        }
        var shader=Resources.Load<Shader>("Hanseatic/Map/MapAtmosphere");
        if(shader==null) throw new System.Exception("URP Shader Graph missing");
        foreach(var message in ShaderUtil.GetShaderMessages(shader)) Debug.Log("ATMOSPHERE_SHADER: "+message.message);
        Debug.Log("ATMOSPHERE_CONFIGURED "+shader.name+" supported="+shader.isSupported);
    }
    [MenuItem("Hanseatic/Global Map/Preview Atmosphere")]
    public static void Preview()
    {
        if(!Application.isPlaying) throw new System.Exception("Enter Play from menu first");
        Object.FindAnyObjectByType<CustomSceneManager>().LoadMapScene();
    }
    [MenuItem("Hanseatic/Global Map/Inspect Atmosphere")]
    public static void Inspect()
    {
        foreach(var doc in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include))
        {
            var dismiss=doc.rootVisualElement.Q<Button>("dismiss");
            if(dismiss!=null && doc.name.Contains("CityArrival"))
            {
                var view=Object.FindAnyObjectByType<RoadMapView>();
                var arrival=typeof(RoadMapView).GetField("arrival",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(view);
                arrival.GetType().GetMethod("Close",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(arrival,null);
            }
        }
        var shader=Resources.Load<Shader>("Hanseatic/Map/MapAtmosphere");
        foreach(var message in ShaderUtil.GetShaderMessages(shader)) Debug.LogError("ATMOSPHERE_SHADER: "+message.message);
        var rt=(RenderTexture)GameObject.Find("Map 8.192 x 6.5").GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_HanseVisibility");
        Debug.Log($"ATMOSPHERE_CHECK shader={shader.name} supported={shader.isSupported} mask={rt.format} filter={rt.filterMode} size={rt.width}x{rt.height}");
    }
}

