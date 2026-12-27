using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>
    /// Lets one Player enter a short text, either letter by letter with their own controls or by typing on the keyboard.
    /// What the text may look like is up to whoever asks for it.
    /// </summary>
    public sealed class TextEntry
    {
        readonly DeviceShare share;
        readonly HeldButtons held;
        readonly string letters;
        readonly Func<string, char, string> append;
        readonly Keyboard typedOn;
        int letter;
        int lastUpdate;

        /// <param name="letters">All that can be chosen one by one. Small ones if each word shall begin with a capital.</param>
        /// <param name="append">Adds a letter to a text, or leaves it as it is if the letter can't be there.</param>
        /// <param name="isTyped">Only with a keyboard.</param>
        /// <param name="text">What is there already.</param>
        public TextEntry(DeviceShare share, string letters, Func<string, char, string> append, bool isTyped, string text = "")
        {
            Text = text;
            this.share = share;
            this.letters = letters;
            this.append = append;
            held = new HeldButtons(share);
            lastUpdate = Time.frameCount;
            if (!isTyped) return;
            typedOn = (Keyboard)share.Device;
            typedOn.onTextInput += Take;
        }

        /// <summary>Whether the keys are letters, and nothing else.</summary>
        public bool IsTyped => typedOn != null;

        /// <summary>As far as it has got.</summary>
        public string Text { get; private set; }

        /// <summary>The one that a Player who doesn't type is just choosing. It is not part of the text yet.</summary>
        public char Letter => Text == "" || Text[Text.Length - 1] is ' ' or '-' ? char.ToUpperInvariant(letters[letter]) : letters[letter];

        /// <summary>Does what was pressed in this frame.</summary>
        public TextEntryResult Update()
        {
            lastUpdate = Time.frameCount;
            return IsTyped ? Type() : Spell();
        }

        /// <summary>Has to be called when it is over.</summary>
        public void Close()
        {
            if (IsTyped) typedOn.onTextInput -= Take;
        }

        TextEntryResult Type()
        {
            if (typedOn.escapeKey.wasPressedThisFrame) return TextEntryResult.GivenUp;
            if (typedOn.enterKey.wasPressedThisFrame || typedOn.numpadEnterKey.wasPressedThisFrame) return TextEntryResult.Done;
            if (typedOn.backspaceKey.wasPressedThisFrame) RemoveLast();
            return TextEntryResult.Open;
        }

        TextEntryResult Spell()
        {
            if (share.Pressed(MenuButton.Back)) return TextEntryResult.GivenUp;
            if (share.Pressed(MenuButton.Confirm))
            {
                Text = append(Text, Letter);
                letter = 0;
                return TextEntryResult.Done;
            }
            if (held.IsRepeated(MenuButton.Up)) letter = (letter + letters.Length - 1) % letters.Length;
            if (held.IsRepeated(MenuButton.Down)) letter = (letter + 1) % letters.Length;
            if (share.Pressed(MenuButton.Right)) GoOn();
            if (share.Pressed(MenuButton.Left))
            {
                letter = Text == "" ? 0 : Mathf.Max(0, letters.IndexOf(Text.Substring(Text.Length - 1), StringComparison.OrdinalIgnoreCase));
                RemoveLast();
            }
            return TextEntryResult.Open;
        }

        void GoOn()
        {
            var longer = append(Text, Letter);
            if (longer == Text) return;
            Text = longer;
            letter = 0;
        }

        void RemoveLast()
        {
            if (Text != "") Text = Text.Substring(0, Text.Length - 1);
        }

        void Take(char typed)
        {
            // The menu was closed, or the Player is gone.
            if (Time.frameCount > lastUpdate + 1) Close();
            else Text = append(Text, typed);
        }
    }

    /// <summary>How far somebody has got with a text.</summary>
    public enum TextEntryResult
    {
        Open,
        Done,
        GivenUp
    }
}
