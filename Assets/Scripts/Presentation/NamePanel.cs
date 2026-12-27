using System.Collections.Generic;
using Bumpolino.Controls;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>The part of a card in the menu where a Player chooses or enters their Player Name.</summary>
    sealed class NamePanel
    {
        const int MostShown = 5;

        // Pixels for the one that is just chosen.
        const float RoomForLetter = 56f;

        readonly VisualElement panel;
        readonly VisualElement list;
        readonly List<Label> entries = new List<Label>();
        readonly VisualElement newName;
        readonly Label text;
        readonly VisualElement spelled;
        readonly Label letter;
        readonly Label question;
        readonly Label help;

        public NamePanel(VisualElement card)
        {
            panel = Add(card, new VisualElement(), "naming");
            list = Add(panel, new VisualElement(), "known-names");
            for (var i = 0; i < MostShown; i++) entries.Add(Add(list, new NameLabel(), "known-name"));
            newName = Add(panel, new VisualElement(), "new-name");
            text = Add(newName, new NameLabel(() => newName.layout.width - RoomForLetter), "new-name-text");
            spelled = Add(newName, new VisualElement(), "letter-choice");
            Add(spelled, new VisualElement(), "up");
            letter = Add(spelled, new Label(), "letter");
            Add(spelled, new VisualElement(), "down");
            question = Add(panel, new Label(), "naming-question");
            help = Add(panel, new Label(), "naming-help");
        }

        /// <summary>What a button is called on the device of a Player.</summary>
        public static string KeyFor(DeviceShare share, MenuButton button) =>
            Texts.Get($"key.{(share.IsGamepad ? "gamepad" : share.IsLeftHalfOfKeyboard ? "left" : "right")}.{button.ToString().ToLowerInvariant()}");

        /// <param name="player">Null if nobody has joined here.</param>
        public void Display(PlayerChoice player)
        {
            var naming = player?.Naming;
            Show(panel, naming != null);
            if (naming == null) return;

            var all = naming.Entries;
            var selected = naming.Selected;
            Show(newName, naming.NewName != null);
            Show(list, naming.NewName == null && !naming.IsRemoving);
            if (naming.NewName is { } entry) ShowNewName(entry);
            else ShowList(all, selected);
            Show(question, naming.IsRemoving ? Texts.Get("menu.remove-name", all[selected].Name) : naming.IsRefused ? Texts.Get("menu.name-is-taken") : "");
            help.text = Help(player.Share, naming, all[selected]);
        }

        void ShowNewName(TextEntry entry)
        {
            Show(spelled, !entry.IsTyped);
            // A space at the end would not be seen, and the cursor tells that something can be typed.
            text.text = entry.Text.Replace(' ', '\u00A0') + (entry.IsTyped ? "_" : "");
            letter.text = entry.Letter == ' ' ? "_" : entry.Letter.ToString();
        }

        /// <summary>As many as there is room for, with the selected one in the middle if possible.</summary>
        void ShowList(IReadOnlyList<NameEntry> all, int selected)
        {
            var first = Mathf.Clamp(selected - MostShown / 2, 0, Mathf.Max(0, all.Count - MostShown));
            for (var i = 0; i < entries.Count; i++)
            {
                var number = first + i;
                Show(entries[i], number >= all.Count ? "" : TextFor(all[number]));
                entries[i].EnableInClassList("selected", number == selected);
                entries[i].EnableInClassList("is-known", number < all.Count && all[number].Way == NameWay.Known);
            }
        }

        static string TextFor(NameEntry entry) => entry.Way switch
        {
            NameWay.Typed => Texts.Get("menu.type-name"),
            NameWay.Spelled => Texts.Get("menu.spell-name"),
            NameWay.None => Texts.Get("menu.no-name"),
            _ => entry.Name
        };

        static string Help(DeviceShare share, NameChoice naming, NameEntry selected)
        {
            if (naming.NewName is { IsTyped: true }) return Texts.Get("menu.how-to-type");
            var (confirm, back) = (KeyFor(share, MenuButton.Confirm), KeyFor(share, MenuButton.Back));
            if (naming.NewName != null) return Texts.Get("menu.how-to-spell", confirm);
            if (naming.IsRemoving) return Texts.Get("menu.how-to-remove", confirm, back);
            return selected.Way == NameWay.Known ? Texts.Get("menu.how-to-forget", KeyFor(share, MenuButton.Name)) : Texts.Get("menu.how-to-go-back", back);
        }
    }
}
