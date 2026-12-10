using Action = System.Action;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class TitleBootstrap
{
    private static SceneLoader loader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        if (loader != null) loader.OnSceneLoaded -= OnSceneLoaded;
        loader = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        bool showInitialTitle = SceneManager.GetActiveScene().name == GameManager.BootstrapSceneName;
        var game = GameManager.Instance;
        loader = game != null ? game.GetComponent<SceneLoader>() : null;
        if (loader == null)
        {
            if (showInitialTitle)
                Debug.LogError("[TitleBootstrap] GameManager and SceneLoader are required to start the game.");
            return;
        }

        loader.OnSceneLoaded += OnSceneLoaded;
        if (showInitialTitle) ShowTitle(game, loader, showSplash: true);
    }

    private static void OnSceneLoaded(string sceneName)
    {
        if (sceneName == GameManager.BootstrapSceneName)
            ShowTitle(GameManager.Instance, loader, showSplash: false);
    }

    private static bool StartSinglePlayer(GameManager game)
    {
        if (!game.BeginFromTitle()) return false;

        if (game.CurrentPhase != DayPhase.NightRaid)
            TownIntroCutscene.RequestReplay();

        return true;
    }

    private static void ShowTitle(GameManager game, SceneLoader titleLoader, bool showSplash)
    {
        if (game == null || titleLoader == null || GameObject.Find("NutNutTitle") != null) return;

        var root = new GameObject("NutNutTitle");
        if (Object.FindFirstObjectByType<AudioListener>() == null)
            root.AddComponent<AudioListener>();

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var input = new GameObject("Title EventSystem");
            input.transform.SetParent(root.transform, false);
            input.AddComponent<EventSystem>();
            input.AddComponent<InputSystemUIInputModule>();
        }

        var titleMusic = Resources.Load<AudioClip>("NutNutMusic/Music_Bootstrap");
        if (titleMusic != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayBgm(titleMusic, 1.5f);

        void AddMenu()
        {
            if (root == null || game == null || titleLoader == null) return;
            var menu = root.AddComponent<TitleMenu_TEMP>();
            menu.ConfigureSceneStart(() => StartSinglePlayer(game), titleLoader);
            if (showSplash && !TitleScreenFade.IsActive)
                TitleScreenFade.Begin().Reveal();
        }

        if (showSplash) root.AddComponent<TitleSplash>().Show(AddMenu);
        else AddMenu();
    }
}

internal sealed class TitleSplash : MonoBehaviour
{
    private const float FadeInSeconds = 0.5f;
    private const float FadeOutSeconds = 0.5f;
    private const float HoldSeconds = 1.5f;

    internal void Show(Action onComplete)
    {
        var sprite = Resources.Load<Sprite>("GstnSplash");
        if (sprite == null)
        {
            Debug.LogWarning("[TitleSplash] Splash image is missing; continuing to the title.");
            onComplete?.Invoke();
            Destroy(this);
            return;
        }
        StartCoroutine(ShowRoutine(sprite, onComplete));
    }

    private IEnumerator ShowRoutine(Sprite sprite, Action onComplete)
    {
        var canvasRoot = new GameObject("GSTN Splash", typeof(RectTransform), typeof(Canvas));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(canvasRoot.transform, false);
        Stretch((RectTransform)background.transform);
        background.GetComponent<Image>().color = Color.white;

        var logo = new GameObject("Logo", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
        logo.transform.SetParent(canvasRoot.transform, false);
        var logoRect = (RectTransform)logo.transform;
        logoRect.anchorMin = new Vector2(0.3f, 0f);
        logoRect.anchorMax = new Vector2(0.7f, 1f);
        logoRect.offsetMin = logoRect.offsetMax = Vector2.zero;
        logoRect.localScale = Vector3.one * 0.5f;
        logo.GetComponent<Image>().sprite = sprite;
        var aspect = logo.GetComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = sprite.rect.width / sprite.rect.height;

        var veil = new GameObject("Fade", typeof(RectTransform), typeof(Image));
        veil.transform.SetParent(canvasRoot.transform, false);
        Stretch((RectTransform)veil.transform);
        var image = veil.GetComponent<Image>();
        image.color = Color.black;
        yield return null;
        yield return Fade(image, 1f, 0f, FadeInSeconds);
        yield return new WaitForSecondsRealtime(HoldSeconds);
        yield return Fade(image, 0f, 1f, FadeOutSeconds);
        Destroy(canvasRoot);
        onComplete?.Invoke();
        Destroy(this);
    }

    private static IEnumerator Fade(Image image, float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            image.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        }
        image.color = new Color(0f, 0f, 0f, to);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
