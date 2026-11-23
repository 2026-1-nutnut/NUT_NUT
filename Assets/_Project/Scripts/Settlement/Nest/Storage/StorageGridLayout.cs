using System.Collections.Generic;
using UnityEngine;

// 그리드 자동 배치 계산(왼쪽 위부터 가로로 처음 들어가는 자리). 창고 구현과 가방 표시가 같은 규칙을 쓴다.
public static class StorageGridLayout
{
    // 물건 크기(회전 없음). 최소 1×1.
    public static Vector2Int SizeOf(ItemData item)
    {
        if (item == null)
        {
            return Vector2Int.one;
        }

        return new Vector2Int(Mathf.Max(1, item.iconSize.x), Mathf.Max(1, item.iconSize.y));
    }

    // 회전하면 가로·세로가 바뀐다.
    public static Vector2Int SizeOf(ItemData item, bool rotated)
    {
        Vector2Int size = SizeOf(item);
        return rotated ? new Vector2Int(size.y, size.x) : size;
    }

    public static bool Fits(HashSet<Vector2Int> occupied, Vector2Int origin, Vector2Int size, int columns, int rows)
    {
        if (origin.x < 0 || origin.y < 0 || origin.x + size.x > columns || origin.y + size.y > rows)
        {
            return false;
        }

        for (int y = 0; y < size.y; y++)
        {
            for (int x = 0; x < size.x; x++)
            {
                if (occupied.Contains(new Vector2Int(origin.x + x, origin.y + y)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    public static bool FindFirstFit(HashSet<Vector2Int> occupied, Vector2Int size, int columns, int rows, out Vector2Int origin)
    {
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                var candidate = new Vector2Int(x, y);
                if (Fits(occupied, candidate, size, columns, rows))
                {
                    origin = candidate;
                    return true;
                }
            }
        }

        origin = default;
        return false;
    }

    public static void Occupy(HashSet<Vector2Int> occupied, Vector2Int origin, Vector2Int size)
    {
        for (int y = 0; y < size.y; y++)
        {
            for (int x = 0; x < size.x; x++)
            {
                occupied.Add(new Vector2Int(origin.x + x, origin.y + y));
            }
        }
    }

    // 행 수 제한 없이 순서대로 자동 배치한다(가방 표시용). 결과 행 수는 minRows 이상.
    // 열 수보다 넓은 물건은 열 수에 맞춰 잘라 표시한다.
    public static int AutoLayout(IReadOnlyList<ItemData> items, int columns, int minRows, List<Vector2Int> origins, List<Vector2Int> sizes)
    {
        origins.Clear();
        sizes.Clear();
        columns = Mathf.Max(1, columns);
        var occupied = new HashSet<Vector2Int>();
        int usedRows = 0;
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Vector2Int size = SizeOf(items[i]);
                size.x = Mathf.Min(size.x, columns);
                // 지금까지 쓴 행 아래로 한 물건 높이만큼 여유를 두면 반드시 자리가 있다.
                FindFirstFit(occupied, size, columns, usedRows + size.y, out Vector2Int origin);
                Occupy(occupied, origin, size);
                origins.Add(origin);
                sizes.Add(size);
                usedRows = Mathf.Max(usedRows, origin.y + size.y);
            }
        }

        return Mathf.Max(minRows, usedRows);
    }
}
