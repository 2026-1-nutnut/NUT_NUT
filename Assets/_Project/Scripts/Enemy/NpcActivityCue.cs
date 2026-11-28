using System;
using UnityEngine;

// Small depth-tested signs that leave the activity itself visible and disappear behind room geometry.
internal sealed class NpcActivityCue : IDisposable
{
    internal const float WarningSeconds = 3f;

    private static readonly Color Ink = new Color(0.055f, 0.10f, 0.13f, 0.95f);
    private static readonly Color Aqua = new Color(0.65f, 1f, 0.90f);
    private static readonly Color Gold = new Color(1f, 0.77f, 0.36f);
    private readonly GameObject root;
    private readonly Sprite soundSprite;
    private readonly Sprite pipSprite;
    private readonly SpriteRenderer sound;
    private readonly SpriteRenderer[] pips = new SpriteRenderer[3];

    internal NpcActivityCue(Transform owner)
    {
        root = new GameObject("Activity Timing and Sound Cue");
        root.transform.SetParent(owner, false);
        soundSprite = DrawSprite(96, 64, 180f, SoundPixel);
        pipSprite = DrawSprite(32, 32, 320f, p => Layer(new Color(0.06f, 0.10f, 0.13f),
            14.5f - p.magnitude, Color.white, 10.5f - p.magnitude));
        sound = CreateRenderer("Movement noise covered", soundSprite);
        for (int i = 0; i < pips.Length; i++) pips[i] = CreateRenderer("Time remaining", pipSprite);
    }

    internal void Show(Camera camera, Vector3 head, bool coversNoise, float secondsRemaining)
    {
        bool ending = secondsRemaining > 0f && secondsRemaining <= WarningSeconds;
        root.SetActive(true);
        var view = camera.transform;
        var position = head + Vector3.up * 0.57f;
        root.transform.SetPositionAndRotation(position, view.rotation * Quaternion.Euler(0f, 180f, 0f));
        root.transform.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(view.position, position) / 4.5f, 0.76f, 1.4f);
        sound.enabled = coversNoise;
        sound.transform.localScale = Vector3.one * (1f + 0.055f * Mathf.Sin(Time.time * 5f));
        int remainingPips = Mathf.CeilToInt(Mathf.Min(secondsRemaining, WarningSeconds));
        for (int i = 0; i < pips.Length; i++)
        {
            var pip = pips[i];
            pip.enabled = ending;
            pip.transform.localPosition = new Vector3((i - 1) * 0.10f, coversNoise ? -0.20f : 0f, 0.01f);
            pip.color = i < remainingPips ? Gold : new Color(0.38f, 0.42f, 0.41f, 0.65f);
        }
    }

    internal void Hide() => root.SetActive(false);

    public void Dispose()
    {
        DestroySprite(soundSprite);
        DestroySprite(pipSprite);
        UnityEngine.Object.Destroy(root);
    }

    private SpriteRenderer CreateRenderer(string name, Sprite sprite)
    {
        var item = new GameObject(name);
        item.transform.SetParent(root.transform, false);
        var renderer = item.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        return renderer;
    }

    private static Color SoundPixel(Vector2 p)
    {
        var core = new Vector2(Mathf.Max(0f, Mathf.Abs(p.x) - 18f), Mathf.Max(0f, Mathf.Abs(p.y) - 1f));
        float shape = 25f - core.magnitude;
        float speaker = Mathf.Max(Box(p + new Vector2(22f, 0f), new Vector2(5f, 7f)),
            Mathf.Min(p.x + 20f, -7f - p.x, 12f - Mathf.Abs(p.y) + (p.x + 7f) * 0.55f));
        var wave = p + new Vector2(9f, 0f);
        float waveInk = Mathf.Min(wave.x - Mathf.Abs(wave.y) * 0.68f, Mathf.Max(
            1.6f - Mathf.Abs(wave.magnitude - 13f), 1.6f - Mathf.Abs(wave.magnitude - 22f)));
        var plate = Layer(new Color(0.20f, 0.54f, 0.49f), shape, Ink, shape - 2f);
        return Color.Lerp(plate, Aqua, Coverage(Mathf.Max(speaker, waveInk)));
    }

    private static float Box(Vector2 p, Vector2 half) => Mathf.Min(half.x - Mathf.Abs(p.x), half.y - Mathf.Abs(p.y));
    private static float Coverage(float distance) => Mathf.Clamp01(distance + 0.5f);

    private static Color Layer(Color back, float backDistance, Color front, float frontDistance)
    {
        back.a *= Coverage(backDistance);
        return Color.Lerp(back, front, Coverage(frontDistance));
    }

    private static Sprite DrawSprite(int width, int height, float pixelsPerUnit, Func<Vector2, Color> pixel)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var colors = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                colors[y * width + x] = pixel(new Vector2(x + 0.5f - width * 0.5f, y + 0.5f - height * 0.5f));
        texture.SetPixels32(colors);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f,
            pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    private static void DestroySprite(Sprite sprite)
    {
        UnityEngine.Object.Destroy(sprite.texture);
        UnityEngine.Object.Destroy(sprite);
    }
}
