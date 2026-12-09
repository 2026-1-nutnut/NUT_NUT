using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutNut.Multiplayer.Tests
{
    public sealed class MultiplayerWindowTests
    {
        private const string HousePath = "Assets/_Project/Scenes/02_HouseRaid.unity";

        [TestCase(1.68f, .23f)]
        [TestCase(.36f, .105f)]
        public void BedroomWindowAllowsBothRolesFromInsideOnly(float height, float radius)
        {
            var scene = SceneManager.GetSceneByPath(HousePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(HousePath, OpenSceneMode.Additive);
            var pawn = new GameObject("Window reach test");
            GameObject obstruction = null;
            try
            {
                SceneManager.MoveGameObjectToScene(pawn, scene);
                var window = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MultiplayerWindowPassage>(true)).Single();
                Vector3 feet = window.InsideApproach;
                Vector3 up = window.transform.up;
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(feet + up * .2f, -up, .55f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, "Standing surface");
                var overlap = Physics.OverlapCapsule(feet + up * (radius + .04f),
                    feet + up * (height - radius + .04f), radius, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                Assert.That(overlap, Is.Empty, "Approach occupied by " + string.Join(", ", overlap.Select(c => c.name)));
                pawn.transform.position = feet;
                var body = pawn.AddComponent<CharacterController>();
                body.radius = radius;
                body.height = height;
                body.center = Vector3.up * (height * .5f);
                Physics.SyncTransforms();
                Assert.That(window.CanUse(feet, body), Is.True, "Unobstructed handle");
                Assert.That(window.CanUse(window.OutsideLanding, body), Is.False);
                Assert.That(window.CrossedOutward(feet, window.OutsideLanding), Is.False, "Closed sash");

                obstruction = new GameObject("Closed obstacle");
                SceneManager.MoveGameObjectToScene(obstruction, scene);
                obstruction.transform.position = window.transform.TransformPoint(0f, .4f, -.64f);
                obstruction.transform.rotation = window.transform.rotation;
                obstruction.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, .08f);
                Physics.SyncTransforms();
                Assert.That(window.CanUse(feet, body), Is.False, "Obstructed handle");
                window.SetOpen(true);
                Assert.That(window.CrossedOutward(feet, window.OutsideLanding), Is.True);
                Assert.That(window.CrossedOutward(window.OutsideLanding, feet), Is.False);
                window.SetOpen(false);
            }
            finally
            {
                if (obstruction != null) Object.DestroyImmediate(obstruction);
                Object.DestroyImmediate(pawn);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
