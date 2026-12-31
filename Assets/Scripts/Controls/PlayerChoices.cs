using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;

namespace Bumpolino.Controls
{
    /// <summary>Lets the Players on this PC join before a Race and choose a Vehicle, a Player Marker and a Player Name, all at the same time.</summary>
    public sealed class PlayerChoices
    {
        readonly VehicleModels models;
        readonly int markers;
        readonly GameOptions options;
        readonly List<PlayerChoice> players = new List<PlayerChoice>();
        IReadOnlyCollection<LobbyPlayer> others = new LobbyPlayer[0];

        /// <param name="markers">How many Player Markers there are.</param>
        /// <param name="options">Tell what was chosen the last time.</param>
        /// <param name="before">Those who have just raced and stay.</param>
        public PlayerChoices(VehicleModels models, int markers, GameOptions options, IEnumerable<PlayerChoice> before)
        {
            this.models = models;
            this.markers = markers;
            this.options = options;
            players.AddRange(before.Select(player => player.Again()));
        }

        /// <summary>In the order in which they have joined.</summary>
        public IReadOnlyList<PlayerChoice> Players => players;

        /// <summary>There are as many Player Markers as places in a Race.</summary>
        public bool HasRoom => players.Count < LocalPlayers.MostPlayers && players.Count + others.Count < markers;

        public bool AreAllReady => players.Count > 0 && players.All(player => player.IsReady);

        /// <summary>Those whose device is gone can't play any more.</summary>
        public void LeaveOutDisconnected()
        {
            var connected = DeviceShare.Connected().ToArray();
            players.RemoveAll(player => !connected.Contains(player.Share));
        }

        /// <summary>Does what was pressed in this frame.</summary>
        /// <param name="canGoBack">Whether there is something to do before they choose. Then the first one goes back to it instead of leaving, and so does anybody as long as nobody plays yet.</param>
        /// <returns>False if somebody goes back.</returns>
        public bool Update(bool canGoBack)
        {

            // Whoever joins now begins to choose in the next frame.
            var before = players.ToArray();
            if (canGoBack && before.Length == 0 && DeviceShare.Connected().Any(share => share.Pressed(MenuButton.Back))) return false;
            LetOthersJoin();
            // Until the end of this frame, so that the key that ends the name does nothing else.
            var typist = Typist;
            foreach (var player in before)
            {
                if (typist != null && player != typist && player.Share.Device == typist.Share.Device) continue;
                var goesBack = canGoBack && player == before[0] && !player.IsReady && player.Naming == null && player.Share.Pressed(MenuButton.Back);
                if (!goesBack) Continue(player);
                // Somebody who is just entering a name can finish that first.
                else if (players.All(other => other.Naming == null)) return false;
            }
            return true;
        }

        /// <summary>Whoever does not play yet joins by pressing a button.</summary>
        public void LetOthersJoin()
        {
            foreach (var share in DeviceShare.Connected())
                if (HasRoom && share.Device != Typist?.Share.Device && share.Pressed(MenuButton.Confirm) && !players.Any(player => player.Share.Equals(share))) Join(share);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Lets Players take part who are ready at once and have nothing to drive with. Only to measure something without anybody there.</summary>
        public void JoinWithoutDevices(int count)
        {
            for (var i = 0; i < count; i++) Join(default);
            foreach (var player in players) player.IsReady = true;
        }
#endif

        /// <summary>Whoever plays with it does so no more.</summary>
        public void Leave(DeviceShare share) => players.RemoveAll(player => player.Share.Equals(share));

        public void ThinkAgain()
        {
            foreach (var player in players) player.IsReady = false;
        }

        /// <summary>Takes over what was agreed with the other PCs.</summary>
        /// <param name="agreed">Those here with the Player Markers and the Teams that they have got, only as many as have found room. Null if there is nothing new.</param>
        /// <param name="onOtherPCs">Those on other PCs.</param>
        public void Settle(IReadOnlyList<LobbyPlayer> agreed, IReadOnlyCollection<LobbyPlayer> onOtherPCs)
        {
            others = onOtherPCs;
            if (agreed == null) return;
            if (players.Count > agreed.Count) players.RemoveRange(agreed.Count, players.Count - agreed.Count);
            for (var i = 0; i < players.Count; i++) (players[i].Marker, players[i].Team) = (agreed[i].Marker, agreed[i].Team ?? players[i].Team);
        }

        /// <summary>The one who types a name. Meanwhile the keys mean nothing else. Null if nobody does.</summary>
        PlayerChoice Typist => players.Find(player => player.Naming is { NewName: { IsTyped: true } });

        void Join(DeviceShare share)
        {
            var (model, marker) = options.ChoiceOf(players.Count);
            players.Add(new PlayerChoice(share)
            {
                Model = ModelNamed(model),
                Marker = NextFree(marker, 1),
                Team = TeamRules.Smaller(players.Select(player => player.Team).Concat(others.Select(player => player.Team ?? default)))
            });
        }

        void Continue(PlayerChoice player)
        {
            var share = player.Share;
            if (player.Naming is { } naming)
            {
                if (!naming.Update(out var chosen)) return;
                player.Naming = null;
                if (chosen != null) GiveName(player, chosen);
                // They have just removed their own.
                else if (!options.Names.Contains(player.Name)) player.Name = "";
                return;
            }
            if (share.Pressed(MenuButton.Back))
            {
                if (player.IsReady) player.IsReady = false;
                else players.Remove(player);
                return;
            }
            if (player.IsReady) return;

            if (share.Pressed(MenuButton.Left)) player.Model = models.After(player.Model, -1);
            if (share.Pressed(MenuButton.Right)) player.Model = models.After(player.Model, 1);
            if (share.Pressed(MenuButton.Up)) player.Marker = NextFree(player.Marker - 1, -1, player);
            if (share.Pressed(MenuButton.Down)) player.Marker = NextFree(player.Marker + 1, 1, player);
            if (share.Pressed(MenuButton.Confirm)) player.IsReady = true;
            else if (share.Pressed(MenuButton.Name))
                player.Naming = new NameChoice(share, options, player.Name, name => players.Any(other => other != player && PlayerName.AreSame(other.Name, name)));
        }

        /// <summary>Gives a Player a name. Whoever has played here before also gets the Vehicle Model and the Player Marker from then.</summary>
        void GiveName(PlayerChoice player, string name)
        {
            player.Name = name;
            if (name == "") return;
            if (options.ChoiceOf(name) is { } last)
            {
                player.Model = ModelNamed(last.model);
                player.Marker = NextFree(last.marker, 1, player);
                options.UseAgain(name);
            }
            else options.Remember(player);
            options.Save();
        }

        VehicleModel ModelNamed(string name) => models.All.FirstOrDefault(known => known.name == name) ?? models.All[0];

        /// <summary>The first Player Marker from there on that nobody else has. Any if others were faster and none is left.</summary>
        int NextFree(int marker, int step, PlayerChoice asking = null)
        {
            marker = (marker + markers) % markers;
            for (var i = 0; i < markers && IsTaken(); i++) marker = (marker + step + markers) % markers;
            return marker;

            bool IsTaken() => others.Any(player => player.Marker == marker) || players.Any(player => player != asking && player.Marker == marker);
        }
    }
}
