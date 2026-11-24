using System;
using UnityEngine;

// A short sound or a pickup alert update. Loudness uses the same units as ItemData.noiseOnPickup.
public readonly struct NoiseEvent
{
    public readonly Vector3 Position;
    public readonly float Loudness;
    public readonly float Duration;
    public readonly GameObject Source;
    public readonly string Kind;
    public readonly float PickupAlertPoints;

    public NoiseEvent(Vector3 position, float loudness, float duration, GameObject source, string kind,
        float pickupAlertPoints = 0f)
    {
        Position = position;
        Loudness = loudness;
        Duration = duration;
        Source = source;
        Kind = kind;
        PickupAlertPoints = pickupAlertPoints;
    }
}

// Raid-scene noise channel: the squirrel emits (eating, picking up), listeners (house NPCs) decide what they hear.
// Kept outside Core on purpose; promote to the shared API only after SM agrees.
public static class NoiseBus
{
    internal const string PickupComplete = "PickupComplete";
    internal const string DogBark = "DogBark";

    public static event Action<NoiseEvent> OnNoise;
    public static NoiseEvent Last { get; private set; }

    public static void Emit(Vector3 position, float loudness, float duration, GameObject source, string kind,
        float pickupAlertPoints = 0f)
    {
        // A jump or pickup can startle someone asleep in the same room even if its loudness is zero.
        if (duration <= 0f || (loudness <= 0f && pickupAlertPoints <= 0f && kind is not ("Jump" or "Pickup")))
            return;
        Last = new NoiseEvent(position, loudness, duration, source, kind, pickupAlertPoints);
        OnNoise?.Invoke(Last);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        OnNoise = null;
        Last = default;
    }
}
