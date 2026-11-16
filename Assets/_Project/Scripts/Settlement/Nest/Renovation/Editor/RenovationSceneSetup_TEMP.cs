using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TEMP: 03_Settlement 둥지 내부에 작업대(Workbench_TEMP + InteractPoint_Workbench),
// 개조 화면(RenovationCanvas_TEMP + RenovationView_TEMP), RenovationController, 개조 대사 에셋을 만든다.
// 메뉴: NutNut > Town > Setup Renovation (TEMP)
// 여러 번 실행해도 이미 있는 오브젝트·에셋은 다시 만들지 않고 참조만 다시 연결한다. 실행 후 씬을 저장한다.
// 기존 오브젝트(침대, 창고, 출구, 벽 등)는 읽기만 하고 수정하지 않는다.
public static class RenovationSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string FontPath = "Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf";
    private const string NestDataFolder = "Assets/_Project/Data/Nest";
    private const string DialoguePath = NestDataFolder + "/NestRenovationDialogueSet_TEMP.asset";
    private const string StorageUpgradePath = NestDataFolder + "/NestUpgrade_StorageExpand_TEMP.asset";
    private const string RoofUpgradePath = NestDataFolder + "/NestUpgrade_RoofRepair_TEMP.asset";

    // 작업대 배치 기준.
    private const float FloorRadius = 6f;              // NestRoomSceneSetup_TEMP의 바닥 반지름
    private const float StorageMaxScale = 1.69f;       // 창고 최대 크기(창고 확장 2단계)
    private static readonly Vector3 WorkbenchSize = new Vector3(1.4f, 1.0f, 0.8f);
    private const float Clearance = 0.7f;              // 창고 최대 크기와 작업대 사이 여유
    private const float WallClearance = 0.3f;          // 벽 안쪽 여유
    private const float InteractDistance = 1.8f;       // 작업대 앞 상호작용 지점 거리
    private const float InteractRadius = 1.5f;

    private static Font font;

    [MenuItem("NutNut/Town/Setup Renovation (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[RenovationSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        GameObject interior = GameObject.Find("NestInterior_TEMP");
        if (interior == null)
        {
            Debug.LogError("[RenovationSetup_TEMP] NestInterior_TEMP가 없습니다. Setup Nest Room (TEMP)을 먼저 실행하세요.");
            return;
        }

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        NestRenovationDialogueSet dialogue = EnsureDialogue();
        TownInteractable workbenchPoint = EnsureWorkbench(interior.transform);
        RenovationView_TEMP view = EnsureCanvas();

        GameObject controllerObject = GameObject.Find("RenovationController");
        if (controllerObject == null)
        {
            controllerObject = new GameObject("RenovationController");
            Undo.RegisterCreatedObjectUndo(controllerObject, "Create RenovationController");
        }

        RenovationController controller = controllerObject.GetComponent<RenovationController>();
        if (controller == null)
        {
            controller = controllerObject.AddComponent<RenovationController>();
        }

        var so = new SerializedObject(controller);
        SerializedProperty upgrades = so.FindProperty("upgrades");
        upgrades.arraySize = 2;
        upgrades.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<NestUpgradeData>(StorageUpgradePath);
        upgrades.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<NestUpgradeData>(RoofUpgradePath);
        so.FindProperty("dialogue").objectReferenceValue = dialogue;
        so.FindProperty("view").objectReferenceValue = view;
        so.FindProperty("workbenchPoint").objectReferenceValue = workbenchPoint;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[RenovationSetup_TEMP] 완료. 씬을 저장하세요.");
    }

    // ───────── 데이터 ─────────

    private static NestRenovationDialogueSet EnsureDialogue()
    {
        var dialogue = AssetDatabase.LoadAssetAtPath<NestRenovationDialogueSet>(DialoguePath);
        if (dialogue != null)
        {
            return dialogue;
        }

        dialogue = ScriptableObject.CreateInstance<NestRenovationDialogueSet>();
        dialogue.situations = new[]
        {
            new RenovationSituationLines { situation = RenovationSituation.NotEnoughAcorns, lines = new[] { "도토리가 부족해." } },
            new RenovationSituationLines { situation = RenovationSituation.NotEnoughMaterials, lines = new[] { "재료가 모자라. 더 모아 와야겠어." } },
            new RenovationSituationLines { situation = RenovationSituation.NotEnoughBoth, lines = new[] { "도토리도 재료도 모자라." } },
        };
        dialogue.successLines = new[]
        {
            new RenovationSuccessLines { upgradeId = NestUpgradeIds.StorageExpand, lines = new[] { "좋아, 더 넓어졌어!" } },
            new RenovationSuccessLines { upgradeId = NestUpgradeIds.RoofRepair, lines = new[] { "이제 비는 안 새겠지." } },
        };
        AssetDatabase.CreateAsset(dialogue, DialoguePath);
        AssetDatabase.SaveAssets();
        return dialogue;
    }

    // ───────── 작업대 ─────────

    private static TownInteractable EnsureWorkbench(Transform interior)
    {
        Transform bench = interior.Find("Workbench_TEMP");
        if (bench == null)
        {
            var benchObject = new GameObject("Workbench_TEMP");
            Undo.RegisterCreatedObjectUndo(benchObject, "Create Workbench_TEMP");
            bench = benchObject.transform;
            bench.SetParent(interior, false);
            Vector3 local = ComputeWorkbenchLocalPosition(interior);
            bench.localPosition = local;
            // forward가 방 중심을 향한다.
            bench.localRotation = Quaternion.LookRotation(new Vector3(-local.x, 0f, -local.z).normalized, Vector3.up);

            Primitive(PrimitiveType.Cube, "Visual_Body_TEMP", bench, new Vector3(0f, WorkbenchSize.y * 0.5f, 0f), WorkbenchSize, true);
            Primitive(PrimitiveType.Cube, "Visual_Front_TEMP", bench, new Vector3(0f, WorkbenchSize.y * 0.6f, WorkbenchSize.z * 0.5f + 0.05f), new Vector3(0.4f, 0.25f, 0.1f), false);
        }

        Transform point = bench.Find("InteractPoint_Workbench");
        if (point == null)
        {
            var pointObject = new GameObject("InteractPoint_Workbench");
            Undo.RegisterCreatedObjectUndo(pointObject, "Create InteractPoint_Workbench");
            point = pointObject.transform;
            point.SetParent(bench, false);
            point.localPosition = new Vector3(0f, 0f, InteractDistance);
            point.localRotation = Quaternion.identity;
        }

        SphereCollider sphere = GetOrAdd<SphereCollider>(point.gameObject);
        sphere.isTrigger = true;
        sphere.radius = InteractRadius;

        TownInteractable interactable = GetOrAdd<TownInteractable>(point.gameObject);
        var so = new SerializedObject(interactable);
        so.FindProperty("label").stringValue = "Renovate";
        // 작업대 크기와 무관하게 반경을 고정한다.
        so.FindProperty("interactRadius").floatValue = InteractRadius;
        so.ApplyModifiedPropertiesWithoutUndo();
        return interactable;
    }

    // 창고(Storage_TEMP)가 최대 크기가 되어도 겹치지 않는 창고 옆(+Z) 벽 쪽 자리.
    private static Vector3 ComputeWorkbenchLocalPosition(Transform interior)
    {
        Vector3 storagePos = new Vector3(3.5f, 0f, 0f);
        float storageHalfMax = 1.6f * StorageMaxScale * 0.5f;
        Transform storage = interior.Find("Storage_TEMP");
        if (storage != null)
        {
            storagePos = storage.localPosition;
            Transform body = storage.Find("Visual_Body_TEMP");
            if (body != null)
            {
                // 창고 몸통의 바닥 면 반경(가로·세로 중 큰 쪽)을 최대 크기로 계산한다.
                Vector3 s = body.localScale;
                storageHalfMax = Mathf.Max(s.x, s.z) * StorageMaxScale * 0.5f;
            }
        }

        float benchHalfExtent = new Vector2(WorkbenchSize.x, WorkbenchSize.z).magnitude * 0.5f;
        var position = new Vector3(storagePos.x + 0.1f, 0f, storagePos.z + storageHalfMax + benchHalfExtent + Clearance);

        // 벽 안쪽으로 제한한다.
        float maxDistance = FloorRadius - WallClearance - benchHalfExtent;
        Vector2 flat = new Vector2(position.x, position.z);
        if (flat.magnitude > maxDistance)
        {
            flat = flat.normalized * maxDistance;
            position = new Vector3(flat.x, 0f, flat.y);
        }

        return position;
    }

    // ───────── 개조 화면 ─────────

    private static RenovationView_TEMP EnsureCanvas()
    {
        GameObject existing = GameObject.Find("RenovationCanvas_TEMP");
        if (existing != null)
        {
            RenovationView_TEMP existingView = existing.GetComponent<RenovationView_TEMP>();
            if (existingView == null)
            {
                existingView = existing.AddComponent<RenovationView_TEMP>();
            }

            return existingView;
        }

        var canvasObject = new GameObject("RenovationCanvas_TEMP", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create RenovationCanvas_TEMP");
        canvasObject.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12; // 상점 10, 이정표 15, 인벤토리 20, 디버그 100, 취침 200
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var view = canvasObject.AddComponent<RenovationView_TEMP>();
        var canvasRect = (RectTransform)canvasObject.transform;

        // 화면 전체 반투명 배경(상점과 같은 스타일).
        RectTransform panel = Box("RenovationPanel_TEMP", canvasRect, Vector2.zero, Vector2.zero, new Color(0.08f, 0.07f, 0.06f, 0.88f));
        Stretch(panel);

        // 왼쪽 안내 자리(상점 두더지 자리와 같은 영역). 평소에는 비어 있다.
        RectTransform guide = Empty("Guide", panel, new Vector2(-660f, 0f), new Vector2(560f, 900f));
        RectTransform icon = Box("GuideIcon", guide, new Vector2(0f, 230f), new Vector2(260f, 260f), Color.white);
        icon.GetComponent<Image>().raycastTarget = false;
        Text description = Label("GuideDescription", guide, string.Empty, new Vector2(0f, -10f), new Vector2(520f, 180f), 32, TextAnchor.UpperCenter, Color.white);
        RectTransform bubble = Box("DialogueBubble_TEMP", guide, new Vector2(0f, -230f), new Vector2(520f, 160f), new Color(0.98f, 0.96f, 0.9f));
        bubble.GetComponent<Image>().raycastTarget = false;
        Text bubbleText = Label("Text", bubble, string.Empty, Vector2.zero, new Vector2(480f, 140f), 34, TextAnchor.MiddleCenter, new Color(0.15f, 0.1f, 0.05f));

        // 오른쪽 영역.
        RectTransform right = Box("RightArea_TEMP", panel, new Vector2(290f, 0f), new Vector2(1240f, 980f), new Color(0.14f, 0.12f, 0.1f, 0.95f));
        Label("Title", right, "둥지 개조", new Vector2(-440f, 445f), new Vector2(320f, 60f), 40, TextAnchor.MiddleLeft, Color.white);
        Text acorns = Label("Acorns", right, "도토리 0", new Vector2(230f, 445f), new Vector2(260f, 56f), 32, TextAnchor.MiddleRight, Color.white);
        Button close = TextButton("CloseButton", right, "닫기", new Vector2(545f, 445f), new Vector2(120f, 60f), 30);

        // 목록(스크롤 없음).
        RectTransform list = Box("List", right, new Vector2(0f, -40f), new Vector2(1180f, 820f), new Color(0f, 0f, 0f, 0.25f));
        list.GetComponent<Image>().raycastTarget = false;
        RectTransform content = Empty("Content", list, Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = new Vector2(0f, -10f);
        content.sizeDelta = Vector2.zero;

        var so = new SerializedObject(view);
        so.FindProperty("panelRoot").objectReferenceValue = panel.gameObject;
        so.FindProperty("guideRoot").objectReferenceValue = guide.gameObject;
        so.FindProperty("guideIcon").objectReferenceValue = icon.GetComponent<Image>();
        so.FindProperty("guideDescription").objectReferenceValue = description;
        so.FindProperty("dialogueBubble").objectReferenceValue = bubble.gameObject;
        so.FindProperty("dialogueText").objectReferenceValue = bubbleText;
        so.FindProperty("acornText").objectReferenceValue = acorns;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("listContent").objectReferenceValue = content;
        so.FindProperty("font").objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();

        bubble.gameObject.SetActive(false);
        guide.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        return view;
    }

    // ───────── 헬퍼 ─────────

    private static GameObject Primitive(PrimitiveType type, string objectName, Transform parent, Vector3 localPosition, Vector3 localScale, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        if (!keepCollider)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        return go;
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

    private static Text Label(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize, TextAnchor anchor, Color color)
    {
        RectTransform rect = Empty(objectName, parent, position, size);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = anchor;
        label.color = color;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    private static Button TextButton(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Box(objectName, parent, position, size, new Color(0.35f, 0.3f, 0.25f));
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        Text label = Label("Text", rect, text, Vector2.zero, size, fontSize, TextAnchor.MiddleCenter, Color.white);
        Stretch((RectTransform)label.transform);
        return button;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }
}
