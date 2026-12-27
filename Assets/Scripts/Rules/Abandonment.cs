namespace Bumpolino.Rules
{
    /// <summary>Tells when a game on the Server is of no use any more.</summary>
    public sealed class Abandonment
    {
        // For somebody who has only lost the connection for a moment.
        const float SecondsToReturn = 10f;
        const float SecondsToArrive = 20f;

        float? emptySince;
        bool wasUsed;

        /// <param name="now">s</param>
        public bool IsAbandoned(bool isAnybodyHere, float now)
        {
            wasUsed |= isAnybodyHere;
            if (isAnybodyHere) emptySince = null;
            else emptySince ??= now;
            return now - emptySince >= (wasUsed ? SecondsToReturn : SecondsToArrive);
        }
    }
}
