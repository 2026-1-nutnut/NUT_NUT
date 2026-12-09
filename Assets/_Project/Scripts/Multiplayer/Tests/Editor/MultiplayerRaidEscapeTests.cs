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
            art.humanModel = art.squirrelModel = model;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(art);
        }

        private RaidParticipant Pawn(ulong id, byte skin) =>
            new RaidParticipant(id, skin, Vector3.zero, root.transform, false, art);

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
