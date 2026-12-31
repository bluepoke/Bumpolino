namespace Bumpolino.Rules
{
    /// <summary>A moment of a contest that may be shown again in slow motion at the end.</summary>
    public readonly struct Highlight
    {
        /// <param name="seconds">When it happened.</param>
        /// <param name="place">m</param>
        /// <param name="hasPlayer">Whether it was not only among Bots.</param>
        /// <param name="violence">Of a Crash, in m/s.</param>
        public Highlight(HighlightKind kind, float seconds, (float x, float y, float z) place, bool hasPlayer, float violence = 0f)
        {
            Kind = kind;
            Seconds = seconds;
            Place = place;
            HasPlayer = hasPlayer;
            Violence = violence;
        }

        public HighlightKind Kind { get; }

        /// <summary>When it happened.</summary>
        public float Seconds { get; }

        /// <summary>m</summary>
        public (float x, float y, float z) Place { get; }

        /// <summary>Whether it was not only among Bots.</summary>
        public bool HasPlayer { get; }

        /// <summary>How hard the hit was, in m/s. Only of a Crash.</summary>
        public float Violence { get; }
    }
}
