using System;
using System.Collections.Generic;
using UnityEngine;

// 둥지 창고 그리드(가로 고정, 행은 기본 + 추가 행). 총명의 GridInventory와 별개의 독립 구현이다.
// 물건은 iconSize만큼 칸을 차지하고 회전하지 않는다. 겹침·범위 밖 배치는 거부한다. 같은 아이템은 한도(StorageStackRule)까지 한 칸에 뭉친다.
public class NestStorage : IStorageContainer
{
    private readonly List<StoredItem> items = new List<StoredItem>();
    private readonly int columns;
    private readonly int baseRows;
    private int extraRows;

    public NestStorage(int columns, int baseRows)
    {
        this.columns = Mathf.Max(1, columns);
        this.baseRows = Mathf.Max(1, baseRows);
    }

    public int Columns => columns;
    public int Rows => baseRows + extraRows;
    public int ExtraRows => extraRows;
    public IReadOnlyList<StoredItem> Items => items;

    public event Action OnChanged;

    // 추가 행은 늘리기만 한다(줄이지 않는다). 기존 물건 위치는 그대로다.
    public bool SetExtraRows(int rows)
    {
        if (rows <= extraRows)
        {
            return false;
        }

        extraRows = rows;
        OnChanged?.Invoke();
        return true;
    }

    public bool CanPlace(ItemData item, Vector2Int origin, bool rotated = false)
    {
        return item != null && StorageGridLayout.Fits(Occupied(), origin, StorageGridLayout.SizeOf(item, rotated), columns, Rows);
    }

    public bool CanAdd(ItemData item)
    {
        if (item == null)
        {
            return false;
        }

        return FindOpenStack(item) >= 0
            || StorageGridLayout.FindFirstFit(Occupied(), StorageGridLayout.SizeOf(item), columns, Rows, out _);
    }

    public bool TryAdd(ItemData item)
    {
        if (item == null)
        {
            return false;
        }

        int open = FindOpenStack(item);
        if (open >= 0)
        {
            StoredItem stack = items[open];
            stack.count++;
            items[open] = stack;
            OnChanged?.Invoke();
            return true;
        }

        if (!StorageGridLayout.FindFirstFit(Occupied(), StorageGridLayout.SizeOf(item), columns, Rows, out Vector2Int origin))
        {
            return false;
        }

        items.Add(new StoredItem(item, origin, 1));
        OnChanged?.Invoke();
        return true;
    }

    public int TryPlace(ItemData item, int count, Vector2Int origin, bool rotated = false)
    {
        if (item == null || count <= 0)
        {
            return 0;
        }

        int limit = StorageStackRule.Limit(item);
        int target = IndexAt(origin);
        if (target >= 0)
        {
            // 같은 아이템 뭉치 위: 여유만큼 합친다. 다른 아이템이거나 가득이면 0.
            StoredItem stack = items[target];
            int room = stack.item == item ? limit - stack.count : 0;
            int merged = Mathf.Min(count, Mathf.Max(0, room));
            if (merged <= 0)
            {
                return 0;
            }

            stack.count += merged;
            items[target] = stack;
            OnChanged?.Invoke();
            return merged;
        }

        if (!CanPlace(item, origin, rotated))
        {
            return 0;
        }

        int placed = Mathf.Min(count, limit);
        items.Add(new StoredItem(item, origin, placed, rotated));
        OnChanged?.Invoke();
        return placed;
    }

    public int RemoveAt(Vector2Int cell, int amount)
    {
        int index = IndexAt(cell);
        if (index < 0 || amount <= 0)
        {
            return 0;
        }

        StoredItem stack = items[index];
        int taken = Mathf.Min(amount, stack.count);
        stack.count -= taken;
        if (stack.count <= 0)
        {
            items.RemoveAt(index);
        }
        else
        {
            items[index] = stack;
        }

        OnChanged?.Invoke();
        return taken;
    }

