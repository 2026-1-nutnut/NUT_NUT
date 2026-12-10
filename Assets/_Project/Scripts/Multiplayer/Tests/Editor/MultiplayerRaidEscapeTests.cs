using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace NutNut.Multiplayer.Tests
{
    public sealed class MultiplayerRaidEscapeTests
    {
        private GameObject root;
        private MultiplayerRaidArt art;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Raid escape test");
            var model = new GameObject("Test model");
            model.transform.SetParent(root.transform);
            art = ScriptableObject.CreateInstance<MultiplayerRaidArt>();
            art.humanModel = art.squirrelModel = art.batModel = model;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(art);
        }

        private RaidParticipant Pawn(ulong id, byte skin, string nickname = "테스트") =>
            new RaidParticipant(id, skin, Vector3.zero, root.transform, false, art, nickname);

        [TestCase(0f, 3f, 1.55f, true)]
        [TestCase(.75f, 1f, .75f, true)]
        [TestCase(-.75f, -1f, .75f, true)]
        [TestCase(.8f, 2f, .75f, false)]
        [TestCase(-.8f, -2f, .75f, false)]
        [TestCase(0f, 4f, 1.56f, false)]
        [TestCase(0f, 0f, -.4f, false)]
        public void BatChecksRangeAndAngleOnTheGroundPlane(float x, float y, float z, bool expected)
        {
            Assert.That(MultiplayerRaidRound.IsInBatArc(Vector3.forward, new Vector3(x, y, z)), Is.EqualTo(expected));
        }

        [TestCase("Struct", 1.12f, false, true)]
        [TestCase("Upper envelope", 3.78f, false, true)]
        [TestCase("Doors", 1.12f, false, true)]
        [TestCase("Floor", 1.12f, false, false)]
        [TestCase("Furniture", 1.12f, false, false)]
        [TestCase("Struct", 1.12f, true, false)]
        public void BatChecksWallsAtBothPlayersHeights(string groupName, float height, bool trigger, bool blocked)
        {
            var human = new Vector3(500f, 200f, 500f);
            var squirrel = human + new Vector3(0f, 3.6f, 1.2f);
            var group = new GameObject(groupName);
            group.transform.SetParent(root.transform);
            var panel = new GameObject("Panel");
            panel.transform.SetParent(group.transform);
            panel.transform.position = human + new Vector3(0f, height, .6f);
            var collider = panel.AddComponent<BoxCollider>();
            collider.size = new Vector3(1f, .3f, .1f);
            collider.isTrigger = trigger;
            Physics.SyncTransforms();

            Assert.That(MultiplayerRaidRound.IsBatPathBlocked(human, squirrel), Is.EqualTo(blocked));
            collider.enabled = false;
            Assert.That(MultiplayerRaidRound.IsBatPathBlocked(human, squirrel), Is.False);
        }

        [Test]
        public void ResultsShowEveryPlayerAndKeepScoresSeparateForMatchingNicknames()
        {
            var human = Pawn(23, 0, "집주인 별명");
            var escaped = Pawn(45, 3, "밤톨");
            var timedOut = Pawn(67, 1, "밤톨");
            var left = Pawn(89, 2, "도토리");
            escaped.Banked = 300;
            escaped.SetFate(RaidFate.Escaped);
            timedOut.Carried = 500;
            timedOut.SetFate(RaidFate.TimedOut);
            left.SetFate(RaidFate.Left);

            var rows = RaidStandings.ResultPlayers(new[] { left, timedOut, human, escaped }).ToArray();
            Assert.That(rows.Select(p => p.Id), Is.EqualTo(new[] { 45UL, 23UL, 67UL, 89UL }));
            Assert.That(rows.Select(p => p.Nickname), Is.EqualTo(new[] { "밤톨", "집주인 별명", "밤톨", "도토리" }));
            Assert.That(rows.Select(p => p.ExtractedValue), Is.EqualTo(new[] { 300, 0, 0, 0 }));
        }

        [Test]
        public void TimeoutCountsOnlyTheLootCarriedOutside()
        {
            var human = Pawn(0, 0);
            var escaped = Pawn(1, 1);
            var inside = Pawn(2, 2);
            var roster = new[] { human, escaped, inside };
            escaped.Banked = 100;
            escaped.SetFate(RaidFate.Escaped);
            inside.Carried = 900;
            inside.PouchValue = 60;

            var playing = RaidStandings.From(roster);
            Assert.That(playing.ExtractedValue, Is.EqualTo(100));
            Assert.That(playing.SquirrelsInside, Is.EqualTo(1));

            inside.SetFate(RaidFate.TimedOut);
            var finished = RaidStandings.From(roster);
            Assert.That(finished.ExtractedValue, Is.EqualTo(100));
            Assert.That(finished.SquirrelsInside, Is.Zero);
        }

        [Test]
        public void LastEmptyHandedEscapeLeavesNoSquirrelInside()
        {
            var first = Pawn(1, 1);
            var second = Pawn(2, 2);
            var last = Pawn(3, 3);
            var roster = new[] { Pawn(0, 0), first, second, last };
            first.Banked = 200;
            first.SetFate(RaidFate.Escaped);
            second.Banked = 300;
            second.SetFate(RaidFate.Escaped);
            Assert.That(RaidStandings.From(roster).SquirrelsInside, Is.EqualTo(1));

            last.SetFate(RaidFate.Escaped);
            var finished = RaidStandings.From(roster);
            Assert.That(finished.SquirrelsInside, Is.Zero);
            Assert.That(finished.ExtractedValue, Is.EqualTo(500));
        }

        [Test]
        public void EscapedSpectatorInitiallyFollowsAnIndoorSquirrelAndCanChooseTheHunter()
        {
            var host = Pawn(0, 0);
            var escaped = Pawn(1, 1);
            var inside = Pawn(2, 2);
            escaped.SetFate(RaidFate.Escaped);
            var roster = new[] { host, escaped, inside };

            Assert.That(MultiplayerRaidRound.PickSpectatorTarget(roster, null), Is.SameAs(inside));
            Assert.That(MultiplayerRaidRound.PickSpectatorTarget(roster, host.Id), Is.SameAs(host));
        }

        [Test]
        public void SpectatorFollowsAnotherIndoorSquirrelWhenTheSelectedOneEscapes()
        {
            var escaped = Pawn(1, 1);
            var watched = Pawn(2, 2);
            var inside = Pawn(3, 3);
            escaped.SetFate(RaidFate.Escaped);
            var roster = new[] { Pawn(0, 0), escaped, watched, inside };

            Assert.That(MultiplayerRaidRound.PickSpectatorTarget(roster, watched.Id), Is.SameAs(watched));
            watched.SetFate(RaidFate.Escaped);
            Assert.That(MultiplayerRaidRound.PickSpectatorTarget(roster, watched.Id), Is.SameAs(inside));
        }
    }
}
