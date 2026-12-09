using UnityEngine;

namespace NutNut.Multiplayer
{
    [CreateAssetMenu(menuName = "NutNut/Multiplayer/Map", fileName = "NewMultiplayerMap")]
    public sealed class MultiplayerMapDefinition : ScriptableObject
    {
        [Tooltip("Stable network ID. Use lowercase letters, digits, hyphens or underscores.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Tooltip("Full path of the enabled scene in the player build, including .unity.")]
        [SerializeField] private string scenePath;
        [Tooltip("Increment when multiplayer geometry, spawn points or interactions change.")]
        [SerializeField, Min(1)] private int contentVersion = 1;

        public string Id => id;
        public string DisplayName => displayName;
        public string ScenePath => scenePath;
        public int ContentVersion => contentVersion;
    }
}
