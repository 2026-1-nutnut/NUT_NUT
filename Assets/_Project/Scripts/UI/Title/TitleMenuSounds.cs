using UnityEngine;

internal static class TitleMenuSounds
{
    private const int SampleRate = 24000;
    private static readonly int[] Melody = { 67, 71, 74, 76, 74, 71, 69, 66, 64, 67, 71, 74, 72, 69, 67, 62 };
    private static readonly int[] Bass = { 43, 47, 40, 48 };

    public static AudioClip CreateLoop()
    {
        int beat = Mathf.RoundToInt(.48f * SampleRate);
        var samples = new float[beat * Melody.Length];
        for (int index = 0; index < Melody.Length; index++)
            AddNote(samples, index * beat, beat * 2, Melody[index], index % 4 == 0 ? .093f : .068f);
        for (int index = 0; index < Bass.Length; index++)
        {
            AddNote(samples, index * beat * 4, beat * 4, Bass[index], .080f);
            AddNote(samples, (index * 4 + 2) * beat, beat * 2, Bass[index] + 7, .052f);
        }
        return CreateClip("NutNut title loop", samples);
    }

    public static AudioClip CreateSelection()
    {
        var samples = new float[SampleRate / 5];
        AddNote(samples, 0, SampleRate / 8, 76, .18f);
        AddNote(samples, SampleRate / 32, SampleRate / 7, 83, .11f);
        return CreateClip("NutNut menu selection", samples);
    }

    private static void AddNote(float[] mix, int offset, int length, int midi, float volume)
    {
        float frequency = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        for (int sample = 0; sample < length; ++sample)
        {
            float t = (float)sample / SampleRate;
            float phase = t * frequency * 2f * Mathf.PI;
            float envelope = Mathf.Clamp01(t * 130f) * Mathf.Exp(-6f * t) * Mathf.Clamp01((length - sample) / 720f);
            float timbre = Mathf.Sin(phase) + .25f * Mathf.Sin(phase * 2f) + .08f * Mathf.Sin(phase * 3f);
            mix[(offset + sample) % mix.Length] += timbre * envelope * volume;
        }
    }

    private static AudioClip CreateClip(string name, float[] samples)
    {
        var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
