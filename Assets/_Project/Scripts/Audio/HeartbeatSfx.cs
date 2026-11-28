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
        float envelope = Mathf.Min(1f, age / 0.008f) * Mathf.Exp(-age * 17f);
        float phase = 2f * Mathf.PI * (95f * age - 70f * age * age);
        return strength * envelope * (0.65f * Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f));
    }

    internal void SetThreatened(bool value) => threatened = value;

    private void Update()
    {
        bool active = threatened && Time.timeScale > 0f;
        level = Mathf.MoveTowards(level, active ? 0.7f : 0f, Time.unscaledDeltaTime * 1.4f);
        source.volume = level * GameSettings.SfxVolume;
        if (level > 0f && !source.isPlaying) source.Play();
        else if (level <= 0f && source.isPlaying) source.Stop();
    }

    private void OnDestroy()
    {
        if (clip != null) Destroy(clip);
    }
}
