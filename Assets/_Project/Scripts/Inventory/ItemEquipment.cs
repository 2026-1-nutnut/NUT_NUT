using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class ItemEquipment : MonoBehaviour
{
    [SerializeField] private ItemEquipmentProfile[] profiles;
    [SerializeField] private AudioClip defaultFootstepClip;
    [SerializeField, Min(0.1f)] private float stepDistance = 0.8f;
    private IInventory inventory;
    private AudioSource audioSource;
    private AudioClip[] tileSteps;
    private AudioClip[] grassSteps;
    private int nextTileStep;
    private ItemEquipmentProfile localProfile;
    private float travelled;

    private PlayerInventory PlayerBag => inventory as PlayerInventory;

    public ItemEquipmentProfile Equipped => PlayerBag != null ? PlayerBag.EquippedFootwearProfile : localProfile;
    public IReadOnlyList<ItemEquipmentProfile> Profiles => profiles ?? Array.Empty<ItemEquipmentProfile>();
    public float SpeedMultiplier => Equipped != null ? Equipped.speedMultiplier : 1f;
    public float NoiseMultiplier => Equipped != null ? Equipped.movementNoiseMultiplier : 1f;
    public float LastNoise { get; private set; }
    public int StepsEmitted { get; private set; }
    public event Action<Vector3, float> OnMovementNoise;
    public event Action OnEquipmentChanged;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        // Player footsteps should stay audible regardless of camera distance.
        audioSource.spatialBlend = 0f;
        SettingsAudioGain.Bind(audioSource, SettingsAudioChannel.Sfx);
        tileSteps = new AudioClip[8];
        grassSteps = new AudioClip[8];
        for (int i = 0; i < tileSteps.Length; i++)
        {
            tileSteps[i] = Resources.Load<AudioClip>($"WalkSfx/Footsteps_Tile_Walk_{i + 1:00}");
            grassSteps[i] = Resources.Load<AudioClip>($"WalkSfx/Footsteps_Walk_Grass_Mono_{i + 1:00}");
        }
    }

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
        var previousSession = PlayerBag;
        if (previousSession != null)
            previousSession.OnFootwearChanged -= NotifyEquipmentChanged;
        else if (inventory != null)
            inventory.OnInventoryChanged -= ValidateEquipment;

        inventory = current;
        var session = PlayerBag;
        if (session != null)
        {
            localProfile = null;
            session.OnFootwearChanged += NotifyEquipmentChanged;
            NotifyEquipmentChanged();
            return;
        }

        if (inventory != null) inventory.OnInventoryChanged += ValidateEquipment;
        if (previousSession != null) NotifyEquipmentChanged();
        else ValidateEquipment();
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

    public bool CanEquip(ItemData item) => TrySelectProfile(item, out _) &&
        (PlayerBag != null ? PlayerBag.CanChangeFootwear(item, null) : Owns(item));
    public bool CanUnequip => Equipped != null && (PlayerBag == null || PlayerBag.CanChangeFootwear(null, null));

    private bool TrySelectProfile(ItemData item, out ItemEquipmentProfile selected)
    {
        selected = null;
        if (!isActiveAndEnabled || item == null || item.category != ItemCategory.Gear || profiles == null) return false;
        ItemEquipmentProfile candidate = null;
        foreach (var profile in profiles)
        {
            if (profile == null || profile.item != item) continue;
            // A repeated reference is harmless. Conflicting profiles must be fixed in the configuration.
            if (candidate != null && candidate != profile) return false;
            candidate = profile;
        }
        if (candidate == null || !(candidate.speedMultiplier > 0f) || float.IsInfinity(candidate.speedMultiplier) ||
            !(candidate.movementNoiseMultiplier >= 0f && candidate.movementNoiseMultiplier <= 2f)) return false;
        selected = candidate;
        return true;
    }

    public bool TryEquip(ItemData item, long? placementId = null)
    {
        if (!TrySelectProfile(item, out ItemEquipmentProfile selected)) return false;
        if (PlayerBag != null) return PlayerBag.TryChangeFootwear(selected, placementId);
        if (!Owns(item)) return false;
        if (Equipped != selected)
        {
            localProfile = selected;
            NotifyEquipmentChanged();
        }
        return true;
    }

    public void Unequip()
    {
        var session = PlayerBag;
        if (session != null)
            session.TryChangeFootwear(null, null);
        else if (localProfile != null)
        {
            localProfile = null;
            NotifyEquipmentChanged();
        }
    }

    private void NotifyEquipmentChanged()
    {
        travelled = 0f;
        LastNoise = 0f;
        OnEquipmentChanged?.Invoke();
    }

    // Call with collision-resolved horizontal distance from the movement owner.
    public void RecordMovement(float distance)
    {
        if (!isActiveAndEnabled || distance <= 0f || float.IsNaN(distance) || float.IsInfinity(distance))
        {
            LastNoise = 0f;
            return;
        }
        float distancePerStep = Mathf.Max(0.1f, stepDistance);
        travelled += distance;
        while (travelled + 0.0001f >= distancePerStep)
        {
            travelled = Mathf.Max(0f, travelled - distancePerStep);
            LastNoise = NoiseMultiplier * CarriedWeightEffects.Noise;
            StepsEmitted++;
            int soundInterval = Equipped != null && Equipped.item != null && Equipped.item.id == "squeaky_shoes" ? 4 : 2;
            if (StepsEmitted % soundInterval == 0)
            {
                var clip = Equipped != null && Equipped.footstepClip != null ? Equipped.footstepClip : NextDefaultFootstep();
                if (clip != null) audioSource.PlayOneShot(clip, Mathf.Clamp01(NoiseMultiplier * CarriedWeightEffects.AudioVolume));
            }
            OnMovementNoise?.Invoke(transform.position, LastNoise);
        }
    }

    private AudioClip NextDefaultFootstep()
    {
        var steps = JumpSounds.UseGrass ? grassSteps : tileSteps;
        if (steps == null) return defaultFootstepClip;
        for (int i = 0; i < steps.Length; i++)
        {
            var clip = steps[nextTileStep];
            nextTileStep = (nextTileStep + 1) % steps.Length;
            if (clip != null) return clip;
        }
        return defaultFootstepClip;
    }
}
