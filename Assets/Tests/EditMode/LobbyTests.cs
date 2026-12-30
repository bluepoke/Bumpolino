using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    public class LobbyTests
    {
        [Test]
        public void Several_PCs_bring_several_Players_each()
        {
            var lobby = new Lobby();
            Assert.That(lobby.TrySettle(1, Wish(0), Wish(1)), Is.True);
            Assert.That(lobby.TrySettle(2, Wish(2), Wish(3), Wish(4)), Is.True);
            Assert.That(lobby.Players.Select(player => player.PC), Is.EqualTo(new[] { 1, 1, 2, 2, 2 }));
            Assert.That(Markers(lobby), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
        }

        [Test]
        public void Whoever_asks_first_gets_the_Player_Marker_and_the_other_one_the_next_free_one()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(3), Wish(4));
            lobby.TrySettle(2, Wish(3), Wish(5));
            Assert.That(Markers(lobby), Is.EqualTo(new[] { 3, 4, 5, 6 }), "the second Player of the second PC gives way to the first");

            lobby.TrySettle(1, Wish(3), Wish(5));
            Assert.That(Markers(lobby), Is.EqualTo(new[] { 3, 7, 5, 6 }), "nobody loses one they already have");
        }

        [Test]
        public void The_last_free_Player_Marker_is_found_beyond_the_end()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(4), Wish(5), Wish(6), Wish(7));
            lobby.TrySettle(2, Wish(7), Wish(7), Wish(7), Wish(7));
            Assert.That(Markers(lobby).Skip(4), Is.EqualTo(new[] { 0, 1, 2, 3 }));
        }

        [Test]
        public void A_PC_only_comes_in_if_there_is_room_for_all_its_Players()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0), Wish(1), Wish(2), Wish(3));
            lobby.TrySettle(2, Wish(4), Wish(5), Wish(6));
            Assert.That(lobby.TrySettle(3, Wish(0), Wish(1)), Is.False);
            Assert.That(lobby.Players.Count, Is.EqualTo(7));
            Assert.That(lobby.TrySettle(3, Wish(0)), Is.True);
            Assert.That(lobby.TrySettle(4, Wish(0)), Is.False, "eight are the most");
        }

        [Test]
        public void Whoever_came_first_leads_until_they_are_gone()
        {
            var lobby = new Lobby();
            Assert.That(lobby.Leader, Is.Zero);
            lobby.TrySettle(7, Wish(0));
            lobby.TrySettle(3, Wish(1));
            lobby.TrySettle(5, Wish(2));
            Assert.That(lobby.Leader, Is.EqualTo(7));
            lobby.Leave(7);
            Assert.That(lobby.Leader, Is.EqualTo(3), "nobody is there who could start");
            lobby.TrySettle(7, Wish(0));
            Assert.That(lobby.Leader, Is.EqualTo(7));

            lobby.Disconnect(7);
            Assert.That(lobby.Leader, Is.EqualTo(3));
            Assert.That(lobby.Players.Count, Is.EqualTo(2));
            lobby.TrySettle(7, Wish(0));
            Assert.That(lobby.Leader, Is.EqualTo(3), "whoever comes back is the last one");
        }

        [Test]
        public void The_Players_of_all_PCs_are_shared_out_evenly_to_the_Teams_and_stay_there()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0));
            lobby.TrySettle(2, Wish(1));
            lobby.TrySettle(3, Wish(2), Wish(3), Wish(4));
            Assert.That(TeamsIn(lobby), Is.EqualTo(new[] { Team.Stripes, Team.Dots, Team.Stripes, Team.Dots, Team.Stripes }));
            lobby.TrySettle(2, Wish(5));
            lobby.Leave(1);
            lobby.TrySettle(3, Wish(2), Wish(3), Wish(6));
            Assert.That(TeamsIn(lobby), Is.EqualTo(new[] { Team.Dots, Team.Stripes, Team.Dots, Team.Stripes }), "whatever else they change and whoever leaves");
            lobby.TrySettle(3, Wish(3), Wish(6));
            Assert.That(TeamsIn(lobby), Is.EqualTo(new[] { Team.Dots, Team.Dots, Team.Stripes }), "also on the same PC");
        }

        [Test]
        public void Everybody_can_change_their_Team_and_nobody_else_has_to_give_way()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0), Wish(1));
            lobby.TrySettle(2, Wish(2, Team.Dots));
            Assert.That(TeamsIn(lobby), Is.EqualTo(new[] { Team.Stripes, Team.Dots, Team.Dots }));
            lobby.TrySettle(1, Wish(0, Team.Dots), Wish(1));
            Assert.That(TeamsIn(lobby), Is.EqualTo(new[] { Team.Dots, Team.Dots, Team.Dots }));
            lobby.TrySettle(2, Wish(2, Team.Stripes));
            Assert.That(TeamsIn(lobby), Is.EqualTo(new[] { Team.Dots, Team.Dots, Team.Stripes }));
        }

        [Test]
        public void No_PC_brings_nobody_or_more_than_four()
        {
            var lobby = new Lobby();
            Assert.That(lobby.TrySettle(1), Is.False);
            Assert.That(lobby.TrySettle(1, Wish(0), Wish(1), Wish(2), Wish(3), Wish(4)), Is.False);
            Assert.That(lobby.Players, Is.Empty);
        }

        [Test]
        public void Only_as_many_Players_join_later_as_there_is_room_for()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0), Wish(1), Wish(2), Wish(3));
            lobby.TrySettle(2, Wish(4), Wish(5), Wish(6));
            lobby.TrySettle(3, Wish(7));
            Assert.That(lobby.TrySettle(3, Wish(7), Wish(0)), Is.True, "the PC stays");
            Assert.That(lobby.Players.Count(player => player.PC == 3), Is.EqualTo(1));
        }

        [Test]
        public void Whoever_comes_back_gets_their_Player_Markers_again_if_they_are_still_free()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0));
            lobby.TrySettle(2, Wish(3), Wish(5));
            lobby.Leave(2);
            lobby.TrySettle(3, Wish(5));
            Assert.That(lobby.TrySettle(4, Wish(3), Wish(5)), Is.True);
            Assert.That(Markers(lobby), Is.EqualTo(new[] { 0, 5, 3, 6 }));
        }

        [Test]
        public void Whoever_leaves_makes_room()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0));
            lobby.TrySettle(2, Wish(1));
            lobby.Leave(1);
            Assert.That(lobby.Players.Select(player => player.PC), Is.EqualTo(new[] { 2 }));
            lobby.TrySettle(3, Wish(0));
            Assert.That(Markers(lobby), Is.EqualTo(new[] { 1, 0 }));
        }

        [Test]
        public void A_PC_is_ready_once_all_of_its_Players_are()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(0, isReady: true));
            lobby.TrySettle(2, Wish(1, isReady: true), Wish(2));
            Assert.That(lobby.ReadyPCs, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void A_Player_Marker_that_does_not_exist_becomes_one_that_does()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, Wish(-3), Wish(int.MaxValue), Wish(int.MinValue));
            Assert.That(Markers(lobby), Is.All.InRange(0, 7));
            Assert.That(Markers(lobby).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void Names_are_kept_but_never_trusted()
        {
            var lobby = new Lobby();
            lobby.TrySettle(1, new LobbyPlayer { Marker = 0, Name = "Anna" }, new LobbyPlayer { Marker = 1, Name = "<size=900>A name without end" }, new LobbyPlayer { Marker = 2 });
            Assert.That(lobby.Players.Select(player => player.Name), Is.EqualTo(new[] { "Anna", "size900A nam", "" }));
        }

        static LobbyPlayer Wish(int marker, Team? team = null, bool isReady = false) => new LobbyPlayer { Marker = marker, Team = team, IsReady = isReady };

        static Team?[] TeamsIn(Lobby lobby) => lobby.Players.Select(player => player.Team).ToArray();

        static int[] Markers(Lobby lobby) => lobby.Players.Select(player => player.Marker).ToArray();
    }
}
