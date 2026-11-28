using UnityEngine;

// Heartbeat for the player's tension while a resident is alerted.
internal sealed class HeartbeatSfx : MonoBehaviour
{
    private AudioSource source;
    private AudioClip clip;
    private float level;
    private bool threatened;

    private void Awake()
    {
        clip = Resources.Load<AudioClip>("RaidSfx/sfx_heartbeat");
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.volume = 0f;
    }

    internal void SetThreatened(bool value) => threatened = value;

    private void Update()
    {
        bool active = threatened && Time.timeScale > 0f;
        level = Mathf.MoveTowards(level, active ? 0.7f : 0f, Time.unscaledDeltaTime * 1.4f);
        source.volume = level * GameSettings.SfxVolume;
        if (clip != null && level > 0f && !source.isPlaying) source.Play();
        else if (level <= 0f && source.isPlaying) source.Stop();
    }

    // Amplify only this source; AudioSource.volume itself is limited to 1.
    private void OnAudioFilterRead(float[] data, int channels)
    {
        for (int i = 0; i < data.Length; i++) data[i] *= 1.5f;
    }
}
