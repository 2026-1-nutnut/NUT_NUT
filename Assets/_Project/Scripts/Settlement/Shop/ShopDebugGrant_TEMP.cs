using UnityEngine;
using UnityEngine.InputSystem;

// TEMP: 상점 확인용 디버그 지급. G 키를 누르면 샘플 아이템과 도토리를 현재 인벤토리에 넣는다.
// IInventory(InventoryProvider.Current)만 쓴다. 상점 확인이 끝나면 오브젝트와 함께 지운다.
public class ShopDebugGrant_TEMP : MonoBehaviour
{
    [SerializeField] private ItemData[] sampleItems;
    [SerializeField, Min(0)] private int acornsPerPress = 100;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame && KeyboardBindings.AllowsDebugShortcut(Key.G))
        {
            Grant();
        }
    }

    [ContextMenu("Grant (TEMP)")]
    public void Grant()
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            Debug.LogWarning("[ShopDebugGrant_TEMP] InventoryProvider.Current가 없습니다.", this);
            return;
        }

        int added = 0;
        int skipped = 0;
        if (sampleItems != null)
        {
            foreach (ItemData item in sampleItems)
            {
                if (item == null)
                {
                    continue;
                }

                if (inventory.TryAdd(item))
                {
                    added++;
                }
                else
                {
                    skipped++;
                }
            }
        }

        bool pouchFilled = false;
        if (inventory.GetPouch() == null && sampleItems != null && sampleItems.Length > 0 && sampleItems[0] != null)
        {
            pouchFilled = inventory.TrySetPouch(sampleItems[0]);
        }

        inventory.AddAcorns(acornsPerPress);
        Debug.Log($"[ShopDebugGrant_TEMP] 가방 +{added} (공간 부족 {skipped}), 볼주머니 {(pouchFilled ? "채움" : "그대로")}, 도토리 +{acornsPerPress} → {inventory.Acorns}", this);
    }
}
