using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class ItemEquipment : MonoBehaviour
{
    [SerializeField] private ItemEquipmentProfile[] profiles;
    [SerializeField] private Transform footwearAnchor;
    [SerializeField] private AudioClip defaultFootstepClip;
    [SerializeField, Min(0.1f)] private float stepDistance = 0.8f;
    private IInventory inventory;
    private AudioSource audioSource;
    private GameObject footwear;
    private float travelled;

    public ItemEquipmentProfile Equipped { get; private set; }
    public float SpeedMultiplier => Equipped != null ? Equipped.speedMultiplier : 1f;
    public float NoiseMultiplier => Equipped != null ? Equipped.movementNoiseMultiplier : 1f;
    public float LastNoise { get; private set; }
    public int StepsEmitted { get; private set; }
    public event Action<Vector3, float> OnMovementNoise;

    private void Awake() => audioSource = GetComponent<AudioSource>();

    private void OnEnable()
    {
        InventoryProvider.OnCurrentChanged += BindInventory;
        BindInventory(InventoryProvider.Current);
    }

    private void OnDisable()
    {
        InventoryProvider.OnCurrentChanged -= BindInventory;
        BindInventory(null);
    }

    private void BindInventory(IInventory current)
    {
        if (inventory != null) inventory.OnInventoryChanged -= ValidateEquipment;
        inventory = current;
        if (inventory != null) inventory.OnInventoryChanged += ValidateEquipment;
        ValidateEquipment();
    }

    private bool Owns(ItemData item)
    {
        if (inventory == null) return false;
        if (inventory.GetPouch() == item) return true;
        foreach (var owned in inventory.GetItems())
            if (owned == item) return true;
        return false;
    }

    private void ValidateEquipment()
    {
        if (Equipped != null && !Owns(Equipped.item)) Unequip();
    }

    public bool TryEquip(ItemData item)
    {
        if (item == null || !Owns(item) || profiles == null) return false;
        foreach (var profile in profiles)
        {
            if (profile == null || profile.item != item) continue;
            Unequip();
            Equipped = profile;
            if (profile.worldPrefab != null && footwearAnchor != null)
            {
                var model = profile.worldPrefab.transform.Find("Model_TEMP");
                if (model != null)
                {
                    footwear = Instantiate(model.gameObject, footwearAnchor);
                    footwear.transform.localPosition = Vector3.zero;
                    footwear.transform.localRotation = Quaternion.identity;
                    footwear.transform.localScale = Vector3.one * 0.6f;
                }
            }
            return true;
        }
        return false;
    }

    public void Unequip()
    {
        if (footwear != null)
        {
            footwear.SetActive(false);
            Destroy(footwear);
            footwear = null;
        }
        Equipped = null;
        travelled = 0f;
        LastNoise = 0f;
    }

    // Call with collision-resolved horizontal distance from the movement owner.
    public void RecordMovement(float distance)
    {
        if (distance <= 0f) { LastNoise = 0f; return; }
        travelled += distance;
        while (travelled + 0.0001f >= stepDistance)
        {
            travelled = Mathf.Max(0f, travelled - stepDistance);
            LastNoise = NoiseMultiplier;
            StepsEmitted++;
            OnMovementNoise?.Invoke(transform.position, LastNoise);
            var clip = Equipped != null && Equipped.footstepClip != null ? Equipped.footstepClip : defaultFootstepClip;
            if (clip != null) audioSource.PlayOneShot(clip, Mathf.Clamp01(NoiseMultiplier));
        }
    }
}
