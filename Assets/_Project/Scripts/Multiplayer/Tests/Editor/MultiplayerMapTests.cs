using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NutNut.Multiplayer.Tests
{
    public sealed class MultiplayerMapTests
    {
        private const string HouseScene = "Assets/_Project/Scenes/02_HouseRaid.unity";
        private string fixtureFolder;

        [TearDown]
        public void RemoveFixtureMaps()
        {
            if (fixtureFolder == null) return;
            AssetDatabase.DeleteAsset(fixtureFolder);
            fixtureFolder = null;
        }

        [Test]
        public void BuiltInHouseResolvesToItsEnabledScene()
        {
            var maps = MultiplayerMapCatalog.Load();
            Assert.That(MultiplayerMapCatalog.TryResolve(maps, "house-raid", 1, out var map), Is.True);
            Assert.That(map.ScenePath, Is.EqualTo(HouseScene));
            Assert.That(map.DisplayName, Is.Not.Empty);
        }

        [Test]
        public void RaidArtResolvesPlayerModelsAndLootInTheCatalog()
        {
            if (Type.GetType("Unity.Netcode.NetworkManager, Unity.Netcode.Runtime") == null)
                Assert.Ignore("The gameplay assembly requires Netcode for GameObjects.");
            var art = Resources.Load<ScriptableObject>("MultiplayerRaidArt");
            Assert.That(art, Is.Not.Null);
            var serialized = new SerializedObject(art);
            foreach (string field in new[] { "humanModel", "squirrelModel", "lootModel", "ringModel", "hideBoxModel" })
            {
                var model = serialized.FindProperty(field).objectReferenceValue as GameObject;
                Assert.That(model, Is.Not.Null, field);
                Assert.That(model.GetComponentInChildren<Renderer>(true), Is.Not.Null, field);
            }
            foreach (string field in new[] { "humanAnimations", "squirrelAnimations", "lootItem", "ringItem" })
                Assert.That(serialized.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
        }

        [Test]
        public void AddingMapResolvesNewRoomSelectionWithoutChangingPriorSelection()
        {
            string secondScene = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings)
                .Select(SceneUtility.GetScenePathByBuildIndex).First(path => path != HouseScene);
            AddMap("Garden", "fixture-garden", secondScene, 3);
            var maps = MultiplayerMapCatalog.Load();
            var original = new RoomSelection("house-raid", 1, 500, 1);
            var selected = new RoomSelection("fixture-garden", 3, 500, 2);

            Assert.That(selected.IsValid, Is.True);
            Assert.That(MultiplayerMapCatalog.TryResolve(maps, selected.MapId, selected.ContentVersion, out var garden), Is.True);
            Assert.That(garden.ScenePath, Is.EqualTo(secondScene));
            Assert.That(MultiplayerMapCatalog.TryResolve(maps, original.MapId, original.ContentVersion, out var house), Is.True);
            Assert.That(house.ScenePath, Is.EqualTo(HouseScene));
            Assert.That(MultiplayerMapCatalog.TryResolve(maps, selected.MapId, 2, out _), Is.False);
            Assert.That(MultiplayerMapCatalog.TryResolve(maps, secondScene, 3, out _), Is.False);
        }

        [Test]
        public void DuplicateMapIdsRejectBothAssets()
        {
            AddMap("DuplicateA", "fixture-duplicate", HouseScene, 1);
            AddMap("DuplicateB", "fixture-duplicate", HouseScene, 2);
            var duplicateMessage = new System.Text.RegularExpressions.Regex("Invalid multiplayer map 'Duplicate[AB]'");
            LogAssert.Expect(LogType.Error, duplicateMessage);
            LogAssert.Expect(LogType.Error, duplicateMessage);
            var maps = MultiplayerMapCatalog.Load();
            Assert.That(maps.Any(map => map.Id == "fixture-duplicate"), Is.False);
        }

        [Test]
        public void MissingSceneIsNotSelectable()
        {
            const string missing = "Assets/_NoSuchMap_/Lost.unity";
            AddMap("Lost", "fixture-lost", missing, 1);
            LogAssert.Expect(LogType.Error, $"Multiplayer map 'fixture-lost' has no enabled build scene at '{missing}'.");
            Assert.That(MultiplayerMapCatalog.Load().Any(map => map.Id == "fixture-lost"), Is.False);
        }

        [TestCase("house-raid", 1, 100, 1, true)]
        [TestCase("house-raid", 1, 1000, 2, true)]
        [TestCase("", 1, 100, 1, false)]
        [TestCase("house-raid", 0, 100, 1, false)]
        [TestCase("house-raid", 1, 0, 1, false)]
        [TestCase("house-raid", 1, 150, 1, false)]
        [TestCase("house-raid", 1, 1100, 1, false)]
        [TestCase("house-raid", 1, 100, 0, false)]
        public void RoomSelectionChecksTargetAndPublishedRevision(string id, int version, int goal, int revision, bool valid)
        {
            Assert.That(new RoomSelection(id, version, goal, revision).IsValid, Is.EqualTo(valid));
        }

        private void AddMap(string assetName, string id, string scenePath, int version)
        {
            if (fixtureFolder == null)
            {
                var folderGuid = AssetDatabase.CreateFolder("Assets", "MultiplayerMapTest_" + Guid.NewGuid().ToString("N"));
                fixtureFolder = AssetDatabase.GUIDToAssetPath(folderGuid);
                AssetDatabase.CreateFolder(fixtureFolder, "Resources");
                AssetDatabase.CreateFolder(fixtureFolder + "/Resources", "MultiplayerMaps");
            }
            var map = ScriptableObject.CreateInstance<MultiplayerMapDefinition>();
            var serialized = new SerializedObject(map);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayName").stringValue = assetName;
            serialized.FindProperty("scenePath").stringValue = scenePath;
            serialized.FindProperty("contentVersion").intValue = version;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(map, $"{fixtureFolder}/Resources/MultiplayerMaps/{assetName}.asset");
        }
    }
}
