using UnityEngine;

[CreateAssetMenu(menuName = "NutNut/Bag Data")]
public sealed class BagData : ScriptableObject
{
    public const int ColumnCount = 10;

    public string id;
    public string displayName;
    [TextArea] public string description;
    public int width => ColumnCount;
    [Min(1)] public int height = 3;
    public Sprite icon;
    public ItemData item;
    public GameObject worldPrefab;
}
