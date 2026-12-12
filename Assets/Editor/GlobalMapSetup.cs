using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Linq;

public static class GlobalMapSetup
{
    [MenuItem("Hanseatic/Global Map/Install")]
    public static void Install()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MapScene.unity");
        var camera=Object.FindAnyObjectByType<Camera>();
        if(camera!=null) camera.transform.SetParent(null);
        foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
            if(new[]{"MapRoot","CameraRig","Environment","UnitsRoot","RouteRoot","JourneyWaypoints","CitiesRoot"}.Contains(root.name)) Object.DestroyImmediate(root);
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(t!=null && (t.name=="JourneyWaypoints" || t.name.StartsWith("Path_") || t.name.StartsWith("WP_"))) Object.DestroyImmediate(t.gameObject);
        var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/Resources/Hanseatic/Map/map.png");
        importer.maxTextureSize=8192; importer.npotScale=TextureImporterNPOTScale.None; importer.SaveAndReimport();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("GLOBAL_MAP_INSTALLED");
    }
    [MenuItem("Hanseatic/Global Map/Check Runtime")]
    public static void Check()
    {
        var j=Object.FindAnyObjectByType<JourneyController>();
        Debug.Log($"GLOBAL_MAP_CHECK state={j?.State} position={j?.Position} choices={j?.ChoiceCount} city={j?.LocationName}");
        if(j==null || j.State==JourneyControllerState.Error) throw new System.Exception("Map failed to initialize");
    }
    [MenuItem("Hanseatic/Global Map/Test Direction")]
    public static void Choose()
    {
        var j=Object.FindAnyObjectByType<JourneyController>();
        var graph=JsonUtility.FromJson<RoadGraph>(Resources.Load<TextAsset>("Hanseatic/Map/RoadGraph").text);
        int n=GameState.Instance.MapNode;
        int i=System.Array.FindIndex(graph.edges,e=>e.a==n || e.b==n); j.Choose(i);
        Debug.Log("GLOBAL_MAP_DIRECTION_SELECTED");
    }
}

