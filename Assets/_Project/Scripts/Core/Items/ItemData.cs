using UnityEngine;

[CreateAssetMenu(fileName = "NewItemData", menuName = "NutNut/Item Data")]
public class ItemData : ScriptableObject
{
    public string id;
    public string displayName;
    [TextArea] public string description;
    public ItemCategory category;
    [Min(0)] public int baseValue;
    [Min(0f)] public float weight;
    [Min(0f)] public float openTime;
    [Min(0f)] public float noiseOnPickup;
    public Vector2Int iconSize = Vector2Int.one;
    public Sprite icon;

    private void OnValidate()
    {
        iconSize = new Vector2Int(Mathf.Max(1, iconSize.x), Mathf.Max(1, iconSize.y));
    }
}
