using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TEMP: 03_Settlement에 둥지 내부(NestInterior_TEMP), NestReturnPoint, NestRoomController(취침·임시 날짜 포함),
// SleepCanvas_TEMP(확인 팝업과 암전)를 만든다.
// 메뉴: NutNut > Town > Setup Nest Room (TEMP)
// 여러 번 실행해도 이미 있는 오브젝트는 다시 만들지 않고 참조만 다시 연결한다. 실행 후 씬을 저장한다.
public static class NestRoomSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string FontPath = "Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf";

    // 마을 땅(30×30m, 원점 중심) 바깥.
    private static readonly Vector3 NestCenter = new Vector3(0f, 0f, 60f);
    private const float FloorRadius = 6f;
    private const float WallHeight = 1.5f;
    private const float WallThickness = 0.3f;
    private const int WallSegments = 24;

    private static Font font;

    [MenuItem("NutNut/Town/Setup Nest Room (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[NestRoomSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        GameObject playerObject = GameObject.Find("TownPlayer_TEMP");
        GameObject spawnObject = GameObject.Find("PlayerSpawn");
        GameObject nestPoint = GameObject.Find("InteractPoint_Nest");
        GameObject shopLogic = GameObject.Find("ShopLogic");
        Camera mainCamera = Camera.main;
        if (playerObject == null || nestPoint == null || shopLogic == null || mainCamera == null)
        {
            Debug.LogError("[NestRoomSetup_TEMP] TownPlayer_TEMP, InteractPoint_Nest, ShopLogic, Main Camera 중 없는 것이 있습니다. Step 3·4 셋업을 먼저 실행하세요.");
            return;
        }

        GameObject interior = EnsureInterior(playerObject.transform, out Transform nestSpawn, out TownInteractable bedPoint, out TownInteractable exitPoint);

        // 마을 InteractPoint_Nest 바로 앞(-Z 1.5m) 땅 위.
        GameObject returnPoint = GameObject.Find("NestReturnPoint");
        if (returnPoint == null)
        {
            returnPoint = new GameObject("NestReturnPoint");
            Undo.RegisterCreatedObjectUndo(returnPoint, "Create NestReturnPoint");
            Vector3 p = nestPoint.transform.position;
            returnPoint.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.z - 1.5f), Quaternion.Euler(0f, 180f, 0f));
        }

        NestSleepController sleep;
        GameObject controllerObject = GameObject.Find("NestRoomController");
        if (controllerObject == null)
        {
            controllerObject = new GameObject("NestRoomController");
            Undo.RegisterCreatedObjectUndo(controllerObject, "Create NestRoomController");
        }

        NestRoomController room = GetOrAdd<NestRoomController>(controllerObject);
        sleep = GetOrAdd<NestSleepController>(controllerObject);
        TownDayLoop_TEMP dayLoop = GetOrAdd<TownDayLoop_TEMP>(controllerObject);

        float standHeight = spawnObject != null
            ? playerObject.transform.position.y - spawnObject.transform.position.y
            : 1.05f;

        var roomSo = new SerializedObject(room);
        roomSo.FindProperty("player").objectReferenceValue = playerObject.GetComponent<TownPlayerTemp>();
        roomSo.FindProperty("townCamera").objectReferenceValue = mainCamera.GetComponent<TownCamera>();
        roomSo.FindProperty("nestSpawn").objectReferenceValue = nestSpawn;
        roomSo.FindProperty("townReturnPoint").objectReferenceValue = returnPoint.transform;
        roomSo.FindProperty("townNestInteractable").objectReferenceValue = nestPoint.GetComponent<TownInteractable>();
        roomSo.FindProperty("exitInteractable").objectReferenceValue = exitPoint;
        roomSo.FindProperty("standHeight").floatValue = standHeight;
        roomSo.ApplyModifiedPropertiesWithoutUndo();

        SetupSleepCanvas(sleep, bedPoint, room);

        var daySo = new SerializedObject(dayLoop);
        daySo.FindProperty("sleep").objectReferenceValue = sleep;
        daySo.FindProperty("shop").objectReferenceValue = shopLogic.GetComponent<SettlementShop>();
        daySo.ApplyModifiedPropertiesWithoutUndo();

        _ = interior;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[NestRoomSetup_TEMP] 완료. 씬을 저장하세요.");
    }

    // ───────── 둥지 내부 ─────────

    private static GameObject EnsureInterior(Transform player, out Transform nestSpawn, out TownInteractable bedPoint, out TownInteractable exitPoint)
    {
        GameObject root = GameObject.Find("NestInterior_TEMP");
        if (root == null)
        {
            root = new GameObject("NestInterior_TEMP");
            Undo.RegisterCreatedObjectUndo(root, "Create NestInterior_TEMP");
            root.transform.position = NestCenter;
            BuildInterior(root.transform);
        }

        nestSpawn = FindDeep(root.transform, "NestSpawn");
        bedPoint = FindDeep(root.transform, "InteractPoint_Bed").GetComponent<TownInteractable>();
        exitPoint = FindDeep(root.transform, "InteractPoint_NestExit").GetComponent<TownInteractable>();

        RoofHideZone_TEMP zone = GetOrAdd<RoofHideZone_TEMP>(root);
        var so = new SerializedObject(zone);
        so.FindProperty("playerRef").objectReferenceValue = player;
        so.FindProperty("roof").objectReferenceValue = FindDeep(root.transform, "Roof_TEMP").gameObject;
        so.FindProperty("zoneCenter").objectReferenceValue = root.transform;
        so.FindProperty("radius").floatValue = FloorRadius + 0.5f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return root.gameObject;
    }

    private static void BuildInterior(Transform root)
    {
        // 바닥: 납작한 원통. 기본 CapsuleCollider 대신 원통 모양 MeshCollider를 쓴다.
        GameObject floor = Primitive(PrimitiveType.Cylinder, "Visual_Floor_TEMP", root, new Vector3(0f, -0.1f, 0f), Quaternion.identity, new Vector3(FloorRadius * 2f, 0.1f, FloorRadius * 2f));
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        floor.AddComponent<MeshCollider>().sharedMesh = floor.GetComponent<MeshFilter>().sharedMesh;

        // 원형 벽: 바닥 둘레에 세운 조각들(충돌체 포함).
        var walls = new GameObject("Walls_TEMP").transform;
        walls.SetParent(root, false);
        float wallRadius = FloorRadius + WallThickness * 0.5f;
        float segmentWidth = 2f * Mathf.PI * wallRadius / WallSegments + 0.15f;
        for (int i = 0; i < WallSegments; i++)
        {
            float angle = i * 360f / WallSegments;
            Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
            Vector3 position = rotation * Vector3.forward * wallRadius + Vector3.up * (WallHeight * 0.5f);
            Primitive(PrimitiveType.Cube, $"Visual_Wall_{i:00}_TEMP", walls, position, rotation, new Vector3(segmentWidth, WallHeight, WallThickness));
        }

        // 출구 표시(-Z 벽 안쪽, 충돌체 없음).
        GameObject door = Primitive(PrimitiveType.Cube, "Visual_ExitDoor_TEMP", root, new Vector3(0f, 0.65f, -(FloorRadius - 0.1f)), Quaternion.identity, new Vector3(1.4f, 1.3f, 0.1f));
        Object.DestroyImmediate(door.GetComponent<Collider>());

        // 지붕: 납작한 구(돔). 충돌체 없음. 안에 있으면 RoofHideZone_TEMP가 끈다.
        GameObject roof = Primitive(PrimitiveType.Sphere, "Roof_TEMP", root, new Vector3(0f, WallHeight, 0f), Quaternion.identity, new Vector3(FloorRadius * 2f + 1.2f, 4f, FloorRadius * 2f + 1.2f));
        Object.DestroyImmediate(roof.GetComponent<Collider>());

        // 침대(-X)와 창고(+X): 방 중심을 사이에 두고 서로 마주 본다(forward가 서로를 향함).
        var bed = new GameObject("Bed_TEMP").transform;
        bed.SetParent(root, false);
        bed.localPosition = new Vector3(-3.5f, 0f, 0f);
        bed.localRotation = Quaternion.Euler(0f, 90f, 0f);   // forward = +X(창고 쪽)
        Primitive(PrimitiveType.Cube, "Visual_Body_TEMP", bed, new Vector3(0f, 0.3f, 0f), Quaternion.identity, new Vector3(1.2f, 0.6f, 2f));
        RemoveCollider(Primitive(PrimitiveType.Cube, "Visual_Pillow_TEMP", bed, new Vector3(0f, 0.7f, -0.7f), Quaternion.identity, new Vector3(0.9f, 0.2f, 0.4f)));
        RemoveCollider(Primitive(PrimitiveType.Cube, "Visual_Front_TEMP", bed, new Vector3(0f, 0.35f, 1.1f), Quaternion.identity, new Vector3(0.3f, 0.3f, 0.3f)));

        var storage = new GameObject("Storage_TEMP").transform;
        storage.SetParent(root, false);
        storage.localPosition = new Vector3(3.5f, 0f, 0f);
        storage.localRotation = Quaternion.Euler(0f, -90f, 0f); // forward = -X(침대 쪽)
        Primitive(PrimitiveType.Cube, "Visual_Body_TEMP", storage, new Vector3(0f, 0.75f, 0f), Quaternion.identity, new Vector3(1.6f, 1.5f, 1f));
        RemoveCollider(Primitive(PrimitiveType.Cube, "Visual_Front_TEMP", storage, new Vector3(0f, 0.75f, 0.55f), Quaternion.identity, new Vector3(0.4f, 0.4f, 0.1f)));

        // 시작 위치(침대 근처 빈 바닥, 창고 쪽을 봄).
        var spawn = new GameObject("NestSpawn").transform;
        spawn.SetParent(root, false);
        spawn.localPosition = new Vector3(-2f, 0f, -2f);
        spawn.localRotation = Quaternion.Euler(0f, 90f, 0f);

        InteractPoint("InteractPoint_Bed", "Sleep", root, new Vector3(-1.7f, 0f, 0f));
        InteractPoint("InteractPoint_NestExit", "Exit", root, new Vector3(0f, 0f, -(FloorRadius - 1.2f)));
    }

    private static void InteractPoint(string objectName, string label, Transform parent, Vector3 localPosition)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        var sphere = go.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = 1.5f;
        var interactable = go.AddComponent<TownInteractable>();
        var so = new SerializedObject(interactable);
        so.FindProperty("label").stringValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Primitive(PrimitiveType type, string objectName, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
        go.transform.localScale = localScale;
        return go;
    }

    private static void RemoveCollider(GameObject go)
    {
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    // ───────── 취침 UI ─────────

    private static void SetupSleepCanvas(NestSleepController sleep, TownInteractable bedPoint, NestRoomController room)
    {
        GameObject canvasObject = GameObject.Find("SleepCanvas_TEMP");
        Transform popup;
        Text message;
        Button sleepButton;
        Button cancelButton;
        Image fade;
        if (canvasObject == null)
        {
            canvasObject = new GameObject("SleepCanvas_TEMP", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create SleepCanvas_TEMP");
            canvasObject.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200; // 암전이 가장 위(상점 10, 이정표 15, 인벤토리 20, 디버그 100)
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var canvasRect = (RectTransform)canvasObject.transform;

            RectTransform popupRect = Box("SleepPopup_TEMP", canvasRect, Vector2.zero, new Vector2(640f, 320f), new Color(0.1f, 0.09f, 0.08f, 0.95f));
            message = Label("Message", popupRect, "잘까요?", new Vector2(0f, 60f), new Vector2(600f, 100f), 48);
            sleepButton = TextButton("SleepButton", popupRect, "자기", new Vector2(-130f, -80f), new Vector2(200f, 80f), 38);
            cancelButton = TextButton("CancelButton", popupRect, "취소", new Vector2(130f, -80f), new Vector2(200f, 80f), 38);
            popup = popupRect;

            // 암전: 화면 전체 검은 이미지. 가장 마지막 자식이라 팝업보다 위에 그린다.
            RectTransform fadeRect = Box("Fade_TEMP", canvasRect, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = Vector2.zero;
            fadeRect.offsetMax = Vector2.zero;
            fade = fadeRect.GetComponent<Image>();
            fade.raycastTarget = false;
            fade.enabled = false;
            popup.gameObject.SetActive(false);
        }
        else
        {
            popup = canvasObject.transform.Find("SleepPopup_TEMP");
            message = popup.Find("Message").GetComponent<Text>();
            sleepButton = popup.Find("SleepButton").GetComponent<Button>();
            cancelButton = popup.Find("CancelButton").GetComponent<Button>();
            fade = canvasObject.transform.Find("Fade_TEMP").GetComponent<Image>();
        }

        var so = new SerializedObject(sleep);
        so.FindProperty("bedInteractable").objectReferenceValue = bedPoint;
        so.FindProperty("nestRoom").objectReferenceValue = room;
        so.FindProperty("popupRoot").objectReferenceValue = popup.gameObject;
        so.FindProperty("messageText").objectReferenceValue = message;
        so.FindProperty("sleepButton").objectReferenceValue = sleepButton;
        so.FindProperty("cancelButton").objectReferenceValue = cancelButton;
        so.FindProperty("fadeImage").objectReferenceValue = fade;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static RectTransform Box(string objectName, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        go.GetComponent<Image>().color = color;
        return rect;
    }

    private static Text Label(string objectName, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var label = go.GetComponent<Text>();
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

    // W2-3에서 일부 오브젝트가 HouseShell_TEMP, Bed_TEMP 아래로 옮겨졌으므로 이름으로 하위 전체에서 찾는다.
    private static Transform FindDeep(Transform parent, string objectName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child != parent && child.name == objectName)
            {
                return child;
            }
        }

        return null;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }
}
