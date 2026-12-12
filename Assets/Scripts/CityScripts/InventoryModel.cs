using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class InventoryModel
{
    private static readonly string[] CargoPriority = { "cloth", "salt", "fur", "wax" };

    [SerializeField] private List<InventorySlotData> slots = new();

    public int SlotCount => slots.Count;

    internal void EnsureSlotCount(int count)
    {
        count = Mathf.Max(1, count);
        slots ??= new List<InventorySlotData>();

        if (slots.Count > count)
            slots.RemoveRange(count, slots.Count - count);

        for (int i = 0; i < slots.Count; i++)
            slots[i] = new InventorySlotData(slots[i].Item, slots[i].Quantity);

        while (slots.Count < count)
            slots.Add(default);
    }

    public InventorySlotData GetSlot(int index) => ContainsIndex(index) ? slots[index] : default;

    public int GetOccupiedSlotCount()
    {
        int count = 0;
        foreach (InventorySlotData slot in slots)
            if (!slot.IsEmpty) count++;
        return count;
    }

    public int GetItemQuantity(GoodItem item)
    {
        if (item == null) return 0;

        int quantity = 0;
        foreach (InventorySlotData slot in slots)
            if (slot.Item == item) quantity += slot.Quantity;
        return quantity;
    }

    public bool HasItem(GoodItem item, int quantity) => quantity <= 0 || GetItemQuantity(item) >= quantity;

    internal bool TryAddItem(GoodItem item, int quantity)
    {
        if (item == null || quantity <= 0) return false;

        long capacity = 0;
        foreach (InventorySlotData slot in slots)
        {
            if (slot.IsEmpty)
                capacity += item.MaxStack;
            else if (slot.Item == item)
                capacity += item.MaxStack - slot.Quantity;
        }

        if (capacity < quantity) return false;

        int remaining = quantity;
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            InventorySlotData slot = slots[i];
            if (slot.Item != item || slot.Quantity >= item.MaxStack) continue;
            int added = Mathf.Min(item.MaxStack - slot.Quantity, remaining);
            slots[i] = new InventorySlotData(item, slot.Quantity + added);
            remaining -= added;
        }

        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (!slots[i].IsEmpty) continue;
            int added = Mathf.Min(item.MaxStack, remaining);
            slots[i] = new InventorySlotData(item, added);
            remaining -= added;
        }

        return true;
    }

    internal bool TryRemoveItem(GoodItem item, int quantity)
    {
        if (item == null || quantity <= 0 || !HasItem(item, quantity)) return false;

        int remaining = quantity;
        for (int i = 0; i < slots.Count && remaining > 0; i++)
            if (slots[i].Item == item) RemoveFromSlot(i, ref remaining);
        return true;
    }

    internal bool TryRemoveAnyCargo(int quantity)
    {
        if (quantity <= 0) return quantity == 0;

        long total = 0;
        foreach (InventorySlotData slot in slots)
            total += slot.Quantity;
        if (total < quantity) return false;

        int remaining = quantity;
        foreach (string itemId in CargoPriority)
        {
            for (int i = 0; i < slots.Count && remaining > 0; i++)
                if (!slots[i].IsEmpty && slots[i].Item.Id == itemId)
                    RemoveFromSlot(i, ref remaining);
        }

        // If priority goods aren't enough, remove other goods in slot order.
        for (int i = 0; i < slots.Count && remaining > 0; i++)
            if (!slots[i].IsEmpty) RemoveFromSlot(i, ref remaining);
        return true;
    }

    // True means the slot contents changed. A drop onto the same slot is a no-op.
    internal bool MoveOrMergeSlot(int sourceIndex, int targetIndex)
    {
        if (!ContainsIndex(sourceIndex) || !ContainsIndex(targetIndex) || sourceIndex == targetIndex)
            return false;

        InventorySlotData source = slots[sourceIndex];
        InventorySlotData target = slots[targetIndex];
        if (source.IsEmpty) return false;

        if (source.Item != target.Item)
        {
            slots[sourceIndex] = target;
            slots[targetIndex] = source;
            return true;
        }

        int moved = Mathf.Min(source.Quantity, source.Item.MaxStack - target.Quantity);
        if (moved <= 0) return false;

        slots[sourceIndex] = new InventorySlotData(source.Item, source.Quantity - moved);
        slots[targetIndex] = new InventorySlotData(target.Item, target.Quantity + moved);
        return true;
    }

    internal void Clear()
    {
        for (int i = 0; i < slots.Count; i++)
            slots[i] = default;
    }

    private bool ContainsIndex(int index) => index >= 0 && index < slots.Count;

    private void RemoveFromSlot(int index, ref int remaining)
    {
        InventorySlotData slot = slots[index];
        int removed = Mathf.Min(slot.Quantity, remaining);
        slots[index] = new InventorySlotData(slot.Item, slot.Quantity - removed);
        remaining -= removed;
    }
}
