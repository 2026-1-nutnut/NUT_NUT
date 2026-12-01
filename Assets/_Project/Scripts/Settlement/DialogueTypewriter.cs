using System;
using System.Globalization;
using UnityEngine;

// Dialogue is plain text. The transparent suffix reserves the final line breaks while typing.
internal sealed class DialogueTypewriter
{
    private static AudioClip tap;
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
            if (tap == null) tap = Resources.Load<AudioClip>("DialogueTap");
            if (tap != null) SoundManager.Instance.PlaySfx(tap, 0.35f);
        }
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
