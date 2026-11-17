using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Bake readable UI art from the existing workshop models without changing them.
public static class InventoryItemIconBuilder_TEMP
{
    private const string Models = "Assets/_Project/Scenes/Sandbox/ItemWorkshop_TEMP/Prefabs";
    private const string Art = "Assets/_Project/Prefabs/UI/Art/Items";
    private const int Resolution = 768;
    private const int PreviewLayer = 31;
    private static readonly string[] Ids = {
        "acorn", "chestnut", "mixed_nuts", "screw", "cloth", "cotton", "nail",
        "gold_watch", "ring", "picture_frame", "jukebox", "turntable", "mirror_ball",
        "jack_in_the_box", "game_console"
    };

    [MenuItem("NutNut/TEMP/Bake Inventory Item Icons")]
    public static void Rebuild() => Build();

    public static string[] Build()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Bake icons outside Play mode.");
        var sources = new List<Transform>();
        var items = new List<ItemData>();
        foreach (string id in Ids)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/World_" + id + "_TEMP.prefab");
            var source = prefab != null ? prefab.transform.Find("Model_TEMP") : null;
            var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/Item_" + id + ".asset");
            if (source == null || item == null) throw new InvalidOperationException("Missing icon source: " + id);
            sources.Add(source);
            items.Add(item);
        }
        Directory.CreateDirectory(Art);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var paths = new List<string>();
        for (int i = 0; i < Ids.Length; i++)
        {
            string path = Art + "/" + Ids[i] + ".png";
            Render(sources[i], path);
            Import(path);
            var data = new SerializedObject(items[i]);
            data.FindProperty("icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(items[i]);
            paths.Add(path);
        }
        foreach (string id in new[] { "squeaky_shoes", "quiet_shoes", "boots_of_swiftness" })
            Import("Assets/_Project/Prefabs/UI/Art/Equipment/" + id + ".png");
        foreach (string id in new[] { "bag_ordinary", "bag_excellent", "bag_legendary" })
            Import("Assets/_Project/Prefabs/UI/Art/Bags/" + id + ".png");
        return paths.ToArray();
    }

    private static void Render(Transform source, string path)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        RenderTexture target = null;
        RenderTexture resolved = null;
        Texture2D image = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            var model = UnityEngine.Object.Instantiate(source.gameObject);
            model.name = "Inventory icon model";
            SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.position = Vector3.zero;
            foreach (var child in model.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = PreviewLayer;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("Model contains no renderers: " + source.name);
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);

            var cameraObject = new GameObject("Inventory icon camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 1 << PreviewLayer;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.nearClipPlane = .01f;
            float distance = Mathf.Max(2f, bounds.size.magnitude * 3f);
            camera.farClipPlane = distance * 3f;
            camera.transform.position = bounds.center + new Vector3(1.2f, .85f, -2.2f).normalized * distance;
            camera.transform.LookAt(bounds.center);
            // Fit the projected bounds rather than assuming every model is alike.
            float extent = 0f;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                        Vector3 local = camera.transform.InverseTransformPoint(corner);
                        extent = Mathf.Max(extent, Mathf.Abs(local.x), Mathf.Abs(local.y));
                    }
            camera.orthographicSize = Mathf.Max(.01f, extent / .86f);
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;
            AddLight(scene, "Warm key", new Vector3(38, -35, 0), 1.15f, new Color(1f, .96f, .88f));
            AddLight(scene, "Cool fill", new Vector3(28, 145, 0), .55f, new Color(.84f, .93f, 1f));

            target = new RenderTexture(Resolution, Resolution, 24, RenderTextureFormat.ARGB32) {
                antiAliasing = 4, useMipMap = false, autoGenerateMips = false
            };
            target.Create();
            camera.targetTexture = target;
            camera.Render();
            resolved = new RenderTexture(Resolution, Resolution, 0, RenderTextureFormat.ARGB32);
            resolved.Create();
            target.ResolveAntiAliasedSurface(resolved);
            RenderTexture.active = resolved;
            image = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            camera.targetTexture = null;
        }
        finally
        {
            RenderTexture.active = previous;
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
            if (resolved != null) { resolved.Release(); UnityEngine.Object.DestroyImmediate(resolved); }
            if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void AddLight(Scene scene, string name, Vector3 rotation, float intensity, Color color)
    {
        var obj = new GameObject(name, typeof(Light));
        SceneManager.MoveGameObjectToScene(obj, scene);
        obj.transform.rotation = Quaternion.Euler(rotation);
        var light = obj.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = color;
        light.cullingMask = 1 << PreviewLayer;
        light.shadows = LightShadows.None;
    }

    private static void Import(string path)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Missing texture: " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100;
        var textureSettings = new TextureImporterSettings();
        importer.ReadTextureSettings(textureSettings);
        textureSettings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(textureSettings);
        importer.alphaIsTransparency = true;
        // These 3D thumbnails are minified from 768px to 30-64px in the UI.
        // Mip filtering preserves their silhouette without sparkling edges.
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var defaults = importer.GetDefaultPlatformTextureSettings();
        defaults.maxTextureSize = 2048;
        defaults.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(defaults);
        // Keep platform overrides from reintroducing block compression.
        var standalone = importer.GetPlatformTextureSettings("Standalone");
        standalone.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(standalone);
        importer.SaveAndReimport();
    }
}
