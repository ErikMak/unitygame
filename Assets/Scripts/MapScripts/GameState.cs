using System;
using System.Collections.Generic;
using UnityEngine;

public class GameState : MonoBehaviour
{
    private const float DistancePerDay = 0.5f;

    public int MapNode = -1;
    public readonly HashSet<int> VisitedMapCities = new();
    public readonly HashSet<int> RevealedMapCells = new();
    internal JourneyTrail Trail { get; } = new();
    public IReadOnlyList<Vector2> MapTrail => Trail.Points;
    public static GameState Instance { get; private set; }

    [SerializeField, Min(0)] private int startingGold = 100;
    [SerializeField] private GameRulesDefinition rules;
    [SerializeField] private InventoryModel inventory = new();

    private readonly Dictionary<int, int> cityVisitCounts = new();
    private readonly HashSet<string> completedEventIds = new();
    private float dayDistance;
    private float encounterDistance;
    private int gold;
    private int daysElapsed;

    public event Action<int> OnGoldChanged;
    public event Action<int> OnDaysChanged;
    public event Action OnInventoryChanged;

    public int StartingGold => rules != null ? rules.StartingGold : startingGold;
    public int Gold => gold;
    public int DaysElapsed => daysElapsed;
    public string ElapsedTimeText => $"{daysElapsed} {DayWord(daysElapsed)} 0 часов";
    public LocationId CurrentLocation { get; private set; }
    public string CurrentCityName { get; private set; }
    public bool IsNewGameInitialized { get; private set; }
    public bool IsGameFinished { get; private set; }
    public int InventorySlotCount => inventory.SlotCount;
    public int RequiredGoldForSuccess => rules != null ? rules.RequiredGoldForSuccess : 160;
    public int MaximumDaysForSuccess => rules != null ? rules.MaximumDaysForSuccess : GameRulesDefinition.DefaultMaximumDays;
    public bool IsJourneySuccessful => IsGameFinished && Gold >= RequiredGoldForSuccess && DaysElapsed <= MaximumDaysForSuccess;
    public int CurrentCityVisitCount => cityVisitCounts.GetValueOrDefault(MapNode);

    private int ConfiguredInventorySlotCount => rules != null ? rules.InventorySlotCount : 8;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeInventory();
    }

    private void OnDestroy()
    {
        Trail.Clear();
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        startingGold = Mathf.Max(0, startingGold);
        InitializeInventory();
    }

    private void InitializeInventory()
    {
        inventory ??= new InventoryModel();
        inventory.EnsureSlotCount(ConfiguredInventorySlotCount);
    }

    public void StartNewGame()
    {
        MapNode = -1;
        VisitedMapCities.Clear();
        RevealedMapCells.Clear();
        Trail.Clear();
        gold = Mathf.Max(0, StartingGold);
        daysElapsed = 0;
        dayDistance = 0;
        encounterDistance = 0;
        CurrentLocation = LocationId.NevaMouth;
        CurrentCityName = null;
        IsGameFinished = false;
        IsNewGameInitialized = true;
        completedEventIds.Clear();
        cityVisitCounts.Clear();
        inventory.Clear();

        OnGoldChanged?.Invoke(gold);
        OnDaysChanged?.Invoke(daysElapsed);
        OnInventoryChanged?.Invoke();
    }

    public void AddGold(int amount)
    {
        if (amount <= 0) return;
        gold += amount;
        OnGoldChanged?.Invoke(gold);
    }

    public bool TrySpendGold(int amount)
    {
        if (amount < 0 || amount > gold) return false;
        if (amount == 0) return true;
        gold -= amount;
        OnGoldChanged?.Invoke(gold);
        return true;
    }

    public void AddDays(int days)
    {
        if (days <= 0) return;
        daysElapsed += days;
        OnDaysChanged?.Invoke(daysElapsed);
    }

    public void RecordTravelDistance(float distance)
    {
        dayDistance += distance;
        encounterDistance += distance;
        int days = Mathf.FloorToInt(dayDistance / DistancePerDay);
        if (days == 0) return;
        dayDistance -= days * DistancePerDay;
        AddDays(days);
    }

    public bool TryConsumeEncounterDistance(float interval)
    {
        if (encounterDistance < interval) return false;
        encounterDistance -= interval;
        return true;
    }

    public void EnterMapCity(string cityName, LocationId location)
    {
        CurrentCityName = cityName;
        CurrentLocation = location;
        cityVisitCounts[MapNode] = CurrentCityVisitCount + 1;
    }

    public void ClearCityEntry()
    {
        CurrentCityName = null;
    }

    public void CompleteJourney()
    {
        CurrentLocation = LocationId.BalticReturn;
        IsGameFinished = true;
    }

    public InventorySlotData GetInventorySlot(int index) => inventory.GetSlot(index);
    public int GetOccupiedSlotCount() => inventory.GetOccupiedSlotCount();
    public bool HasItem(GoodItem item, int quantity) => inventory.HasItem(item, quantity);
    public int GetItemQuantity(GoodItem item) => inventory.GetItemQuantity(item);

    public bool TryAddItem(GoodItem item, int quantity) =>
        NotifyInventoryChanged(inventory.TryAddItem(item, quantity));

    public bool TryRemoveItem(GoodItem item, int quantity) =>
        NotifyInventoryChanged(inventory.TryRemoveItem(item, quantity));

    public bool TryRemoveAnyCargo(int quantity) =>
        quantity == 0 || NotifyInventoryChanged(inventory.TryRemoveAnyCargo(quantity));

    public bool MoveOrMergeSlot(int sourceIndex, int targetIndex) =>
        NotifyInventoryChanged(inventory.MoveOrMergeSlot(sourceIndex, targetIndex));

    public bool HasCompletedEvent(string eventId) => completedEventIds.Contains(eventId);

    public void RegisterCompletedEvent(string eventId)
    {
        if (!string.IsNullOrWhiteSpace(eventId)) completedEventIds.Add(eventId);
    }

    private bool NotifyInventoryChanged(bool changed)
    {
        if (changed) OnInventoryChanged?.Invoke();
        return changed;
    }

    private static string DayWord(int value) => value % 100 >= 11 && value % 100 <= 14 ? "дней" : value % 10 == 1 ? "день" : value % 10 >= 2 && value % 10 <= 4 ? "дня" : "дней";
}
