using System;
using System.Collections.Generic;
using UnityEngine;

// 둥지 창고 그리드(가로 고정, 행은 기본 + 추가 행). 총명의 GridInventory와 별개의 독립 구현이다.
// 물건은 iconSize만큼 칸을 차지하고 회전하지 않는다. 겹침·범위 밖 배치는 거부한다.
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

    public bool CanPlace(ItemData item, Vector2Int origin)
    {
        return item != null && StorageGridLayout.Fits(Occupied(), origin, StorageGridLayout.SizeOf(item), columns, Rows);
    }

    public bool CanAdd(ItemData item)
    {
        return item != null && StorageGridLayout.FindFirstFit(Occupied(), StorageGridLayout.SizeOf(item), columns, Rows, out _);
    }

    public bool TryAdd(ItemData item)
    {
        if (item == null || !StorageGridLayout.FindFirstFit(Occupied(), StorageGridLayout.SizeOf(item), columns, Rows, out Vector2Int origin))
        {
            return false;
        }

        items.Add(new StoredItem(item, origin));
        OnChanged?.Invoke();
        return true;
    }

    public bool TryPlace(ItemData item, Vector2Int origin)
    {
        if (!CanPlace(item, origin))
        {
            return false;
        }

        items.Add(new StoredItem(item, origin));
        OnChanged?.Invoke();
        return true;
    }

    public bool RemoveAt(Vector2Int cell)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (Covers(items[i], cell))
            {
                items.RemoveAt(i);
                OnChanged?.Invoke();
                return true;
            }
        }

        return false;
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

        items.RemoveAt(best);
        OnChanged?.Invoke();
        return true;
    }

    public bool CanMove(Vector2Int fromCell, Vector2Int toOrigin)
    {
        int index = IndexAt(fromCell);
        if (index < 0)
        {
            return false;
        }

        StoredItem stored = items[index];
        return StorageGridLayout.Fits(Occupied(index), toOrigin, StorageGridLayout.SizeOf(stored.item), columns, Rows);
    }

    public bool TryMove(Vector2Int fromCell, Vector2Int toOrigin)
    {
        int index = IndexAt(fromCell);
        if (index < 0)
        {
            return false;
        }

        StoredItem stored = items[index];
        if (stored.origin == toOrigin)
        {
            return true; // 같은 위치: 변경 아님(이벤트 없음)
        }

        if (!StorageGridLayout.Fits(Occupied(index), toOrigin, StorageGridLayout.SizeOf(stored.item), columns, Rows))
        {
            return false;
        }

        items[index] = new StoredItem(stored.item, toOrigin);
        OnChanged?.Invoke();
        return true;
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
                StorageGridLayout.Occupy(occupied, items[i].origin, StorageGridLayout.SizeOf(items[i].item));
            }
        }

        return occupied;
    }

    private static bool Covers(StoredItem stored, Vector2Int cell)
    {
        Vector2Int size = StorageGridLayout.SizeOf(stored.item);
        return cell.x >= stored.origin.x && cell.x < stored.origin.x + size.x
            && cell.y >= stored.origin.y && cell.y < stored.origin.y + size.y;
    }

    private static bool IsBefore(Vector2Int a, Vector2Int b)
    {
        return a.y < b.y || (a.y == b.y && a.x < b.x);
    }
}
