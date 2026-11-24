using UnityEngine;
using UnityEngine.Audio;

public enum AudioGroup { Master, Bgm, Sfx }

[DisallowMultipleComponent]
public sealed class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [SerializeField, Min(1)] private int maxSfxVoices = 8;

    private AudioMixer mixer;
    private AudioSource currentBgm, outgoingBgm;
    private AudioSource[] sfxVoices;
    private ulong[] sfxStartOrder;
    private ulong nextOrder;
    private bool paused, fading, stopping;
    private float elapsed, duration, currentStart, outgoingStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance == null && FindFirstObjectByType<SoundManager>() == null)
            new GameObject(nameof(SoundManager)).AddComponent<SoundManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        mixer = Resources.Load<AudioMixer>("Audio/MainMixer");
        var bgm = mixer != null ? mixer.FindMatchingGroups("Master/BGM") : null;
        var sfx = mixer != null ? mixer.FindMatchingGroups("Master/SFX") : null;
        if (bgm == null || bgm.Length != 1 || sfx == null || sfx.Length != 1)
        {
            Debug.LogError("[SoundManager] Missing Audio/MainMixer or its BGM/SFX groups.", this);
            enabled = false;
            return;
        }

        // Share the settings UI's keys and preserve previously saved user values.
        if (!PlayerPrefs.HasKey("nutnut.settings.bgmVolume")) GameSettings.SetBgmVolume(1f);
        if (!PlayerPrefs.HasKey("nutnut.settings.sfxVolume")) GameSettings.SetSfxVolume(1f);
        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);
        currentBgm = CreateSource(bgm[0], true);
        outgoingBgm = CreateSource(bgm[0], true);
        sfxVoices = new AudioSource[Mathf.Max(1, maxSfxVoices)];
        sfxStartOrder = new ulong[sfxVoices.Length];
        for (int i = 0; i < sfxVoices.Length; i++)
            sfxVoices[i] = CreateSource(sfx[0], false);
    }

    private AudioSource CreateSource(AudioMixerGroup group, bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.volume = loop ? 0f : 1f;
        // Managed voices receive master gain from MainMixer; other scene audio uses the listener.
        source.ignoreListenerVolume = true;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = group;
        return source;
    }

    // Unity applies exposed mixer parameters reliably from Start onward.
    private void Start()
    {
        if (Instance != this) return;
        GameSettings.OnChanged += ApplyVolumes;
        ApplyVolumes();
    }

    private void OnDestroy()
    {
        GameSettings.OnChanged -= ApplyVolumes;
        if (Instance == this) Instance = null;
    }

    public float GetVolume(AudioGroup group)
    {
        switch (group)
        {
            case AudioGroup.Master: return GameSettings.MasterVolume;
            case AudioGroup.Bgm: return GameSettings.BgmVolume;
            case AudioGroup.Sfx: return GameSettings.SfxVolume;
            default: throw new System.ArgumentOutOfRangeException(nameof(group));
        }
    }

    public void SetVolume(AudioGroup group, float value)
    {
        string key;
        switch (group)
        {
            case AudioGroup.Master:
                GameSettings.SetMasterVolume(value);
                key = "nutnut.settings.masterVolume";
                break;
            case AudioGroup.Bgm:
                GameSettings.SetBgmVolume(value);
                key = "nutnut.settings.bgmVolume";
                break;
            case AudioGroup.Sfx:
                GameSettings.SetSfxVolume(value);
                key = "nutnut.settings.sfxVolume";
                break;
            default: throw new System.ArgumentOutOfRangeException(nameof(group));
        }

        // This API saves one channel; the settings screen saves its own draft explicitly.
        PlayerPrefs.SetFloat(key, GetVolume(group));
        PlayerPrefs.Save();
    }

    private void ApplyVolumes()
    {
        mixer.SetFloat("MasterVolume", ToDecibels(GameSettings.MuteAll ? 0f : GameSettings.MasterVolume));
        mixer.SetFloat("BgmVolume", ToDecibels(GameSettings.BgmVolume));
        mixer.SetFloat("SfxVolume", ToDecibels(GameSettings.SfxVolume));
    }

    private static float ToDecibels(float linear) =>
        linear <= 0f ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(linear));

    public void PlayBgm(AudioClip clip, float fadeSeconds = 1f)
    {
        if (clip == null)
        {
            Debug.LogWarning("[SoundManager] PlayBgm requires a clip.", this);
            return;
        }
        if (currentBgm.clip == clip && !stopping) return;

        if (paused) ResumeBgm();
        if (currentBgm.clip != clip)
        {
            // Reuse the quieter voice when a third track interrupts a crossfade.
            if (outgoingBgm.clip == clip || outgoingBgm.volume <= currentBgm.volume ||
                outgoingBgm.clip == null)
                (currentBgm, outgoingBgm) = (outgoingBgm, currentBgm);

            if (currentBgm.clip != clip)
            {
                currentBgm.Stop();
                currentBgm.clip = clip;
                currentBgm.volume = 0f;
                currentBgm.Play();
            }
        }
        BeginFade(fadeSeconds, false);
    }

    public void StopBgm(float fadeSeconds = 1f)
    {
        if (currentBgm.clip == null) return;
        BeginFade(paused ? 0f : fadeSeconds, true);
    }

    public void PauseBgm()
    {
        if (paused || currentBgm.clip == null) return;
        currentBgm.Pause();
        outgoingBgm.Pause();
        paused = true;
    }

    public void ResumeBgm()
    {
        if (!paused) return;
        currentBgm.UnPause();
        outgoingBgm.UnPause();
        paused = false;
    }

    private void BeginFade(float seconds, bool stop)
    {
        duration = (!float.IsNaN(seconds) && !float.IsInfinity(seconds)) ? Mathf.Max(0f, seconds) : 0f;
        elapsed = 0f;
        currentStart = currentBgm.volume;
        outgoingStart = outgoingBgm.volume;
        stopping = stop;
        fading = true;
        if (duration == 0f) UpdateFade(1f);
    }

    private void Update()
    {
        if (!fading || paused) return;
        elapsed += Time.unscaledDeltaTime;
        UpdateFade(Mathf.Clamp01(elapsed / duration));
    }

    private void UpdateFade(float t)
    {
        // Fade the square root of amplitude so the drop is audible throughout,
        // while still starting exactly at the current level after an interruption.
        float current = Mathf.Lerp(Mathf.Sqrt(currentStart), stopping ? 0f : 1f, t);
        float outgoing = Mathf.Lerp(Mathf.Sqrt(outgoingStart), 0f, t);
        currentBgm.volume = current * current;
        outgoingBgm.volume = outgoing * outgoing;
        if (t < 1f) return;

        ClearVoice(outgoingBgm);
        if (stopping)
        {
            ClearVoice(currentBgm);
            paused = false;
        }
        fading = stopping = false;
    }

    private static void ClearVoice(AudioSource voice)
    {
        voice.Stop();
        voice.clip = null;
        voice.volume = 0f;
    }

    public void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip == null)
        {
            Debug.LogWarning("[SoundManager] PlaySfx requires a clip.", this);
            return;
        }
        int slot = 0;
        for (int i = 0; i < sfxVoices.Length; i++)
        {
            if (!sfxVoices[i].isPlaying)
            {
                slot = i;
                break;
            }
            if (sfxStartOrder[i] < sfxStartOrder[slot]) slot = i;
        }

        var source = sfxVoices[slot];
        source.Stop();
        source.clip = clip;
        source.volume = float.IsNaN(volume) ? 0f : Mathf.Clamp01(volume);
        sfxStartOrder[slot] = ++nextOrder;
        source.Play();
    }
}
