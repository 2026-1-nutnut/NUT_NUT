using System;
using System.Collections.Generic;
using UnityEngine;

// 지금 입고 있는 꾸미기 아이템(부위마다 하나). 씬을 넘어 유지되고 Play마다 비워진다(NestStateProvider와 같은 방식).
// 저장 파일에는 아직 넣지 않았다.
public static class CosmeticLoadout
{
    private static readonly Dictionary<CosmeticSlot, CosmeticItemData> equipped = new Dictionary<CosmeticSlot, CosmeticItemData>();

    // 부위의 착용이 바뀔 때 발생한다(새 아이템, 벗으면 null).
    public static event Action<CosmeticSlot, CosmeticItemData> OnChanged;

    public static CosmeticItemData Get(CosmeticSlot slot) => equipped.TryGetValue(slot, out CosmeticItemData item) ? item : null;

    public static bool IsEquipped(CosmeticItemData item) => item != null && Get(item.slot) == item;

    public static IEnumerable<KeyValuePair<CosmeticSlot, CosmeticItemData>> All => equipped;

    // 같은 부위의 다른 아이템은 벗는다.
    public static void Equip(CosmeticItemData item)
    {
        if (item == null || IsEquipped(item))
        {
            return;
        }

        equipped[item.slot] = item;
        OnChanged?.Invoke(item.slot, item);
    }

    public static void Unequip(CosmeticSlot slot)
    {
        if (!equipped.Remove(slot))
        {
            return;
        }

        OnChanged?.Invoke(slot, null);
    }

    // 입고 있으면 벗고, 아니면 입는다.
    public static void Toggle(CosmeticItemData item)
    {
        if (item == null)
        {
            return;
        }

        if (IsEquipped(item))
        {
            Unequip(item.slot);
        }
        else
        {
            Equip(item);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        equipped.Clear();
        OnChanged = null;
    }
}
