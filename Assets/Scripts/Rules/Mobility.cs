namespace Bumpolino.Rules
{
    /// <summary>Whether a Vehicle gets on.</summary>
    public enum Mobility
    {
        /// <summary>It has moved on, or could if it wanted to.</summary>
        Free,

        /// <summary>It stands still because nobody tries to drive on. Whether it could is unknown.</summary>
        Waiting,

        /// <summary>It has fallen, is overturned or tries to drive on in vain.</summary>
        Helpless
    }
}
