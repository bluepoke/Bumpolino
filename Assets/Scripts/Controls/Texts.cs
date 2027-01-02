using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Everything the game says, in the language of this PC. Each language is a file with a line "key = text" for each text.</summary>
    public static class Texts
    {
        const string Folder = "Texts";
        const string Usual = "English";
        const string BeginningOfBotNames = "bot.name.";

        static string language;
        static Dictionary<string, string> texts;

        /// <summary>The names of the files.</summary>
        public static IReadOnlyList<string> Languages => Resources.LoadAll<TextAsset>(Folder).Select(file => file.name).OrderBy(name => name).ToArray();

        /// <summary>The one that was set in the menu, or else the one of Windows if the game knows it.</summary>
        public static string Language
        {
            get
            {
                if (language == null) Language = FirstKnown(GameOptions.Load().Language, Application.systemLanguage.ToString());
                return language;
            }
            set
            {
                texts = Read(Resources.Load<TextAsset>($"{Folder}/{value}").text);
                language = value;
            }
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => language = null;

        /// <param name="values">Go into the text at {0}, {1} and so on.</param>
        public static string Get(string key, params object[] values)
        {
            _ = Language;
            if (texts.TryGetValue(key, out var text)) return values.Length == 0 ? text : string.Format(text, values);
            Debug.LogError($"There is no text for \"{key}\" in {language}");
            return key;
        }

        /// <summary>What a kind of contest calls something that they all have, such as another one of its kind.</summary>
        public static string Get(ContestKind contest, string what, params object[] values) => Get($"{contest.ToString().ToLowerInvariant()}.{what}", values);

        /// <summary>What a Player is called on the screen: by their Player Name, or by their number if they have none.</summary>
        public static string NameOf(string playerName, int number) => string.IsNullOrEmpty(playerName) ? Get("player", number) : playerName;

        /// <summary>All that a Bot can be called in the language of this PC.</summary>
        public static IReadOnlyList<string> BotNames
        {
            get
            {
                _ = Language;
                return texts.Where(text => text.Key.StartsWith(BeginningOfBotNames, StringComparison.Ordinal)).Select(text => text.Value).ToArray();
            }
        }

        public static Dictionary<string, string> Read(string file) =>
            file.Split('\n').Select(line => line.Split('=', 2)).Where(parts => parts.Length == 2)
                .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.Ordinal);

        static string FirstKnown(params string[] wanted) => wanted.FirstOrDefault(Languages.Contains) ?? Usual;
    }
}
