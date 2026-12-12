using UnityEditor;
using UnityEditor.SceneManagement;

// A normal Play launch always goes through the same menu as a player build.
[InitializeOnLoad]
public static class GamePlayEntry
{
    static GamePlayEntry()
    {
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
    }
}
