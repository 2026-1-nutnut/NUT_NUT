using System;
using UnityEngine;

[Serializable]
internal sealed class CasinoPlayDay
{
    internal const int MaxBet = 500;
    internal const int PokerLimit = 3;
    internal static CasinoPlayDay Current { get; private set; } = new();

    public int day, pokerHands, slotSpins;
    public int deadline = 1, round = 1, spinsLeft = AcornSlotRun.SpinsPerRound;
    public long progress;
    public bool failed;

    internal int PokerRemaining => PokerLimit - pokerHands;
    internal int SlotRemaining => AcornSlotRun.SpinsPerRound - slotSpins;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Current = new CasinoPlayDay();

    internal static CasinoPlayDay Capture(int today)
    {
        Current.BeginDay(today);
        return (CasinoPlayDay)Current.MemberwiseClone();
    }

    internal static void Restore(int today, CasinoPlayDay saved = null)
    {
        Current = saved == null ? new CasinoPlayDay() : (CasinoPlayDay)saved.MemberwiseClone();
        Current.BeginDay(today);
    }

    internal bool ValidFor(int today) =>
        day == today && pokerHands >= 0 && pokerHands <= PokerLimit &&
        slotSpins >= 0 && slotSpins <= AcornSlotRun.SpinsPerRound &&
        spinsLeft >= 0 && spinsLeft <= AcornSlotRun.SpinsPerRound &&
        round >= 1 && round <= 3 && deadline >= 1 && deadline <= 1 + (int.MaxValue - 36) / 24 &&
        progress >= 0 && progress <= 3L * AcornSlotRun.SpinsPerRound * MaxBet * AcornSlotRun.MaximumBoardPrize &&
        (spinsLeft == 0 || spinsLeft == AcornSlotRun.SpinsPerRound || spinsLeft + slotSpins == AcornSlotRun.SpinsPerRound) &&
        (!failed || (spinsLeft == 0 && round == 3));

    internal void BeginDay(int today)
    {
        if (day == today) return;
        // A partially played round belongs to the day on which it was started.
        // Its winnings still count towards the three-round goal.
        if (slotSpins > 0 && spinsLeft < AcornSlotRun.SpinsPerRound) spinsLeft = 0;
        day = today;
        pokerHands = slotSpins = 0;
    }

    internal void RecordSlot(AcornSlotRun slot)
    {
        round = slot.Round;
        deadline = slot.Deadline;
        spinsLeft = slot.Spins;
        progress = slot.Progress;
        failed = slot.Failed;
    }
}
