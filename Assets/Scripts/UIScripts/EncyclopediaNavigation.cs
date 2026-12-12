using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

internal sealed class EncyclopediaNavigation : MonoBehaviour
{
    internal static bool IsOpen { get; private set; }
    private static EncyclopediaNavigation owner;
    private static readonly string SceneName = "Encyclopedia";
    private float previousTimeScale;
    private JourneyController journey;
    private bool journeyWasPaused;
    private bool transitioning;
    private Button returnFocus;

    public void Open(Button source)
    {
        if (IsOpen || transitioning || SceneManager.GetSceneByName(SceneName).isLoaded) return;
        EventController events = FindAnyObjectByType<EventController>();
        InventoryPanelUI inventory = FindAnyObjectByType<InventoryPanelUI>(FindObjectsInactive.Include);
        if ((events != null && events.IsEventOpen) || (inventory != null && inventory.IsDragging)) return;
        inventory?.Hide();
        returnFocus = source;
        StartCoroutine(OpenScene());
    }

    private IEnumerator OpenScene()
    {
        transitioning = true;
        owner = this;
        IsOpen = true;
        previousTimeScale = Time.timeScale;
        journey = FindAnyObjectByType<JourneyController>();
        if (journey != null)
        {
            journeyWasPaused = journey.IsPaused;
            journey.IsPaused = true;
        }
        Time.timeScale = 0f;
        AsyncOperation load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
        if (load != null) yield return load;
        transitioning = false;
        if (!SceneManager.GetSceneByName(SceneName).isLoaded) Restore();
    }

    internal static void Close()
    {
        if (owner == null)
        {
            SceneManager.LoadScene("MainMenu");
            return;
        }
        if (!owner.transitioning) owner.StartCoroutine(owner.CloseScene());
    }

    private IEnumerator CloseScene()
    {
        transitioning = true;
        AsyncOperation unload = SceneManager.UnloadSceneAsync(SceneName);
        if (unload != null) yield return unload;
        Restore();
        returnFocus?.Focus();
        returnFocus = null;
        transitioning = false;
    }

    private void Restore()
    {
        if (owner != this) return;
        Time.timeScale = previousTimeScale;
        if (journey != null) journey.IsPaused = journeyWasPaused;
        owner = null;
        IsOpen = false;
    }

    private void OnDestroy() => Restore();
}
