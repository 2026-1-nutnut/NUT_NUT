using UnityEngine;

[CreateAssetMenu(menuName = "NutNut/Fishing/River fish")]
public sealed class TownFishItem : ItemData
{
    public GameObject model;
    public WorldItem pickup;
    public Vector2Int lengthRangeCm;
}
