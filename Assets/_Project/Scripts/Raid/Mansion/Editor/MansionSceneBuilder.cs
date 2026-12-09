using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class MansionSceneBuilder
{
    private const string Source = "Assets/_Project/Scenes/02_HouseRaid.unity";
    public const string Destination = "Assets/_Project/Scenes/04_MansionRaid.unity";

    [MenuItem("NutNut/Raid/Rebuild Collector Mansion")]
    private static void RebuildFromMenu()
    {
        if (EditorUtility.DisplayDialog("저택 씬 재생성", "현재 저택 씬을 원본 프리팹과 저택 배치 설정으로 다시 만들까요?", "재생성", "취소"))
            Build();
    }

    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 ||
            SceneManager.GetActiveScene().isDirty || string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            throw new InvalidOperationException("Build from a single saved scene in Edit mode.");

        string previous = SceneManager.GetActiveScene().path;
        // Edit a transient instance of the reference house. Save only to the mansion path.
        Scene scene = EditorSceneManager.OpenScene(Source);
        try
        {
            var grounds = scene.GetRootGameObjects().Single(g => g.name == "Raid Forest Exterior");
            PrepareGarden(grounds.transform);
            string[] oldLayout = { "FlatFamily", "FlatOpenplan", "SM_LPI_Kitchen_SinkBase_03", "Furniture Clearance",
                "Raid Practical Lighting", "HidingSpots", "Dog Patrol" };
            foreach (var obj in scene.GetRootGameObjects())
                if (oldLayout.Contains(obj.name) || obj.name.StartsWith("TEMP_JumpBox_", StringComparison.Ordinal))
                    Object.DestroyImmediate(obj);
            var house = new GameObject("Collector Mansion").transform;
            MansionArchitecture.Build(house);
            MansionDressing.Build(house);
            MansionGameplay.Build(house);
            MansionDressing.BindRoomLighting(house);
            SetEveningLight(scene);
            if (!EditorSceneManager.SaveScene(scene, Destination, true))
                throw new InvalidOperationException("Could not save the authored mansion scene.");
            var mansion = EditorSceneManager.OpenScene(Destination);
            StaticOcclusionCulling.Clear();
            if (!EditorSceneManager.SaveScene(mansion))
                throw new InvalidOperationException("Could not clear the reference house's baked visibility.");
        }
        finally
        {
            // Discard all transient edits to the reference house, even if authoring failed.
            EditorSceneManager.OpenScene(previous);
        }
    }

    private static void SetEveningLight(Scene scene)
    {
        // Warm lamplight bounces from the ceiling. A cooler fill keeps the unlit
        // sides of the furniture readable when the resident switches off a room.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.ambientSkyColor = new Color(.72f, .67f, .58f);
        RenderSettings.ambientEquatorColor = new Color(.52f, .51f, .50f);
        RenderSettings.ambientGroundColor = new Color(.36f, .30f, .25f);

        const string profilePath = "Assets/_Project/Scenes/04_MansionRaid/Mansion_Evening.asset";
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(profilePath);
        if (profile == null) throw new InvalidOperationException("Missing mansion volume: " + profilePath);
        var volume = scene.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<UnityEngine.Rendering.Volume>(true)).Single(v => v.isGlobal);
        volume.sharedProfile = profile;
    }

    private static void PrepareGarden(Transform garden)
    {
        // Keep the gravel path and its wooded view for the extraction camera.
        // Remove the original facade and forest sections that overlap the new wings.
        Object.DestroyImmediate(garden.Find("House front").gameObject);
        var ground = garden.Find("Terrain and footpath");
        foreach (Transform piece in ground.Cast<Transform>().ToArray())
            if (piece.name == "Door sill" || piece.name.EndsWith("woodland", StringComparison.OrdinalIgnoreCase))
                Object.DestroyImmediate(piece.gameObject);
        var forest = garden.Find("Forest perimeter");
        foreach (Transform tree in forest.Cast<Transform>().ToArray())
            if (tree.position.x < 9f) Object.DestroyImmediate(tree.gameObject);

        garden.name = "Mansion Garden Approach";
        garden.rotation = Quaternion.Euler(0f, 90f, 0f);
        const float southFacadeZ = -6f;
        garden.position = new Vector3(-9f, 0f, southFacadeZ) - garden.rotation * new Vector3(7.09f, 0f, 0f);
        // End the garden at the south facade. The mansion veranda supplies its own threshold.
        var clearing = ground.Find("Front clearing");
        float overhang = clearing.GetComponent<Renderer>().bounds.max.z - southFacadeZ;
        if (overhang > 0f)
        {
            clearing.position += Vector3.back * overhang;
            PrefabUtility.RecordPrefabInstancePropertyModifications(clearing);
        }
        // The original tree line runs straight through the mansion's new front-door approach.
        // Keep its trees in the garden and open a sight line down the drive for the exit shot.
        foreach (Transform tree in forest)
        {
            var position = tree.position;
            if (Mathf.Abs(position.x) > 1.5f || position.z < -19f || position.z > -6f) continue;
            if (position.z > -10f) position.x = 6.8f;
            else if (position.z > -14f) position.x = 3.9f;
            else if (position.z > -16f) position.x = 7.5f;
            position.z -= 3.6f;
            tree.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
        }
        var topiary = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/LowPolyInteriors/Prefabs/15_Plants/SM_LPI_Plant_Topiary_01.prefab");
        for (int row = 0; row < 3; row++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var pot = ((GameObject)PrefabUtility.InstantiatePrefab(topiary, garden)).transform;
                pot.position = new Vector3(-9f + side * 1.65f, .015f, -7.6f - row * 3f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pot);
            }
        }
    }
}
