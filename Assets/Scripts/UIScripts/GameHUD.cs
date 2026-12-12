using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public sealed class GameHUD : MonoBehaviour
{
    [SerializeField] private InventoryPanelUI inventoryPanel;
    [SerializeField] private EventController eventController;

    private GameState gameState;
    private HanseaticHudView hud;
    private JourneyController journey;

    private void Awake()
    {
        gameState = GameState.Instance != null ? GameState.Instance : FindAnyObjectByType<GameState>();
        eventController ??= FindAnyObjectByType<EventController>();

        Transform oldBar = transform.Find("TopBar");
        if (oldBar != null)
            oldBar.gameObject.SetActive(false);
        if (gameObject.scene.name != "MapScene")
            return;

        hud = new HanseaticHudView(transform, city: false);
        journey = FindAnyObjectByType<JourneyController>();
        hud.Inventory.clicked += ToggleInventory;

        if (inventoryPanel != null)
        {
            inventoryPanel.Hide();
        }
    }

    private void OnDestroy() => hud?.Dispose();

    private void OnEnable()
    {
        if (hud == null)
            return;

        Subscribe();
        RefreshAll();
    }

    private void OnDisable()
    {
        if (hud != null)
            Unsubscribe();
    }

    private void Update()
    {
        if (hud == null)
            return;

        if (journey != null)
        {
            journey.IsUiBlocked = hud.IsMenuOpen || (inventoryPanel != null && inventoryPanel.IsOpen);
            hud.Location.text = journey.State == JourneyControllerState.Moving ? "Отряд в пути" :
                string.IsNullOrEmpty(journey.LocationName) ? "Выберите направление" : journey.LocationName;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.iKey.wasPressedThisFrame && !IsEventOpen() && !hud.IsMenuOpen)
        {
            ToggleInventory();
        }

        if (keyboard.escapeKey.wasPressedThisFrame && inventoryPanel != null && inventoryPanel.IsOpen)
        {
            inventoryPanel.Hide();
        }
    }

    private void Subscribe()
    {
        if (gameState == null)
        {
            return;
        }

        gameState.OnGoldChanged += HandleGoldChanged;
        gameState.OnDaysChanged += HandleDaysChanged;
        gameState.OnInventoryChanged += RefreshSummary;
    }

    private void Unsubscribe()
    {
        if (gameState == null)
        {
            return;
        }

        gameState.OnGoldChanged -= HandleGoldChanged;
        gameState.OnDaysChanged -= HandleDaysChanged;
        gameState.OnInventoryChanged -= RefreshSummary;
    }

    public void RefreshAll()
    {
        RefreshSummary();
    }

    private void HandleGoldChanged(int value) => RefreshSummary();
    private void HandleDaysChanged(int value) => RefreshSummary();

    private void RefreshSummary()
    {
        if (hud == null || gameState == null) return;
        hud.Time.text = gameState.ElapsedTimeText;
        hud.Summary.text = $"Золото: {gameState.Gold}\nГруз: {gameState.GetOccupiedSlotCount()} / {gameState.InventorySlotCount}\nЦель: {gameState.RequiredGoldForSuccess} золота";
    }

    private void ToggleInventory()
    {
        if (inventoryPanel == null || IsEventOpen())
        {
            return;
        }

        inventoryPanel.SetVisible(!inventoryPanel.IsOpen);
    }

    private bool IsEventOpen()
    {
        eventController ??= FindAnyObjectByType<EventController>();
        return eventController != null && eventController.IsEventOpen;
    }
}
