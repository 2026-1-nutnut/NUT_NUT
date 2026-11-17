using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static FootwearEquipmentUIBuilder_TEMP;

public static class BagEquipmentBuilder_TEMP
{
    private const string Art = "Assets/_Project/Prefabs/UI/Art/Bags";
    private const string Prefabs = "Assets/_Project/Scenes/Sandbox/ItemWorkshop_TEMP/Prefabs";
    private static readonly string[] Ids = { "bag_ordinary", "bag_excellent", "bag_legendary" };
    private static readonly string[] Names = { "평범한 가방", "뛰어난 가방", "레전드 가방" };
    private static readonly string[] Files = { "Bag_Starter", "Bag_Medium_TEMP", "Bag_Large_TEMP" };

    [MenuItem("NutNut/TEMP/Build Bag Equipment")]
    public static void Build()
    {
        Directory.CreateDirectory(Art);
        AssetDatabase.Refresh();
        var bags = new BagData[3];
        for (int i = 0; i < bags.Length; i++)
        {
            var bag = AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/" + Files[i] + ".asset");
            var path = "Assets/_Project/Data/Items/Item_" + Ids[i] + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.id = Ids[i];
            item.displayName = Names[i];
            item.description = $"착용하면 수납 공간이 {bag.width}×{bag.height}칸이 되는 가방.";
            item.category = ItemCategory.Gear;
            item.iconSize = Vector2Int.one;
            bag.id = Ids[i];
            bag.displayName = Names[i];
            bag.description = item.description;
            bag.item = item;
            var root = new GameObject("World_" + Ids[i]);
            var world = root.AddComponent<WorldItem>();
            var serialized = new SerializedObject(world);
            serialized.FindProperty("item").objectReferenceValue = item;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var labelSettings = new SerializedObject(root.AddComponent<ItemWorldLabel_TEMP>());
            SetObject(labelSettings, "font", AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf"));
            labelSettings.ApplyModifiedPropertiesWithoutUndo();
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 0.7f, 0);
            collider.size = new Vector3(1.3f, 1.5f, 1.1f);
            collider.isTrigger = true;
            var model = new GameObject("Model_TEMP").transform;
            model.SetParent(root.transform, false);
            ItemWorkshopModels_TEMP.Build(model, Ids[i]);
            bag.worldPrefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/World_" + Ids[i] + ".prefab");
            Object.DestroyImmediate(root);
            RenderIcon(bag, Art + "/" + Ids[i] + ".png");
            item.icon = bag.icon;
            EditorUtility.SetDirty(item);
            EditorUtility.SetDirty(bag);
            bags[i] = bag;
        }
        BuildPanel(bags);
        ConfigureInventorySandbox(bags);
        ConfigureItemSandbox(bags);
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Sandbox/Sandbox_Inventory.unity");
    }

