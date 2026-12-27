namespace Bumpolino.Rules
{
    /// <summary>What can be written in names. Those from other PCs are not trusted.</summary>
    static class ShortText
    {
        // The end of the Latin letters with accents. The font of the game has no others.
        const char LastLetter = '\u024F';

        /// <summary>Nothing that could be taken for formatting.</summary>
        public static bool Allows(char letter) => letter is ' ' or '-' || letter <= LastLetter && char.IsLetterOrDigit(letter);

        /// <summary>Adds a letter if it is allowed there and there is room for it.</summary>
        public static string Append(string text, char letter, int mostLetters)
        {
            var isUseless = letter == ' ' && (text.Length == 0 || text[text.Length - 1] == ' ');
            return !Allows(letter) || isUseless || text.Length >= mostLetters ? text : text + letter;
        }

        /// <summary>What is left of it without everything that is not allowed. Empty if that is nothing.</summary>
        public static string Clean(string text, int mostLetters)
        {
            var clean = "";
            foreach (var letter in text ?? "") clean = Append(clean, letter, mostLetters);
            return clean.TrimEnd();
        }
    }
}
