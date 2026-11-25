using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Drive the real keyboard/PlayerInteractor path over distinct player frames.
// Do not stop/recompile during a run; the reload/Play hooks still clean up if it happens.
public static class ItemPickupPileChecks_TEMP
{
    private enum Phase { FullTarget, FullPressed, FullReleased, Target, Pressed, Released, EmptyTarget, EmptyPressed, EmptyReleased }

    private sealed class PileResult
    {
        public string id;
        public int collected;
        public int remaining;
        public bool exhaustedPressIgnored;
    }

    private sealed class Run
    {
        public PlayerInventory inventory;
        public PlayerInteractor interactor;
        public CharacterController character;
        public InventoryToggle toggle;
        public ItemPickupPile_TEMP[] piles;
        public bool[] activeStates;
        public Vector3 originalPosition;
        public Quaternion originalRotation;
        public bool originalCharacterEnabled, originalUiOpen, originalBackground;
        public bool backgroundChanged, virtualStarted, subscribed, originalStateCaptured, activeStatesComplete;
        public BagData originalBag, testBag;
        public readonly Dictionary<ItemData, int> originalItems = new Dictionary<ItemData, int>();
        public readonly List<PileResult> results = new List<PileResult>();
        public ItemData acorn, lastSuccess, lastFailure;
        public int fillerCount, baselineCount, index, collectedThisPile, collectedTotal;
        public int successEvents, failureEvents, beforeSuccess, beforeFailure, beforeCount, beforeStock;
        public WorldItem beforePreview;
        public Phase phase;
        public int nextFrame, lastFrame = -1;
        public double deadline;
        public float firstHoldUntil;
        public bool fullBagRejected, heldPressSingle;
        public bool cleanupStarted;
    }

    private static Run run;
    private static bool running;
    private static string state = "idle", error = "", cleanupError = "";

    public static object Start()
    {
        if (running) throw new InvalidOperationException("Pickup verification is already running.");
        run = new Run();
        state = "starting"; error = cleanupError = "";
        try
        {
            Initialize();
            running = true;
            state = "running";
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        }
        catch (Exception exception) { Finish("failed", exception.ToString()); }
        return Status();
    }

    public static object Status()
    {
        return new {
            state, running, error, cleanupError,
            phase = run == null ? "none" : run.phase.ToString(),
            currentItem = CurrentItemId(),
            pileNumber = run == null ? 0 : run.index + 1,
            totalPiles = run == null || run.piles == null ? 0 : run.piles.Length,
            completedPiles = run == null ? 0 : run.results.Count,
            collectedThisPile = run == null ? 0 : run.collectedThisPile,
            collectedTotal = run == null ? 0 : run.collectedTotal,
            successEvents = run == null ? 0 : run.successEvents,
            failureEvents = run == null ? 0 : run.failureEvents,
            fullBagRejected = run != null && run.fullBagRejected,
            heldPressSingle = run != null && run.heldPressSingle,
            results = run == null ? new PileResult[0] : run.results.ToArray()
        };
    }

    public static object Cancel()
    {
        if (running) Finish("cancelled", "Verification cancelled before completion.");
        return Status();
    }

    private static void Initialize()
    {
        Require(Application.isPlaying, "Play Sandbox_Items before starting pickup verification.");
        Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path ==
            "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity", "Sandbox_Items must be active.");
        run.interactor = UnityEngine.Object.FindFirstObjectByType<PlayerInteractor>();
        Require(run.interactor != null, "No scene interactor found.");
        run.inventory = run.interactor.GetComponent<PlayerInventory>();
        Require(run.inventory != null && ReferenceEquals(InventoryProvider.Current, run.inventory),
            "Fresh scene inventory is not registered; verification will not register it for you.");
        run.character = run.interactor.GetComponent<CharacterController>();
        run.toggle = UnityEngine.Object.FindFirstObjectByType<InventoryToggle>();
        run.originalPosition = run.interactor.transform.position;
        run.originalRotation = run.interactor.transform.rotation;
        run.originalCharacterEnabled = run.character != null && run.character.enabled;
        run.originalUiOpen = run.toggle != null && run.toggle.IsVisible;
        run.originalBackground = Application.runInBackground;
        run.originalStateCaptured = true;
        run.originalBag = run.inventory.CurrentBag;
        Require(run.originalBag != null && run.originalBag.item != null && run.inventory.GetPouch() == null,
            "Start a fresh Play session with its starting bag and empty pouch.");
        Require(run.inventory.GetItems().Count == 1 && run.inventory.GetItems()[0] == run.originalBag.item,
            "Start a fresh Play session containing only the original starting bag.");
        run.originalItems.Add(run.originalBag.item, 1);
        run.testBag = AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/Bag_Large_TEMP.asset");
        run.acorn = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/Item_acorn.asset");
        Require(run.testBag != null && run.testBag.item != null && run.acorn != null && run.acorn.iconSize == Vector2Int.one,
            "Large bag/acorn fixture assets are missing.");
        run.piles = UnityEngine.Object.FindObjectsByType<ItemPickupPile_TEMP>(FindObjectsSortMode.None);
        Array.Sort(run.piles, (a, b) => string.CompareOrdinal(a.Item.id, b.Item.id));
        Require(run.piles.Length == 21 && run.piles[0].Item == run.acorn, "Expected all 21 fresh workshop piles.");
        run.activeStates = new bool[run.piles.Length];
        var ids = new HashSet<string>();
        for (int i = 0; i < run.piles.Length; i++)
        {
            var pile = run.piles[i];
            run.activeStates[i] = pile.gameObject.activeSelf;
            Require(pile.TotalCount == 50 && pile.Remaining == 50 && pile.Preview != null &&
                pile.Preview.gameObject.activeInHierarchy && ids.Add(pile.Item.id), "Pile is not fresh: " + pile.name);
        }
        run.activeStatesComplete = true;

