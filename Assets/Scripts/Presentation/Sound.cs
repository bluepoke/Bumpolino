namespace Bumpolino.Presentation
{
    /// <summary>What is heard once, whenever it happens.</summary>
    public enum Sound
    {
        RedLight,
        GreenLight,
        StartBoost,

        HitVehicle,
        HitWall,
        HitLooseObstacle,
        Crash,

        /// <summary>Of the Driver on the way out of the Vehicle.</summary>
        Scream,

        /// <summary>The Driver lands on the ground.</summary>
        Thud,
        HeadShake,

        /// <summary>Gibberish of a Driver who was Bumped.</summary>
        Swearing,

        /// <summary>A Power-Up out of its crate.</summary>
        Collect,
        Turbo,
        OilSlick,
        Shield,
        GiantCar,
        JumpSpring,
        BoxingGlove,

        /// <summary>The Vehicle has driven into an oil slick.</summary>
        Slip,
        TankFull,

        /// <summary>Beside the finish line, throws confetti for the winner.</summary>
        ConfettiCannon,

        /// <summary>Of the spectators close to a Bump.</summary>
        Cheer,

        /// <summary>Of all spectators at a Crash.</summary>
        LoudCheer,

        /// <summary>Of the bumper car rink, at the start and at the end.</summary>
        FunfairHorn,

        /// <summary>Of the Fort in the pirate harbour.</summary>
        FortCannon,

        /// <summary>A cannonball lands on the road.</summary>
        CannonballImpact
    }
}
