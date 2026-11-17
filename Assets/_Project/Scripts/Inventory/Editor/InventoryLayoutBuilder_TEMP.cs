using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class InventoryLayoutBuilder_TEMP
{
    private static readonly Color Panel = new Color(.065f, .082f, .09f);
    private static readonly Color Card = new Color(.105f, .13f, .14f);
    private static readonly Color Ink = new Color(.88f, .91f, .87f);
    private static readonly Color Muted = new Color(.53f, .61f, .60f);
    private static Font font;

    [MenuItem("NutNut/TEMP/Build Inventory Drop Layout")]
    public static void Rebuild()
    {
        const string path = "Assets/_Project/Prefabs/UI/InventoryPanel.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf");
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
            frame.GetComponent<Image>().sprite = null;
            frame.GetComponent<Image>().color = Panel;
            Border(frame);
            var shade = outer.GetComponent<Image>();
            if (shade != null) shade.color = new Color(.015f, .025f, .025f, .85f);
            var shadow = (RectTransform)outer.Find("CozyShadow_TEMP");
            shadow.sizeDelta = frame.sizeDelta;
            shadow.anchoredPosition = new Vector2(4, -5);
            shadow.GetComponent<Image>().sprite = null;
            shadow.GetComponent<Image>().color = new Color(0,0,0,.6f);
            Set(ui, "preferredPanelSize", new Vector2(440, 682));

            ImageAt("Accent", frame, 24, 22, 3, 28, new Color(.70f,.77f,.48f));
            Label("Title", frame, "소지품", 22, 36, 20, 220, 30, Ink);
            Label("Subtitle", frame, "챙기고, 착용하고, 살아 돌아오기", 11, 24, 54, 340, 18, Muted);
            var close = ButtonAt("Close", frame, "닫기  I", 319, 22, 65, 26);
            var toggle = root.GetComponentInChildren<InventoryToggle>(true);
            if (toggle != null) UnityEventTools.AddPersistentListener(close.onClick, toggle.Toggle);
            Label("Equipment heading", frame, "착용 슬롯", 11, 24, 75, 180, 16, Muted);
            var feedback = Label("DropFeedback", frame, "장비를 위 슬롯에 드롭해 착용하세요", 11, 24, 258, 360, 32, new Color(.76f,.80f,.62f));

            var pocket = (RectTransform)pouch.transform;
            MakeCard(pocket, frame, 24, "볼주머니");
            var pocketIcon = Icon("ItemIcon", pocket, 37, 42, 38, 38);
            var pocketName = CenterLabel("ItemName", pocket, "비어 있어요", 11, 4, 93, 104, 18);
            var pocketStatus = CenterLabel("Capacity", pocket, "0 / 1", 10, 4, 115, 104, 18);
            CenterLabel("Hint", pocket, "아이템 1개 보관", 9, 4, 138, 104, 14).color = Muted;
            Set(pouch, "background", pocket.GetComponent<Image>());
            Set(pouch, "itemLabel", pocketName); Set(pouch, "itemIcon", pocketIcon);
            Set(pouch, "statusLabel", pocketStatus); Set(pouch, "dropArea", pocket);
            Set(pouch, "emptyColor", Card); Set(pouch, "occupiedColor", new Color(.13f,.18f,.17f));

            var bag = (RectTransform)bags.transform;
            MakeCard(bag, frame, 148, "착용한 가방");
            var bagIcon = Icon("EquippedIcon", bag, 30, 34, 52, 52);
            var bagName = CenterLabel("EquippedName", bag, "미착용", 11, 4, 93, 104, 18);
            var bagSize = CenterLabel("Capacity", bag, "", 10, 4, 113, 104, 16);
            var bagUnequip = ButtonAt("Unequip", bag, "벗기", 36, 136, 40, 18);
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
            var shoeIcon = Icon("EquippedIcon", shoe, 30, 34, 52, 52);
            var shoeName = CenterLabel("EquippedName", shoe, "미착용", 11, 4, 93, 104, 18);
            var effect = CenterLabel("Effect", shoe, "기본 이동 효과", 9, 4, 113, 104, 20);
            var shoeUnequip = ButtonAt("Unequip", shoe, "벗기", 36, 136, 40, 18);
            Set(shoes, "equippedIcon", shoeIcon); Set(shoes, "equippedName", shoeName);
            Set(shoes, "equippedEffect", effect); Set(shoes, "unequipButton", shoeUnequip);
            Set(shoes, "statusLabel", feedback); Set(shoes, "dropArea", shoe);

            Label("BagHeading", frame, "가방 수납", 14, 24, 300, 160, 22, Ink);
            var capacity = Label("Capacity", frame, "0 / 24 칸", 11, 248, 303, 136, 20, Muted);
            capacity.alignment = TextAnchor.UpperRight;
            var area = ImageAt("BagArea_TEMP", frame, 24, 330, 360, 270, new Color(.04f,.055f,.06f)).rectTransform;
            Border(area);
            grid.transform.SetParent(area, false);
            Place((RectTransform)grid.transform, 36.675f, 9, 286.65f, 107.1f);
            Set(grid, "pouchSlot", pouch); Set(grid, "bagEquipment", bags); Set(grid, "footwearEquipment", shoes);
            Set(grid, "capacityLabel", capacity); Set(grid, "interactionLabel", feedback);
            var detail = Label("ItemDetails", frame, "아이템에 마우스를 올려 확인", 10, 24, 607, 360, 27, Muted);
            Set(grid, "detailLabel", detail);
            Label("Controls", frame, "드래그 이동  ·  R 회전  ·  Esc 취소", 12, 24, 632, 360, 18, Muted);
            foreach (var t in new[] { pocket, bag, shoe }) t.gameObject.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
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
        border.effectColor=new Color(.27f,.32f,.32f);border.effectDistance=new Vector2(1,-1);
    }
    private static Image ImageAt(string n,Transform p,float x,float y,float w,float h,Color c)
    {
        var i=Rect(n,p,x,y,w,h).gameObject.AddComponent<Image>();i.color=c;return i;
    }
    private static Image Icon(string n,Transform p,float x,float y,float w,float h)
    {
        var i=ImageAt(n,p,x,y,w,h,Color.white);i.preserveAspect=true;i.raycastTarget=false;return i;
    }
    private static Text Label(string n,Transform p,string value,int size,float x,float y,float w,float h,Color c)
    {
        var t=Rect(n,p,x,y,w,h).gameObject.AddComponent<Text>();t.text=value;t.font=font;t.fontSize=Mathf.Max(12,size);t.color=c;
        t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    private static Text CenterLabel(string n,Transform p,string value,int size,float x,float y,float w,float h)
    {
        var t=Label(n,p,value,size,x,y,w,h,Ink);t.alignment=TextAnchor.MiddleCenter;return t;
    }
    private static Button ButtonAt(string n,Transform p,string value,float x,float y,float w,float h)
    {
        var image=ImageAt(n,p,x,y,w,h,new Color(.18f,.23f,.23f));var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
        CenterLabel("Caption",image.transform,value,10,0,0,w,h);return b;
    }
    private static void MakeCard(RectTransform r,Transform frame,float x,string title)
    {
        r.SetParent(frame,false);Place(r,x,92,112,156);
        var i=r.GetComponent<Image>() ?? r.gameObject.AddComponent<Image>();i.sprite=null;i.enabled=true;i.color=Card;Border(r);
        CenterLabel("Heading",r,title,12,4,10,104,18);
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
