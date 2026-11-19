using System;
using UnityEngine;

// One sound the house can hear. Loudness is in ItemData.noiseOnPickup units (acorn 1 ... jukebox 25); Duration says how
// much of it a listener takes in: 1 for one-shot sounds (a pickup, a footstep).
public readonly struct NoiseEvent
{
    public readonly Vector3 Position;
    public readonly float Loudness;
    public readonly float Duration;
    public readonly GameObject Source;
    public readonly string Kind;

    public NoiseEvent(Vector3 position, float loudness, float duration, GameObject source, string kind)
    {
        Position = position;
        Loudness = loudness;
        Duration = duration;
        Source = source;
        Kind = kind;
    }
}

// Raid-scene noise channel: the squirrel emits (eating, picking up), listeners (house NPCs) decide what they hear.
// Kept outside Core on purpose; promote to the shared API only after SM agrees.
public static class NoiseBus
{
    public static event Action<NoiseEvent> OnNoise;
    public static NoiseEvent Last { get; private set; }

    public static void Emit(Vector3 position, float loudness, float duration, GameObject source, string kind)
    {
        if (loudness <= 0f || duration <= 0f) return;
        Last = new NoiseEvent(position, loudness, duration, source, kind);
        OnNoise?.Invoke(Last);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        OnNoise = null;
        Last = default;
    }
}
