using System;
using System.Globalization;
using UnityEngine;

// Dialogue is plain text. The transparent suffix reserves the final line breaks while typing.
internal sealed class DialogueTypewriter
{
    // One voiced tap per displayed Hangul block, indexed by its medial vowel (ㅏ through ㅣ).
    private const string HangulVowels = "aeaeoeoeoaeeouoeiuuii";
    private const string VoiceKeys = "aeiou";
    private static readonly string[] TapResources =
        { "DialogueTapA", "DialogueTapE", "DialogueTapI", "DialogueTapO", "DialogueTapU", "DialogueTap" };
    private static readonly AudioClip[] taps = new AudioClip[TapResources.Length];
    private string line;
    private int[] letters = Array.Empty<int>();
    private int visible;
    private float progress;
    private Action<string> display;

    public bool IsTyping => visible < letters.Length;

    public void Begin(string text, Action<string> render)
    {
        line = text ?? string.Empty;
        letters = StringInfo.ParseCombiningCharacters(line);
        visible = 0;
        progress = 0f;
        display = render;
        Render();
    }

    public void Tick(float deltaTime, float lettersPerSecond = 30f)
    {
        if (!IsTyping) return;
        // Keep taps distinct even when a frame stalls.
        progress += Mathf.Min(1f, deltaTime * Mathf.Max(1f, lettersPerSecond));
        if (progress < 1f) return;
        progress -= 1f;
        int start = letters[visible++];
        Render();
        if (!char.IsWhiteSpace(line, start) && SoundManager.Instance != null)
        {
            AudioClip tap = GetTap(line[start]);
            if (tap != null) SoundManager.Instance.PlaySfx(tap, 0.35f);
        }
    }

    private static AudioClip GetTap(char letter)
    {
        char vowel = char.ToLowerInvariant(letter);
        if (letter >= '가' && letter <= '힣')
            vowel = HangulVowels[(letter - '가') / 28 % 21];
        int index = VoiceKeys.IndexOf(vowel);
        if (index < 0) index = VoiceKeys.Length;
        if (taps[index] == null) taps[index] = Resources.Load<AudioClip>(TapResources[index]);
        return taps[index];
    }

    public void Complete()
    {
        if (!IsTyping) return;
        visible = letters.Length;
        Render();
    }

    private void Render()
    {
        if (!IsTyping)
        {
            display(line);
            return;
        }
        int end = letters[visible];
        display(line.Substring(0, end) + "<color=#00000000>" + line.Substring(end) + "</color>");
    }
}
