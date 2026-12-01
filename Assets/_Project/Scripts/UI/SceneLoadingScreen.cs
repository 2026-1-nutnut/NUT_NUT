using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class SceneLoadingScreen : MonoBehaviour
{
    private static readonly string[] Frames = { "Loading.", "Loading..", "Loading..." };
    private const float DotInterval = 0.25f;
    private const float FadeInSeconds = 0.3f;
    private const float FadeOutSeconds = 0.55f;
    private static SceneLoadingScreen instance;
    internal static bool IsVisible => instance != null && instance.enabled;
    private GameManager game;
    private SceneLoader loader;
    private Canvas canvas;
    private CanvasGroup opacity;
    private Text label;
    private string destination;
    private bool ignoreInitialRequest;
    private double shownAt;
    private Coroutine waitingForMap;
    private bool mapReady;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var manager = GameManager.Instance;
        if (manager == null || !manager.TryGetComponent<SceneLoader>(out var sceneLoader)) return;
        var root = new GameObject("Scene Loading Screen", typeof(RectTransform));
        DontDestroyOnLoad(root);
        var screen = root.AddComponent<SceneLoadingScreen>();
        instance = screen;
        screen.game = manager;
        screen.loader = sceneLoader;
        screen.ignoreInitialRequest = SceneManager.GetActiveScene().name != GameManager.BootstrapSceneName;
        manager.OnSceneTransitionRequested += screen.OnRequested;
        sceneLoader.OnSceneLoaded += screen.OnLoaded;
        SceneManager.sceneLoaded += screen.OnActivated;
        screen.enabled = false;
    }

    private void OnRequested(string scene)
    {
        if (ignoreInitialRequest)
        {
            ignoreInitialRequest = false;
            return;
        }
        if (!loader.isActiveAndEnabled || string.IsNullOrEmpty(scene)) return;
#if UNITY_EDITOR
        if (scene != GameManager.DebugItemRoomScenePath && !Application.CanStreamedLevelBeLoaded(scene)) return;
#else
        if (!Application.CanStreamedLevelBeLoaded(scene)) return;
#endif
        var active = SceneManager.GetActiveScene();
        if (destination == null && (scene == active.name || scene == active.path)) return;

        destination = Path.GetFileNameWithoutExtension(scene);
        if (waitingForMap != null)
        {
            StopCoroutine(waitingForMap);
            waitingForMap = null;
        }
        mapReady = false;
        if (enabled) return; // Keep the dots moving through queued transitions.
        if (canvas == null) Build();
        shownAt = Time.realtimeSinceStartupAsDouble;
        opacity.alpha = TitleScreenFade.IsActive ? 1f : 0f;
        canvas.enabled = true;
        enabled = true;
        Update();
    }

    private void OnActivated(Scene scene, LoadSceneMode mode)
    {
        // Even a load faster than the fade must cover the new scene before its first render.
        if (enabled && destination != null && mode == LoadSceneMode.Single)
            opacity.alpha = 1f;
    }

    private void OnLoaded(string scene)
    {
        if (!string.Equals(scene, destination, StringComparison.OrdinalIgnoreCase)) return;
        destination = null;
        waitingForMap = StartCoroutine(WaitForMap(SceneManager.GetActiveScene()));
    }

    private IEnumerator WaitForMap(Scene scene)
    {
        // sceneLoaded callbacks can create builders. Let their Start methods place the
        // raid loot, saved furniture and town player before revealing the destination.
        yield return null;
        var loot = FindObjectsByType<RaidLootSpawner>(FindObjectsSortMode.None);
        var furniture = FindObjectsByType<NestInteriorPlacement>(FindObjectsSortMode.None);
        var town = FindObjectsByType<TownDayFlow>(FindObjectsSortMode.None);
        while (AwaitingStart(loot, scene) || AwaitingStart(furniture, scene) || AwaitingStart(town, scene))
            yield return null;

        // Objects instantiated during Start also get an update and a presentation frame.
        yield return null;
        mapReady = true;
        waitingForMap = null;
    }

    private static bool AwaitingStart(MonoBehaviour[] builders, Scene scene)
    {
        foreach (var builder in builders)
            if (builder != null && builder.gameObject.scene == scene && builder.isActiveAndEnabled && !builder.didStart)
                return true;
        return false;
    }

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        opacity = gameObject.AddComponent<CanvasGroup>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var backdrop = gameObject.AddComponent<Image>();
        backdrop.color = Color.black;

        label = new GameObject("Loading Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rect = label.rectTransform;
        rect.SetParent(transform, false);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(135f, 44f);
        rect.anchoredPosition = new Vector2(-28f, 24f);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 28;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
    }

    private void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        double elapsed = now - shownAt;
        bool reveal = mapReady && elapsed >= Frames.Length * DotInterval;
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        opacity.alpha = Mathf.MoveTowards(opacity.alpha, reveal ? 0f : 1f,
            step / (reveal ? FadeOutSeconds : FadeInSeconds));
        if ((reveal && opacity.alpha <= 0f) || loader == null || !loader.isActiveAndEnabled)
        {
            if (waitingForMap != null) StopCoroutine(waitingForMap);
            waitingForMap = null;
            destination = null;
            canvas.enabled = false;
            enabled = false;
            return;
        }
        label.text = Frames[(int)(elapsed / DotInterval) % Frames.Length];
        if (Screen.width > 0 && Screen.height > 0)
        {
            Rect safe = Screen.safeArea;
            var anchor = new Vector2(safe.xMax / Screen.width, safe.yMin / Screen.height);
            var rect = label.rectTransform;
            if (rect.anchorMax != anchor || rect.anchorMin != anchor)
                rect.anchorMin = rect.anchorMax = anchor;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        SceneManager.sceneLoaded -= OnActivated;
        if (game != null) game.OnSceneTransitionRequested -= OnRequested;
        if (loader != null) loader.OnSceneLoaded -= OnLoaded;
    }
}
