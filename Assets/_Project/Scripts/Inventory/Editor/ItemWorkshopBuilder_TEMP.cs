using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ItemWorkshopBuilder_TEMP
{
    private const string Root = "Assets/_Project/Scenes/Sandbox/ItemWorkshop_TEMP";
    private static Material brown, dark, cream, gold, metal, red, blue, green;

    [MenuItem("NutNut/Build Item Workshop TEMP")]
    public static void Build()
    {
        Directory.CreateDirectory(Root + "/Prefabs");
        Directory.CreateDirectory(Root + "/Materials");
        Directory.CreateDirectory(Root + "/Equipment");
        AssetDatabase.Refresh();
        brown = Material("Wood", new Color(0.42f, 0.22f, 0.10f));
        dark = Material("Charcoal", new Color(0.07f, 0.09f, 0.12f));
        cream = Material("Cream", new Color(0.94f, 0.85f, 0.62f));
        gold = Material("Gold", new Color(1f, 0.66f, 0.12f), 0.8f);
        metal = Material("Steel", new Color(0.6f, 0.7f, 0.78f), 0.85f);
        red = Material("Coral", new Color(0.9f, 0.2f, 0.16f));
        blue = Material("Blue", new Color(0.1f, 0.42f, 0.8f));
        green = Material("Green", new Color(0.23f, 0.55f, 0.28f));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Workshop floor";
        floor.transform.position = new Vector3(7.5f, -0.15f, 4f);
        floor.transform.localScale = new Vector3(25, 0.3f, 18);
        floor.GetComponent<Renderer>().sharedMaterial = cream;
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(7.5f, 18, -13);
        cameraObject.transform.rotation = Quaternion.Euler(48, 0, 0);
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 12;
        var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.6f;
        light.transform.rotation = Quaternion.Euler(50, -35, 0);
        RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.72f);
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf");
        var ids = new[] { "acorn", "chestnut", "mixed_nuts", "screw", "cloth", "cotton", "nail", "gold_watch", "ring", "picture_frame", "jukebox", "turntable", "mirror_ball", "jack_in_the_box", "game_console", "squeaky_shoes", "quiet_shoes", "boots_of_swiftness" };
        var profiles = new System.Collections.Generic.List<ItemEquipmentProfile>();
        for (int index = 0; index < ids.Length; index++)
        {
            string id = ids[index];
            var data = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/Item_" + id + ".asset");
            if (data == null) throw new InvalidOperationException("Missing item " + id);
            var root = new GameObject("World_" + id + "_TEMP");
            var world = root.AddComponent<WorldItem>();
            var serialized = new SerializedObject(world);
            serialized.FindProperty("item").objectReferenceValue = data;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 0.55f, 0);
            collider.size = new Vector3(1.3f, 1.1f, 1.1f);
            collider.isTrigger = true;
            var model = new GameObject("Model_TEMP").transform;
            model.SetParent(root.transform, false);
            BuildModel(model, id);
            string path = Root + "/Prefabs/World_" + id + "_TEMP.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(index % 6 * 3, 0, index / 6 * 4);
            var label = new GameObject("Label", typeof(TextMesh)).GetComponent<TextMesh>();
            label.transform.position = instance.transform.position + new Vector3(0, 1.6f, 0);
            label.transform.rotation = cameraObject.transform.rotation;
            label.text = data.displayName;
            label.font = font;
            label.GetComponent<Renderer>().sharedMaterial = font.material;
            label.fontSize = 42;
            label.characterSize = 0.055f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = Color.black;
            if (data.category == ItemCategory.Gear)
            {
                string profilePath = Root + "/Equipment/" + id + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<ItemEquipmentProfile>(profilePath);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<ItemEquipmentProfile>();
                    AssetDatabase.CreateAsset(profile, profilePath);
                }
                profile.item = data;
                profile.worldPrefab = prefab;
                profile.speedMultiplier = id == "boots_of_swiftness" ? 1.4f : 1f;
                profile.movementNoiseMultiplier = id == "quiet_shoes" ? 0.5f : 1f;
                if (id == "squeaky_shoes") profile.footstepClip = CreateStepClip("Squeak_TEMP", 1100, -1800);
                EditorUtility.SetDirty(profile);
                profiles.Add(profile);
            }
        }
        var player = new GameObject("Item Sandbox Player TEMP");
        player.transform.position = new Vector3(0, 0.05f, -2);
        var controller = player.AddComponent<CharacterController>();
        controller.height = 1.4f;
        controller.radius = 0.3f;
        controller.center = new Vector3(0, 0.7f, 0);
        var inventory = player.AddComponent<PlayerInventory>();
        var inventorySettings = new SerializedObject(inventory);
        inventorySettings.FindProperty("bagWidth").intValue = 12;
        inventorySettings.FindProperty("bagHeight").intValue = 10;
        inventorySettings.ApplyModifiedPropertiesWithoutUndo();
        var interactor = player.AddComponent<PlayerInteractor>();
        var pickupSettings = new SerializedObject(interactor);
        pickupSettings.FindProperty("showDebugPrompt").boolValue = false;
        pickupSettings.ApplyModifiedPropertiesWithoutUndo();
        var equipment = player.AddComponent<ItemEquipment>();
        var anchor = new GameObject("Footwear Anchor").transform;
        anchor.SetParent(player.transform, false);
        var equipmentSettings = new SerializedObject(equipment);
        equipmentSettings.FindProperty("defaultFootstepClip").objectReferenceValue = CreateStepClip("Footstep_TEMP", 150, -120);
        equipmentSettings.FindProperty("footwearAnchor").objectReferenceValue = anchor;
        var array = equipmentSettings.FindProperty("profiles");
        array.arraySize = profiles.Count;
        for (int i = 0; i < profiles.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = profiles[i];
        equipmentSettings.ApplyModifiedPropertiesWithoutUndo();
        var movement = player.AddComponent<ItemSandboxPlayer_TEMP>();
        var movementSettings = new SerializedObject(movement);
        movementSettings.FindProperty("font").objectReferenceValue = font;
        movementSettings.ApplyModifiedPropertiesWithoutUndo();
        AddInventoryUI(inventory);
        var body = new GameObject("Player model TEMP").transform;
        body.SetParent(player.transform, false);
        Part(body, "Body", PrimitiveType.Capsule, new Vector3(0, 0.85f, 0), new Vector3(0.5f, 0.5f, 0.5f), green);
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Common/EventSystem.prefab"));
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity");
    }

    public static void AddInventoryUI(PlayerInventory inventory)
    {
        var canvasObject = new GameObject("Inventory Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.matchWidthOrHeight = 0.5f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/InventoryPanel.prefab");
        var panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasObject.transform);
        foreach (var ui in panel.GetComponentsInChildren<InventoryUI>(true))
        {
            var settings = new SerializedObject(ui);
            settings.FindProperty("playerInventory").objectReferenceValue = inventory;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(ui);
        }
    }

    private static Material Material(string name, Color color, float metallic = 0)
    {
        string path = Root + "/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        return part.transform;
    }

    private static void Box(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material material)
        => Part(parent, name, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), material);

    private static void Ball(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material material)
        => Part(parent, name, PrimitiveType.Sphere, new Vector3(x, y, z), new Vector3(sx, sy, sz), material);

    private static void Disc(Transform parent, string name, float x, float y, float z, float radius, float halfHeight, Material material)
        => Part(parent, name, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(radius, halfHeight, radius), material);

    private static void Ring(Transform parent, float y, float radius, Material material)
    {
        for (int i = 0; i < 20; i++)
        {
            float angle = i * Mathf.PI * 2 / 20;
            var segment = Part(parent, "Ring segment", PrimitiveType.Cube,
                new Vector3(Mathf.Sin(angle) * radius, y + Mathf.Cos(angle) * radius, 0), new Vector3(radius * 0.33f, 0.09f, 0.13f), material);
            segment.localRotation = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
        }
    }

    private static void BuildModel(Transform m, string id)
    {
        switch (id)
        {
            case "acorn":
                Ball(m, "Nut", 0, 0.4f, 0, 0.55f, 0.7f, 0.55f, brown);
                Ball(m, "Cap", 0, 0.69f, 0, 0.66f, 0.25f, 0.66f, dark);
                Disc(m, "Stem", 0, 0.86f, 0, 0.1f, 0.1f, brown); break;
            case "chestnut":
                Ball(m, "Chestnut", 0, 0.4f, 0, 0.85f, 0.65f, 0.75f, brown);
                Ball(m, "Pale base", 0, 0.15f, -0.1f, 0.65f, 0.2f, 0.55f, cream); break;
            case "mixed_nuts":
                Box(m, "Pouch", 0, 0.45f, 0, 0.75f, 0.8f, 0.4f, red);
                Box(m, "Sealed top", 0, 0.9f, 0, 0.85f, 0.12f, 0.12f, gold);
                Ball(m, "Nut label", 0, 0.45f, -0.22f, 0.35f, 0.35f, 0.05f, cream); break;
            case "screw":
            case "nail":
                Disc(m, "Shaft", 0, 0.4f, 0, 0.12f, 0.35f, metal);
                Disc(m, "Head", 0, 0.8f, 0, 0.45f, 0.08f, metal);
                if (id == "screw")
                {
                    Box(m, "Head slot", 0, 0.89f, 0, 0.3f, 0.01f, 0.05f, dark);
                    for (int i = 0; i < 6; i++) Disc(m, "Thread", 0, 0.15f + i * 0.1f, 0, 0.22f, 0.02f, metal);
                }
                break;
            case "cloth":
                for (int i = 0; i < 3; i++) Box(m, "Fold", 0.02f * i, 0.1f + i * 0.1f, 0, 0.9f, 0.09f, 0.7f, blue);
                Box(m, "Stitch", 0, 0.36f, -0.25f, 0.75f, 0.02f, 0.025f, cream); break;
            case "cotton":
                for (int i = 0; i < 7; i++) Ball(m, "Cotton puff", Mathf.Sin(i * 2f) * 0.3f, 0.3f + (i % 2) * 0.18f, Mathf.Cos(i * 2f) * 0.25f, 0.6f, 0.5f, 0.6f, cream);
                break;
            case "gold_watch":
                Box(m, "Strap", 0, 0.1f, 0, 0.35f, 0.16f, 1.2f, brown);
                Disc(m, "Case", 0, 0.24f, 0, 0.8f, 0.1f, gold);
                Disc(m, "Dial", 0, 0.35f, 0, 0.65f, 0.02f, cream);
                Box(m, "Minute hand", 0, 0.38f, 0.12f, 0.035f, 0.02f, 0.25f, dark);
                Box(m, "Hour hand", 0.1f, 0.38f, 0, 0.2f, 0.02f, 0.035f, dark); break;
            case "ring":
                Ring(m, 0.45f, 0.32f, gold);
                var gem = Part(m, "Gem", PrimitiveType.Cube, new Vector3(0, 0.87f, 0), Vector3.one * 0.25f, blue);
                gem.localRotation = Quaternion.Euler(0, 45, 45); break;
            case "picture_frame":
                Box(m, "Picture", 0, 0.65f, 0.03f, 1.1f, 0.8f, 0.08f, blue);
                Box(m, "Top", 0, 1.1f, 0, 1.4f, 0.15f, 0.18f, gold);
                Box(m, "Bottom", 0, 0.2f, 0, 1.4f, 0.15f, 0.18f, gold);
                for (int i = -1; i <= 1; i += 2) Box(m, "Side", i * 0.63f, 0.65f, 0, 0.15f, 0.9f, 0.18f, gold);
                Ball(m, "Portrait", 0, 0.65f, -0.04f, 0.4f, 0.5f, 0.05f, cream); break;
            case "jukebox":
                Box(m, "Cabinet", 0, 0.65f, 0, 1.1f, 1.3f, 0.6f, brown);
                Ball(m, "Arch", 0, 1.25f, 0, 1.1f, 0.7f, 0.6f, red);
                Box(m, "Selection panel", 0, 0.9f, -0.32f, 0.8f, 0.35f, 0.04f, gold);
                for (int i = 0; i < 5; i++) Box(m, "Speaker grille", 0, 0.25f + i * 0.1f, -0.32f, 0.8f, 0.04f, 0.04f, dark);
                break;
            case "turntable":
                Box(m, "Deck", 0, 0.15f, 0, 1.25f, 0.3f, 0.9f, brown);
                Disc(m, "Vinyl", -0.15f, 0.33f, 0, 0.8f, 0.02f, dark);
                Disc(m, "Label", -0.15f, 0.36f, 0, 0.2f, 0.01f, red);
                Box(m, "Tone arm", 0.4f, 0.4f, 0, 0.04f, 0.04f, 0.65f, metal); break;
            case "mirror_ball":
                Disc(m, "Stand", 0, 0.08f, 0, 0.7f, 0.06f, dark);
                Disc(m, "Stem", 0, 0.35f, 0, 0.05f, 0.3f, metal);
                Ball(m, "Mirror ball", 0, 0.9f, 0, 0.8f, 0.8f, 0.8f, metal);
                for (int i = 0; i < 12; i++)
                    Box(m, "Mirror tile", Mathf.Sin(i * Mathf.PI / 6) * 0.4f, 0.9f, Mathf.Cos(i * Mathf.PI / 6) * 0.4f, 0.12f, 0.18f, 0.12f, i % 2 == 0 ? blue : gold);
                break;
            case "jack_in_the_box":
                Box(m, "Box", 0, 0.35f, 0, 0.8f, 0.7f, 0.8f, red);
                Box(m, "Lid", 0, 0.85f, 0.4f, 0.85f, 0.8f, 0.1f, gold);
                for (int i = 0; i < 4; i++) Disc(m, "Spring", 0, 0.8f + i * 0.08f, 0, 0.2f, 0.025f, metal);
                Ball(m, "Surprise face", 0, 1.2f, 0, 0.4f, 0.4f, 0.4f, cream); break;
            case "game_console":
                Box(m, "Console", 0, 0.4f, 0, 1.2f, 0.65f, 0.2f, dark);
                Box(m, "Screen", 0, 0.45f, -0.11f, 0.7f, 0.4f, 0.02f, blue);
                Box(m, "D pad vertical", -0.47f, 0.4f, -0.12f, 0.05f, 0.18f, 0.02f, cream);
                Box(m, "D pad horizontal", -0.47f, 0.4f, -0.12f, 0.18f, 0.05f, 0.02f, cream);
                Ball(m, "Button", 0.47f, 0.4f, -0.12f, 0.13f, 0.13f, 0.04f, red); break;
            default:
                bool boots = id == "boots_of_swiftness";
                var color = boots ? blue : id == "quiet_shoes" ? dark : red;
                for (int i = -1; i <= 1; i += 2)
                {
                    Ball(m, "Toe", i * 0.24f, 0.18f, -0.16f, 0.38f, 0.3f, 0.72f, color);
                    Box(m, "Sole", i * 0.24f, 0.06f, -0.05f, 0.4f, 0.1f, 0.8f, cream);
                    Box(m, "Upper", i * 0.24f, boots ? 0.43f : 0.26f, 0.18f, 0.32f, boots ? 0.65f : 0.3f, 0.35f, color);
                    for (int lace = 0; lace < 3; lace++) Box(m, "Lace", i * 0.24f, 0.33f, -0.2f + lace * 0.1f, 0.25f, 0.025f, 0.03f, gold);
                    if (id == "squeaky_shoes") Ball(m, "Squeaker", i * 0.24f, 0.35f, -0.35f, 0.13f, 0.1f, 0.13f, gold);
                }
                break;
        }
    }

    private static AudioClip CreateStepClip(string name, float frequency, float slide)
    {
        const int rate = 22050;
        string path = Root + "/Equipment/" + name + ".wav";
        var existing = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (existing != null) return existing;
        const int sampleCount = rate / 5;
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + sampleCount * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(sampleCount * 2);
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / rate;
                float phase = 2 * Mathf.PI * (frequency * t + slide * t * t);
                float sample = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * i / sampleCount) * 0.35f;
                writer.Write((short)(sample * short.MaxValue));
            }
        }
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
