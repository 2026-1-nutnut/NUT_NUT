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
        bagTab.onClick.AddListener(() => Select(true));
        shoeTab.onClick.AddListener(() => Select(false));
        Select(true);
    }

    private void Select(bool showBags)
    {
        bags.SetActive(showBags);
        shoes.SetActive(!showBags);
        bagTab.interactable = !showBags;
        shoeTab.interactable = showBags;
    }
}
