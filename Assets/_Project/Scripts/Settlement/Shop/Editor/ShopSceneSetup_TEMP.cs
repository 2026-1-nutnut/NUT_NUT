using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TEMP: Step 4 상점 데이터와 03_Settlement 씬 배치를 한 번에 만든다.
// 메뉴: NutNut > Town > Setup Shop (TEMP)
// 여러 번 실행해도 이미 있는 것은 다시 만들지 않는다. 실행 후 씬을 저장하고 커밋한다.
// Step 4가 안정화되면 지워도 된다.
public static class ShopSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string ShopDataFolder = "Assets/_Project/Data/Shop";
    private const string ItemsFolder = "Assets/_Project/Data/Items";
    private const string FontPath = "Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf";
    private const string InventoryPanelPath = "Assets/_Project/Art/UI/Yoonju/Inventory/InventoryPanel.prefab";
    private const string EventSystemPath = "Assets/_Project/Prefabs/Common/EventSystem.prefab";

    // 총명님 타입은 컴파일 의존 없이 이름으로만 찾는다(상점 코드는 IInventory만 사용).
    private const string PlayerInventoryTypeName = "PlayerInventory, Assembly-CSharp";
    private const string InventoryUiTypeName = "InventoryUI, Assembly-CSharp";

    private static Font font;

    [MenuItem("NutNut/Town/Setup Shop (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[ShopSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        SetupData(out ShopDialogueSet dialogue, out ItemData[] sampleItems);
        SetupScene(dialogue, sampleItems);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ShopSetup_TEMP] 완료. 씬을 저장하세요.");
    }

    // ───────── 데이터 ─────────

    private static void SetupData(out ShopDialogueSet dialogue, out ItemData[] sampleItems)
    {
        ItemData gearB = EnsureItem("TEMP_ShopGear_B", "temp_shop_gear_02", "TEMP 상점 장비 B", ItemCategory.Gear, 30);
        ItemData gearC = EnsureItem("TEMP_ShopGear_C", "temp_shop_gear_03", "TEMP 상점 장비 C", ItemCategory.Gear, 20);
        ItemData matB = EnsureItem("TEMP_ShopMaterial_B", "temp_shop_material_02", "TEMP 강화물품 B", ItemCategory.Material, 15);
        ItemData matC = EnsureItem("TEMP_ShopMaterial_C", "temp_shop_material_03", "TEMP 강화물품 C", ItemCategory.Material, 10);
        ItemData lootMid = EnsureItem("TEMP_LootMid", "temp_loot_mid_01", "TEMP 전리품(중)", ItemCategory.Luxury, 350);
        ItemData lootHigh = EnsureItem("TEMP_LootHigh", "temp_loot_high_01", "TEMP 전리품(고)", ItemCategory.Luxury, 550);
        ItemData unsellable = EnsureItem("TEMP_UnsellableGear", "temp_unsellable_gear_01", "TEMP 판매불가 장비", ItemCategory.Gear, 40);

        ItemData shopGear = Load<ItemData>($"{ShopDataFolder}/TEMP_ShopGear.asset");
        ItemData testFood = Load<ItemData>($"{ItemsFolder}/TEMP_TestFood.asset");
        ItemData testLuxury = Load<ItemData>($"{ItemsFolder}/TEMP_TestLuxury.asset");
        ItemData testMaterial = Load<ItemData>($"{ItemsFolder}/TEMP_TestMaterial.asset");

        var catalog = Load<ShopCatalog>($"{ShopDataFolder}/ShopCatalog_TEMP.asset");
        if (catalog != null)
        {
            var entries = new List<ShopCatalogEntry>(catalog.entries ?? new ShopCatalogEntry[0]);
            AddEntry(entries, gearB, 60, ShopTab.Gear, 0);
            AddEntry(entries, gearC, 45, ShopTab.Gear, 0);
            AddEntry(entries, matB, 30, ShopTab.Material, 2);
            AddEntry(entries, matC, 20, ShopTab.Material, 1);
            catalog.entries = entries.ToArray();
            EditorUtility.SetDirty(catalog);
        }

        string dialoguePath = $"{ShopDataFolder}/ShopDialogueSet_TEMP.asset";
        dialogue = Load<ShopDialogueSet>(dialoguePath);
        if (dialogue == null)
        {
            dialogue = ScriptableObject.CreateInstance<ShopDialogueSet>();
            dialogue.midSellThreshold = 300;
            dialogue.highSellThreshold = 500;
            dialogue.itemOverrides = new ItemLineOverride[0];
            dialogue.situations = new[]
            {
                Lines(ShopSituation.Opening),
                Lines(ShopSituation.SellNormal, "잘 받았어", "다른 건 없어?"),
                Lines(ShopSituation.SellMid, "그래 이런 물건을 들고 오라고"),
                Lines(ShopSituation.SellHigh, "이건 좀 희귀한건데.."),
                Lines(ShopSituation.Buy, "보는 눈이 있는걸?"),
                Lines(ShopSituation.NotEnoughAcorns, "너 도토리가 부족한 것 같은데?"),
                Lines(ShopSituation.OutOfStock, "그 물건은 재고가 다 떨어졌어"),
                Lines(ShopSituation.NotSellable, "이 물건은 받지 않아"),
                Lines(ShopSituation.BagFull, "물건 들 공간은 있고?"),
            };
            AssetDatabase.CreateAsset(dialogue, dialoguePath);
        }

        sampleItems = new[] { testFood, testLuxury, testMaterial, shopGear, lootMid, lootHigh, unsellable };
        AssetDatabase.SaveAssets();
    }

    private static ShopSituationLines Lines(ShopSituation situation, params string[] lines)
    {
        return new ShopSituationLines { situation = situation, lines = lines };
    }

    private static void AddEntry(List<ShopCatalogEntry> entries, ItemData item, int price, ShopTab tab, int stock)
    {
        if (item == null || entries.Exists(e => e.item == item))
        {
            return;
        }

        entries.Add(new ShopCatalogEntry { item = item, price = price, tab = tab, dailyStock = stock });
    }

    private static ItemData EnsureItem(string assetName, string id, string displayName, ItemCategory category, int baseValue)
    {
        string path = $"{ShopDataFolder}/{assetName}.asset";
        var item = Load<ItemData>(path);
        if (item != null)
        {
            return item;
        }

        item = ScriptableObject.CreateInstance<ItemData>();
        item.id = id;
        item.displayName = displayName;
        item.description = "TEMP: Step 4 상점 확인용 임시 아이템";
        item.category = category;
        item.baseValue = baseValue;
        item.weight = 1f;
        item.openTime = 0.5f;
        item.iconSize = Vector2Int.one;
        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

    // ───────── 씬 ─────────

    private static void SetupScene(ShopDialogueSet dialogue, ItemData[] sampleItems)
    {
        // 건물 배치: 둥지 왼쪽 위(-X), 상점 오른쪽 위(+X). 좌우(X 부호)만 바꾼다.
        PlaceRight("Shop_TEMP");
        PlaceRight("InteractPoint_Shop");
        PlaceLeft("Nest_TEMP");
        PlaceLeft("InteractPoint_Nest");

        // 인벤토리 공급(TEMP). 상점 코드는 InventoryProvider.Current로만 접근한다.
        GameObject playerInventoryObject = GameObject.Find("PlayerInventory_TEMP");
        if (playerInventoryObject == null)
        {
            playerInventoryObject = new GameObject("PlayerInventory_TEMP");
            Undo.RegisterCreatedObjectUndo(playerInventoryObject, "Create PlayerInventory_TEMP");
            System.Type inventoryType = System.Type.GetType(PlayerInventoryTypeName);
            if (inventoryType != null)
            {
                playerInventoryObject.AddComponent(inventoryType);
            }
            else
            {
                Debug.LogWarning("[ShopSetup_TEMP] PlayerInventory 타입을 찾지 못했습니다.");
            }
        }

        GameObject grantObject = GameObject.Find("ShopDebugGrant_TEMP");
        if (grantObject == null)
        {
            grantObject = new GameObject("ShopDebugGrant_TEMP");
            Undo.RegisterCreatedObjectUndo(grantObject, "Create ShopDebugGrant_TEMP");
        }

        var grant = grantObject.GetComponent<ShopDebugGrant_TEMP>();
        if (grant == null)
        {
            grant = grantObject.AddComponent<ShopDebugGrant_TEMP>();
        }

        var grantSo = new SerializedObject(grant);
        SerializedProperty itemsProp = grantSo.FindProperty("sampleItems");
        itemsProp.arraySize = sampleItems.Length;
        for (int i = 0; i < sampleItems.Length; i++)
        {
            itemsProp.GetArrayElementAtIndex(i).objectReferenceValue = sampleItems[i];
        }

        grantSo.FindProperty("acornsPerPress").intValue = 100;
        grantSo.ApplyModifiedPropertiesWithoutUndo();

        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var eventSystemPrefab = Load<GameObject>(EventSystemPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(eventSystemPrefab);
            Undo.RegisterCreatedObjectUndo(instance, "Create EventSystem");
        }

        System.Type playerInventoryType = System.Type.GetType(PlayerInventoryTypeName);
        SetupInventoryCanvas(playerInventoryType != null ? playerInventoryObject.GetComponent(playerInventoryType) : null);
        ShopView_TEMP view = SetupShopCanvas();

        GameObject controllerObject = GameObject.Find("ShopController");
        if (controllerObject == null)
        {
            controllerObject = new GameObject("ShopController");
            Undo.RegisterCreatedObjectUndo(controllerObject, "Create ShopController");
        }

        var controller = controllerObject.GetComponent<ShopController>();
        if (controller == null)
        {
            controller = controllerObject.AddComponent<ShopController>();
        }

        var controllerSo = new SerializedObject(controller);
        GameObject shopLogic = GameObject.Find("ShopLogic");
        controllerSo.FindProperty("shop").objectReferenceValue = shopLogic != null ? shopLogic.GetComponent<SettlementShop>() : null;
        controllerSo.FindProperty("dialogue").objectReferenceValue = dialogue;
        controllerSo.FindProperty("view").objectReferenceValue = view;
        GameObject shopPoint = GameObject.Find("InteractPoint_Shop");
        controllerSo.FindProperty("shopPoint").objectReferenceValue = shopPoint != null ? shopPoint.GetComponent<TownInteractable>() : null;
        controllerSo.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void PlaceRight(string objectName) => SetXSign(objectName, 1f);

    private static void PlaceLeft(string objectName) => SetXSign(objectName, -1f);

    private static void SetXSign(string objectName, float sign)
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null)
        {
            Debug.LogWarning($"[ShopSetup_TEMP] {objectName}을 찾지 못했습니다.");
            return;
        }

        Vector3 p = go.transform.position;
        if (Mathf.Sign(p.x) == sign)
        {
            return;
        }

        Undo.RecordObject(go.transform, "Move building");
        go.transform.position = new Vector3(-p.x, p.y, p.z);
    }

    private static void SetupInventoryCanvas(Component playerInventory)
    {
        GameObject canvasObject = GameObject.Find("InventoryCanvas");
        if (canvasObject == null)
        {
            canvasObject = CreateCanvas("InventoryCanvas", 20);
        }

        Transform existing = canvasObject.transform.Find("InventoryPanel");
        GameObject panel = existing != null ? existing.gameObject : null;
        if (panel == null)
        {
            var prefab = Load<GameObject>(InventoryPanelPath);
            panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasObject.transform);
            Undo.RegisterCreatedObjectUndo(panel, "Create InventoryPanel");
        }

        // 프리팹은 수정하지 않고 인스턴스 오버라이드로 연결한다.
        System.Type inventoryUiType = System.Type.GetType(InventoryUiTypeName);
        Component inventoryUi = inventoryUiType != null ? panel.GetComponentInChildren(inventoryUiType, true) : null;
        if (inventoryUi != null)
        {
            var so = new SerializedObject(inventoryUi);
            so.FindProperty("playerInventory").objectReferenceValue = playerInventory;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static GameObject CreateCanvas(string objectName, int sortingOrder)
    {
        var canvasObject = new GameObject(objectName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, $"Create {objectName}");
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.layer = LayerMask.NameToLayer("UI");
        return canvasObject;
    }

    private static ShopView_TEMP SetupShopCanvas()
    {
        GameObject existing = GameObject.Find("ShopCanvas_TEMP");
        if (existing != null)
        {
            return existing.GetComponent<ShopView_TEMP>();
        }

        GameObject canvasObject = CreateCanvas("ShopCanvas_TEMP", 10);
        var canvasRect = (RectTransform)canvasObject.transform;
        var view = canvasObject.AddComponent<ShopView_TEMP>();

        // 화면 전체 반투명 배경.
        RectTransform panel = Box("ShopPanel_TEMP", canvasRect, Vector2.zero, Vector2.zero, new Color(0.08f, 0.07f, 0.06f, 0.88f));
        Stretch(panel);

        // 왼쪽: 두더지(나중에 스프라이트로 교체할 별도 Image)와 말풍선.
        RectTransform mole = Box("Mole_TEMP", panel, new Vector2(-660f, -140f), new Vector2(300f, 300f), new Color(0.45f, 0.32f, 0.22f));
        Label("MoleName_TEMP", panel, "두더지", new Vector2(-660f, -330f), new Vector2(300f, 60f), 40, TextAnchor.MiddleCenter, Color.white);
        RectTransform bubble = Box("SpeechBubble_TEMP", panel, new Vector2(-660f, 170f), new Vector2(520f, 200f), new Color(0.98f, 0.96f, 0.9f));
        Text bubbleText = Label("Text", bubble, string.Empty, Vector2.zero, new Vector2(480f, 170f), 34, TextAnchor.MiddleCenter, new Color(0.15f, 0.1f, 0.05f));

        // 오른쪽 영역.
        RectTransform right = Box("RightArea_TEMP", panel, new Vector2(290f, 0f), new Vector2(1240f, 980f), new Color(0.14f, 0.12f, 0.1f, 0.95f));

        // 좌측 상단 카테고리.
        Button sellCategory = TextButton("Category_Sell", right, "판매", new Vector2(-545f, 440f), new Vector2(130f, 64f), 34);
        Button buyCategory = TextButton("Category_Buy", right, "구입", new Vector2(-405f, 440f), new Vector2(130f, 64f), 34);
        RectTransform buyTabs = Empty("BuyTabs", right, new Vector2(-400f, 370f), new Vector2(420f, 56f));
        Button gearTab = TextButton("Tab_Gear", buyTabs, "약탈 아이템", new Vector2(-105f, 0f), new Vector2(200f, 52f), 28);
        Button materialTab = TextButton("Tab_Material", buyTabs, "둥지 강화물품", new Vector2(105f, 0f), new Vector2(200f, 52f), 28);

        // 오른쪽 위 정보.
        Text acorns = Label("Acorns", right, "도토리 0", new Vector2(230f, 445f), new Vector2(260f, 56f), 32, TextAnchor.MiddleRight, Color.white);
        Button close = TextButton("CloseButton", right, "닫기", new Vector2(545f, 445f), new Vector2(120f, 60f), 30);
        Button dayMinus = TextButton("DayMinus_TEMP", right, "Day -", new Vector2(80f, 375f), new Vector2(110f, 50f), 26);
        Text day = Label("Day", right, "Day 1", new Vector2(200f, 375f), new Vector2(120f, 50f), 30, TextAnchor.MiddleCenter, Color.white);
        Button dayPlus = TextButton("DayPlus_TEMP", right, "Day +", new Vector2(320f, 375f), new Vector2(110f, 50f), 26);
        Text trend = Label("Trend", right, "오늘 시세", new Vector2(495f, 375f), new Vector2(220f, 50f), 28, TextAnchor.MiddleLeft, Color.white);

        // 목록(스크롤).
        RectTransform scrollRect = Box("List", right, new Vector2(0f, -10f), new Vector2(1180f, 680f), new Color(0f, 0f, 0f, 0.25f));
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        RectTransform viewport = Box("Viewport", scrollRect, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.01f));
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Empty("Content", viewport, Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 0f);
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        // 아래쪽: 선택 정보와 [판매].
        RectTransform footer = Empty("SellFooter", right, new Vector2(0f, -420f), new Vector2(1180f, 80f));
        Text selection = Label("Selection", footer, string.Empty, new Vector2(-200f, 0f), new Vector2(760f, 70f), 30, TextAnchor.MiddleLeft, Color.white);
        Button sell = TextButton("SellButton", footer, "판매", new Vector2(480f, 0f), new Vector2(200f, 70f), 34);

        // 시스템 메시지(가방 가득 전용): 가로 중앙, 아래에서 약 25% 지점. 패널 밖에 둔다.
        RectTransform toast = Box("Toast_TEMP", canvasRect, Vector2.zero, new Vector2(760f, 100f), new Color(0.1f, 0.05f, 0.05f, 0.9f));
        toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 0.25f);
        toast.anchoredPosition = Vector2.zero;
        Text toastText = Label("Text", toast, "가방이 가득 찼습니다!", Vector2.zero, new Vector2(740f, 90f), 40, TextAnchor.MiddleCenter, Color.white);

        var so = new SerializedObject(view);
        so.FindProperty("panelRoot").objectReferenceValue = panel.gameObject;
        so.FindProperty("dialogueBubble").objectReferenceValue = bubble.gameObject;
        so.FindProperty("dialogueText").objectReferenceValue = bubbleText;
        so.FindProperty("acornText").objectReferenceValue = acorns;
        so.FindProperty("dayText").objectReferenceValue = day;
        so.FindProperty("trendText").objectReferenceValue = trend;
        so.FindProperty("dayMinusButton").objectReferenceValue = dayMinus;
        so.FindProperty("dayPlusButton").objectReferenceValue = dayPlus;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("sellCategoryButton").objectReferenceValue = sellCategory;
        so.FindProperty("buyCategoryButton").objectReferenceValue = buyCategory;
        so.FindProperty("buyTabRoot").objectReferenceValue = buyTabs.gameObject;
        so.FindProperty("gearTabButton").objectReferenceValue = gearTab;
        so.FindProperty("materialTabButton").objectReferenceValue = materialTab;
        so.FindProperty("listContent").objectReferenceValue = content;
        so.FindProperty("listScroll").objectReferenceValue = scroll;
        so.FindProperty("sellFooter").objectReferenceValue = footer.gameObject;
        so.FindProperty("selectionText").objectReferenceValue = selection;
        so.FindProperty("sellButton").objectReferenceValue = sell;
        so.FindProperty("toastRoot").objectReferenceValue = toast.gameObject;
        so.FindProperty("toastText").objectReferenceValue = toastText;
        so.FindProperty("font").objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();

        bubble.gameObject.SetActive(false);
        toast.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        _ = mole;
        return view;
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
}
