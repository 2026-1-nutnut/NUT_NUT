#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public sealed class SoundTestButton_TEMP : MonoBehaviour
{
    private const string ClipPath = "Assets/_Project/Audio/SFX/sfx_click.ogg";
    private PanelSettings panel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= AddToScene;
        SceneManager.sceneLoaded += AddToScene;
        CreateButton();
    }

    private static void AddToScene(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            CreateButton();
    }

    private static void CreateButton() =>
        new GameObject("Sound Test (Editor Only)").AddComponent<SoundTestButton_TEMP>();

    private void Start()
    {
        panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/_Project/Scripts/Audio/SoundTestButton_TEMP.tss");
        panel.sortingOrder = 30000;
        var document = gameObject.AddComponent<UIDocument>();
        document.panelSettings = panel;

        var root = document.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.style.flexGrow = 1;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        var button = new Button { text = "Play SFX", focusable = false };
        button.style.position = Position.Absolute;
        button.style.right = 12;
        button.style.bottom = 12;
        button.style.width = 138;
        button.style.height = 36;
        button.style.backgroundColor = new Color(.12f, .19f, .22f, .96f);
        button.style.color = Color.white;
        button.style.fontSize = 16;
        button.style.unityTextAlign = TextAnchor.MiddleCenter;
        button.style.unityFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        root.Add(button);

        if (clip == null || SoundManager.Instance == null)
        {
            button.text = clip == null ? "Missing SFX clip" : "No SoundManager";
            button.SetEnabled(false);
            return;
        }

        int plays = 0;
        button.clicked += () =>
        {
            SoundManager.Instance.PlaySfx(clip);
            button.text = $"Play SFX ({++plays})";
        };
    }

    private void OnDestroy()
    {
        if (panel != null) Destroy(panel);
    }
}
#endif
