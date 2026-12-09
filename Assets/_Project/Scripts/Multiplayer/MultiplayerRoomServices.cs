using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace NutNut.Multiplayer
{
    /// <summary>The map and goal confirmed together by the room owner.</summary>
    public readonly struct RoomSelection : IEquatable<RoomSelection>
    {
        public string MapId { get; }
        public int ContentVersion { get; }
        public int Goal { get; }
        public int Revision { get; }

        public RoomSelection(string mapId, int contentVersion, int goal, int revision)
        {
            MapId = mapId;
            ContentVersion = contentVersion;
            Goal = goal;
            Revision = revision;
        }

        public bool IsValid => !string.IsNullOrWhiteSpace(MapId) && ContentVersion > 0
            && Goal >= 100 && Goal <= 1000 && Goal % 100 == 0 && Revision > 0;

        public bool Equals(RoomSelection other) =>
            string.Equals(MapId, other.MapId, StringComparison.Ordinal)
            && ContentVersion == other.ContentVersion && Goal == other.Goal && Revision == other.Revision;

        public override bool Equals(object obj) => obj is RoomSelection other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(MapId, ContentVersion, Goal, Revision);
    }

    public interface IRoomConnection : IDisposable
    {
        event Action Changed;
        bool IsHost { get; }
        bool IsOpen { get; }
        bool IsBusy { get; }
        bool IsLocked { get; }
        string Code { get; }
        int PlayerCount { get; }
        RoomSelection Selection { get; }
        Task HostAsync(RoomSelection initial);
        Task JoinAsync(string code);
        Task SelectAsync(RoomSelection value);
        Task LeaveAsync();
        Task<RoomSelection> LockForStartAsync();
        Task UnlockAsync();
    }

    public interface IRoomRoster
    {
        IReadOnlyList<string> PlayerLabels { get; }
        int ReadyPlayerCount { get; }
    }

    // A bag exists only on the authoritative peer for the lifetime of one squirrel's run.
    public interface IRoundBag
    {
        bool TryPickup(ScriptableObject item);
        int Value { get; }
        bool TogglePouch();
        int PouchValue { get; }
    }

    public static class MultiplayerRoomServices
    {
        public static Func<IRoomConnection> Create { get; set; }
        public static Func<IRoomConnection, RoomSelection, Task> StartRound { get; set; }
        public static RoomSelection? ActiveRound { get; set; }
        public static IRoomConnection PendingRoom { get; set; }
        public static string ReturnNotice { get; set; }
        public static Func<string, bool> RequestScene { get; set; }
        public static Action<string> BeginNetworkLoad { get; set; }
        public static Func<Task> ReturnToLobby { get; set; }
        public static Action<IRoomConnection, RoomSelection> RoundLoaded { get; set; }
        public static Func<IRoundBag> CreateBag { get; set; }
        public static Func<Vector3, string> TryOpenDoor { get; set; }
        public static Action<string> ReplayOpenDoor { get; set; }
        public static Func<bool> CanCrossFrontDoor { get; set; }
        public static Func<bool> LocalInputBlocked { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Create = null;
            StartRound = null;
            ActiveRound = null;
            PendingRoom = null;
            ReturnNotice = null;
            RequestScene = null;
            BeginNetworkLoad = null;
            ReturnToLobby = null;
            RoundLoaded = null;
            CreateBag = null;
            TryOpenDoor = null;
            ReplayOpenDoor = null;
            CanCrossFrontDoor = null;
            LocalInputBlocked = null;
        }
    }
}