        if (run.originalUiOpen) run.toggle.Toggle();
        while (run.inventory.CanAdd(run.acorn))
        {
            Require(run.fillerCount < run.inventory.BagWidth * run.inventory.BagHeight, "Unexpected acorn stacking/fixture capacity.");
            Require(run.inventory.TryAdd(run.acorn), "Could not fill the inventory fixture.");
            run.fillerCount++;
        }
        Require(run.fillerCount > 0 && !run.inventory.CanAdd(run.acorn), "Full-bag setup failed.");
        run.interactor.OnPickedUp += PickedUp;
        run.interactor.OnPickupFailed += PickupFailed;
        run.subscribed = true;
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
        InventoryEquipmentDropChecks_TEMP.BeginVirtualInput();
        run.virtualStarted = true;
        Application.runInBackground = true;
        run.backgroundChanged = true;
        InventoryEquipmentDropChecks_TEMP.QueuePickupKey(false);
        SelectPile(0);
        Schedule(Phase.FullTarget, 2);
    }

    private static void PickedUp(ItemData item) { run.successEvents++; run.lastSuccess = item; }
    private static void PickupFailed(ItemData item, string reason) { run.failureEvents++; run.lastFailure = item; }

    private static void Tick()
    {
        if (!running) return;
        try
        {
            Require(Application.isPlaying && !EditorApplication.isPaused, "Play was stopped or paused during verification.");
            Require(ReferenceEquals(InventoryProvider.Current, run.inventory), "Registered inventory changed during verification.");
            Require(EditorApplication.timeSinceStartup < run.deadline, "Timed out waiting for real player frames in " + run.phase);
            int frame = Time.frameCount;
            if (frame == run.lastFrame || frame < run.nextFrame) return;
            run.lastFrame = frame;
            var pile = run.piles[run.index];
            switch (run.phase)
            {
                case Phase.FullTarget:
                    if (!TargetReady(pile)) { WaitAnotherFrame(); return; }
                    CaptureBefore(pile);
                    InventoryEquipmentDropChecks_TEMP.QueuePickupKey(true);
                    Schedule(Phase.FullPressed, 2);
                    break;
                case Phase.FullPressed:
                    Require(run.inventory.GetItems().Count == run.beforeCount && pile.Remaining == run.beforeStock &&
                        pile.Preview == run.beforePreview && pile.Preview.gameObject.activeInHierarchy &&
                        run.successEvents == run.beforeSuccess && run.failureEvents == run.beforeFailure + 1 &&
                        run.lastFailure == pile.Item, "Full-bag rejection consumed stock, inventory, or missed its failure event.");
                    run.fullBagRejected = true;
                    InventoryEquipmentDropChecks_TEMP.QueuePickupKey(false);
                    Schedule(Phase.FullReleased, 2);
                    break;
                case Phase.FullReleased:
                    while (run.fillerCount > 0)
                    {
                        Require(run.inventory.Remove(run.acorn), "Could not remove fixture acorn.");
                        run.fillerCount--;
                    }
                    Require(run.inventory.TryAdd(run.testBag.item) && run.inventory.TryEquipBag(run.testBag),
                        "Could not equip the real large-bag fixture.");
                    run.baselineCount = run.inventory.GetItems().Count;
                    Require(run.baselineCount == 2 && run.inventory.BagWidth == 8 && run.inventory.BagHeight == 7,
                        "Large-bag fixture must retain the original bag and one temporary large bag.");
                    Schedule(Phase.Target, 2);
                    break;
                case Phase.Target:
                    if (!TargetReady(pile)) { WaitAnotherFrame(); return; }
                    CaptureBefore(pile);
                    InventoryEquipmentDropChecks_TEMP.QueuePickupKey(true);
                    Schedule(Phase.Pressed, 2);
                    break;
                case Phase.Pressed:
                    if (run.successEvents == run.beforeSuccess)
                    {
                        Require(run.inventory.GetItems().Count == run.beforeCount && pile.Remaining == run.beforeStock &&
                            run.failureEvents == run.beforeFailure, "Timed pickup changed the stack before completion: " + pile.Item.id);
                        WaitAnotherFrame();
                        return;
                    }
                    Require(run.inventory.GetItems().Count == run.beforeCount + 1 && pile.Remaining == run.beforeStock - 1 &&
                        run.successEvents == run.beforeSuccess + 1 && run.failureEvents == run.beforeFailure &&
                        run.lastSuccess == pile.Item, "E did not collect exactly one item: " + pile.Item.id);
                    Require(run.beforePreview == null || !run.beforePreview.gameObject.activeInHierarchy,
                        "Collected preview is still active: " + pile.Item.id);
                    if (pile.Remaining > 0)
                    {
                        Require(pile.Preview != null && pile.Preview.gameObject.activeInHierarchy &&
                            pile.Preview.Item == pile.Item && Vector3.Distance(pile.Preview.transform.position, pile.transform.position) < .001f,
                            "Replacement preview is missing or moved: " + pile.Item.id);
                    }
                    else Require(pile.Preview == null, "Exhausted pile still has a preview.");
                    if (run.collectedTotal == 0)
                    {
                        if (run.firstHoldUntil == 0f)
                            run.firstHoldUntil = Time.time + PlayerInteractor.CalculatePickupDuration(pile.Item.weight);
                        Require(!run.interactor.IsPicking, "A held E started collecting the replacement preview.");
                        if (Time.time < run.firstHoldUntil) { WaitAnotherFrame(); return; }
                        run.heldPressSingle = true;
                    }
                    run.collectedThisPile++;
                    run.collectedTotal++;
                    Require(run.inventory.Remove(pile.Item) && run.inventory.GetItems().Count == run.baselineCount,
                        "Could not free the just-collected unit: " + pile.Item.id);
                    InventoryEquipmentDropChecks_TEMP.QueuePickupKey(false);
                    Schedule(Phase.Released, 2);
                    break;
                case Phase.Released:
                    Schedule(run.collectedThisPile == 50 ? Phase.EmptyTarget : Phase.Target, 1);
                    break;
                case Phase.EmptyTarget:
                    Require(pile.Remaining == 0 && pile.Preview == null, "Pile did not exhaust at 50.");
                    if (run.interactor.Target != null) { WaitAnotherFrame(); return; }
                    CaptureBefore(pile);
                    InventoryEquipmentDropChecks_TEMP.QueuePickupKey(true);
                    Schedule(Phase.EmptyPressed, 2);
                    break;
                case Phase.EmptyPressed:
                    Require(run.inventory.GetItems().Count == run.beforeCount && pile.Remaining == 0 && pile.Preview == null &&
                        run.successEvents == run.beforeSuccess && run.failureEvents == run.beforeFailure,
                        "The 51st E changed an exhausted pile: " + pile.Item.id);
                    InventoryEquipmentDropChecks_TEMP.QueuePickupKey(false);
                    Schedule(Phase.EmptyReleased, 2);
                    break;
                case Phase.EmptyReleased:
                    run.results.Add(new PileResult { id = pile.Item.id, collected = run.collectedThisPile,
                        remaining = pile.Remaining, exhaustedPressIgnored = true });
                    if (run.index + 1 == run.piles.Length)
                    {
                        Require(run.collectedTotal == 1050 && run.successEvents == 1050 && run.failureEvents == 1,
                            "Unexpected final success/failure totals.");
                        Finish("passed", "");
                        return;
                    }
                    SelectPile(run.index + 1);
                    Schedule(Phase.Target, 2);
                    break;
            }
        }
        catch (Exception exception) { Finish("failed", exception.ToString()); }
    }

    private static void CaptureBefore(ItemPickupPile_TEMP pile)
    {
        run.beforeCount = run.inventory.GetItems().Count;
        run.beforeStock = pile.Remaining;
        run.beforeSuccess = run.successEvents;
        run.beforeFailure = run.failureEvents;
        run.beforePreview = pile.Preview;
    }

    private static bool TargetReady(ItemPickupPile_TEMP pile) =>
        pile.Preview != null && run.interactor.Target == pile.Preview;

    private static void WaitAnotherFrame() => run.nextFrame = Time.frameCount + 1;

    private static void Schedule(Phase phase, int frames)
    {
        run.phase = phase;
        run.nextFrame = Time.frameCount + frames;
        run.deadline = EditorApplication.timeSinceStartup + 15d;
    }

    private static void SelectPile(int index)
    {
        run.index = index;
        run.collectedThisPile = 0;
        for (int i = 0; i < run.piles.Length; i++) run.piles[i].gameObject.SetActive(i == index);
        Teleport(run.piles[index].transform.position + Vector3.up * .08f, run.originalRotation);
    }

    private static void Teleport(Vector3 position, Quaternion rotation)
    {
        bool enabled = run.character != null && run.character.enabled;
        if (run.character != null) run.character.enabled = false;
        run.interactor.transform.SetPositionAndRotation(position, rotation);
        if (run.character != null) run.character.enabled = enabled;
        Physics.SyncTransforms();
    }

    private static void Finish(string result, string message)
    {
        running = false;
        state = result;
        error = message;
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
        if (run != null && !run.cleanupStarted)
        {
            run.cleanupStarted = true;
            TryCleanup(() => {
                if (run.subscribed && run.interactor != null)
                {
                    run.interactor.OnPickedUp -= PickedUp;
                    run.interactor.OnPickupFailed -= PickupFailed;
                    run.subscribed = false;
                }
            });
            TryCleanup(() => {
                if (run.virtualStarted) InventoryEquipmentDropChecks_TEMP.EndVirtualInput();
                run.virtualStarted = false;
            });
            TryCleanup(RestoreInventory);
            TryCleanup(() => {
                if (!run.activeStatesComplete || run.piles == null || run.activeStates == null) return;
                for (int i = 0; i < run.piles.Length; i++)
                    if (run.piles[i] != null) run.piles[i].gameObject.SetActive(run.activeStates[i]);
            });
            TryCleanup(() => {
                if (!run.originalStateCaptured || run.interactor == null) return;
                Teleport(run.originalPosition, run.originalRotation);
                if (run.character != null) run.character.enabled = run.originalCharacterEnabled;
            });
            TryCleanup(() => {
                if (run.originalStateCaptured && run.toggle != null && run.toggle.IsVisible != run.originalUiOpen) run.toggle.Toggle();
            });
            TryCleanup(() => {
                if (run.backgroundChanged) Application.runInBackground = run.originalBackground;
                run.backgroundChanged = false;
            });
        }
        if (!string.IsNullOrEmpty(cleanupError) && state == "passed") state = "failed";
        Debug.Log("[ItemPickupPileChecks_TEMP] " + state + ": " +
            (run == null ? 0 : run.collectedTotal) + "/1050 pickups. " + error + cleanupError);
    }

    private static void RestoreInventory()
    {
        if (run.inventory == null || run.originalItems.Count == 0) return;
        var items = new HashSet<ItemData>(run.inventory.GetItems());
        foreach (var item in items)
        {
            int desired = run.originalItems.TryGetValue(item, out int count) ? count : 0;
            while (Count(item) > desired)
            {
                if (!run.inventory.Remove(item)) break; // Keep the last equipped copy until the original bag is restored.
            }
        }
        if (run.originalBag != null)
            Require(run.inventory.TryEquipBag(run.originalBag), "Could not restore the original equipped bag.");
        items = new HashSet<ItemData>(run.inventory.GetItems());
        foreach (var item in items)
        {
            int desired = run.originalItems.TryGetValue(item, out int count) ? count : 0;
            while (Count(item) > desired)
                Require(run.inventory.Remove(item), "Could not remove temporary inventory unit: " + item.id);
        }
        foreach (var pair in run.originalItems)
            Require(Count(pair.Key) == pair.Value, "Original item count changed: " + pair.Key.id);
    }

    private static int Count(ItemData item)
    {
        int count = 0;
        foreach (var held in run.inventory.GetItems()) if (held == item) count++;
        return count;
    }

    private static string CurrentItemId()
    {
        if (run == null || run.piles == null || run.index >= run.piles.Length || run.piles[run.index] == null)
            return "none";
        var item = run.piles[run.index].Item;
        return item != null ? item.id : "none";
    }

    private static void TryCleanup(Action action)
    {
        try { action(); }
        catch (Exception exception) { cleanupError += exception.Message + "\n"; }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (running && change == PlayModeStateChange.ExitingPlayMode)
            Finish("cancelled", "Play mode is exiting.");
    }

    private static void BeforeReload()
    {
        if (running) Finish("cancelled", "Scripts are reloading.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
