using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>What a Join Code may look like. Easy to pass on by phone: only capitals and digits.</summary>
    public static class JoinCode
    {
        public const int FewestLetters = 4;
        public const int MostLetters = 8;

        /// <summary>All that can be chosen one by one.</summary>
        public const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        /// <summary>Adds a letter if it is allowed there and there is room for it.</summary>
        public static string Append(string code, char letter)
        {
            letter = char.ToUpperInvariant(letter);
            return code.Length < MostLetters && letter is (>= 'A' and <= 'Z' or >= '0' and <= '9') ? code + letter : code;
        }

        /// <summary>What is left of it without everything that is not allowed. Empty if that is nothing.</summary>
        public static string Clean(string code) => (code ?? "").Aggregate("", Append);

        /// <summary>Whether it is long enough that others don't guess it. A game without one is open to everybody.</summary>
        public static bool IsValid(string code) => code.Length >= FewestLetters && Clean(code) == code;
    }
}
