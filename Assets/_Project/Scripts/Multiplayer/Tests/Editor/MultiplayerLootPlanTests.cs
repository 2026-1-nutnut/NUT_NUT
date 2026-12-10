using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NutNut.Multiplayer.Tests
{
    public sealed class MultiplayerLootPlanTests
    {
        [TestCase("02_HouseRaid")]
        [TestCase("04_MansionRaid")]
        public void RealMapSuppliesToolsAndMaximumGoalAtSinglePlayerScale(string name)
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/" + name + ".unity", OpenSceneMode.Additive);
            try
            {
                var source = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                    .OfType<IRoundLootSource>().Single();
                var table = new SerializedObject((MonoBehaviour)source).FindProperty("items");
                var plan = source.Plan(1000, 17);
                Assert.That(plan.Length, Is.InRange(1, 32));
                int value = 0, tools = 0;
                foreach (var drop in plan)
                {
                    var item = new SerializedObject(source.Item(drop.Type));
                    value += item.FindProperty("baseValue").intValue;
                    if (source.Tool(drop.Type) != RaidTool.None) tools++;
                    var spec = table.GetArrayElementAtIndex(drop.Type);
                    var prefab = (Component)spec.FindPropertyRelative("prefab").objectReferenceValue;
                    var model = source.Spawn(drop, ((Component)source).transform);
                    Assert.That(model.transform.localScale, Is.EqualTo(prefab.transform.localScale *
                        spec.FindPropertyRelative("scale").floatValue));
                    Object.DestroyImmediate(model);
                }
                Assert.That(value, Is.GreaterThanOrEqualTo(1000));
                Assert.That(tools, Is.GreaterThanOrEqualTo(5));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
