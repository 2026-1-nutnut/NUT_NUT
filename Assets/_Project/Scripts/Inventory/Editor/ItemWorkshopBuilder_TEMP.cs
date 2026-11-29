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
        Directory.CreateDirectory(Root + "/Models");
        AssetDatabase.Refresh();
        brown = Material("Wood", new Color(0.47f, 0.28f, 0.16f));
        dark = Material("Charcoal", new Color(0.17f, 0.23f, 0.24f));
        cream = Material("Cream", new Color(0.87f, 0.74f, 0.52f));
        gold = Material("Gold", new Color(0.83f, 0.59f, 0.23f), 0.35f);
        metal = Material("Steel", new Color(0.54f, 0.65f, 0.68f), 0.3f);
        red = Material("Coral", new Color(0.78f, 0.34f, 0.29f));
        blue = Material("Blue", new Color(0.25f, 0.53f, 0.60f));
        green = Material("Green", new Color(0.39f, 0.57f, 0.39f));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Workshop floor";
        floor.transform.position = new Vector3(7.5f, -0.15f, 4f);
        floor.transform.localScale = new Vector3(100, 0.3f, 100);
        floor.GetComponent<Renderer>().sharedMaterial = Material("Workshop Ground", new Color(0.56f, 0.72f, 0.40f));
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.rotation = Quaternion.Euler(35, 0, 0);
        cameraObject.transform.position = new Vector3(1.2f, 0.7f, -0.4f) - cameraObject.transform.forward * 8.5f;
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = false;
        camera.fieldOfView = 38f;
        camera.nearClipPlane = 0.1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.69f, 0.84f, 0.91f);
        var cameraData = cameraObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cameraData.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
        var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.color = new Color(1f, 0.97f, 0.91f);
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.38f;
        light.shadowBias = 0.03f;
        light.shadowNormalBias = 0.2f;
        light.transform.rotation = Quaternion.Euler(62, -30, 0);
        var fill = new GameObject("Soft sky fill", typeof(Light)).GetComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.3f;
        fill.color = new Color(0.84f, 0.93f, 1f);
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(32, 155, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.76f, 0.81f, 0.80f);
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
            var labelSettings = new SerializedObject(root.AddComponent<ItemWorldLabel_TEMP>());
            labelSettings.FindProperty("font").objectReferenceValue = font;
            labelSettings.ApplyModifiedPropertiesWithoutUndo();
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 0.55f, 0);
            collider.size = new Vector3(1.3f, 1.1f, 1.1f);
            collider.isTrigger = true;
            var model = new GameObject("Model_TEMP").transform;
            model.SetParent(root.transform, false);
            BuildModel(model, id);
            float modelTop = 0f;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                modelTop = Mathf.Max(modelTop, renderer.bounds.max.y);
            labelSettings.FindProperty("offset").vector3Value = new Vector3(0f, modelTop + 0.25f, 0f);
            labelSettings.ApplyModifiedPropertiesWithoutUndo();
            string path = Root + "/Prefabs/World_" + id + "_TEMP.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(index % 6 * 3, 0, index / 6 * 4);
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
                profile.speedMultiplier = id switch
                {
                    "squeaky_shoes" => 1.7f,
                    "boots_of_swiftness" => 1.4f,
                    _ => 1f
                };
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
        inventorySettings.FindProperty("bagHeight").intValue = 3;
        inventorySettings.FindProperty("startingBag").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/Bag_Starter.asset");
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
        var cameraSettings = new SerializedObject(cameraObject.AddComponent<ItemWorkshopCamera_TEMP>());
        cameraSettings.FindProperty("player").objectReferenceValue = player.transform;
        cameraSettings.FindProperty("minZoom").floatValue = 5f;
        cameraSettings.FindProperty("maxZoom").floatValue = 22f;
        cameraSettings.ApplyModifiedPropertiesWithoutUndo();
        AddInventoryUI(inventory);
        var body = new GameObject("Player model TEMP").transform;
        body.SetParent(player.transform, false);
        Part(body, "Body", PrimitiveType.Capsule, new Vector3(0, 0.85f, 0), new Vector3(0.5f, 0.5f, 0.5f), green);
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Common/EventSystem.prefab"));
        UpdateFootwearIcons();
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity");
    }

    public static void UpdateFootwearIcons()
    {
        const string folder = "Assets/_Project/Prefabs/UI/Art/Equipment";
        Directory.CreateDirectory(folder);
        foreach (string id in new[] { "squeaky_shoes", "quiet_shoes", "boots_of_swiftness" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/World_" + id + "_TEMP.prefab");
            var model = UnityEngine.Object.Instantiate(prefab.transform.Find("Model_TEMP").gameObject);
            model.transform.position = new Vector3(1000, 0, 1000);
            foreach (var child in model.GetComponentsInChildren<Transform>()) child.gameObject.layer = 31;
            var cameraObject = new GameObject("Equipment icon camera");
            var iconCamera = cameraObject.AddComponent<Camera>();
            iconCamera.clearFlags = CameraClearFlags.SolidColor;
            iconCamera.backgroundColor = Color.clear;
            iconCamera.cullingMask = 1 << 31;
            iconCamera.orthographic = true;
            iconCamera.orthographicSize = 0.72f;
            iconCamera.transform.position = new Vector3(1001.1f, 1.4f, 998.2f);
            iconCamera.transform.LookAt(new Vector3(1000, 0.42f, 1000));
            var target = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var image = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            string path = folder + "/" + id + ".png";
            try
            {
                iconCamera.targetTexture = target;
                iconCamera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                iconCamera.targetTexture = null;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(model);
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
    }

    public static void AddInventoryUI(PlayerInventory inventory)
    {
        var canvasObject = new GameObject("Inventory Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/UI/Yoonju/Inventory/InventoryPanel.prefab");
        var panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasObject.transform);
        foreach (var ui in panel.GetComponentsInChildren<InventoryUI>(true))
        {
            var settings = new SerializedObject(ui);
            settings.FindProperty("playerInventory").objectReferenceValue = inventory;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(ui);
            var equipmentUI = ui.GetComponentInChildren<FootwearEquipmentUI>(true);
            if (equipmentUI == null)
                equipmentUI = FootwearEquipmentUIBuilder_TEMP.Create(ui.transform, inventory.GetComponent<ItemEquipment>(),
                    AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf"));
            if (equipmentUI != null)
            {
                var equipmentSettings = new SerializedObject(equipmentUI);
                equipmentSettings.FindProperty("equipment").objectReferenceValue = inventory.GetComponent<ItemEquipment>();
                equipmentSettings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(equipmentUI);
            }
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
        material.SetFloat("_Smoothness", 0.28f);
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

    private static void BuildModel(Transform model, string id)
    {
        ItemWorkshopModels_TEMP.Build(model, id);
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
