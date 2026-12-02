using System;
using UnityEngine;

// Serialized references keep non-Resources loot available when loading directly from the title.
internal sealed class SaveCatalog : ScriptableObject
{
    [Serializable] private struct Entry { public string guid; public UnityEngine.Object asset; }
    [SerializeField] private Entry[] entries;
    internal string Key(UnityEngine.Object asset)
    {
        if (asset == null) return "";
        foreach (var entry in entries)
            if (entry.asset == asset) return entry.guid;
        throw new InvalidOperationException("저장 목록에 없는 에셋: " + asset.name);
    }

    internal T Resolve<T>(string guid) where T : UnityEngine.Object
    {
        foreach (var entry in entries)
            if (entry.guid == guid && entry.asset is T value) return value;
        throw new FormatException("세이브의 에셋을 찾을 수 없습니다.");
    }
}
