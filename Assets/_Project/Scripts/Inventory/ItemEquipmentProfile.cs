using UnityEngine;

[CreateAssetMenu(menuName = "NutNut/Equipment Profile")]
public sealed class ItemEquipmentProfile : ScriptableObject
{
    public ItemData item;
    public GameObject worldPrefab;
    [Min(0.1f)] public float speedMultiplier = 1f;
    [Range(0f, 2f)] public float movementNoiseMultiplier = 1f;
    public AudioClip footstepClip;
}
