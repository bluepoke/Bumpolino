using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Who gets into a game on the Server, and when it ends.</summary>
    public class ServerGameTests
    {
        [Test]
        public void Only_the_right_Join_Code_opens_a_game()
        {
            var check = new CodeCheck("COW7");
            Assert.That(check.IsRight("COW8", 0f), Is.False);
            Assert.That(check.IsRight("", 0f), Is.False);
            Assert.That(check.IsRight("cow7", 0f), Is.True);
            Assert.That(new CodeCheck("").IsRight("whatever", 0f), Is.True, "a game without one is open to everybody");
        }

        [Test]
        public void Nobody_can_try_out_all_Join_Codes()
        {
            var check = new CodeCheck("COW7");
            for (var i = 0; i < 5; i++) Assert.That(check.IsRight("AAAA", 10f), Is.False);
            Assert.That(check.IsRight("AAAA", 10f), Is.Null);
            Assert.That(check.IsRight("COW7", 11f), Is.Null, "or else it would tell that it is right");
            Assert.That(check.IsRight("AAAA", 13.1f), Is.False);
            Assert.That(check.IsRight("COW7", 16.2f), Is.True);

            var wrong = 0;
            for (var second = 20f; second < 620f; second += 0.1f)
                if (check.IsRight("AAAA", second) == false) wrong++;
            Assert.That(wrong, Is.LessThan(210));
        }

        [Test]
        public void Whoever_knows_the_Join_Code_can_return_as_often_as_they_like()
        {
            var check = new CodeCheck("COW7");
            for (var i = 0; i < 20; i++) Assert.That(check.IsRight("COW7", 0f), Is.True);
        }

        [Test]
        public void A_game_ends_shortly_after_the_last_PC_has_left()
        {
            var game = new Abandonment();
            Assert.That(game.IsAbandoned(false, 100f), Is.False);
            Assert.That(game.IsAbandoned(false, 115f), Is.False, "whoever has created it is still on the way");
            Assert.That(game.IsAbandoned(true, 118f), Is.False);
            Assert.That(game.IsAbandoned(false, 500f), Is.False);
            Assert.That(game.IsAbandoned(false, 505f), Is.False);
            Assert.That(game.IsAbandoned(true, 506f), Is.False, "it was only a bad connection");
            Assert.That(game.IsAbandoned(false, 600f), Is.False);
            Assert.That(game.IsAbandoned(false, 610f), Is.True);
        }

        [Test]
        public void A_game_ends_if_nobody_ever_comes()
        {
            var game = new Abandonment();
            Assert.That(game.IsAbandoned(false, 5f), Is.False);
            Assert.That(game.IsAbandoned(false, 24f), Is.False);
            Assert.That(game.IsAbandoned(false, 25f), Is.True);
        }
    }
}
