using UnityEngine;

[CreateAssetMenu(fileName = "RaidUtility", menuName = "NutNut/Raid Utility Item")]
public sealed class RaidUtilityItemData : ItemData
{
    internal const int HideBoxUses = 5;
    public enum UtilityKind { Timer, Firework, HideBox }

    public UtilityKind kind;
    internal string InventoryActionLabel => kind switch
    {
        UtilityKind.HideBox => "배치",
        UtilityKind.Firework => "조준",
        _ => "사용"
    };
    public WorldItem pickup;
    public GameObject model;
    public Vector3 placementHalfSize = Vector3.one * .2f;
    [Min(0f)] public float reuseCooldown;
    public AudioClip fuse;
    public AudioClip report;
    public Material sparkMaterial;
}
