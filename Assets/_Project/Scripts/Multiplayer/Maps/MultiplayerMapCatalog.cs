using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutNut.Multiplayer
{
    public static class MultiplayerMapCatalog
    {
        public static IReadOnlyList<MultiplayerMapDefinition> Load()
        {
            var definitions = Resources.LoadAll<MultiplayerMapDefinition>("MultiplayerMaps");
            var sceneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ambiguousNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                var name = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (!sceneNames.Add(name)) ambiguousNames.Add(name);
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var duplicated = new HashSet<string>(StringComparer.Ordinal);
            foreach (var map in definitions)
            {
                if (!ids.Add(map.Id)) duplicated.Add(map.Id);
            }

            var result = new List<MultiplayerMapDefinition>(definitions.Length);
            foreach (var map in definitions)
            {
                if (!IsValidId(map.Id) || duplicated.Contains(map.Id) || map.ContentVersion < 1 ||
                    string.IsNullOrWhiteSpace(map.DisplayName))
                {
                    Debug.LogError($"Invalid multiplayer map '{map.name}'. Check its unique ID, name and version.", map);
                    continue;
                }

                int index = string.IsNullOrEmpty(map.ScenePath) ? -1 : SceneUtility.GetBuildIndexByScenePath(map.ScenePath);
                if (index < 0 || !string.Equals(SceneUtility.GetScenePathByBuildIndex(index), map.ScenePath, StringComparison.Ordinal))
                {
                    Debug.LogError($"Multiplayer map '{map.Id}' has no enabled build scene at '{map.ScenePath}'.", map);
                    continue;
                }
                if (ambiguousNames.Contains(Path.GetFileNameWithoutExtension(map.ScenePath)))
                {
                    Debug.LogError($"Multiplayer map '{map.Id}' shares its scene name with another enabled scene.", map);
                    continue;
                }

                result.Add(map);
            }

            result.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            return result.AsReadOnly();
        }

        public static bool TryResolve(IReadOnlyList<MultiplayerMapDefinition> maps, string id, int contentVersion,
            out MultiplayerMapDefinition map)
        {
            foreach (var candidate in maps)
            {
                if (candidate.Id == id && candidate.ContentVersion == contentVersion)
                {
                    map = candidate;
                    return true;
                }
            }
            map = null;
            return false;
        }

        private static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 48) return false;
            foreach (char ch in id)
            {
                if (!(ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9' || ch == '-' || ch == '_'))
                    return false;
            }
            return true;
        }
    }
}
