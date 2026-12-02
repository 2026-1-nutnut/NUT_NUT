using UnityEngine;

public enum SettingsAudioChannel
{
    Bgm,
    Sfx
}

public sealed class SettingsAudioGain : MonoBehaviour
{
    private AudioSource source;
    private SettingsAudioChannel channel;
    private float baseVolume;

    // Bind explicitly at the sound owner so ambience, dialogue, and future mixer sources
    // are never classified by names or modified by a scene scan.
    public static void Bind(AudioSource source, SettingsAudioChannel channel)
    {
        if (source == null) return;

        foreach (var binding in source.GetComponents<SettingsAudioGain>())
        {
            if (binding.source != source) continue;
            binding.channel = channel;
            binding.Apply();
            return;
        }

        var gain = source.gameObject.AddComponent<SettingsAudioGain>();
        gain.source = source;
        gain.channel = channel;
        gain.baseVolume = source.volume;
        gain.Apply();
    }

    // Owners which dispose of a source without destroying its GameObject can release it first.
    public static void Unbind(AudioSource source)
    {
        if (source == null) return;
        foreach (var binding in source.GetComponents<SettingsAudioGain>())
        {
            if (binding.source != source) continue;
            binding.enabled = false;
            binding.source = null;
            Destroy(binding);
            return;
        }
    }

    private void OnEnable()
    {
        GameSettings.OnChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        GameSettings.OnChanged -= Apply;
        if (source != null) source.volume = baseVolume;
    }

    private void Apply()
    {
        if (source == null || !isActiveAndEnabled) return;
        source.volume = baseVolume * (channel == SettingsAudioChannel.Bgm ? GameSettings.BgmVolume : GameSettings.SfxVolume);
    }
}
