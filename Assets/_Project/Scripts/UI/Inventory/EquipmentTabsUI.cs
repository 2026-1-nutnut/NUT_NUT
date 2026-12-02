using UnityEngine;
using UnityEngine.UI;

public sealed class EquipmentTabsUI : MonoBehaviour
{
    [SerializeField] private GameObject bags;
    [SerializeField] private GameObject shoes;
    [SerializeField] private Button bagTab;
    [SerializeField] private Button shoeTab;

    private void Awake()
    {
        // Compatibility for older prefab instances: show both cards, retire tabs.
        if (bags != null) bags.SetActive(true);
        if (shoes != null) shoes.SetActive(true);
        if (bagTab != null) bagTab.gameObject.SetActive(false);
        if (shoeTab != null) shoeTab.gameObject.SetActive(false);
    }
}
