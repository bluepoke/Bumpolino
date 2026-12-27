using System;

namespace Bumpolino.Rules
{
    /// <summary>What a Player Name may look like. Those from other PCs are not trusted.</summary>
    public static class PlayerName
    {
        public const int MostLetters = 12;

        /// <summary>All that can be chosen one by one, beginning with a space.</summary>
        public const string Letters = " abcdefghijklmnopqrstuvwxyzäöüß0123456789-";

        // The end of the Latin letters with accents. The font of the game has no others.
        const char LastLetter = '\u024F';

        /// <summary>Nothing that could be taken for formatting.</summary>
        public static bool Allows(char letter) => letter is ' ' or '-' || letter <= LastLetter && char.IsLetterOrDigit(letter);

        /// <summary>Adds a letter if it is allowed there and there is room for it.</summary>
        public static string Append(string name, char letter)
        {
            var isUseless = letter == ' ' && (name.Length == 0 || name[name.Length - 1] == ' ');
            return !Allows(letter) || isUseless || name.Length >= MostLetters ? name : name + letter;
        }

        /// <summary>What is left of it without everything that is not allowed. Empty if that is nothing.</summary>
        public static string Clean(string name)
        {
            var clean = "";
            foreach (var letter in name ?? "") clean = Append(clean, letter);
            return clean.TrimEnd();
        }

        /// <summary>Whether two Players would have the same name. Never if they have none.</summary>
        public static bool AreSame(string one, string other) => !string.IsNullOrEmpty(one) && string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
    }
}
