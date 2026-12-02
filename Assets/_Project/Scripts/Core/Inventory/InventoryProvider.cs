using System;
using UnityEngine;

// Main-thread access point shared by the bootstrap and additive region scenes.
public static class InventoryProvider
{
    public static IInventory Current { get; private set; }
    public static bool HasInventory => Current != null;

    public static event Action<IInventory> OnCurrentChanged;

    public static void Register(IInventory inventory)
    {
        if (inventory == null)
            throw new ArgumentNullException(nameof(inventory));

        if (ReferenceEquals(Current, inventory))
            return;

        if (Current != null)
            Debug.LogWarning("[InventoryProvider] Replacing an already registered inventory.");

        Current = inventory;
        OnCurrentChanged?.Invoke(Current);
    }

    public static void Unregister(IInventory inventory)
    {
        if (inventory == null || !ReferenceEquals(Current, inventory))
            return;

        Current = null;
        OnCurrentChanged?.Invoke(null);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Current = null;
        OnCurrentChanged = null;
    }
}
