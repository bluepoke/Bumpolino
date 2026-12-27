using System;

namespace Bumpolino.Rules
{
    /// <summary>What a game on the Server may be called.</summary>
    public static class GameName
    {
        /// <summary>As many as fit in the list of games.</summary>
        public const int MostLetters = 18;

        /// <summary>All that can be chosen one by one.</summary>
        public const string Letters = PlayerName.Letters;

        public static string Append(string name, char letter) => ShortText.Append(name, letter, MostLetters);

        /// <summary>What is left of it without everything that is not allowed. Empty if that is nothing.</summary>
        public static string Clean(string name) => ShortText.Clean(name, MostLetters);

        /// <summary>Whether nobody could tell the two games apart.</summary>
        public static bool AreSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
    }
}
