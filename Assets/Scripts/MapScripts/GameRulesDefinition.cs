using UnityEngine;

[CreateAssetMenu(fileName = "GameRulesDefinition", menuName = "Hanseatic/Rules/Game Rules Definition")]
public sealed class GameRulesDefinition : ScriptableObject
{
    public const int DefaultMaximumDays = 20;

    [SerializeField, Min(0)] private int startingGold = 100;
    [SerializeField, Min(1)] private int inventorySlotCount = 8;
    [SerializeField, Min(0)] private int requiredGoldForSuccess = 160;
    [SerializeField, Min(0)] private int maximumDaysForSuccess = DefaultMaximumDays;

    public int StartingGold => startingGold;
    public int InventorySlotCount => inventorySlotCount;
    public int RequiredGoldForSuccess => requiredGoldForSuccess;
    public int MaximumDaysForSuccess => maximumDaysForSuccess;

    private void OnValidate()
    {
        startingGold = Mathf.Max(0, startingGold);
        inventorySlotCount = Mathf.Max(1, inventorySlotCount);
        requiredGoldForSuccess = Mathf.Max(0, requiredGoldForSuccess);
        maximumDaysForSuccess = Mathf.Max(0, maximumDaysForSuccess);
    }
}
