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
            var pouch = root.GetComponentInChildren<PouchSlotUI>(true);
            var bags = root.GetComponentInChildren<BagEquipmentUI>(true);
            var shoes = root.GetComponentInChildren<FootwearEquipmentUI>(true);
            foreach (var t in new[] { grid.transform, pouch.transform, bags.transform, shoes.transform }) t.SetParent(outer, false);
            Clear(frame);
            Clear(pouch.transform); Clear(bags.transform); Clear(shoes.transform);
            var tabs = outer.Find("Equipment Tabs");
            if (tabs != null) Object.DestroyImmediate(tabs.gameObject);
            frame.sizeDelta = new Vector2(408, 650);
            frame.anchoredPosition = Vector2.zero;
            frame.GetComponent<Image>().sprite = rounded;
            frame.GetComponent<Image>().type = Image.Type.Sliced;
            frame.GetComponent<Image>().color = Panel;
            Border(frame);
            var shade = outer.GetComponent<Image>();
            if (shade != null) shade.color = new Color(.22f, .35f, .29f, .35f);
            var shadow = (RectTransform)outer.Find("CozyShadow_TEMP");
            shadow.sizeDelta = frame.sizeDelta;
            shadow.anchoredPosition = new Vector2(4, -5);
            shadow.GetComponent<Image>().sprite = rounded;
            shadow.GetComponent<Image>().type = Image.Type.Sliced;
            shadow.GetComponent<Image>().color = new Color(.25f,.31f,.20f,.18f);
            Set(ui, "preferredPanelSize", new Vector2(440, 682));

            ImageAt("HeaderPill", frame, 18, 14, 150, 40, InventoryTheme.Button);
            var leaf = ImageAt("LeafOne", frame, 29, 24, 11, 20, InventoryTheme.Valid);
            leaf.transform.localEulerAngles = new Vector3(0,0,-25);
            var leafTwo = ImageAt("LeafTwo", frame, 39, 24, 8, 15, new Color(.50f,.69f,.43f));
            leafTwo.transform.localEulerAngles = new Vector3(0,0,30);
            Label("Title", frame, "소지품", 22, 51, 18, 160, 34, Ink);
            Label("Subtitle", frame, "드래그 이동  ·  R 회전  ·  Esc 닫기", 16, 24, 54, 360, 28, Muted);
            var close = ButtonAt("Close", frame, "닫기  I", 319, 22, 65, 26);
            var toggle = root.GetComponentInChildren<InventoryToggle>(true);
            if (toggle != null) UnityEventTools.AddPersistentListener(close.onClick, toggle.Toggle);
            ImageAt("FeedbackPill", frame, 24, 254, 360, 44, new Color(.92f,.96f,.85f));
            var feedback = Label("DropFeedback", frame, "장비를 위 슬롯에 드롭해 착용하세요", 16, 30, 254, 348, 44, InventoryTheme.Valid);

            var pocket = (RectTransform)pouch.transform;
            MakeCard(pocket, frame, 24, "볼주머니");
            pocket.GetComponent<Image>().color = InventoryTheme.Pocket;
            var pocketIcon = Icon("ItemIcon", pocket, 37, 42, 38, 38);
            var pocketName = CenterLabel("ItemName", pocket, "비어 있어요", 18, 4, 82, 104, 26);
            var pocketStatus = CenterLabel("Capacity", pocket, "0 / 1", 16, 4, 108, 104, 24);
            Set(pouch, "background", pocket.GetComponent<Image>());
            Set(pouch, "itemLabel", pocketName); Set(pouch, "itemIcon", pocketIcon);
            Set(pouch, "statusLabel", pocketStatus); Set(pouch, "dropArea", pocket);
            Set(pouch, "emptyColor", InventoryTheme.Pocket); Set(pouch, "occupiedColor", InventoryTheme.Item);

            var bag = (RectTransform)bags.transform;
            MakeCard(bag, frame, 148, "착용한 가방");
            bag.GetComponent<Image>().color = InventoryTheme.Bag;
            var bagIcon = Icon("EquippedIcon", bag, 32, 32, 48, 48);
            var bagName = CenterLabel("EquippedName", bag, "미착용", 18, 4, 82, 104, 26);
            var bagSize = CenterLabel("Capacity", bag, "", 16, 4, 108, 104, 24);
            var bagUnequip = ButtonAt("Unequip", bag, "벗기", 36, 132, 40, 24);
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
            MakeCard(shoe, frame, 272, "착용한 신발");
            shoe.GetComponent<Image>().color = InventoryTheme.Shoes;
            var shoeIcon = Icon("EquippedIcon", shoe, 32, 32, 48, 48);
            var shoeName = CenterLabel("EquippedName", shoe, "미착용", 18, 4, 82, 104, 26);
            var effect = CenterLabel("Effect", shoe, "기본 효과", 16, 4, 108, 104, 24);
            var shoeUnequip = ButtonAt("Unequip", shoe, "벗기", 36, 132, 40, 24);
            Set(shoes, "equippedIcon", shoeIcon); Set(shoes, "equippedName", shoeName);
            Set(shoes, "equippedEffect", effect); Set(shoes, "unequipButton", shoeUnequip);
            Set(shoes, "statusLabel", feedback); Set(shoes, "dropArea", shoe);

            Label("BagHeading", frame, "가방 수납", 18, 24, 300, 160, 26, Ink);
            var capacity = Label("Capacity", frame, "0 / 24 칸", 16, 248, 302, 136, 24, Muted);
            capacity.alignment = TextAnchor.UpperRight;
            var area = ImageAt("BagArea_TEMP", frame, 24, 330, 360, 270, new Color(.90f,.94f,.82f)).rectTransform;
            Border(area);
            grid.transform.SetParent(area, false);
            Place((RectTransform)grid.transform, 36.675f, 9, 286.65f, 107.1f);
            Set(grid, "pouchSlot", pouch); Set(grid, "bagEquipment", bags); Set(grid, "footwearEquipment", shoes);
            Set(grid, "capacityLabel", capacity); Set(grid, "interactionLabel", feedback);
            var detail = Label("ItemDetails", frame, "아이템에 마우스를 올려 확인", 16, 24, 603, 360, 44, Muted);
            Set(grid, "detailLabel", detail);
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
        var border=r.GetComponent<Outline>() ?? r.gameObject.AddComponent<Outline>();
        border.effectColor=InventoryTheme.Border;border.effectDistance=new Vector2(.6f,-.6f);
    }
    private static Image ImageAt(string n,Transform p,float x,float y,float w,float h,Color c)
    {
        var i=Rect(n,p,x,y,w,h).gameObject.AddComponent<Image>();i.color=c;i.sprite=rounded;i.type=Image.Type.Sliced;return i;
    }
    private static Image Icon(string n,Transform p,float x,float y,float w,float h)
    {
        var i=ImageAt(n,p,x,y,w,h,Color.white);i.sprite=null;i.type=Image.Type.Simple;i.preserveAspect=true;i.raycastTarget=false;return i;
    }
    private static Text Label(string n,Transform p,string value,int size,float x,float y,float w,float h,Color c)
    {
        var t=Rect(n,p,x,y,w,h).gameObject.AddComponent<Text>();t.text=value;t.font=font;t.fontSize=Mathf.Max(16,size);t.color=c;
        t.resizeTextForBestFit=false;t.lineSpacing=.9f;
        t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    private static Text CenterLabel(string n,Transform p,string value,int size,float x,float y,float w,float h)
    {
        var t=Label(n,p,value,size,x,y,w,h,Ink);t.alignment=TextAnchor.MiddleCenter;return t;
    }
    private static Button ButtonAt(string n,Transform p,string value,float x,float y,float w,float h)
    {
        var image=ImageAt(n,p,x,y,w,h,InventoryTheme.Button);var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
        CenterLabel("Caption",image.transform,value,10,0,0,w,h);return b;
    }
    private static void MakeCard(RectTransform r,Transform frame,float x,string title)
    {
        r.SetParent(frame,false);Place(r,x,92,112,156);
        var i=r.GetComponent<Image>() ?? r.gameObject.AddComponent<Image>();i.sprite=rounded;i.type=Image.Type.Sliced;i.enabled=true;i.color=Card;Border(r);
        CenterLabel("Heading",r,title,18,4,6,104,26);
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
