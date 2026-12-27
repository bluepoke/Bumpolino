using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>What games on the Server are called and how they are protected.</summary>
    public class GameNameTests
    {
        [TestCase("Annas Rennen", "Annas Rennen")]
        [TestCase("  Jörgs  Spiel ", "Jörgs Spiel")]
        [TestCase("Maximilianos the Great 2", "Maximilianos the G")]
        [TestCase("<color=red>x", "colorredx")]
        [TestCase(" ", "")]
        [TestCase(null, "")]
        public void The_name_of_a_game_is_short_and_harmless(string given, string expected) => Assert.That(GameName.Clean(given), Is.EqualTo(expected));

        [Test]
        public void Names_that_only_differ_in_capitals_are_the_same()
        {
            Assert.That(GameName.AreSame("Kitchen", "KITCHEN"), Is.True);
            Assert.That(GameName.AreSame("Kitchen", "Kitchen 2"), Is.False);
        }

        [TestCase("abc7", "ABC7")]
        [TestCase("a b-c!d", "ABCD")]
        [TestCase("1234567890", "12345678")]
        [TestCase("äöü", "")]
        [TestCase(null, "")]
        public void A_Join_Code_has_only_capitals_and_digits(string given, string expected) => Assert.That(JoinCode.Clean(given), Is.EqualTo(expected));

        [TestCase("ABC", false)]
        [TestCase("ABCD", true)]
        [TestCase("12345678", true)]
        [TestCase("123456789", false)]
        [TestCase("abcd", false)]
        [TestCase("", false)]
        public void A_Join_Code_is_long_enough_that_nobody_guesses_it(string code, bool isValid) => Assert.That(JoinCode.IsValid(code), Is.EqualTo(isValid));

        [Test]
        public void Every_letter_on_offer_can_be_part_of_a_Join_Code() =>
            Assert.That(JoinCode.Letters.All(letter => JoinCode.Clean(letter.ToString()) == letter.ToString().ToUpperInvariant()), Is.True);
    }
}
