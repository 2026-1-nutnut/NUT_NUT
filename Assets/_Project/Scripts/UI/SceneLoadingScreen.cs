using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class SceneLoadingScreen : MonoBehaviour
{
    private static readonly string[] Frames = { "Loading.", "Loading..", "Loading..." };
    private const float DotInterval = 0.25f;
    private GameManager game;
    private SceneLoader loader;
    private Canvas canvas;
    private Text label;
    private string destination;
    private bool ignoreInitialRequest;
    private double shownAt;
    private double requestedAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var manager = GameManager.Instance;
        if (manager == null || !manager.TryGetComponent<SceneLoader>(out var sceneLoader)) return;
        var root = new GameObject("Scene Loading Screen", typeof(RectTransform));
        DontDestroyOnLoad(root);
        var screen = root.AddComponent<SceneLoadingScreen>();
        screen.game = manager;
        screen.loader = sceneLoader;
        screen.ignoreInitialRequest = SceneManager.GetActiveScene().name != GameManager.BootstrapSceneName;
        manager.OnSceneTransitionRequested += screen.OnRequested;
        sceneLoader.OnSceneLoaded += screen.OnLoaded;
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
        requestedAt = Time.realtimeSinceStartupAsDouble;
        if (enabled) return; // Keep the dots moving through queued transitions.
        if (canvas == null) Build();
        shownAt = requestedAt;
        canvas.enabled = true;
        enabled = true;
        Update();
    }

    private void OnLoaded(string scene)
    {
        if (string.Equals(scene, destination, StringComparison.OrdinalIgnoreCase))
            destination = null;
    }

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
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
        // A fast transition still gets one readable cycle. Loading itself never waits on the UI.
        if ((destination == null && elapsed >= Frames.Length * DotInterval) ||
            loader == null || !loader.isActiveAndEnabled || now - requestedAt >= 45d)
        {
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
        if (game != null) game.OnSceneTransitionRequested -= OnRequested;
        if (loader != null) loader.OnSceneLoaded -= OnLoaded;
    }
}
