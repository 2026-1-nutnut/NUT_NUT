using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Run in a fresh Sandbox_Items Play session. Inputs are queued to a temporary
// keyboard; the real PlayerInteractor and HUD execute on ordinary player frames.
public static class PickupFeedbackChecks_TEMP
{
    private enum Phase
    {
        Target, Collect, ReleaseTarget, ReleasePicking, ReleaseCancel,
        RangeTarget, RangePicking, RangeCancel, UiTarget, UiPicking, UiCancel
    }
    private sealed class Sample
    {
        public string id;
        public float weight, expected, elapsed, maximumRingError;
        public int progressSamples;
    }
    private sealed class Run
    {
        public PlayerInteractor actor;
        public PlayerInventory inventory;
        public ItemPickupFeedback hud;
        public PickupTargetOutline outline;
        public InventoryToggle toggle;
        public CharacterController character;
        public BagData originalBag, largeBag;
        public Vector3 originalPosition;
        public Quaternion originalRotation;
        public bool originalCharacterEnabled, originalUiOpen, originalBackground, captured;
        public ItemPickupPile_TEMP[] piles;
        public bool[] pileStates;
        public WorldItem preview;
        public Keyboard keyboard, originalKeyboard;
        public Mouse originalMouse;
        public InputSettings originalSettings, temporarySettings;
        public InputAction observer;
        public readonly Dictionary<ItemData, int> originalItems = new Dictionary<ItemData, int>();
        public readonly List<Sample> results = new List<Sample>();
        public Sample sample;
        public Phase phase;
        public int index, baseline, successes, beforeSuccess, nextFrame, lastFrame = -1;
        public float pressedAt, completedAt;
        public double deadline;
        public bool capturePress, measure, heldAtCompletion, releaseCancelled, rangeCancelled, uiCancelled;
        public string eventError;
    }
    private static readonly string[] ItemIds = { "cotton", "game_console", "jukebox" };
    private static Run run;
    private static bool running;
    private static string state = "idle", error = "", cleanupError = "";

    public static object Start()
    {
        if (running) throw new InvalidOperationException("Pickup feedback checks are already running.");
        run = new Run(); state = "starting"; error = cleanupError = "";
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += PlayChanged;
        AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        try { Initialize(); running = true; state = "running"; }
        catch (Exception exception) { Finish("failed", exception.ToString()); }
        return Status();
    }
    public static object Status() => new {
        state, running, error, cleanupError,
        phase = run == null ? "none" : run.phase.ToString(),
        results = run == null ? new Sample[0] : run.results.ToArray(),
        releaseCancelled = run != null && run.releaseCancelled,
        rangeCancelled = run != null && run.rangeCancelled,
        uiCancelled = run != null && run.uiCancelled,
        notCovered = new[] { "held E repetition", "full-bag rejection", "target-to-target outline transition" }
    };
    public static object Cancel() { if (running) Finish("cancelled", "Cancelled by caller."); return Status(); }

