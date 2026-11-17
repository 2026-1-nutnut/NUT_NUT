using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class InventoryLayoutBuilder_TEMP
{
    private static readonly Color Panel = InventoryTheme.Panel;
    private static readonly Color Card = InventoryTheme.Card;
    private static readonly Color Ink = InventoryTheme.Ink;
    private static readonly Color Muted = InventoryTheme.Muted;
    private static Font font;
    private static Sprite rounded;

    [MenuItem("NutNut/TEMP/Build Inventory Drop Layout")]
    public static void Rebuild()
    {
        const string path = "Assets/_Project/Prefabs/UI/InventoryPanel.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/NotoSansCJKkr-Regular.otf");
            rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Prefabs/UI/Art/CozyRound_TEMP.png");
            var ui = root.GetComponentInChildren<InventoryUI>(true);
            var outer = ui.transform;
            var frame = (RectTransform)outer.Find("InventoryFrame_TEMP");
            var grid = root.GetComponentInChildren<BagGridUI>(true);
            var dropper = ui.GetComponent<InventoryWorldDropper>() ?? ui.gameObject.AddComponent<InventoryWorldDropper>();
            var worldItems = new System.Collections.Generic.List<WorldItem>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Scenes/Sandbox/ItemWorkshop_TEMP/Prefabs" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var world = prefab != null ? prefab.GetComponent<WorldItem>() : null;
                if (world != null && world.Item != null) worldItems.Add(world);
            }
            worldItems.Sort((a, b) => string.CompareOrdinal(a.Item.id, b.Item.id));
            var dropSettings = new SerializedObject(dropper);
            var prefabArray = dropSettings.FindProperty("prefabs");
            prefabArray.arraySize = worldItems.Count;
            for (int i = 0; i < worldItems.Count; i++) prefabArray.GetArrayElementAtIndex(i).objectReferenceValue = worldItems[i];
            dropSettings.ApplyModifiedPropertiesWithoutUndo();
            var pouch = root.GetComponentInChildren<PouchSlotUI>(true);
            var bags = root.GetComponentInChildren<BagEquipmentUI>(true);
            var shoes = root.GetComponentInChildren<FootwearEquipmentUI>(true);
            foreach (var t in new[] { grid.transform, pouch.transform, bags.transform, shoes.transform }) t.SetParent(outer, false);
            Clear(frame);
            Clear(pouch.transform); Clear(bags.transform); Clear(shoes.transform);
            var tabs = outer.Find("Equipment Tabs");
            if (tabs != null) Object.DestroyImmediate(tabs.gameObject);
            frame.sizeDelta = new Vector2(720, 488);
            frame.anchoredPosition = Vector2.zero;
            frame.GetComponent<Image>().sprite = rounded;
            frame.GetComponent<Image>().type = Image.Type.Sliced;
            frame.GetComponent<Image>().pixelsPerUnitMultiplier = 1.5f;
            frame.GetComponent<Image>().color = Panel;
            Border(frame);
            var shade = outer.GetComponent<Image>();
            if (shade != null) shade.color = new Color(.10f, .17f, .12f, .62f);
            var shadow = (RectTransform)outer.Find("CozyShadow_TEMP");
            shadow.sizeDelta = frame.sizeDelta;
            shadow.anchoredPosition = new Vector2(4, -5);
            shadow.GetComponent<Image>().sprite = rounded;
            shadow.GetComponent<Image>().type = Image.Type.Sliced;
            shadow.GetComponent<Image>().color = new Color(.25f,.31f,.20f,.18f);
            Set(ui, "preferredPanelSize", new Vector2(744, 504));

            ImageAt("HeaderPill", frame, 20, 12, 152, 36, InventoryTheme.Button);
            var leaf = ImageAt("LeafOne", frame, 31, 20, 11, 20, InventoryTheme.Valid, false);
            leaf.transform.localEulerAngles = new Vector3(0,0,-25);
            var leafTwo = ImageAt("LeafTwo", frame, 41, 20, 8, 15, new Color(.50f,.69f,.43f), false);
            leafTwo.transform.localEulerAngles = new Vector3(0,0,30);
            Label("Title", frame, "소지품", 24, 58, 11, 112, 38, Ink);
            Label("Subtitle", frame, "창 밖 드래그로 버리기 · R 회전", 16, 192, 18, 368, 26, Muted);
            var close = ButtonAt("Close", frame, "닫기  Esc", 588, 14, 112, 32);
            var toggle = root.GetComponentInChildren<InventoryToggle>(true);
            if (toggle != null) UnityEventTools.AddPersistentListener(close.onClick, toggle.Toggle);
            var details = ImageAt("ItemInfoPanel", frame, 364, 200, 336, 280, InventoryTheme.Card).rectTransform;
            Border(details);
            ImageAt("IconWell", details, 16, 16, 72, 72, new Color(.79f,.85f,.72f));
            var detailIcon = Icon("DetailIcon", details, 20, 20, 64, 64);
            var detailTitle = Label("DetailTitle", details, "아이템 정보", 20, 104, 16, 216, 54, Ink);
            var detailMeta = Label("DetailMeta", details, "마우스를 올려 확인", 16, 104, 72, 216, 24, Muted);
            var detail = Label("ItemDetails", details, "아이템에 마우스를 올려 확인", 16, 16, 104, 304, 88, Ink);
            ImageAt("FeedbackPill", details, 12, 202, 312, 58, new Color(.87f,.93f,.79f));
            var feedback = Label("DropFeedback", details, "위 슬롯에 놓기 · 장비 착용\n창 밖에 놓기 · 묶음 버리기", 16, 24, 206, 288, 50, Ink);
            feedback.alignment = TextAnchor.MiddleLeft;

            var pocket = (RectTransform)pouch.transform;
            MakeCard(pocket, frame, 20, "볼주머니");
            pocket.GetComponent<Image>().color = InventoryTheme.Pocket;
            var pocketIcon = Icon("ItemIcon", pocket, 12, 38, 48, 48);
            var pocketName = Label("ItemName", pocket, "비어 있어요", 18, 72, 36, 132, 28, Ink);
            var pocketStatus = Label("Capacity", pocket, "0 / 1", 16, 72, 66, 132, 24, Muted);
            Set(pouch, "background", pocket.GetComponent<Image>());
            Set(pouch, "itemLabel", pocketName); Set(pouch, "itemIcon", pocketIcon);
            Set(pouch, "statusLabel", pocketStatus); Set(pouch, "dropArea", pocket);
            Set(pouch, "emptyColor", InventoryTheme.Pocket); Set(pouch, "occupiedColor", InventoryTheme.Item);

            var bag = (RectTransform)bags.transform;
            MakeCard(bag, frame, 252, "착용 가방");
            bag.GetComponent<Image>().color = InventoryTheme.Bag;
            var bagIcon = Icon("EquippedIcon", bag, 12, 38, 48, 48);
            var bagName = Label("EquippedName", bag, "미착용", 18, 72, 36, 132, 28, Ink);
            var bagSize = Label("Capacity", bag, "", 16, 72, 66, 132, 24, Muted);
            var bagUnequip = ButtonAt("Unequip", bag, "벗기", 158, 8, 46, 26);
            Set(bags, "equippedIcon", bagIcon); Set(bags, "equippedName", bagName);
            Set(bags, "capacity", bagSize); Set(bags, "status", feedback);
            Set(bags, "unequip", bagUnequip); Set(bags, "dropArea", bag);
            var definitions = new SerializedObject(bags);
            var array = definitions.FindProperty("definitions"); array.arraySize = 3;
            var files = new[] { "Bag_Starter", "Bag_Medium_TEMP", "Bag_Large_TEMP" };
            for (int i = 0; i < files.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/" + files[i] + ".asset");
            definitions.ApplyModifiedPropertiesWithoutUndo();

            var shoe = (RectTransform)shoes.transform;
            MakeCard(shoe, frame, 484, "착용 신발");
            shoe.GetComponent<Image>().color = InventoryTheme.Shoes;
            var shoeIcon = Icon("EquippedIcon", shoe, 12, 38, 48, 48);
            var shoeName = Label("EquippedName", shoe, "미착용", 18, 72, 36, 132, 28, Ink);
            var effect = Label("Effect", shoe, "기본 효과", 16, 72, 66, 132, 24, Muted);
            var shoeUnequip = ButtonAt("Unequip", shoe, "벗기", 158, 8, 46, 26);
            Set(shoes, "equippedIcon", shoeIcon); Set(shoes, "equippedName", shoeName);
            Set(shoes, "equippedEffect", effect); Set(shoes, "unequipButton", shoeUnequip);
            Set(shoes, "statusLabel", feedback); Set(shoes, "dropArea", shoe);

            Label("BagHeading", frame, "가방 수납", 18, 20, 170, 160, 26, Ink);
            var capacity = Label("Capacity", frame, "0 / 24 칸", 16, 192, 172, 156, 24, Muted);
            capacity.alignment = TextAnchor.UpperRight;
            var area = ImageAt("BagArea_TEMP", frame, 20, 200, 328, 280, new Color(.85f,.90f,.77f)).rectTransform;
            Border(area);
            grid.transform.SetParent(area, false);
            Place((RectTransform)grid.transform, 12, 7, 303.24f, 111.84f);
            Set(grid, "spacing", new Vector2(3, 3));
            Set(grid, "maxDisplaySize", new Vector2(312, 270));
            Set(grid, "pouchSlot", pouch); Set(grid, "bagEquipment", bags); Set(grid, "footwearEquipment", shoes);
            Set(grid, "inventoryFrame", frame); Set(grid, "worldDropper", dropper);
            Set(grid, "capacityLabel", capacity); Set(grid, "interactionLabel", feedback);
            Set(grid, "detailLabel", detail);
            Set(grid, "detailTitle", detailTitle); Set(grid, "detailMeta", detailMeta); Set(grid, "detailIcon", detailIcon);
            foreach (var t in new[] { pocket, bag, shoe }) t.gameObject.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        const string slotPath = "Assets/_Project/Prefabs/UI/BagSlot.prefab";
        var slot = PrefabUtility.LoadPrefabContents(slotPath);
        try
        {
            var image = slot.GetComponent<Image>();
            image.sprite = rounded; image.type = Image.Type.Sliced; image.color = InventoryTheme.Cell;
            image.pixelsPerUnitMultiplier = 6f;
            Border((RectTransform)slot.transform);
            PrefabUtility.SaveAsPrefabAsset(slot, slotPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(slot); }
    }

    private static void Clear(Transform parent)
    {
        for (int i = parent.childCount-1; i >= 0; i--) Object.DestroyImmediate(parent.GetChild(i).gameObject);
    }
    private static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.anchoredPosition=new Vector2(x,-y); r.sizeDelta=new Vector2(w,h); r.localScale=Vector3.one;
    }
    private static RectTransform Rect(string name, Transform p, float x, float y, float w, float h)
    {
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(p,false); Place(r,x,y,w,h);return r;
    }
    private static void Border(RectTransform r)
    {
        InventoryTheme.ApplyBorder(r.GetComponent<Graphic>());
    }
    private static Image ImageAt(string n,Transform p,float x,float y,float w,float h,Color c,bool outlined=true)
    {
        var i=Rect(n,p,x,y,w,h).gameObject.AddComponent<Image>();i.color=c;i.sprite=rounded;i.type=Image.Type.Sliced;i.pixelsPerUnitMultiplier=3f;
        if (outlined) InventoryTheme.ApplyBorder(i);
        return i;
    }
    private static Image Icon(string n,Transform p,float x,float y,float w,float h)
    {
        var i=ImageAt(n,p,x,y,w,h,Color.white,false);i.sprite=null;i.type=Image.Type.Simple;i.preserveAspect=true;i.raycastTarget=false;return i;
    }
    private static Text Label(string n,Transform p,string value,int size,float x,float y,float w,float h,Color c)
    {
        var t=Rect(n,p,x,y,w,h).gameObject.AddComponent<Text>();t.text=value;t.font=font;t.fontSize=Mathf.Max(16,size);t.color=c;
        t.resizeTextForBestFit=false;t.lineSpacing=1.05f;
        t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    private static Text CenterLabel(string n,Transform p,string value,int size,float x,float y,float w,float h)
    {
        var t=Label(n,p,value,size,x,y,w,h,Ink);t.alignment=TextAnchor.MiddleCenter;return t;
    }
    private static Button ButtonAt(string n,Transform p,string value,float x,float y,float w,float h)
    {
        var image=ImageAt(n,p,x,y,w,h,InventoryTheme.Button);var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
        InventoryTheme.ApplyBorder(image);
        CenterLabel("Caption",image.transform,value,10,0,0,w,h);return b;
    }
    private static void MakeCard(RectTransform r,Transform frame,float x,string title)
    {
        r.SetParent(frame,false);Place(r,x,60,216,100);
        var i=r.GetComponent<Image>() ?? r.gameObject.AddComponent<Image>();i.sprite=rounded;i.type=Image.Type.Sliced;i.pixelsPerUnitMultiplier=3f;i.enabled=true;i.color=Card;Border(r);
        Label("Heading",r,title,16,12,8,140,26,Ink);
    }
    private static void Set(Object owner,string field,Object value)
    {
        var s=new SerializedObject(owner);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Set(Object owner,string field,Vector2 value)
    {
        var s=new SerializedObject(owner);s.FindProperty(field).vector2Value=value;s.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Set(Object owner,string field,Color value)
    {
        var s=new SerializedObject(owner);s.FindProperty(field).colorValue=value;s.ApplyModifiedPropertiesWithoutUndo();
    }
}
