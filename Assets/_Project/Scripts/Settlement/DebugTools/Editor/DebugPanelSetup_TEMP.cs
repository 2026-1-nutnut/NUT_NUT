using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TEMP: 03_Settlement에 DebugCanvas_TEMP(디버그 패널)를 만들고 아이템 목록을 채운다.
// 메뉴: NutNut > Town > Setup Debug Panel (TEMP)
// 여러 번 실행해도 캔버스는 한 번만 만들고, 아이템 목록은 매번 Data/Items, Data/Shop의 모든 ItemData로 다시 채운다(중복 없음).
// 플레이와 개발 빌드에서는 씬에 저장된 목록도 현재 아이템 데이터와 동기화한다.
public static class DebugPanelSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string ItemRoomPath = "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity";
    private const string CanvasName = "DebugCanvas_TEMP";
    private const string FontPath = "Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf";
    private static readonly string[] ItemFolders = { "Assets/_Project/Data/Items", "Assets/_Project/Data/Shop" };

    private static Font font;

    [InitializeOnLoadMethod]
    private static void RegisterItemRoomPanel()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        // A script reload during Play does not load the scene again.
        EditorApplication.delayCall += CheckActiveScene;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode) CheckActiveScene();
    }

    private static void CheckActiveScene() => PreparePanel(SceneManager.GetActiveScene());

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => PreparePanel(scene);

    private static void PreparePanel(Scene scene)
    {
        if (!Application.isPlaying || !scene.isLoaded || (scene.path != ItemRoomPath && scene.name != SceneName))
            return;

        var panel = FindPanel(scene);
        if (panel != null) FillItems(panel);
        else if (scene.path == ItemRoomPath) Configure(scene, null);
    }

    private static DebugPanel_TEMP FindPanel(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var panel = root.GetComponentInChildren<DebugPanel_TEMP>(true);
            if (panel != null) return panel;
        }
        return null;
    }

    [MenuItem("NutNut/Town/Setup Debug Panel (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[DebugPanelSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        int itemCount = Configure(scene, FindPanel(scene));
        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[DebugPanelSetup_TEMP] 완료. 아이템 {itemCount}개. 씬을 저장하세요.");
        }
    }

    private static int Configure(Scene scene, DebugPanel_TEMP existing)
    {
        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        DebugPanel_TEMP panel = existing != null ? existing : CreateCanvas(scene);
        EnsureDayPhaseRow(panel);
        int count = FillItems(panel);
        if (existing == null) panel.gameObject.SetActive(true);
        return count;
    }

    private static int FillItems(DebugPanel_TEMP panel)
    {
        ItemData[] items = FindItems();
        var so = new SerializedObject(panel);
        SerializedProperty itemsProp = so.FindProperty("items");
        itemsProp.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            itemsProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return items.Length;
    }

    private sealed class DevelopmentBuildItems : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || (report.summary.options & BuildOptions.Development) == 0) return;
            var panel = FindPanel(scene);
            if (panel != null) FillItems(panel);
        }
    }

    // 경로 순으로 정렬하고 GUID 기준으로 중복을 없앤다.
    private static ItemData[] FindItems()
    {
        var paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData", ItemFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!paths.Contains(path))
            {
                paths.Add(path);
            }
        }

        paths.Sort(System.StringComparer.Ordinal);
        var result = new List<ItemData>();
        foreach (string path in paths)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item != null && !result.Contains(item))
            {
                result.Add(item);
            }
        }

        return result.ToArray();
    }

    private static DebugPanel_TEMP CreateCanvas(Scene scene)
    {
        var canvasObject = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.SetActive(false);
        SceneManager.MoveGameObjectToScene(canvasObject, scene);
        if (!Application.isPlaying) Undo.RegisterCreatedObjectUndo(canvasObject, $"Create {CanvasName}");
        canvasObject.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // 상점(10)·인벤토리(20)·이정표(15)보다 위
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var canvasRect = (RectTransform)canvasObject.transform;
        var panel = canvasObject.AddComponent<DebugPanel_TEMP>();

        RectTransform root = Box("DebugPanel_TEMP", canvasRect, new Vector2(0f, 0f), new Vector2(900f, 900f), new Color(0.06f, 0.07f, 0.09f, 0.96f));
        Label("Title", root, "디버그 패널 (TEMP, F1)", new Vector2(-150f, 410f), new Vector2(560f, 60f), 34, TextAnchor.MiddleLeft);
        Button close = TextButton("CloseButton", root, "닫기", new Vector2(370f, 410f), new Vector2(120f, 56f), 28);

        Text acorns = Label("Acorns", root, "도토리 0", new Vector2(-300f, 330f), new Vector2(260f, 56f), 30, TextAnchor.MiddleLeft);
        Button add10 = TextButton("Add10", root, "+10", new Vector2(-80f, 330f), new Vector2(110f, 56f), 28);
        Button add100 = TextButton("Add100", root, "+100", new Vector2(45f, 330f), new Vector2(120f, 56f), 28);
        Button add1000 = TextButton("Add1000", root, "+1000", new Vector2(180f, 330f), new Vector2(130f, 56f), 28);
        Button zero = TextButton("Zero", root, "0으로", new Vector2(330f, 330f), new Vector2(130f, 56f), 28);

        RectTransform scrollRect = Box("ItemList", root, new Vector2(0f, -60f), new Vector2(860f, 680f), new Color(0f, 0f, 0f, 0.3f));
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        RectTransform viewport = Box("Viewport", scrollRect, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.01f));
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Empty("Content", viewport, Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        Text status = Label("Status", root, string.Empty, new Vector2(0f, -420f), new Vector2(860f, 50f), 28, TextAnchor.MiddleLeft);
        status.color = new Color(1f, 0.85f, 0.4f);

        var so = new SerializedObject(panel);
        so.FindProperty("panelRoot").objectReferenceValue = root.gameObject;
        so.FindProperty("acornText").objectReferenceValue = acorns;
        so.FindProperty("add10Button").objectReferenceValue = add10;
        so.FindProperty("add100Button").objectReferenceValue = add100;
        so.FindProperty("add1000Button").objectReferenceValue = add1000;
        so.FindProperty("zeroButton").objectReferenceValue = zero;
        so.FindProperty("listContent").objectReferenceValue = content;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("font").objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        return panel;
    }

    // 하루 흐름 줄(Day / Phase 표시 + [단계 넘기기]). 이미 있으면 다시 만들지 않는다.
    // 도토리 줄 아래에 두고 아이템 목록을 그만큼 줄인다.
    private static void EnsureDayPhaseRow(DebugPanel_TEMP panel)
    {
        var so = new SerializedObject(panel);
        var root = so.FindProperty("panelRoot").objectReferenceValue as GameObject;
        if (root == null)
        {
            Debug.LogWarning("[DebugPanelSetup_TEMP] panelRoot가 없어 하루 흐름 줄을 만들지 못했습니다.");
            return;
        }

        var rootRect = (RectTransform)root.transform;
        Transform existingLabel = rootRect.Find("DayPhase");
        Transform existingButton = rootRect.Find("AdvancePhaseButton");
        Text dayPhase = existingLabel != null
            ? existingLabel.GetComponent<Text>()
            : Label("DayPhase", rootRect, "Day - / -", new Vector2(-200f, 260f), new Vector2(460f, 56f), 30, TextAnchor.MiddleLeft);
        Button advance = existingButton != null
            ? existingButton.GetComponent<Button>()
            : TextButton("AdvancePhaseButton", rootRect, "단계 넘기기", new Vector2(260f, 260f), new Vector2(260f, 56f), 28);

        Transform list = rootRect.Find("ItemList");
        if (list != null)
        {
            var listRect = (RectTransform)list;
            listRect.anchoredPosition = new Vector2(0f, -95f);
            listRect.sizeDelta = new Vector2(860f, 610f);
        }

        so.FindProperty("dayPhaseText").objectReferenceValue = dayPhase;
        so.FindProperty("advancePhaseButton").objectReferenceValue = advance;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static RectTransform Empty(string objectName, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform Box(string objectName, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Empty(objectName, parent, position, size);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Text Label(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize, TextAnchor anchor)
    {
        RectTransform rect = Empty(objectName, parent, position, size);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = anchor;
        label.color = Color.white;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    private static Button TextButton(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Box(objectName, parent, position, size, new Color(0.3f, 0.35f, 0.45f));
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        Text label = Label("Text", rect, text, Vector2.zero, size, fontSize, TextAnchor.MiddleCenter);
        Stretch((RectTransform)label.transform);
        return button;
    }
}
