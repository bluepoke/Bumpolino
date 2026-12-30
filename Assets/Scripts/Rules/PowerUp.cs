namespace Bumpolino.Rules
{
    /// <summary>What a crate on the Track can contain.</summary>
    public enum PowerUp
    {
        None,

        /// <summary>A burst of speed.</summary>
        Turbo,

        /// <summary>Leaves a slippery patch behind.</summary>
        OilSlick,

        /// <summary>Protects from Bumps, Crashes and the Power-Ups of others.</summary>
        Shield,

        /// <summary>Makes the Vehicle larger and so heavy that its Bumps are harder.</summary>
        GiantCar,

        /// <summary>Hops over whatever is in the way.</summary>
        JumpSpring,

        /// <summary>Pushes the Vehicle ahead away.</summary>
        BoxingGlove,

        /// <summary>Pulls the Vehicle towards the one ahead.</summary>
        Magnet,

        /// <summary>Flies to whoever is first and bothers the Driver there.</summary>
        BeeSwarm,

        /// <summary>Pushes everybody around away and gives them a fright. Also chases bees away.</summary>
        ScareHorn,

        /// <summary>Swaps places with the Vehicle one position ahead.</summary>
        Swap
    }
}