    private static void Initialize()
    {
        Require(Application.isPlaying && !EditorApplication.isPaused, "Run in unpaused Play mode.");
        Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path ==
            "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity", "Open Sandbox_Items first.");
        run.actor = UnityEngine.Object.FindFirstObjectByType<PlayerInteractor>();
        Require(run.actor != null, "PlayerInteractor is missing.");
        run.inventory = run.actor.GetComponent<PlayerInventory>();
        Require(run.inventory != null && ReferenceEquals(InventoryProvider.Current, run.inventory),
            "The real scene inventory must already be registered.");
        run.hud = run.actor.GetComponent<ItemPickupFeedback>();
        run.outline = run.actor.GetComponent<PickupTargetOutline>();
        run.toggle = UnityEngine.Object.FindFirstObjectByType<InventoryToggle>();
        Require(run.hud != null && run.outline != null && run.toggle != null, "HUD/outline/inventory UI is missing.");
        run.character = run.actor.GetComponent<CharacterController>();
        Require(run.character != null && run.character.enabled, "The real movement controller is required.");
        run.originalPosition = run.actor.transform.position; run.originalRotation = run.actor.transform.rotation;
        run.originalCharacterEnabled = run.character.enabled; run.originalUiOpen = run.toggle.IsVisible;
        run.originalBackground = Application.runInBackground; run.originalBag = run.inventory.CurrentBag;
        run.captured = true;
        Require(run.originalBag != null && run.originalBag.item != null && run.inventory.GetPouch() == null &&
            run.inventory.GetItems().Count == 1 && run.inventory.GetItems()[0] == run.originalBag.item,
            "Start a fresh Play session containing only the starting bag.");
        run.originalItems.Add(run.originalBag.item, 1);
        run.largeBag = AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/Bag_Large_TEMP.asset");
        Require(run.largeBag != null && run.inventory.TryAdd(run.largeBag.item) && run.inventory.TryEquipBag(run.largeBag),
            "Could not own/equip the real large bag.");
        Require(run.inventory.BagWidth == 8 && run.inventory.BagHeight == 7, "Expected an 8x7 large bag.");
        run.toggle.Close();
        run.piles = UnityEngine.Object.FindObjectsByType<ItemPickupPile_TEMP>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Require(run.piles.Length == 21, "Expected the 21 workshop piles.");
        run.pileStates = new bool[run.piles.Length];
        for (int i = 0; i < run.piles.Length; i++) run.pileStates[i] = run.piles[i].gameObject.activeSelf;
        foreach (var pile in run.piles) pile.gameObject.SetActive(false);
        BeginVirtualInput();
        run.actor.OnPickedUp += PickedUp; run.actor.OnPickupProgress += ProgressChanged;
        Setup(ItemIds[0]); Schedule(Phase.Target);
    }

    private static void BeginVirtualInput()
    {
        run.originalKeyboard = Keyboard.current; run.originalMouse = Mouse.current;
        run.originalSettings = InputSystem.settings;
        run.temporarySettings = UnityEngine.Object.Instantiate(run.originalSettings);
        run.temporarySettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        run.temporarySettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = run.temporarySettings;
        run.keyboard = InputSystem.AddDevice<Keyboard>("PickupFeedbackCheckKeyboard");
        run.keyboard.MakeCurrent(); Application.runInBackground = true;
        run.observer = new InputAction("ObservePickupVerification", InputActionType.Button, "<Keyboard>/e");
        run.observer.performed += PressObserved; run.observer.Enable(); Queue();
        var gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
        if (gameView != null) EditorWindow.GetWindow(gameView).Focus();
    }
    private static void Queue(params Key[] keys) => InputSystem.QueueStateEvent(run.keyboard, new KeyboardState(keys));
    private static void PressObserved(InputAction.CallbackContext context)
    {
        if (run.capturePress && context.control.device == run.keyboard)
        { run.pressedAt = Time.time; run.capturePress = false; }
    }
    private static void PickedUp(ItemData item)
    {
        run.successes++;
        if (!run.measure) return;
        run.completedAt = Time.time;
        run.heldAtCompletion = run.keyboard.eKey.isPressed;
    }
    private static void ProgressChanged(float value)
    {
        if (!run.measure || value <= 0f) return;
        if (run.inventory.GetItems().Count != run.baseline) run.eventError = "Inventory changed before pickup completed.";
        float difference = Mathf.Abs(run.hud.DisplayedProgress - value);
        run.sample.maximumRingError = Mathf.Max(run.sample.maximumRingError, difference);
        if (value < 1f) run.sample.progressSamples++;
    }

    private static void Tick()
    {
        if (!running) return;
        try
        {
            Require(Application.isPlaying && !EditorApplication.isPaused, "Play was stopped or paused.");
            Require(ReferenceEquals(InventoryProvider.Current, run.inventory), "The registered inventory changed.");
            Require(EditorApplication.timeSinceStartup < run.deadline, "Timed out in " + run.phase);
            Require(string.IsNullOrEmpty(run.eventError), run.eventError);
            if (Time.frameCount == run.lastFrame || Time.frameCount < run.nextFrame) return;
            run.lastFrame = Time.frameCount;
            switch (run.phase)
            {
                case Phase.Target:
                    RequireTarget();
                    run.sample = new Sample { id = ItemIds[run.index], weight = run.preview.Item.weight,
                        expected = PlayerInteractor.CalculatePickupDuration(run.preview.Item.weight) };
                    Require(Mathf.Abs(run.actor.PickupDuration - run.sample.expected) < .0001f, "Duration contract differs from the real actor.");
                    run.measure = true; Press(); Schedule(Phase.Collect, 1); break;
                case Phase.Collect:
                    if (run.completedAt < 0f)
                    { Require(run.inventory.GetItems().Count == run.baseline, "Inventory changed during timed pickup."); break; }
                    run.measure = false;
                    run.sample.elapsed = run.completedAt - run.pressedAt;
                    Require(!run.capturePress && run.heldAtCompletion && run.sample.progressSamples >= 3,
                        "Holding E must supply at least three intermediate samples before completion.");
                    Require(Mathf.Abs(run.sample.elapsed - run.sample.expected) <= .15f && run.sample.maximumRingError < .001f,
                        "Duration or radial HUD progress differs from the real pickup.");
                    Require(run.inventory.GetItems().Count == run.baseline + 1 && run.successes == run.beforeSuccess + 1 &&
                        (run.preview == null || !run.preview.gameObject.activeInHierarchy), "Pickup did not transfer exactly one unit.");
                    Queue();
                    run.results.Add(run.sample); RemoveTestItems();
                    if (++run.index < ItemIds.Length) { Setup(ItemIds[run.index]); Schedule(Phase.Target); }
                    else { Setup("cotton"); Schedule(Phase.ReleaseTarget); }
                    break;
                case Phase.ReleaseTarget:
                    RequireTarget(); Press(); Schedule(Phase.ReleasePicking, 1); break;
                case Phase.ReleasePicking:
                    Require(!run.capturePress && run.actor.IsPicking, "E did not start the release-cancel pickup.");
                    if (run.actor.Progress <= 0f) break;
                    Queue(); Schedule(Phase.ReleaseCancel); break;
                case Phase.ReleaseCancel:
                    Require(!run.actor.IsPicking && run.actor.Progress == 0f && run.hud.DisplayedProgress == 0f &&
                        run.inventory.GetItems().Count == run.baseline && run.successes == run.beforeSuccess &&
                        run.preview != null && run.preview.gameObject.activeInHierarchy && run.actor.Target == run.preview,
                        "Releasing E did not cancel and clear the radial gauge without consuming the target.");
                    if (Time.time - run.pressedAt < run.actor.PickupDuration) break;
                    run.releaseCancelled = true; Schedule(Phase.RangeTarget); break;
                case Phase.RangeTarget:
                    RequireTarget(); Press(); Schedule(Phase.RangePicking, 1); break;
                case Phase.RangePicking:
                    Require(run.actor.IsPicking, "E did not start the movement-cancel pickup.");
                    Queue(Key.E, Key.S); Schedule(Phase.RangeCancel, 1); break;
                case Phase.RangeCancel:
                    if (run.actor.IsPicking) break;
                    Queue();
                    Require(Vector3.Distance(run.actor.transform.position, run.originalPosition) > .25f &&
                        run.inventory.GetItems().Count == run.baseline && run.successes == run.beforeSuccess &&
                        run.preview != null && run.preview.gameObject.activeInHierarchy && run.actor.Progress == 0f,
                        "Real S movement did not cancel without consuming the item.");
                    run.rangeCancelled = true; Setup("cotton"); Schedule(Phase.UiTarget); break;
                case Phase.UiTarget:
                    RequireTarget(); Press(); Schedule(Phase.UiPicking, 1); break;
                case Phase.UiPicking:
                    Require(run.actor.IsPicking, "E did not start the UI-cancel pickup.");
                    Queue(Key.E, Key.I); Schedule(Phase.UiCancel); break;
                case Phase.UiCancel:
                    Require(run.toggle.IsVisible && !run.actor.IsPicking && run.actor.Progress == 0f &&
                        run.inventory.GetItems().Count == run.baseline && run.successes == run.beforeSuccess &&
                        run.preview != null && run.preview.gameObject.activeInHierarchy &&
                        !run.hud.Visible && run.outline.Target == null,
                        "Opening inventory with I did not cancel pickup/HUD/outline without consumption.");
                    run.uiCancelled = true; Finish("passed", ""); break;
            }
        }
        catch (Exception exception) { Finish("failed", exception.ToString()); }
    }
    private static void Press()
    {
        run.baseline = run.inventory.GetItems().Count; run.beforeSuccess = run.successes;
        run.heldAtCompletion = false;
        run.pressedAt = run.completedAt = -1f; run.capturePress = true; Queue(Key.E);
    }
    private static void RequireTarget()
    {
        Require(run.actor.Target == run.preview && run.preview != null && run.hud.Visible &&
            run.outline.Target == run.preview && run.hud.RingImage != null &&
            run.hud.RingImage.type == UnityEngine.UI.Image.Type.Filled &&
            run.hud.RingImage.fillMethod == UnityEngine.UI.Image.FillMethod.Radial360,
            "The real target, silhouette outline, or radial HUD is not ready.");
    }
    private static void Setup(string id)
    {
        DestroyPreview(); Teleport(run.originalPosition, run.originalRotation);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Scenes/Sandbox/ItemWorkshop_TEMP/Prefabs/World_" + id + "_TEMP.prefab");
        Require(prefab != null, "Missing real world prefab: " + id);
        run.preview = UnityEngine.Object.Instantiate(prefab,
            run.originalPosition + Vector3.forward * .55f, Quaternion.identity).GetComponent<WorldItem>();
        Require(run.preview != null, "WorldItem component is missing: " + id);
        Physics.SyncTransforms();
    }
    private static void Schedule(Phase phase, int frames = 2)
    { run.phase = phase; run.nextFrame = Time.frameCount + frames; run.deadline = EditorApplication.timeSinceStartup + 12d; }
    private static void Teleport(Vector3 position, Quaternion rotation)
    {
        bool enabled = run.character.enabled; run.character.enabled = false;
        run.actor.transform.SetPositionAndRotation(position, rotation); run.character.enabled = enabled; Physics.SyncTransforms();
    }
    private static void DestroyPreview()
    { if (run.preview != null) { run.preview.gameObject.SetActive(false); UnityEngine.Object.Destroy(run.preview.gameObject); } run.preview = null; }
    private static void RemoveTestItems()
    {
        foreach (var item in new HashSet<ItemData>(run.inventory.GetItems()))
        {
            if (run.largeBag != null && item == run.largeBag.item) continue;
            int keep = run.originalItems.TryGetValue(item, out int count) ? count : 0;
            while (Count(item) > keep) Require(run.inventory.Remove(item), "Could not remove fixture unit: " + item.id);
        }
    }
    private static int Count(ItemData item)
    { int count = 0; foreach (var held in run.inventory.GetItems()) if (held == item) count++; return count; }

    private static void Finish(string result, string message)
    {
        running = false; state = result; error = message;
        EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= PlayChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
        if (run == null) return;
        Cleanup(() => { if (run.actor != null) { run.actor.OnPickedUp -= PickedUp; run.actor.OnPickupProgress -= ProgressChanged;
            bool enabled = run.actor.enabled; run.actor.enabled = false; run.actor.enabled = enabled; } });
        Cleanup(() => { run.observer?.Dispose(); if (run.keyboard != null && run.keyboard.added) InputSystem.RemoveDevice(run.keyboard);
            if (run.originalSettings != null) InputSystem.settings = run.originalSettings;
            if (run.originalKeyboard != null && run.originalKeyboard.added) run.originalKeyboard.MakeCurrent();
            if (run.originalMouse != null && run.originalMouse.added) run.originalMouse.MakeCurrent();
            if (run.temporarySettings != null) UnityEngine.Object.DestroyImmediate(run.temporarySettings); });
        Cleanup(DestroyPreview);
        Cleanup(() => { if (run.inventory == null || run.originalItems.Count == 0) return; RemoveTestItems();
            Require(run.inventory.TryEquipBag(run.originalBag), "Could not restore the original bag.");
            if (run.largeBag != null && run.largeBag != run.originalBag)
                while (Count(run.largeBag.item) > 0) Require(run.inventory.Remove(run.largeBag.item), "Could not remove the large fixture bag.");
            Require(run.inventory.GetItems().Count == 1 && run.inventory.GetItems()[0] == run.originalBag.item,
                "Original inventory was not restored."); });
        Cleanup(() => { if (run.piles == null || run.pileStates == null) return;
            for (int i = 0; i < run.piles.Length; i++) if (run.piles[i] != null) run.piles[i].gameObject.SetActive(run.pileStates[i]); });
        Cleanup(() => { if (!run.captured) return;
            if (run.actor != null && run.character != null) { Teleport(run.originalPosition, run.originalRotation); run.character.enabled = run.originalCharacterEnabled; }
            if (run.toggle != null && run.toggle.IsVisible != run.originalUiOpen) run.toggle.Toggle();
            Application.runInBackground = run.originalBackground; });
        if (!string.IsNullOrEmpty(cleanupError)) state = "failed";
    }
    private static void Cleanup(Action action)
    { try { action(); } catch (Exception exception) { cleanupError += exception.Message + "\n"; } }
    private static void PlayChanged(PlayModeStateChange change)
    { if (running && change == PlayModeStateChange.ExitingPlayMode) Finish("cancelled", "Play mode is exiting."); }
    private static void BeforeReload() { if (running) Finish("cancelled", "Scripts are reloading."); }
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
