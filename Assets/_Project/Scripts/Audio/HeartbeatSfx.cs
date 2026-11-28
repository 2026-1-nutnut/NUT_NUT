using UnityEngine;

// Low, paired pulses for the player's tension while a resident is alerted.
internal sealed class HeartbeatSfx : MonoBehaviour
{
    private AudioSource source;
    private AudioClip clip;
    private float level;
    private bool threatened;

    private void Awake()
    {
        const int sampleRate = 44100;
        var samples = new float[sampleRate];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / sampleRate;
            samples[i] = Pulse(t, 0.02f, 1f) + Pulse(t, 0.24f, 0.65f);
        }
        clip = AudioClip.Create("Heartbeat", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.volume = 0f;
    }

    private static float Pulse(float time, float onset, float strength)
    {
        float age = time - onset;
        if (age < 0f || age > 0.2f) return 0f;
        float envelope = Mathf.Min(1f, age / 0.008f) * Mathf.Exp(-age * 24f);
        return strength * 0.65f * envelope * Mathf.Sin(2f * Mathf.PI * (65f * age - 85f * age * age));
    }

    internal void SetThreatened(bool value) => threatened = value;

    private void Update()
    {
        bool active = threatened && Time.timeScale > 0f;
        level = Mathf.MoveTowards(level, active ? 0.3f : 0f, Time.unscaledDeltaTime * 0.8f);
        source.volume = level * GameSettings.SfxVolume;
        if (level > 0f && !source.isPlaying) source.Play();
        else if (level <= 0f && source.isPlaying) source.Stop();
    }

    private void OnDestroy()
    {
        if (clip != null) Destroy(clip);
    }
}
