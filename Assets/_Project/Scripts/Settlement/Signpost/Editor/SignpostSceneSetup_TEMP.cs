using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TEMP: 약탈 구역 데이터 4개(Data/Signpost)와 03_Settlement의 이정표(RaidSignpost_TEMP, InteractPoint_Signpost,
// SignpostCanvas_TEMP, RaidSignpostController)를 만든다.
// 메뉴: NutNut > Town > Setup Raid Signpost (TEMP)
// 여러 번 실행해도 이미 있는 것은 다시 만들지 않는다(구역 데이터 값은 아래 표로 다시 맞춘다). 실행 후 씬을 저장한다.
public static class SignpostSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string DataFolder = "Assets/_Project/Data/Signpost";
    private const string FontPath = "Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf";

    // 마을 PlayerSpawn(0,0,-4) 근처 빈 땅. 건물·PlayerSpawn과 겹치지 않는다.
    private static readonly Vector3 SignpostPosition = new Vector3(-4f, 0f, -2f);

    private static Font font;

    [MenuItem("NutNut/Town/Setup Raid Signpost (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[SignpostSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        RaidZoneData[] zones =
        {
            EnsureZone("RaidZone_House", "house_01", "가정집", RaidDifficulty.Easy, RaidProfit.Low, true),
            EnsureZone("RaidZone_Shop", "shop_01", "상점", RaidDifficulty.Normal, RaidProfit.Normal, false),
            EnsureZone("RaidZone_Antique", "antique_01", "골동품 상점", RaidDifficulty.Hard, RaidProfit.High, false),
            EnsureZone("RaidZone_Mansion", "mansion_01", "화려한 집", RaidDifficulty.VeryHard, RaidProfit.High, true),
        };
        AssetDatabase.SaveAssets();

        TownInteractable point = EnsureSignpostObjects();
        RaidSignpostView_TEMP view = EnsureCanvas();

        GameObject controllerObject = GameObject.Find("RaidSignpostController");
        if (controllerObject == null)
        {
            controllerObject = new GameObject("RaidSignpostController");
            Undo.RegisterCreatedObjectUndo(controllerObject, "Create RaidSignpostController");
        }

        var controller = controllerObject.GetComponent<RaidSignpostController>();
        if (controller == null)
        {
            controller = controllerObject.AddComponent<RaidSignpostController>();
        }

        var so = new SerializedObject(controller);
        SerializedProperty zonesProp = so.FindProperty("zones");
        zonesProp.arraySize = zones.Length;
        for (int i = 0; i < zones.Length; i++)
        {
            zonesProp.GetArrayElementAtIndex(i).objectReferenceValue = zones[i];
        }

        so.FindProperty("view").objectReferenceValue = view;
        so.FindProperty("signpostPoint").objectReferenceValue = point;
        GameObject shopController = GameObject.Find("ShopController");
        so.FindProperty("shop").objectReferenceValue = shopController != null ? shopController.GetComponent<ShopController>() : null;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[SignpostSetup_TEMP] 완료. 씬을 저장하세요.");
    }

    private static RaidZoneData EnsureZone(string assetName, string id, string displayName, RaidDifficulty difficulty, RaidProfit profit, bool unlocked)
    {
        if (!AssetDatabase.IsValidFolder(DataFolder))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Data", "Signpost");
        }

        string path = $"{DataFolder}/{assetName}.asset";
        var zone = AssetDatabase.LoadAssetAtPath<RaidZoneData>(path);
        if (zone == null)
        {
            zone = ScriptableObject.CreateInstance<RaidZoneData>();
            AssetDatabase.CreateAsset(zone, path);
        }

        zone.id = id;
        zone.displayName = displayName;
        zone.difficulty = difficulty;
        zone.profit = profit;
        zone.unlocked = unlocked;
        EditorUtility.SetDirty(zone);
        return zone;
    }

    private static TownInteractable EnsureSignpostObjects()
    {
        if (GameObject.Find("RaidSignpost_TEMP") == null)
        {
            var signpost = new GameObject("RaidSignpost_TEMP");
            Undo.RegisterCreatedObjectUndo(signpost, "Create RaidSignpost_TEMP");
            signpost.transform.position = SignpostPosition;
            Primitive("Visual_Post_TEMP", signpost.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.2f, 1.6f, 0.2f));
            Primitive("Visual_Board_TEMP", signpost.transform, new Vector3(0f, 1.45f, -0.12f), new Vector3(1.3f, 0.5f, 0.08f));
        }

        GameObject pointObject = GameObject.Find("InteractPoint_Signpost");
        if (pointObject == null)
        {
            pointObject = new GameObject("InteractPoint_Signpost");
            Undo.RegisterCreatedObjectUndo(pointObject, "Create InteractPoint_Signpost");
            pointObject.transform.position = SignpostPosition + new Vector3(0f, 0f, -1f);
            var sphere = pointObject.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 1.5f;
            var interactable = pointObject.AddComponent<TownInteractable>();
            var so = new SerializedObject(interactable);
            so.FindProperty("label").stringValue = "약탈";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return pointObject.GetComponent<TownInteractable>();
    }

    private static void Primitive(string objectName, Transform parent, Vector3 localPosition, Vector3 localScale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
    }

    private static RaidSignpostView_TEMP EnsureCanvas()
    {
        GameObject existing = GameObject.Find("SignpostCanvas_TEMP");
        if (existing != null)
        {
            return existing.GetComponent<RaidSignpostView_TEMP>();
        }

        var canvasObject = new GameObject("SignpostCanvas_TEMP", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create SignpostCanvas_TEMP");
        canvasObject.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var canvasRect = (RectTransform)canvasObject.transform;
        var view = canvasObject.AddComponent<RaidSignpostView_TEMP>();

        RectTransform panel = Box("SignpostPanel_TEMP", canvasRect, Vector2.zero, new Vector2(1000f, 720f), new Color(0.1f, 0.09f, 0.08f, 0.95f));
        Label("Title", panel, "약탈 구역", new Vector2(0f, 300f), new Vector2(900f, 80f), 52);
        RectTransform list = Box("ZoneList", panel, new Vector2(0f, 10f), new Vector2(920f, 420f), new Color(0f, 0f, 0f, 0.25f));
        RectTransform content = Empty("Content", list);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        Button depart = TextButton("DepartButton", panel, "출발", new Vector2(-140f, -290f), new Vector2(240f, 80f), 40);
        Button close = TextButton("CloseButton", panel, "닫기", new Vector2(140f, -290f), new Vector2(240f, 80f), 40);

        var so = new SerializedObject(view);
        so.FindProperty("panelRoot").objectReferenceValue = panel.gameObject;
        so.FindProperty("listContent").objectReferenceValue = content;
        so.FindProperty("departButton").objectReferenceValue = depart;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("font").objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();

        panel.gameObject.SetActive(false);
        return view;
    }

    private static RectTransform Empty(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Box(string objectName, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Empty(objectName, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static Text Label(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Empty(objectName, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private static Button TextButton(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Box(objectName, parent, position, size, new Color(0.35f, 0.3f, 0.25f));
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        Text label = Label("Text", rect, text, Vector2.zero, size, fontSize);
        var labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        return button;
    }
}
