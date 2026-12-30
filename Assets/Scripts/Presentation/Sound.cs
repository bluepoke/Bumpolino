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

        /// <summary>Gibberish of a Driver who was Bumped, or whom the bees or a tomato have reached.</summary>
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

        /// <summary>Of the spectators close to a Bump, or in Autoball to a Crash.</summary>
        Cheer,

        /// <summary>Of all spectators at a Crash in a Derby.</summary>
        LoudCheer,

        /// <summary>Of the bumper car rink, at the start and at the end.</summary>
        FunfairHorn,

        Magnet,

        /// <summary>The bees take off.</summary>
        BeeSwarm,
        ScareHorn,

        /// <summary>Throws somebody out of a Knockout.</summary>
        EjectorSeat,

        /// <summary>Of the Fort in the pirate harbour.</summary>
        FortCannon,

        /// <summary>A cannonball lands on the road.</summary>
        CannonballImpact,

        /// <summary>Two Vehicles swap places.</summary>
        Swap,

        /// <summary>Opens above whoever was thrown out.</summary>
        Balloon,

        /// <summary>Is dropped.</summary>
        Tomato,

        /// <summary>A tomato lands.</summary>
        Splat,

        /// <summary>Of the stadium, at a Goal.</summary>
        StadiumHorn,

        /// <summary>Of all spectators at a Goal.</summary>
        GoalRoar
    }
}
