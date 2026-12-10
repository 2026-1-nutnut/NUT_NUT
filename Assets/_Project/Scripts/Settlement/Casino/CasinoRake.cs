using System;

internal static class CasinoRake
{
    // Draw one of ten equally likely offsets; Random.Next() has int.MaxValue outcomes.
    internal static int DrawOffset(Random random)
    {
        int sample;
        do { sample = random.Next(); } while (sample >= int.MaxValue - int.MaxValue % 10);
        return sample % 10;
    }

    // Charge exactly one acorn per ten on average, even for a one-acorn win.
    internal static long Fee(long gross, int offset) => gross / 10 + (gross % 10 + offset) / 10;
}
