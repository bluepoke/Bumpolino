using System.Collections.Generic;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Drives a Vehicle in a network game. The Host decides where it is. Every other PC predicts all
    /// Vehicles, because a Bump can only be predicted if both of them are.
    /// </summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed partial class NetworkVehicle : GhostBehaviour
    {
        // Longer than a hiccup in the connection, shorter than it takes to notice a PC that is gone.
        const int LongestWithoutInput = 30;

        GhostField<int> place;
        GhostField<int> localPlayer;

        // The other PCs don't get the commands of this Vehicle. They assume that it keeps doing what
        // it did last.
        GhostField<VehicleCommand> lastCommand;

        // Decided by the Host alone. A predicted Bump might turn out not to have happened.
        GhostField<int> bumpsTaken;

        // Only the Host starts one. How it goes on is predicted, because the Vehicle can't be driven meanwhile.
        GhostField<EjectionSnapshot> ejectionSnapshot;

        // Only the Host knows what is in a crate and drops oil slicks. The effect of the button is predicted.
        GhostField<PowerUpSnapshot> powerUpSnapshot;

        static readonly List<NetworkVehicle> All = new List<NetworkVehicle>();

        GhostInput<VehicleCommand> command;
        Vehicle vehicle;
        BumpCounter bumps;
        Ejection ejection;
        PowerUps powerUps;
        IVehicleControls bot;

        /// <summary>Counts up from 0 through all Vehicles in the game. Assigned by the Host.</summary>
        public int Place => place.Value;

        /// <summary>Counts from 0 through the Players on the PC that drives this Vehicle.</summary>
        public int LocalPlayer => localPlayer.Value;

        /// <summary>Whether a Player on this PC drives this Vehicle.</summary>
        public bool IsDrivenHere => Ghost.OwnerNetworkId.Value == Netcode.LocalConnection.NetworkId.Value;

        /// <summary>Raised before each simulated step, also when one is repeated to correct a prediction.</summary>
        public event System.Action<NetworkVehicle> StepStarted;

        public override void Awake()
        {
            base.Awake();
            vehicle = GetComponent<Vehicle>();
            bumps = GetComponent<BumpCounter>();
            ejection = GetComponent<Ejection>();
            powerUps = GetComponent<PowerUps>();
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => All.Clear();

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        void Start()
        {
            GetComponent<MarkerBearer>().Wear(Place);
            AcceptBumps();
        }

        void Update() => AcceptBumps();

        void AcceptBumps()
        {
            if (!IsServer) bumps.Accept(bumpsTaken.Value);
        }

        /// <param name="newLocalPlayer">Counts from 0 through the Players on the PC that drives it.</param>
        public void Assign(int newPlace, NetworkId owner, int newLocalPlayer)
        {
            Ghost.OwnerNetworkId = owner;
            place.Value = newPlace;
            localPlayer.Value = newLocalPlayer;
        }

        /// <summary>Lets a Bot on the Host drive. The other PCs treat it like a Player on another PC.</summary>
        public void AssignToBot(int newPlace, IVehicleControls newBot)
        {
            Assign(newPlace, default, 0);
            bot = newBot;
            // They do not know yet how to use them.
            powerUps.CanCollect = false;
        }

        public override void PredictionGatherInput(PredictionGatherInputContext context) =>
            command.Capture(VehicleCommand.From(NetworkGame.Current.ReadInput(localPlayer.Value), Netcode.Tick));

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            StepStarted?.Invoke(this);
            if (bot != null) lastCommand.Value = VehicleCommand.From(bot.ReadInput(), Netcode.Tick);
            else if (IsServer || IsDrivenHere)
            {
                var given = command.GetForCurrentTick();
                lastCommand.Value = IsOutdated(given) ? default : given;
            }
            if (!IsServer)
                // Of all of them, because a boxing glove depends on the others, which may not have started over yet.
                foreach (var other in All) other.TakeOver();
            vehicle.Step(lastCommand.Value.ToInput(), context.TickedDeltaTime);
            ejectionSnapshot.Value = EjectionSnapshot.Of(ejection);
            powerUpSnapshot.Value = PowerUpSnapshot.Of(powerUps);
            if (IsServer) bumpsTaken.Value = bumps.BumpsTaken;
        }

        void TakeOver()
        {
            ejectionSnapshot.Value.HandTo(ejection);
            powerUpSnapshot.Value.HandTo(powerUps);
        }

        static bool IsOutdated(VehicleCommand given) =>
            !given.GivenAt.IsValid || Netcode.Tick.TicksSince(given.GivenAt) > LongestWithoutInput;
    }
}
