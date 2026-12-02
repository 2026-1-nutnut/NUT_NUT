using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Screen-space dip to black that survives the start scene being unloaded.</summary>
public sealed class TitleScreenFade : MonoBehaviour
{
    private const float FadeInSeconds = 0.55f;
    private const float LoadTimeoutSeconds = 45f;
    private static TitleScreenFade active;

    private Image black;
    private bool holdsInputLock;
    private SceneLoader sceneLoader;
    private string loadedScene;

    public static bool IsActive => active != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => active = null;

    internal static TitleScreenFade Begin()
    {
        var root = new GameObject("TitleScreenFade", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        DontDestroyOnLoad(root);
        var fade = root.AddComponent<TitleScreenFade>();
        active = fade;
        fade.BuildOverlay();
        fade.holdsInputLock = true;
        TownInputLock.Lock();
        return fade;
    }

    private void BuildOverlay()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;

        var panel = new GameObject("Black", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        black = panel.GetComponent<Image>();
        black.raycastTarget = true;
        SetOpacity(0f);
    }

    private void SetOpacity(float opacity) => black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(opacity));

    internal const float DefaultDipDuration = .32f;
    internal IEnumerator DipToBlack(float duration = DefaultDipDuration) => AnimateOpacity(0f, 1f, duration);

    internal void Reveal() => StartCoroutine(RevealRoutine());

    internal void LoadAndReveal(SceneLoader loader, Func<bool> request, Action onRequested, Action onFailure)
    {
        StartCoroutine(LoadAndRevealRoutine(loader, request, onRequested, onFailure));
    }

    private IEnumerator LoadAndRevealRoutine(SceneLoader loader, Func<bool> request, Action onRequested, Action onFailure)
    {
        var source = SceneManager.GetActiveScene();
        // Paint the fully black frame before dispatching even a fast scene load.
        yield return null;
        bool requested = false;
        if (loader != null && request != null)
        {
            sceneLoader = loader;
            sceneLoader.OnSceneLoaded += OnSceneLoaded;
            try
            {
                requested = request();
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
            }
            if (requested)
            {
                try { onRequested?.Invoke(); }
                catch (Exception error) { Debug.LogException(error, this); }
            }
        }

        if (requested)
        {
            float deadline = Time.realtimeSinceStartup + LoadTimeoutSeconds;
            // The loader signals after Single-mode activation, while this overlay stays opaque.
            while (loadedScene == null && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        UnsubscribeSceneLoader();
        if (requested && loadedScene != null && SceneLoadingScreen.IsVisible)
        {
            // The loading canvas now owns the black frame and the reveal. Keep the
            // transition input lock until the destination is actually visible.
            SetOpacity(0f);
            while (SceneLoadingScreen.IsVisible) yield return null;
            Cancel();
            yield break;
        }
        if (!requested || loadedScene == null)
        {
            if (SceneManager.GetActiveScene() == source) onFailure?.Invoke();
            Debug.LogWarning("[TitleScreenFade] Game start did not complete before revealing the screen.", this);
        }
        yield return RevealRoutine();
    }

    private void OnSceneLoaded(string sceneName) => loadedScene = sceneName;

    private IEnumerator RevealRoutine()
    {
        SetOpacity(1f);
        // Give the destination's camera a full frame behind the black overlay.
        yield return null;
        yield return null;
        yield return AnimateOpacity(1f, 0f, FadeInSeconds);
        Cancel();
    }

    private IEnumerator AnimateOpacity(float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            SetOpacity(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
        }
        SetOpacity(to);
    }

    private void UnsubscribeSceneLoader()
    {
        if (sceneLoader != null) sceneLoader.OnSceneLoaded -= OnSceneLoaded;
        sceneLoader = null;
    }

    internal void Cancel()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        UnsubscribeSceneLoader();
        if (active == this) active = null;
        if (!holdsInputLock) return;
        holdsInputLock = false;
        TownInputLock.Unlock();
    }
}
