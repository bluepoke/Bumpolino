using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>How the Players are shared out to the Teams in Autoball, and when it can't be started.</summary>
    public class TeamTests
    {
        [Test]
        public void Whoever_comes_gets_the_smaller_Team()
        {
            Assert.That(TeamRules.Smaller(Teams("")), Is.EqualTo(Team.Stripes));
            Assert.That(TeamRules.Smaller(Teams("S")), Is.EqualTo(Team.Dots));
            Assert.That(TeamRules.Smaller(Teams("SD")), Is.EqualTo(Team.Stripes));
            Assert.That(TeamRules.Smaller(Teams("DDS")), Is.EqualTo(Team.Stripes));
        }

        [TestCase("S"), TestCase("SSS"), TestCase("DD"), TestCase("SDSDSD"), TestCase("SSSD")]
        public void Bots_make_up_for_an_empty_or_smaller_Team(string players) => Assert.That(TeamRules.ProblemWith(Teams(players), hasBots: true), Is.Null);

        [Test]
        public void Without_Bots_the_Teams_may_differ_but_none_may_be_empty()
        {
            Assert.That(TeamRules.ProblemWith(Teams("SSSD"), hasBots: false), Is.Null);
            Assert.That(TeamRules.ProblemWith(Teams("SSS"), hasBots: false), Is.EqualTo(StartProblem.EmptyTeam));
            Assert.That(TeamRules.ProblemWith(Teams("D"), hasBots: false), Is.EqualTo(StartProblem.EmptyTeam));
        }

        [Test]
        public void There_are_three_in_a_Team_and_six_in_all_at_the_most([Values] bool hasBots)
        {
            Assert.That(TeamRules.ProblemWith(Teams("SSSSD"), hasBots), Is.EqualTo(StartProblem.TooManyInTeam));
            Assert.That(TeamRules.ProblemWith(Teams("DDDD"), hasBots), Is.EqualTo(StartProblem.TooManyInTeam));
            Assert.That(TeamRules.ProblemWith(Teams("SDSDSDS"), hasBots), Is.EqualTo(StartProblem.TooManyPlayers), "changing the Team would not help");
        }

        static Team[] Teams(string players) => players.Select(player => player == 'S' ? Team.Stripes : Team.Dots).ToArray();
    }
}
