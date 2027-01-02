using System.Collections.Generic;
using Bumpolino.Controls;
using Bumpolino.Rules;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the Players on all PCs of a network game with their Player Markers, and who is still choosing.</summary>
    sealed class LobbyDisplay
    {
        readonly VisualElement page;
        readonly PlayerMarkers markers;
        readonly List<(VisualElement plate, VisualElement symbol, Label name, Label state, VisualElement team)> places = new List<(VisualElement, VisualElement, Label, Label, VisualElement)>();

        public LobbyDisplay(VisualElement page, PlayerMarkers markers)
        {
            this.page = page;
            this.markers = markers;
            for (var i = 0; i < Lobby.MostPlayers; i++)
            {
                var plate = Add(page, new VisualElement(), "lobby-player");
                plate.AddToClassList("plate");
                var symbol = Add(plate, new VisualElement(), "symbol");
                var texts = Add(plate, new VisualElement(), "texts");
                places.Add((plate, symbol, Add(texts, new NameLabel(), "lobby-player-name"), Add(texts, new Label(), "lobby-player-state"), Add(plate, new VisualElement(), "team")));
            }
        }

        /// <param name="players">Null outside of a network game.</param>
        /// <param name="showsTeams">Whether they are going to play for one.</param>
        public void Display(IReadOnlyList<LobbyPlayer> players, bool showsTeams)
        {
            Show(page, players != null);
            if (players == null) return;
            for (var i = 0; i < places.Count; i++)
            {
                var (plate, symbol, name, state, team) = places[i];
                Show(plate, i < players.Count);
                if (i >= players.Count) continue;
                ShowMarker(symbol, markers.All[players[i].Marker]);
                name.text = Texts.NameOf(players[i].Name, i + 1);
                state.text = Texts.Get(players[i].IsReady ? "menu.ready" : "menu.choosing");
                plate.EnableInClassList("is-ready", players[i].IsReady);
                Show(team, showsTeams);
                ShowTeam(team, players[i].Team ?? default);
            }
        }
    }
}
