using UnityEngine;

internal static class JumpSounds
{
    // Small drops, such as stair steps, should sound like walking rather than landing.
    public const float MinimumLandingSpeed = 4f;
    private static AudioClip[] startClips;
    private static AudioClip[] landClips;
    private static int nextStart;
    private static int nextLand;

    private static AudioClip[] Load(string kind) => new[]
    {
        Resources.Load<AudioClip>($"JumpSfx/Footsteps_Tile_Jump_{kind}_01"),
        Resources.Load<AudioClip>($"JumpSfx/Footsteps_Tile_Jump_{kind}_02"),
        Resources.Load<AudioClip>($"JumpSfx/Footsteps_Tile_Jump_{kind}_03")
    };

    public static void StartJump()
    {
        startClips ??= Load("Start");
        Play(startClips, ref nextStart);
    }

    public static void Land()
    {
        landClips ??= Load("Land");
        Play(landClips, ref nextLand);
    }

    private static void Play(AudioClip[] clips, ref int next)
    {
        var clip = clips[next];
        next = (next + 1) % clips.Length;
        if (clip != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySfx(clip);
    }
}
