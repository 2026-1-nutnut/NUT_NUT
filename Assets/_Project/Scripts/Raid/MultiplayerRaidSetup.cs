using System.Collections.Generic;
using NutNut.Multiplayer;
using UnityEngine;

// The HouseRaid scene is shared with single player. Suppress its local pawn, AI,
// pickup UI and local raid exit before their Start methods take ownership.
[DefaultExecutionOrder(-31000)]
public sealed class MultiplayerRaidSetup : MonoBehaviour
{
    private void Awake()
    {
        if (!MultiplayerRoomServices.ActiveRound.HasValue) return;
        var doorway = GetComponent<RaidExtraction>();
        if (doorway != null) MultiplayerRoomServices.CanCrossFrontDoor = () => doorway.FrontDoorPassable;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            HideActors<PlayerController>(root);
            HideActors<NpcBrain>(root);
            HideActors<DogBrain>(root);
            HideActors<InventoryToggle>(root);
            Disable<RaidLootSpawner>(root);
            Disable<RaidExtraction>(root);
            Disable<RaidExitCutscene>(root);
            Disable<RaidCountdownHud>(root);
            Disable<ThirdPersonCamera>(root);
            Disable<RaidMediaDebug>(root);
            Disable<RaidExitDebug_TEMP>(root);
        }
    }

    private void OnDestroy()
    {
        MultiplayerRoomServices.CanCrossFrontDoor = null;
    }

    private static void HideActors<T>(GameObject root) where T : Component
    {
        foreach (var actor in root.GetComponentsInChildren<T>(true))
            actor.gameObject.SetActive(false);
    }

    private static void Disable<T>(GameObject root) where T : Behaviour
    {
        foreach (var behaviour in root.GetComponentsInChildren<T>(true))
            behaviour.enabled = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterGameRules()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= PrepareMansion;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += PrepareMansion;
        MultiplayerRoomServices.CreateBag = () => new MultiplayerLootBag();
        MultiplayerRoomServices.LocalInputBlocked = () => SettingsController.IsOpen;
        MultiplayerRoomServices.TryOpenDoor = TryOpenDoor;
        MultiplayerRoomServices.ReplayOpenDoor = ReplayOpenDoor;
    }

    private static void PrepareMansion(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (MultiplayerRoomServices.ActiveRound?.MapId != "mansion-raid" || scene.name != GameManager.MansionSceneName) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            var exit = root.GetComponentInChildren<RaidExtraction>(true);
            if (exit == null) continue;
            if (!exit.TryGetComponent<MultiplayerRaidSetup>(out _)) exit.gameObject.AddComponent<MultiplayerRaidSetup>();
            return;
        }
    }

    private static string TryOpenDoor(Vector3 feet)
    {
        RaidDoor closest = null;
        float best = 1.5f * 1.5f;
        foreach (var door in FindObjectsByType<RaidDoor>(FindObjectsSortMode.None))
        {
            if (door.IsOpenOrOpening || door.Leaf == null) continue;
            var nearest = door.Leaf.ClosestPoint(feet);
            float distance = (nearest - feet).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            closest = door;
        }
        return closest != null && closest.TryOpenFrom(feet) ? DoorKey(closest.transform) : null;
    }

    private static void ReplayOpenDoor(string key)
    {
        foreach (var door in FindObjectsByType<RaidDoor>(FindObjectsSortMode.None))
        {
            if (DoorKey(door.transform) != key) continue;
            door.BeginOpening();
            break;
        }
    }

    private static string DoorKey(Transform door)
    {
        // Scene-authored sibling indices also distinguish doors with identical names.
        var indices = new Stack<int>();
        for (Transform part = door; part != null; part = part.parent)
            indices.Push(part.GetSiblingIndex());
        return string.Join("/", indices);
    }
}
