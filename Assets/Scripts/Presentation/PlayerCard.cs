using Bumpolino.Controls;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>A place in the menu where one Player joins and sees what they have chosen.</summary>
    sealed class PlayerCard
    {
        // As in its style.
        const float ShareOfWidth = 0.96f;
        const float RoomBesideName = 56f;

        readonly VisualElement card;
        readonly Label player;
        readonly Label join;
        readonly VisualElement choice;
        readonly Label vehicle;
        readonly VisualElement symbol;
        readonly Label howToName;
        readonly Label ready;
        readonly NamePanel naming;

        public PlayerCard(VisualElement page)
        {
            card = Add(page, new VisualElement(), "card");
            player = Add(card, new NameLabel(() => ShareOfWidth * card.layout.width - RoomBesideName), "player");
            // Between the two is the Vehicle.
            Add(card, new VisualElement(), "window");
            join = Add(card, new Label(), "join");
            choice = Add(card, new VisualElement(), "choice");
            vehicle = Add(choice, new Label(), "vehicle");
            var marker = Add(choice, new VisualElement(), "marker");
            Add(marker, new VisualElement(), "up");
            symbol = Add(marker, new VisualElement(), "symbol");
            Add(marker, new VisualElement(), "down");
            howToName = Add(choice, new Label(), "how-to-name");
            naming = new NamePanel(card);
            ready = Add(card, new Label(), "ready");
        }

        /// <param name="choiceHere">Null if nobody has joined here.</param>
        /// <param name="hasRoom">Whether somebody still can.</param>
        public void Display(int place, PlayerChoice choiceHere, bool hasRoom, PlayerMarkers markers)
        {
            player.text = Texts.NameOf(choiceHere?.Name, place + 1);
            card.EnableInClassList("taken", choiceHere != null);
            Show(join, choiceHere == null ? Texts.Get(hasRoom ? "menu.join" : "menu.no-place") : "");
            Show(choice, choiceHere is { Naming: null });
            naming.Display(choiceHere);
            Show(ready, choiceHere is { IsReady: true } ? Texts.Get("menu.ready") : "");
            if (choiceHere == null) return;

            vehicle.text = $"< {Texts.Get($"vehicle.{choiceHere.Model.name}")} >";
            Show(howToName, choiceHere.IsReady ? "" : Texts.Get("menu.how-to-name", NamePanel.KeyFor(choiceHere.Share, MenuButton.Name)));
            ShowMarker(symbol, markers.All[choiceHere.Marker]);
        }
    }
}
