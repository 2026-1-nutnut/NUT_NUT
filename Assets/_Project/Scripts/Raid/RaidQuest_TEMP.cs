using System;
using System.Collections.Generic;
using UnityEngine;

// Temporary quest state survives the single-mode transition between town and raid.
internal static class RaidQuest_TEMP
{
    internal sealed class Definition
    {
        internal readonly string Name, Description, Item, Item2;
        internal readonly int Total, Types, Count, Count2, Seconds;
        internal readonly bool NoChase, Hide, Chase, EscapeChase;
        internal Definition(string name, string description, int total = 0, int types = 0,
            string item = null, int count = 0, string item2 = null, int count2 = 0,
            int seconds = 0, bool noChase = false, bool hide = false, bool chase = false, bool escapeChase = false)
        {
            Name = name; Description = description; Total = total; Types = types; Item = item; Count = count;
            Item2 = item2; Count2 = count2; Seconds = seconds; NoChase = noChase; Hide = hide;
            Chase = chase; EscapeChase = escapeChase;
        }
    }

    internal static readonly Definition[] Definitions =
    {
        new("오늘의 수확", "아이템 5개를 가진 채 탈출", total: 5),
        new("다양한 전리품", "서로 다른 아이템 4종을 가진 채 탈출", types: 4),
        new("욕심쟁이", "아이템 8개를 가진 채 탈출", total: 8),
        new("도토리 부탁", "도토리 5개를 가진 채 탈출", item: "acorn", count: 5),
        new("가을 간식", "밤 3개를 가진 채 탈출", item: "chestnut", count: 3),
        new("폭신한 부탁", "솜 3개를 가진 채 탈출", item: "cotton", count: 3),
        new("천이 필요해", "헝겊 3개를 가진 채 탈출", item: "cloth", count: 3),
        new("찻시간 준비", "찻주전자 1개를 가진 채 탈출", item: "ceramic_teapot", count: 1),
        new("액자 수집", "액자 2개를 가진 채 탈출", item: "picture_frame*", count: 2),
        new("특별한 선물", "게임기 1개를 가진 채 탈출", item: "game_console", count: 1),
        new("조금 더 챙겨요", "찻주전자와 다른 아이템 3개를 가진 채 탈출", total: 4, item: "ceramic_teapot", count: 1),
        new("가을 보따리", "도토리와 밤을 각각 2개 가진 채 탈출", item: "acorn", count: 2, item2: "chestnut", count2: 2),
        new("둥지 꾸미기", "액자와 다른 아이템 3종을 가진 채 탈출", types: 4, item: "picture_frame*", count: 1),
        new("서두르는 수집가", "6분 안에 아이템 4개를 가진 채 탈출", total: 4, seconds: 360),
        new("빠른 손놀림", "5분 안에 서로 다른 아이템 3종을 가진 채 탈출", types: 3, seconds: 300),
        new("들키지 않는 수집가", "발각되지 않고 아이템 4개를 가진 채 탈출", total: 4, noChase: true),
        new("숨어서 한숨", "은신처를 이용하고 아이템 4개를 가진 채 탈출", total: 4, hide: true),
        new("위기를 넘겨라", "발각된 뒤 기절하지 않고 아이템 3개를 가진 채 탈출", total: 3, chase: true),
        new("침착한 귀환", "추격을 따돌리고 아이템 4개를 가진 채 탈출", total: 4, escapeChase: true),
        new("알찬 밤", "7분 안에 서로 다른 아이템 5종을 가진 채 탈출", types: 5, seconds: 420)
    };

    internal sealed class QuestProgress
    {
        internal Definition Quest;
        internal readonly Dictionary<string, int> Collected = new();
        internal int CollectedTotal;
        internal bool Completed, Expired;
    }

    internal static readonly List<QuestProgress> Active = new();
    internal static bool HasActive => Active.Count > 0;
    internal static bool HasPending => Active.Exists(q => !q.Completed && !q.Expired);
    internal static bool InRaid, WasChased, EscapedChase, Hid, Failed, SpawnFailed;
    internal static float StartedAt;
    internal static string LastResult;
    internal static int BoardDay = -1;
    internal static int Attempts;
    private static readonly Dictionary<string, int> baseline = new();
    internal static readonly int[] Offers = { -1, -1, -1 };
    internal static readonly bool[] Rerolled = new bool[3];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Reset()
    {
        Active.Clear(); InRaid = WasChased = EscapedChase = Hid = Failed = SpawnFailed = false;
        StartedAt = 0; LastResult = null; BoardDay = -1; Attempts = 0;
        baseline.Clear();
        for (int i = 0; i < 3; i++) { Offers[i] = -1; Rerolled[i] = false; }
    }

