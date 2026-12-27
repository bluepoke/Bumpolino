namespace Bumpolino.Rules
{
    /// <summary>Guards a game with a Join Code. After a few wrong ones it takes its time, so that nobody gets in by trying.</summary>
    public sealed class CodeCheck
    {
        const int MistakesAtOnce = 5;
        const float SecondsPerMistake = 3f;

        readonly string code;
        float mistakesLeft = MistakesAtOnce;
        float checkedAt;

        /// <param name="code">Empty if everybody can join.</param>
        public CodeCheck(string code) => this.code = code;

        /// <param name="now">s</param>
        /// <returns>Null if there were too many wrong ones, so that this one has to be checked later.</returns>
        public bool? IsRight(string given, float now)
        {
            if (code == "") return true;
            mistakesLeft = System.Math.Min(MistakesAtOnce, mistakesLeft + (now - checkedAt) / SecondsPerMistake);
            checkedAt = now;
            if (mistakesLeft < 1f) return null;
            if (JoinCode.Clean(given) == code) return true;
            mistakesLeft--;
            return false;
        }
    }
}
