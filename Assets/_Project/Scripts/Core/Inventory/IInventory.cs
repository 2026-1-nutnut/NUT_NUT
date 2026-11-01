using System;
using System.Collections.Generic;

public interface IInventory
{
    // Bag: automatic grid placement is owned by the implementation.
    // Grid dimensions must be externally configurable, with no fixed size in this API.
    bool CanAdd(ItemData item);
    bool TryAdd(ItemData item);
    bool Remove(ItemData item);
    IReadOnlyList<ItemData> GetItems();

    // Pouch: one item, independent of the bag. GetPouch returns null when empty.
    bool TrySetPouch(ItemData item);
    ItemData GetPouch();
    void ClearPouch();

    // Currency belongs to the inventory, not GameManager.
    int Acorns { get; }
    void AddAcorns(int amount);
    bool SpendAcorns(int amount);

    // Implementations notify listeners after a successful inventory change.
    event Action OnInventoryChanged;
}