    private static void RenderIcon(BagData bag, string path)
    {
        const int layer = 30;
        var preview = (GameObject)PrefabUtility.InstantiatePrefab(bag.worldPrefab);
        preview.transform.position = new Vector3(1000, 1000, 1000);
        foreach (var child in preview.GetComponentsInChildren<Transform>()) child.gameObject.layer = layer;
        var cameraObject = new GameObject("Bag Icon Camera", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        var focus = preview.transform.position + Vector3.up * 0.69f;
        camera.transform.position = focus + new Vector3(-2.8f, 1.7f, -4f);
        camera.transform.LookAt(focus);
        camera.orthographic = true;
        camera.orthographicSize = 0.90f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.cullingMask = 1 << layer;
        var light = new GameObject("Bag Icon Softbox", typeof(Light));
        light.transform.rotation = Quaternion.Euler(40, -35, 0);
        var key = light.GetComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.25f;
        key.color = new Color(1f, 0.97f, 0.89f);
        key.cullingMask = 1 << layer;
        var render = RenderTexture.GetTemporary(768, 768, 24, RenderTextureFormat.ARGB32);
        render.antiAliasing = 4;
        var previous = RenderTexture.active;
        var texture = new Texture2D(768, 768, TextureFormat.RGBA32, false);
        try
        {
            camera.targetTexture = render;
            camera.Render();
            RenderTexture.active = render;
            texture.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(render);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(preview);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(light);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        bag.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void SetObject(SerializedObject owner, string field, Object value)
        => owner.FindProperty(field).objectReferenceValue = value;

    private static void BuildPanel(BagData[] bags) => InventoryLayoutBuilder_TEMP.Rebuild();

    private static void ConfigureInventorySandbox(BagData[] bags)
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Sandbox/Sandbox_Inventory.unity");
        var driver = Object.FindFirstObjectByType<InventoryLoadTest_TEMP>();
        Camera.main.orthographicSize = 5.8f;
        var inventory = driver.Inventory;
        var inventorySettings = new SerializedObject(inventory);
        SetObject(inventorySettings, "startingBag", bags[0]);
        inventorySettings.FindProperty("bagHeight").intValue = 3;
        inventorySettings.ApplyModifiedPropertiesWithoutUndo();
        var driverSettings = new SerializedObject(driver);
        var items = driverSettings.FindProperty("items");
        // Retain the six existing sample pickups and replace only our own bags.
        items.arraySize = 6;
        for (int i = 0; i < 6; i++)
        {
            var sample = (InventorySceneItem_TEMP)items.GetArrayElementAtIndex(i).objectReferenceValue;
            var position = sample.transform.position;
            position.y = sample.name.EndsWith("_1") ? 3.5f : 0.6f;
            sample.transform.position = position;
        }
        var old = GameObject.Find("Bag Samples TEMP");
        if (old != null) Object.DestroyImmediate(old);
        var group = new GameObject("Bag Samples TEMP");
        for (int i = 0; i < bags.Length; i++)
        {
            var pickup = new GameObject("Pickup_" + bags[i].id);
            pickup.transform.SetParent(group.transform, false);
            pickup.transform.position = new Vector3(-3.4f + i * 3.4f, -3.8f, 0);
            var source = bags[i].worldPrefab.transform.Find("Model_TEMP");
            var model = Object.Instantiate(source, pickup.transform, false);
            model.localScale = Vector3.one * 1.4f;
            var collider = pickup.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 0.91f, 0);
            collider.size = new Vector3(1.75f, 2.1f, 1.4f);
            var label = new GameObject("Bag Name").AddComponent<TextMesh>();
            label.transform.SetParent(pickup.transform, false);
            label.transform.localPosition = new Vector3(0, 2.02f, 0);
            label.text = bags[i].displayName;
            label.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf");
            label.fontSize = 64;
            label.characterSize = 0.035f;
            label.anchor = TextAnchor.LowerCenter;
            label.color = new Color(0.27f, 0.30f, 0.22f);
            label.GetComponent<Renderer>().sharedMaterial = label.font.material;
            var component = pickup.AddComponent<InventorySceneItem_TEMP>();
            var itemSettings = new SerializedObject(component);
            SetObject(itemSettings, "item", bags[i].item);
            itemSettings.ApplyModifiedPropertiesWithoutUndo();
            items.InsertArrayElementAtIndex(items.arraySize);
            items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = component;
        }
        driverSettings.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureItemSandbox(BagData[] bags)
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity");
        var inventory = Object.FindFirstObjectByType<PlayerInventory>();
        var settings = new SerializedObject(inventory);
        SetObject(settings, "startingBag", bags[0]);
        settings.FindProperty("bagHeight").intValue = 3;
        settings.ApplyModifiedPropertiesWithoutUndo();
        var anchor = inventory.transform.Find("Bag Anchor");
        if (anchor == null)
        {
            anchor = new GameObject("Bag Anchor").transform;
            anchor.SetParent(inventory.transform, false);
        }
        anchor.localPosition = new Vector3(0, 0.49f, -0.30f);
        var visual = inventory.GetComponent<BagEquipmentVisual>();
        if (visual == null) visual = inventory.gameObject.AddComponent<BagEquipmentVisual>();
        var visualSettings = new SerializedObject(visual);
        SetObject(visualSettings, "bagAnchor", anchor);
        visualSettings.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < bags.Length; i++)
        {
            var old = GameObject.Find("World_" + Ids[i]);
            if (old != null) Object.DestroyImmediate(old);
            var world = (GameObject)PrefabUtility.InstantiatePrefab(bags[i].worldPrefab);
            world.transform.position = new Vector3(i * 2, 0, -0.5f);
        }
        EditorSceneManager.SaveScene(scene);
    }
}
