using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    public class PlayerNameTests
    {
        [TestCase("Anna", "Anna")]
        [TestCase("  Jörg Weiß ", "Jörg Weiß")]
        [TestCase("Eva-Lena 7", "Eva-Lena 7")]
        [TestCase("Ann   a", "Ann a")]
        [TestCase("Maximilianos the Great", "Maximilianos")]
        [TestCase("Maximiliane the Great", "Maximiliane")]
        [TestCase("   ", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void A_name_is_short_and_has_no_useless_spaces(string given, string expected) => Assert.That(PlayerName.Clean(given), Is.EqualTo(expected));

        [TestCase("<b>Max</b>", "bMaxb")]
        [TestCase("{0}", "0")]
        [TestCase("a\nb\0c", "abc")]
        [TestCase("\U0001F697Tom", "Tom")]
        public void Nothing_in_it_can_be_taken_for_formatting(string given, string expected) => Assert.That(PlayerName.Clean(given), Is.EqualTo(expected));

        [Test]
        public void Every_letter_on_offer_can_be_part_of_a_name()
        {
            foreach (var letter in PlayerName.Letters.Trim()) Assert.That(PlayerName.Clean($"x{letter}x"), Is.EqualTo($"x{letter}x"));
            Assert.That(PlayerName.Letters, Does.Contain("ä").And.Contain("ö").And.Contain("ü").And.Contain("ß").And.Contain("0").And.Contain(" "));
        }

        [Test]
        public void The_same_name_counts_as_the_same_whatever_the_case()
        {
            Assert.That(PlayerName.AreSame("Jörg", "jÖRG"), Is.True);
            Assert.That(PlayerName.AreSame("Anna", "Anne"), Is.False);
            Assert.That(PlayerName.AreSame("", ""), Is.False, "nobody has the name of nobody");
        }
    }
}
