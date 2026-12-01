using UnityEngine;

public sealed class BagEquipmentVisual : MonoBehaviour
{
    [SerializeField] private Transform bagAnchor;
    private PlayerInventory inventory;
    private GameObject model;

    private void OnEnable()
    {
        InventoryProvider.OnCurrentChanged += Bind;
        Bind(InventoryProvider.Current);
    }

    private void OnDisable()
    {
        InventoryProvider.OnCurrentChanged -= Bind;
        Bind(null);
    }

    private void Bind(IInventory current)
    {
        if (inventory != null) inventory.OnBagChanged -= Show;
        inventory = current as PlayerInventory;
        if (inventory != null) inventory.OnBagChanged += Show;
        Show(inventory != null ? inventory.CurrentBag : null);
    }

    private void Clear()
    {
        if (model == null) return;
        model.SetActive(false);
        Destroy(model);
        model = null;
    }

    private void Show(BagData bag)
    {
        Clear();
        if (bag == null || bag.worldPrefab == null || bagAnchor == null) return;
        var source = bag.worldPrefab.transform.Find("Model_TEMP");
        if (source == null) return;
        model = Instantiate(source.gameObject, bagAnchor, false);
        model.name = "Equipped_" + bag.id;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * 0.55f;
    }
}