    internal static bool Matches(string pattern, string id) => pattern != null && id != null &&
        (pattern.EndsWith("*") ? id.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.Ordinal) : id == pattern);

    internal static void BeginRaid()
    {
        if (!HasPending) return;
        InRaid = true; WasChased = EscapedChase = Hid = Failed = SpawnFailed = false; StartedAt = Time.time;
        baseline.Clear();
        foreach (var pair in InventoryCounts(InventoryProvider.Current)) baseline[pair.Key] = pair.Value;
    }

    internal static Dictionary<string, int> InventoryCounts(IInventory inventory)
    {
        var counts = new Dictionary<string, int>();
        void Add(ItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.id)) return;
            counts.TryGetValue(item.id, out int count); counts[item.id] = count + 1;
        }
        if (inventory != null)
        {
            foreach (var item in inventory.GetItems()) Add(item);
            Add(inventory.GetPouch());
        }
        return counts;
    }

    internal static Dictionary<string, int> CurrentLoot(IInventory inventory)
    {
        var counts = InventoryCounts(inventory);
        foreach (var pair in baseline)
            if (counts.TryGetValue(pair.Key, out int count)) counts[pair.Key] = Math.Max(0, count - pair.Value);
        return counts;
    }

    internal static void FinishRaid(RaidEndReason reason, IInventory inventory)
    {
        if (!InRaid || !HasActive) return;
        if (SpawnFailed) { InRaid = false; return; }
        Attempts++;
        var loot = CurrentLoot(inventory);
        foreach (var state in Active)
        {
            if (state.Completed || state.Expired) continue;
            var quest = state.Quest;
            bool valid = reason == RaidEndReason.Extracted && (!quest.NoChase || !WasChased) &&
                (!quest.Hide || Hid) && (!quest.Chase || WasChased) && (!quest.EscapeChase || EscapedChase) &&
                (quest.Seconds <= 0 || Time.time - StartedAt < quest.Seconds);
            if (!valid) continue;
            foreach (var pair in loot)
            {
                if (pair.Value <= 0) continue;
                state.Collected.TryGetValue(pair.Key, out int count);
                state.Collected[pair.Key] = count + pair.Value;
                state.CollectedTotal += pair.Value;
            }
        }
        InRaid = false;
        foreach (var state in Active)
        {
            if (state.Completed || state.Expired) continue;
            if (reason == RaidEndReason.Extracted && Evaluate(state, null, out _)) state.Completed = true;
            else if (Attempts >= 3) state.Expired = true;
        }
    }

    internal static void ReconcileLostItems(Dictionary<string, int> before, IInventory inventory)
    {
        var after = InventoryCounts(inventory);
        foreach (var state in Active)
        {
            if (state.Completed) continue;
            foreach (var pair in before)
            {
                after.TryGetValue(pair.Key, out int remaining);
                int lost = Math.Max(0, pair.Value - remaining);
                if (lost == 0 || !state.Collected.TryGetValue(pair.Key, out int credited)) continue;
                int removed = Math.Min(lost, credited);
                if (credited == removed) state.Collected.Remove(pair.Key);
                else state.Collected[pair.Key] = credited - removed;
                state.CollectedTotal -= removed;
            }
        }
    }

    internal static bool Evaluate(QuestProgress state, IInventory inventory, out string progress)
    {
        var quest = state?.Quest;
        if (quest == null) { progress = ""; return false; }
        int total = 0, first = 0, second = 0;
        var kinds = new HashSet<string>();
        var counts = new Dictionary<string, int>(state.Collected);
        if (InRaid && inventory != null)
        {
            foreach (var pair in CurrentLoot(inventory))
            { counts.TryGetValue(pair.Key, out int old); counts[pair.Key] = old + pair.Value; }
        }
        foreach (var pair in counts)
        {
            if (pair.Value <= 0) continue;
            total += pair.Value; kinds.Add(pair.Key);
            if (Matches(quest.Item, pair.Key)) first += pair.Value;
            if (Matches(quest.Item2, pair.Key)) second += pair.Value;
        }
        var lines = new List<string>();
        bool done = true;
        if (quest.Total > 0)
        {
            int current = quest.Name == "조금 더 챙겨요" ? total - first : total;
            int target = quest.Name == "조금 더 챙겨요" ? 3 : quest.Total;
            lines.Add($"{(quest.Name == "조금 더 챙겨요" ? "다른 아이템" : "아이템")} {Math.Min(current, target)}/{target}");
            done &= current >= target;
        }
        if (quest.Types > 0)
        {
            int current = kinds.Count, target = quest.Types;
            if (quest.Name == "둥지 꾸미기")
            {
                foreach (string id in kinds) if (Matches(quest.Item, id)) current--;
                target = 3;
            }
            lines.Add($"종류 {Math.Min(current, target)}/{target}"); done &= current >= target;
        }
        if (quest.Item != null) { lines.Add($"필수 아이템 {Math.Min(first, quest.Count)}/{quest.Count}"); done &= first >= quest.Count; }
        if (quest.Item2 != null) { lines.Add($"두 번째 아이템 {Math.Min(second, quest.Count2)}/{quest.Count2}"); done &= second >= quest.Count2; }
        if (InRaid && quest.Hide) { lines.Add(Hid ? "은신 완료" : "은신 0/1"); done &= Hid; }
        if (InRaid && quest.Chase) { lines.Add(WasChased ? "발각 완료" : "발각 0/1"); done &= WasChased; }
        if (InRaid && quest.EscapeChase) { lines.Add(EscapedChase ? "추격 따돌림 완료" : "추격 따돌림 0/1"); done &= EscapedChase; }
        if (InRaid && quest.NoChase) { lines.Add(WasChased ? "발각됨" : "발각 없음"); done &= !WasChased; }
        if (InRaid && quest.Seconds > 0)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt(quest.Seconds - (Time.time - StartedAt)));
            lines.Add($"남은 시간 {left / 60:00}:{left % 60:00}");
            done &= left > 0;
        }
        progress = string.Join("  ·  ", lines);
        return done && !Failed;
    }
}
