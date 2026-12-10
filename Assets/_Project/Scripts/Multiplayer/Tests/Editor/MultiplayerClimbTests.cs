using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NutNut.Multiplayer.Tests
{
    public sealed class MultiplayerClimbTests
    {
        [UnityTest]
        public IEnumerator ServerInputCanJumpOntoAClimbableWallAndMantleIt()
        {
            yield return new EnterPlayMode();
            var root = new GameObject("Climbing test");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform);
            floor.transform.position = new Vector3(0, 99.5f, 0);
            floor.transform.localScale = new Vector3(4, 1, 5);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(root.transform);
            wall.transform.position = new Vector3(0, 100.8f, .8f);
            wall.transform.localScale = new Vector3(2, 1.6f, .55f);
            wall.AddComponent(Type.GetType("ClimbableSurface, Assembly-CSharp", true));
            var squirrel = new GameObject("Authoritative squirrel");
            squirrel.transform.SetParent(root.transform);
            squirrel.transform.position = new Vector3(0, 100.03f, 0);
            var motor = squirrel.AddComponent<CharacterController>();
            motor.height = .36f;
            motor.radius = .105f;
            motor.center = Vector3.up * .18f;
            motor.stepOffset = .05f;
            motor.skinWidth = .015f;
            var move = MultiplayerRoomServices.CreateMovement(squirrel);
            var player = squirrel.GetComponent("PlayerController");
            var state = player.GetType().GetProperty("CurrentStateName");
            bool climbed = false;
            for (int frame = 0; frame < 175; frame++)
            {
                Physics.SyncTransforms();
                move(frame < 10 ? Vector2.zero : Vector2.up, 0, frame == 10, frame >= 10, false, 0, .02f);
                climbed |= (string)state.GetValue(player) == "Climb";
                if (climbed && squirrel.transform.position.y >= 101.59f) break;
            }
            float height = squirrel.transform.position.y;
            UnityEngine.Object.Destroy(root);
            yield return new ExitPlayMode();
            Assert.That(climbed, Is.True, "The server-owned motor never entered the single-player climb state.");
            Assert.That(height, Is.GreaterThan(101.58f), "The squirrel did not reach the top.");
        }
    }
}