    public bool Remove(ItemData item)
    {
        int best = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].item != item)
            {
                continue;
            }

            if (best < 0 || IsBefore(items[i].origin, items[best].origin))
            {
                best = i;
            }
        }

        if (best < 0)
        {
            return false;
        }

        RemoveAt(items[best].origin, 1);
        return true;
    }

    public bool CanMove(Vector2Int fromCell, Vector2Int toOrigin)
    {
        int i = IndexAt(fromCell);
        return i >= 0 && CanMove(fromCell, toOrigin, items[i].rotated);
    }

    public bool TryMove(Vector2Int fromCell, Vector2Int toOrigin)
    {
        int i = IndexAt(fromCell);
        return i >= 0 && TryMove(fromCell, toOrigin, items[i].rotated);
    }

    public bool CanMove(Vector2Int fromCell, Vector2Int toOrigin, bool rotated)
    {
        int index = IndexAt(fromCell);
        if (index < 0)
        {
            return false;
        }

        StoredItem stored = items[index];
        if (stored.origin == toOrigin && stored.rotated == rotated)
        {
            return true;
        }

        int target = IndexAt(toOrigin);
        if (target >= 0 && target != index && items[target].item == stored.item)
        {
            return StorageStackRule.Limit(stored.item) - items[target].count > 0;
        }

        return StorageGridLayout.Fits(Occupied(index), toOrigin, StorageGridLayout.SizeOf(stored.item, rotated), columns, Rows);
    }

    public bool TryMove(Vector2Int fromCell, Vector2Int toOrigin, bool rotated)
    {
        int index = IndexAt(fromCell);
        if (index < 0)
        {
            return false;
        }

        StoredItem stored = items[index];
        if (stored.origin == toOrigin && stored.rotated == rotated)
        {
            return true; // 같은 위치와 방향: 변경 아님(이벤트 없음)
        }

        int target = IndexAt(toOrigin);
        if (target >= 0 && target != index && items[target].item == stored.item)
        {
            // 같은 아이템 뭉치 위: 여유만큼만 합치고 나머지는 원래 칸에 남긴다.
            int room = StorageStackRule.Limit(stored.item) - items[target].count;
            int moved = Mathf.Min(stored.count, room);
            if (moved <= 0)
            {
                return false;
            }

            StoredItem merged = items[target];
            merged.count += moved;
            items[target] = merged;
            stored.count -= moved;
            if (stored.count <= 0)
            {
                items.RemoveAt(index);
            }
            else
            {
                items[index] = stored;
            }

            OnChanged?.Invoke();
            return true;
        }

        if (!StorageGridLayout.Fits(Occupied(index), toOrigin, StorageGridLayout.SizeOf(stored.item, rotated), columns, Rows))
        {
            return false;
        }

        stored.origin = toOrigin;
        stored.rotated = rotated;
        items[index] = stored;
        OnChanged?.Invoke();
        return true;
    }

    // 같은 아이템이고 여유 있는 첫 뭉치(왼쪽 위부터 가로 순)의 인덱스. 없으면 -1.
    private int FindOpenStack(ItemData item)
    {
        int limit = StorageStackRule.Limit(item);
        int best = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].item != item || items[i].count >= limit)
            {
                continue;
            }

            if (best < 0 || IsBefore(items[i].origin, items[best].origin))
            {
                best = i;
            }
        }

        return best;
    }

    private int IndexAt(Vector2Int cell)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (Covers(items[i], cell))
            {
                return i;
            }
        }

        return -1;
    }

    // skipIndex의 물건은 빈 칸으로 본다(-1이면 모두 포함).
    private HashSet<Vector2Int> Occupied(int skipIndex = -1)
    {
        var occupied = new HashSet<Vector2Int>();
        for (int i = 0; i < items.Count; i++)
        {
            if (i != skipIndex)
            {
                StorageGridLayout.Occupy(occupied, items[i].origin, StorageGridLayout.SizeOf(items[i].item, items[i].rotated));
            }
        }

        return occupied;
    }

    private static bool Covers(StoredItem stored, Vector2Int cell)
    {
        Vector2Int size = StorageGridLayout.SizeOf(stored.item, stored.rotated);
        return cell.x >= stored.origin.x && cell.x < stored.origin.x + size.x
            && cell.y >= stored.origin.y && cell.y < stored.origin.y + size.y;
    }

    private static bool IsBefore(Vector2Int a, Vector2Int b)
    {
        return a.y < b.y || (a.y == b.y && a.x < b.x);
    }
}
