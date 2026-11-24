using UnityEngine;
using UnityEngine.Audio;

// 3D sound sources for raid feedback, routed through MainMixer's SFX group so the SFX volume setting applies.
public static class RaidAudio
{
    private static AudioMixerGroup sfxGroup;
    private static bool looked;

    public static AudioMixerGroup SfxGroup
    {
        get
        {
            if (!looked)
            {
                looked = true;
                var mixer = Resources.Load<AudioMixer>("Audio/MainMixer");
                var groups = mixer != null ? mixer.FindMatchingGroups("Master/SFX") : null;
                sfxGroup = groups != null && groups.Length == 1 ? groups[0] : null;
            }
            return sfxGroup;
        }
    }

    // A positional source on owner: heard clearly within minDistance, fading out linearly by maxDistance.
    public static AudioSource Create3D(GameObject owner, float minDistance, float maxDistance)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        var group = SfxGroup;
        if (group != null)
        {
            source.outputAudioMixerGroup = group;
            source.ignoreListenerVolume = true; // the mixer already applies master volume
        }
        return source;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        sfxGroup = null;
        looked = false;
    }
}
