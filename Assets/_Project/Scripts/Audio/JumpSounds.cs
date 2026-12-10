using UnityEngine;
using UnityEngine.SceneManagement;

// Shared load tuning. Five weight units reaches the capped effect; equipment bonuses remain separate.
internal static class CarriedWeightEffects
{
    private static float Weight(ItemData item) => item != null && !float.IsNaN(item.weight) &&
        !float.IsInfinity(item.weight) ? Mathf.Max(0f, item.weight) : 0f;

    internal static float Load
    {
        get
        {
            return LoadFor(InventoryProvider.Current);
        }
    }

    internal static float LoadFor(IInventory inventory)
    {
        if (inventory == null) return 0f;
        float total = Weight(inventory.GetPouch());
        foreach (var item in inventory.GetItems()) total += Weight(item);
        if (inventory is PlayerInventory player)
        {
            total += Weight(player.EquippedFootwear);
            total += Weight(player.CurrentBag != null ? player.CurrentBag.item : null);
        }
        return Mathf.Clamp01(total / 5f);
    }

    internal static float Speed => 1f - 0.5f * Load;
    internal static float JumpHeight => 1f - 0.5f * Load;
    internal static float Noise => 1f + Load;
    internal static float AudioVolume => 0.65f + 0.35f * Load;
}

internal static class JumpSounds
{
    private static AudioClip[] startClips;
    private static AudioClip[] landClips;
    private static AudioClip[] grassStartClips;
    private static AudioClip[] grassLandClips;
    private static int nextStart;
    private static int nextLand;

    internal static bool UseGrass
    {
        get
        {
            string scene = SceneManager.GetActiveScene().name;
            return scene == "01_Nest" || scene == "03_Settlement";
        }
    }

    private static AudioClip[] Load(string surface, string kind) => new[]
    {
        Resources.Load<AudioClip>($"JumpSfx/Footsteps_{surface}_Jump_{kind}_01"),
        Resources.Load<AudioClip>($"JumpSfx/Footsteps_{surface}_Jump_{kind}_02"),
        Resources.Load<AudioClip>($"JumpSfx/Footsteps_{surface}_Jump_{kind}_03")
    };

    public static void StartJump()
    {
        if (UseGrass)
        {
            grassStartClips ??= Load("Grass", "Start");
            Play(grassStartClips, ref nextStart);
        }
        else
        {
            startClips ??= Load("Tile", "Start");
            Play(startClips, ref nextStart);
        }
    }

    public static void Land()
    {
        var equipment = Object.FindFirstObjectByType<ItemEquipment>();
        var profile = equipment != null ? equipment.Equipped : null;
        if (profile != null && profile.item != null && profile.item.id == "squeaky_shoes" && profile.footstepClip != null)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySfx(profile.footstepClip, CarriedWeightEffects.AudioVolume);
            return;
        }

        if (UseGrass)
        {
            grassLandClips ??= Load("Grass", "Land");
            Play(grassLandClips, ref nextLand);
        }
        else
        {
            landClips ??= Load("Tile", "Land");
            Play(landClips, ref nextLand);
        }
    }

    private static void Play(AudioClip[] clips, ref int next)
    {
        var clip = clips[next];
        next = (next + 1) % clips.Length;
        if (clip != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySfx(clip, CarriedWeightEffects.AudioVolume);
    }
}
