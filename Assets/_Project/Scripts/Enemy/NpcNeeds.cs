using System;
using UnityEngine;

// Six needs in 0..100 (100 = fully satisfied). They decay over time; activities restore them.
[Serializable]
public sealed class NpcNeeds
{
    public const int Count = 6;

    [Tooltip("Points lost per minute, in NpcNeed order: Hunger, Bladder, Energy, Fun, Hygiene, Chores.")]
    [SerializeField] private float[] decayPerMinute = { 3.5f, 2.5f, 2f, 6f, 2.5f, 4f };
    [SerializeField] private float[] start = { 70f, 60f, 85f, 55f, 75f, 50f };

    private readonly float[] values = new float[Count];

    public float this[NpcNeed need] => values[(int)need];

    public void Reset(System.Random random)
    {
        for (int i = 0; i < Count; i++)
            values[i] = Mathf.Clamp(start[i] + (float)(random.NextDouble() * 20.0 - 10.0), 0f, 100f);
    }

    public void Decay(float deltaTime)
    {
        for (int i = 0; i < Count; i++)
            values[i] = Mathf.Max(0f, values[i] - decayPerMinute[i] * deltaTime / 60f);
    }

    public void Restore(NpcNeed need, float amount)
    {
        int i = (int)need;
        values[i] = Mathf.Clamp(values[i] + amount, 0f, 100f);
    }

    // 0 = satisfied, 1 = empty. Squared so urgent needs dominate the choice.
    public float Urgency(NpcNeed need)
    {
        float deficit = 1f - values[(int)need] / 100f;
        return deficit * deficit;
    }

    public string Describe()
    {
        var names = Enum.GetNames(typeof(NpcNeed));
        var s = new System.Text.StringBuilder();
        for (int i = 0; i < Count; i++)
            s.Append(names[i]).Append(' ').Append(values[i].ToString("F0")).Append("  ");
        return s.ToString();
    }
}
