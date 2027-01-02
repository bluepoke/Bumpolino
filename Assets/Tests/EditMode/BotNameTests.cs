using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Bumpolino.Tests
{
    public class BotNameTests
    {
        // As many as there can be on the grid.
        const int MostBots = 8;

        static readonly string[] Languages = { "English", "German" };
        static readonly string[] Known = { "Ada", "Bert", "Cora", "Dirk", "Emmy", "Fritz", "Gerda", "Hugo", "Ilse", "Jupp" };
        static readonly string[] Nobody = { };

        string usual;

        [SetUp]
        public void RememberLanguage() => usual = Texts.Language;

        [TearDown]
        public void RestoreLanguage() => Texts.Language = usual;

        [Test]
        public void Every_language_has_ten_names_of_its_own_that_a_Player_could_have_as_well([ValueSource(nameof(Languages))] string language)
        {
            Texts.Language = language;
            Assert.That(Texts.BotNames.Distinct().Count(), Is.EqualTo(10));
            Assert.That(Texts.BotNames.Count, Is.EqualTo(10));
            Assert.That(Texts.BotNames.Select(PlayerName.Clean), Is.EqualTo(Texts.BotNames), "arrive unchanged on other PCs");
            Texts.Language = Languages.Single(other => other != language);
            var others = Texts.BotNames;
            Texts.Language = language;
            Assert.That(Texts.BotNames.Intersect(others), Is.Empty);
        }

        [Test]
        public void All_Bots_have_different_names_out_of_those_that_are_known([NUnit.Framework.Range(1, MostBots)] int bots)
        {
            for (var lot = 0; lot < 200; lot++)
            {
                var names = Draw(new BotNames(Known, lot, Nobody), bots);
                Assert.That(names, Is.Unique);
                Assert.That(names, Is.SubsetOf(Known));
            }
        }

        [Test]
        public void Every_name_turns_up_sooner_or_later_and_the_first_Bot_is_not_always_the_same()
        {
            var first = Enumerable.Range(0, 200).Select(lot => new BotNames(Known, lot, Nobody).Of(0));
            Assert.That(first.Distinct(), Is.EquivalentTo(Known));
            Assert.That(Enumerable.Range(0, 20).Select(_ => string.Join(" ", Draw(new BotNames(Known, null, Nobody), MostBots))).Distinct().Count(), Is.GreaterThan(1));
        }

        [Test]
        public void No_Bot_is_called_like_a_Player()
        {
            var players = new[] { "ADA", "Hugo", "Peter", "" };
            for (var lot = 0; lot < 200; lot++)
                Assert.That(Draw(new BotNames(Known, lot, players), MostBots - players.Length), Has.None.EqualTo("Ada").And.None.EqualTo("Hugo"));
        }

        [Test]
        public void There_are_still_enough_if_the_Players_have_taken_most_of_them() =>
            Assert.That(Draw(new BotNames(Known, 1, Known.Take(7)), MostBots), Is.Unique);

        [Test]
        public void In_a_Cup_every_Bot_keeps_its_name_whoever_comes_or_goes()
        {
            var cup = new Cup(new[] { "City", "Desert", "Beach" }, lot: 5);
            var names = Draw(cup.NameBots(Known, new[] { "Hugo" }), 7);
            Assert.That(names, Has.None.EqualTo("Hugo"));
            cup.CountRace(new[] { "Player 0", "Bot 0" });
            Assert.That(Draw(cup.NameBots(Known, new[] { names[0], "Peter" }), 6), Is.EqualTo(names.Take(6)));
            Assert.That(Draw(cup.NameBots(Languages, Nobody), 7), Is.EqualTo(names), "also if somebody changes the language");
        }

        [Test]
        public void The_next_Cup_has_other_Bots()
        {
            var names = Enumerable.Range(0, 20).Select(lot => string.Join(" ", Draw(new Cup(new[] { "City" }, lot).NameBots(Known, Nobody), 7)));
            Assert.That(names.Distinct().Count(), Is.GreaterThan(15));
        }

        static string[] Draw(BotNames names, int bots) => Enumerable.Range(0, bots).Select(names.Of).ToArray();
    }
}
