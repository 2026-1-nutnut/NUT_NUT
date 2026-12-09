using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutNut.Editor
{
    public static class ProjectScaffolding
    {
        private const string Root = "Assets/_Project";
        private const string SceneFolder = Root + "/Scenes";

        [MenuItem("NUT_NUT/Create Missing Prototype Scenes")]
        public static void CreateInitialScenes()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before creating prototype scenes.");
                return;
            }

            EnsureFolders();
            CreateSceneIfMissing("00_Bootstrap", SetupBootstrap);
            CreateSceneIfMissing("01_Nest", SetupNest);
            CreateSceneIfMissing("02_HouseRaid", SetupHouseRaid);
            CreateSceneIfMissing("03_Settlement", SetupSettlement);

            var buildScenes = new List<EditorBuildSettingsScene>();
            foreach (var name in new[] { "00_Bootstrap", "01_Nest", "02_HouseRaid", "03_Settlement", "04_MansionRaid" })
            {
                buildScenes.Add(new EditorBuildSettingsScene(SceneFolder + "/" + name + ".unity", true));
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("NUT_NUT prototype scene scaffolds are ready. Existing scene files were left unchanged.");
        }

        private static void EnsureFolders()
        {
            foreach (var path in new[]
            {
                Root, Root + "/Art", Root + "/Art/Characters", Root + "/Art/Environment",
                Root + "/Art/Props", Root + "/Art/UI", Root + "/Audio", Root + "/Audio/Music",
                Root + "/Audio/SFX", Root + "/Data", Root + "/Prefabs",
                Root + "/Prefabs/Characters", Root + "/Prefabs/Environment",
                Root + "/Prefabs/Items", Root + "/Prefabs/UI", SceneFolder,
                Root + "/Scripts", Root + "/Scripts/Core", Root + "/Scripts/Player",
                Root + "/Scripts/Raid", Root + "/Scripts/Nest", Root + "/Scripts/UI",
                Root + "/UI", Root + "/UI/Fonts"
            })
            {
                if (AssetDatabase.IsValidFolder(path)) continue;
                var slash = path.LastIndexOf('/');
                AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
            }
        }

        private static void CreateSceneIfMissing(string name, System.Action setup)
        {
            var path = SceneFolder + "/" + name + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            setup();
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new System.InvalidOperationException("Could not save scene: " + path);
        }

        private static GameObject Group(string name, Transform parent = null)
        {
            var group = new GameObject(name);
            if (parent != null) group.transform.SetParent(parent, false);
            return group;
        }

        private static void Marker(string name, Transform parent, Vector3 position)
        {
            var marker = Group(name, parent);
            marker.transform.position = position;
        }

        private static void Floor(Transform parent, Vector3 scale)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Greybox_Floor_ReplaceMe";
            floor.transform.SetParent(parent, false);
            floor.transform.localPosition = new Vector3(0, -0.1f, 0);
            floor.transform.localScale = scale;
        }

        private static void SetupBootstrap()
        {
            Group("AppRoot_AddGameFlowHere");
            Group("PersistentSystems_AddPrefabsHere");
            Group("UI_Root");
        }

        private static void SetupNest()
        {
            var environment = Group("Environment");
            Floor(environment.transform, new Vector3(12, 0.2f, 12));
            Marker("PlayerSpawn", Group("Spawns").transform, Vector3.zero);
            Group("ShopStations");
            Group("Storage");
            Group("UpgradeSlots");
            Group("UI_Root");
            SetPreviewCamera(new Vector3(0, 10, -10), 45);
        }

        private static void SetupHouseRaid()
        {
            var environment = Group("Environment_Greybox");
            Floor(environment.transform, new Vector3(20, 0.2f, 14));
            var zones = Group("LootZones_Entrance_Kitchen_Living_Bedroom");
            Marker("Entrance", zones.transform, new Vector3(-8, 0, -4));
            Marker("Kitchen", zones.transform, new Vector3(-3, 0, 0));
            Marker("LivingRoom", zones.transform, new Vector3(3, 0, 0));
            Marker("Bedroom", zones.transform, new Vector3(8, 0, 4));
            var spawns = Group("Spawns");
            Marker("PlayerSpawn", spawns.transform, new Vector3(-8, 0, -5));
            Marker("DogSpawn", spawns.transform, new Vector3(0, 0, 3));
            Marker("HumanSpawn", spawns.transform, new Vector3(8, 0, 4));
            Marker("ExtractionPoint", Group("EntryExit").transform, new Vector3(-9, 0, -5));
            Group("LootSpawnPoints");
            Group("PatrolRoutes");
            Group("InteractionPoints");
            Group("UI_Root");
            SetPreviewCamera(new Vector3(0, 8, -11), 35);
        }

        private static void SetupSettlement()
        {
            Group("ResultRoot_AddRunSummaryHere");
            Group("UI_Root");
        }

        private static void SetPreviewCamera(Vector3 position, float angle)
        {
            var camera = Camera.main;
            if (camera == null) return;
            camera.transform.position = position;
            camera.transform.rotation = Quaternion.Euler(angle, 0, 0);
        }
    }
}
