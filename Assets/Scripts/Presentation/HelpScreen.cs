using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>Explains on several pages how to drive, what the Power-Ups do, how the Vehicle Models differ, what else to know before the first Race and what a Derby, a Knockout and Autoball are.</summary>
    sealed class HelpScreen
    {
        const int LampsOfLights = 3;

        readonly VisualElement screen;
        readonly InputActionAsset actions;
        readonly VehicleModels models;
        readonly (string heading, Action<VisualElement> fill)[] pages;
        int page;
        int? shown;

        public HelpScreen(VisualElement screen, InputActionAsset actions, VehicleModels models)
        {
            this.screen = screen;
            this.actions = actions;
            this.models = models;
            pages = new (string, Action<VisualElement>)[] { ("help.controls", AddControls), ("help.power-ups", AddPowerUps), ("help.vehicles", AddVehicles), ("help.race", AddGoodToKnow), ("help.derby", AddDerby), ("help.knockout", AddKnockout), ("help.autoball", AddAutoball) };
        }

        public bool IsOnLastPage => page == pages.Length - 1;

        public void GoToFirstPage() => page = 0;

        /// <summary>Over the last page to the first one and the other way round.</summary>
        public void Turn(int steps) => page = (page + steps + pages.Length) % pages.Length;

        public void Display(bool isOpen)
        {
            Show(screen, isOpen);
            var wanted = isOpen ? page : (int?)null;
            if (wanted == shown) return;
            shown = wanted;
            // Each time afresh, because the language can be another one now.
            screen.Clear();
            if (!isOpen) return;
            Label(screen, "help-heading", $"< {Texts.Get(pages[page].heading)} >").AddToClassList("plate");
            pages[page].fill(Add(screen, new VisualElement(), "help-page"));
            var dots = Add(screen, new VisualElement(), "help-dots");
            for (var i = 0; i < pages.Length; i++) Add(dots, new VisualElement(), "help-dot").EnableInClassList("here", i == page);
        }

        void AddControls(VisualElement page)
        {
            var heading = Line("");
            foreach (var group in DrivingButtons.Groups) Label(heading, "help-device", Texts.Get($"help.{group}"));
            foreach (DrivingAction action in Enum.GetValues(typeof(DrivingAction)))
            {
                var line = Line(Texts.Get($"help.{action}"));
                foreach (var group in DrivingButtons.Groups)
                {
                    var keys = Add(line, new VisualElement(), "help-keys");
                    foreach (var button in DrivingButtons.For(actions, action, group)) Label(keys, "help-key", NameOf(button));
                }
            }

            var pause = Line(Texts.Get("help.pause"));
            foreach (var group in DrivingButtons.Groups) Label(Add(pause, new VisualElement(), "help-keys"), "help-key", NameOf(DrivingButtons.ToPause(group)));

            VisualElement Line(string caption)
            {
                var line = Add(page, new VisualElement(), "help-line");
                Label(line, "help-action", caption);
                return line;
            }
        }

        static string NameOf(string button) => button.Length == 1 ? button.ToUpperInvariant() : Texts.Get($"control.{button}");

        static void AddPowerUps(VisualElement page)
        {
            page.AddToClassList("help-power-ups");
            foreach (var kind in Enum.GetValues(typeof(PowerUp)).Cast<PowerUp>().Where(kind => kind != PowerUp.None))
            {
                var card = Add(page, new VisualElement(), "help-power-up");
                card.AddToClassList("plate");
                ShowPowerUp(Add(card, new VisualElement(), "help-symbol"), kind);
                AddTexts(Add(card, new VisualElement(), "help-texts"), $"power-up.{kind}");
            }
        }

        void AddVehicles(VisualElement page)
        {
            page.AddToClassList("help-vehicles");
            foreach (var model in models.All)
            {
                var card = Add(page, new VisualElement(), "help-vehicle");
                card.AddToClassList("plate");
                AddTexts(Add(card, new VisualElement(), "help-texts"), $"vehicle.{model.name}");
            }
        }

        static void AddGoodToKnow(VisualElement page)
        {
            var cards = Add(page, new VisualElement(), "help-cards");
            cards.AddToClassList("four");
            cards.AddToClassList("noted");
            var refuelling = Card(cards, "refuelling");
            Picture(refuelling, "fuel-ring");
            Picture(refuelling, "refuelling-bay");
            AddTexts(refuelling, "help.refuelling");
            var boost = Card(cards, "start-boost");
            AddLights(boost, "red", "help.wait");
            AddLights(boost, "green", "help.now");
            AddTexts(boost, "help.start-boost");
            var guide = Card(cards, "checkpoint-guide");
            Picture(guide, "guide-arrow");
            Picture(guide, "guide-arch");
            AddTexts(guide, "help.checkpoint-guide");
            var harbour = Card(cards, "cannonballs");
            Picture(harbour, "landing-mark");
            Picture(harbour, "kraken");
            AddTexts(harbour, "help.cannonballs");
            Label(Card(page, "note"), "help-about", Texts.Get("help.preferences"));
        }

        static void AddDerby(VisualElement page) => AddPictures(page, "derby", "bump", "crash", "three-minutes");

        static void AddKnockout(VisualElement page) => AddPictures(page, "knockout", "last-one", "ejector-seat", "balloon", "one-left");

        static void AddAutoball(VisualElement page) => AddPictures(page, "autoball", "teams", "goal", "next-goal");

        /// <summary>A card with a picture and a text for each.</summary>
        static void AddPictures(VisualElement page, string contest, params string[] cards)
        {
            page.AddToClassList("help-cards");
            page.EnableInClassList("four", cards.Length == 4);
            foreach (var about in cards)
            {
                var card = Card(page, about);
                Picture(card, $"{contest}-{about}");
                AddTexts(card, $"help.{about}");
            }
        }

        static VisualElement Card(VisualElement page, string about)
        {
            var card = Add(page, new VisualElement(), "help-card");
            card.AddToClassList("plate");
            card.AddToClassList(about);
            return card;
        }

        static void Picture(VisualElement card, string of) => Add(card, new VisualElement(), "help-picture").AddToClassList(of);

        /// <summary>The traffic lights of the start and what to do then.</summary>
        static void AddLights(VisualElement card, string colour, string what)
        {
            var picture = Add(card, new VisualElement(), "help-picture");
            var lights = Add(picture, new VisualElement(), "lights");
            for (var i = 0; i < LampsOfLights; i++) Add(lights, new VisualElement(), "lamp").AddToClassList(colour);
            Label(picture, "help-moment", Texts.Get(what));
        }

        /// <param name="key">Of the heading. What there is to say about it has the same one with ".about" behind it.</param>
        static void AddTexts(VisualElement card, string key)
        {
            Label(card, "help-name", Texts.Get(key));
            Label(card, "help-about", Texts.Get($"{key}.about"));
        }

        static Label Label(VisualElement parent, string kind, string text)
        {
            var label = Add(parent, new Label(), kind);
            label.text = text;
            return label;
        }
    }
}
