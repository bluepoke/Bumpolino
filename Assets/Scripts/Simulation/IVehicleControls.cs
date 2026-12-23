namespace Bumpolino.Simulation
{
    /// <summary>Whoever decides where a Vehicle goes: the devices of a Player, a Bot or a script.</summary>
    public interface IVehicleControls
    {
        VehicleInput ReadInput();
    }
}
