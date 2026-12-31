namespace Bumpolino.Controls
{
    /// <summary>Who can take part besides the Players on this PC.</summary>
    public enum PlayedOn
    {
        /// <summary>Nobody.</summary>
        ThisPC,

        /// <summary>Those on other PCs of the LAN.</summary>
        Lan,

        /// <summary>Those on other PCs on the internet.</summary>
        Server
    }
}
