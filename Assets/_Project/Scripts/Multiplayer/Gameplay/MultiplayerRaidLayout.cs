using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutNut.Multiplayer
{
    // Place one on each new multiplayer map. Both exits point FROM inside TO outside.
    public sealed class MultiplayerRaidLayout : MonoBehaviour
    {
        public Transform humanSpawn;
        public Transform[] squirrelSpawns;
        public Transform[] lootSpawns;
        public Transform frontDoor;
        public Transform window;

        internal bool IsUsable => humanSpawn != null && squirrelSpawns?.Length >= 3 &&
            squirrelSpawns.All(p => p != null) && frontDoor != null && window != null &&
            lootSpawns?.Length >= 1 && lootSpawns.Length <= 32 && lootSpawns.All(p => p != null);

        internal static MultiplayerRaidLayout InScene(Scene scene, string mapId)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var layout = root.GetComponentInChildren<MultiplayerRaidLayout>(true);
                if (layout != null) return layout;
            }
            if (mapId != "house-raid") return null;
            var house = new GameObject("House raid multiplayer anchors").AddComponent<MultiplayerRaidLayout>();
            Transform Point(string name, float x, float z, float yaw = 0f)
            {
                var point = new GameObject(name).transform;
                point.SetParent(house.transform, false);
                point.SetPositionAndRotation(new Vector3(x, .065f, z), Quaternion.Euler(0f, yaw, 0f));
                return point;
            }
            house.humanSpawn = Point("House owner", 5.95f, 0);
            house.squirrelSpawns = new[] { Point("Squirrel 1", .35f, .15f), Point("Squirrel 2", -.05f, .2f), Point("Squirrel 3", -.5f, .1f) };
            house.frontDoor = Point("Front door", 7.093f, 0, 90f);
            house.window = Point("Bedroom window", -3.92f, 5.47f);
            house.lootSpawns = new[] {
                Point("Hall west", -2, 0), Point("Hall east", 2, 0), Point("Stair approach", 0, .6f),
                Point("Kitchen west", -.6f, 4.5f), Point("Kitchen east", .6f, 4.2f), Point("Kitchen entry", .15f, 2.9f),
                Point("Living room west", 3.9f, 4), Point("Living room east", 5.1f, 4.2f), Point("Hall entrance", 4.1f, .1f),
                Point("Bedroom center", -4, 3.6f), Point("Bedroom entry", -3.1f, 3.8f), Point("Bedroom east", -3.3f, 4.7f),
                Point("Utility entry", 4.8f, -2.1f), Point("Utility center", 5.3f, -3.5f),
                Point("Hall runner", 1.2f, -.1f), Point("Hall corner", -3.1f, .05f),
                Point("Entrance mat", 5.4f, .2f), Point("Living room entry", 4.3f, 2.5f),
                Point("Kitchen aisle", .4f, 3.6f), Point("Bedroom aisle", -4.1f, 4.6f),
                Point("Hall center", -.8f, -.18f), Point("West threshold", -3.7f, .05f)
            };
            return house;
        }
    }
}
