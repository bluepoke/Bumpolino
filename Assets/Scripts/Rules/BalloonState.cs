namespace Bumpolino.Rules
{
    /// <summary>What there is to know about the Balloon of a Player who is out of a Knockout. Only changes when something happens, so it costs a network game next to nothing.</summary>
    public struct BalloonState
    {
        /// <summary>Whether the Player has one already.</summary>
        public bool IsThere;

        /// <summary>The number of the Player Marker of the Vehicle that it hovers in front of.</summary>
        public int Above;

        /// <summary>When the next tomato can be dropped, in seconds since the green light.</summary>
        public float ReadyAt;

        /// <summary>Whether the Player still steers since it went to another Vehicle.</summary>
        public bool IsSteering;

        /// <summary>Whether the Player still holds the button for the Power-Up.</summary>
        public bool IsButtonDown;
    }
}
