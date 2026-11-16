using UnityEngine;

[CreateAssetMenu(menuName = "NutNut/Bag Data")]
public sealed class BagData : ScriptableObject
{
    public string id;
    public string displayName;
    [TextArea] public string description;
    [Min(1)] public int width = 4;
    [Min(1)] public int height = 3;
    public Sprite icon;
    public ItemData item;
    public GameObject worldPrefab;
}
