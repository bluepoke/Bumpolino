using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;

namespace Bumpolino.Controls
{
    /// <summary>Lets the Players on this PC join before a Race and choose a Vehicle and a Player Marker, all at the same time.</summary>
    public sealed class PlayerChoices
    {
        readonly VehicleModels models;
        readonly int markers;
        readonly GameOptions options;
        readonly List<PlayerChoice> players = new List<PlayerChoice>();

        /// <param name="markers">How many Player Markers there are.</param>
        /// <param name="options">Tell what was chosen the last time.</param>
        /// <param name="before">Those who have just raced and stay.</param>
        public PlayerChoices(VehicleModels models, int markers, GameOptions options, IEnumerable<PlayerChoice> before)
        {
            this.models = models;
            this.markers = markers;
            this.options = options;
            foreach (var player in before) players.Add(new PlayerChoice(player.Share) { Model = player.Model, Marker = player.Marker });
        }

        /// <summary>In the order in which they have joined.</summary>
        public IReadOnlyList<PlayerChoice> Players => players;

        public bool HasRoom => players.Count < LocalPlayers.MostPlayers;

        public bool AreAllReady => players.Count > 0 && players.All(player => player.IsReady);

        /// <summary>Those whose device is gone can't play any more.</summary>
        public void LeaveOutDisconnected()
        {
            var connected = DeviceShare.Connected().ToArray();
            players.RemoveAll(player => !connected.Contains(player.Share));
        }

        /// <summary>Does what was pressed in this frame.</summary>
        public void Update()
        {
            // Whoever joins now begins to choose in the next frame.
            var before = players.ToArray();
            LetOthersJoin();
            foreach (var player in before) Continue(player);
        }

        /// <summary>Whoever does not play yet joins by pressing a button.</summary>
        public void LetOthersJoin()
        {
            foreach (var share in DeviceShare.Connected())
                if (HasRoom && share.Pressed(MenuButton.Confirm) && !players.Any(player => player.Share.Equals(share))) Join(share);
        }

        public void ThinkAgain()
        {
            foreach (var player in players) player.IsReady = false;
        }

        void Join(DeviceShare share)
        {
            var (model, marker) = options.ChoiceOf(players.Count);
            players.Add(new PlayerChoice(share)
            {
                Model = models.All.FirstOrDefault(known => known.name == model) ?? models.All[0],
                Marker = NextFree(marker, 1)
            });
        }

        void Continue(PlayerChoice player)
        {
            var share = player.Share;
            if (share.Pressed(MenuButton.Back))
            {
                if (player.IsReady) player.IsReady = false;
                else players.Remove(player);
                return;
            }
            if (player.IsReady) return;

            if (share.Pressed(MenuButton.Left)) player.Model = models.After(player.Model, -1);
            if (share.Pressed(MenuButton.Right)) player.Model = models.After(player.Model, 1);
            if (share.Pressed(MenuButton.Up)) player.Marker = NextFree(player.Marker - 1, -1);
            if (share.Pressed(MenuButton.Down)) player.Marker = NextFree(player.Marker + 1, 1);
            if (share.Pressed(MenuButton.Confirm)) player.IsReady = true;
        }

        /// <summary>The first Player Marker from there on that nobody has. There are more of them than Players.</summary>
        int NextFree(int marker, int step)
        {
            marker = (marker + markers) % markers;
            while (players.Any(player => player.Marker == marker)) marker = (marker + step + markers) % markers;
            return marker;
        }
    }
}
