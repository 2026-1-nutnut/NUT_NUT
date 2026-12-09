using System.Linq;
using System.Text;
using NUnit.Framework;

namespace NutNut.Multiplayer.Tests
{
    public sealed class MultiplayerNicknameTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("  \t ")]
        public void EmptyNicknameCannotIdentifyAPlayer(string input)
        {
            Assert.That(MultiplayerNickname.Normalize(input), Is.Empty);
        }

        [Test]
        public void KoreanNicknameRetainsItsInternalSpacesAndDropsOuterWhitespace()
        {
            Assert.That(MultiplayerNickname.Normalize("  밤 다람쥐  "), Is.EqualTo("밤 다람쥐"));
        }

        [Test]
        public void DecomposedNicknameHasTheSameDisplayValueOnAllPeers()
        {
            const string display = "다람쥐";
            Assert.That(MultiplayerNickname.Normalize(display.Normalize(NormalizationForm.FormD)), Is.EqualTo(display));
        }

        [TestCase("밤\n다람쥐")]
        [TestCase("밤\u202e다람쥐")]
        [TestCase("<b>다람쥐</b>")]
        public void NicknameCannotChangeTheResultRowFormatting(string input)
        {
            Assert.That(MultiplayerNickname.Normalize(input), Is.Empty);
        }

        [Test]
        public void MaxLengthWorksForKoreanAndCompleteEmoji()
        {
            string korean = new string('밤', MultiplayerNickname.MaxLength);
            string emoji = string.Concat(Enumerable.Repeat("🐿", MultiplayerNickname.MaxLength / 2));
            Assert.That(MultiplayerNickname.Normalize(korean), Is.EqualTo(korean));
            Assert.That(MultiplayerNickname.Normalize(emoji), Is.EqualTo(emoji));
            Assert.That(MultiplayerNickname.Normalize(korean + "밤"), Is.Empty);
            Assert.That(MultiplayerNickname.Normalize(emoji + "밤"), Is.Empty);
        }

        [Test]
        public void IncompleteSurrogatePairsAreRejected()
        {
            Assert.That(MultiplayerNickname.Normalize("밤" + (char)0xd83d), Is.Empty);
            Assert.That(MultiplayerNickname.Normalize((char)0xdc3f + "쥐"), Is.Empty);
        }
    }
}
