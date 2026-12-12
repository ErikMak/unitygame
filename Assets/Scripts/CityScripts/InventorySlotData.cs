using System;
using UnityEngine;

[Serializable]
public struct InventorySlotData
{
    [SerializeField] private GoodItem item;
    [SerializeField, Min(0)] private int quantity;

    public GoodItem Item => item;
    public int Quantity => quantity;
    public bool IsEmpty => item == null || quantity <= 0;

    internal InventorySlotData(GoodItem item, int quantity)
    {
        this.item = item != null && quantity > 0 ? item : null;
        this.quantity = this.item != null ? Mathf.Min(quantity, item.MaxStack) : 0;
    }
}
