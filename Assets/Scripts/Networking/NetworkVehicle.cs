using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Collections;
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

        // Only the Host watches the Race.
        GhostField<RaceProgress> progress;
        GhostField<int> position;

        // Only for a Player who is out of a Knockout.
        GhostField<BalloonState> balloonState;

        // Decided by the Host alone, like a Bump.
        GhostField<int> tomatoesTaken;

        // Only in a Derby.
        GhostField<DerbyScore> derbyScore;

        // Only in Autoball.
        GhostField<AutoballScore> autoballScore;

        // Only the Host counts, and gives them once at the end. None until then, and for a Bot.
        GhostField<int> award;
        GhostField<int> awardNumber;

        // Counted from 1, or 0 for a Bot.
        GhostField<int> playerNumber;

        // That of its Player, empty if they have none, or that of a Bot, in the language of whoever decides.
        GhostField<FixedString32Bytes> givenName;
        GhostField<int> model;

        // Those from the Races before.
        GhostField<int> cupPoints;

        static readonly List<NetworkVehicle> All = new List<NetworkVehicle>();

        [SerializeField] VehicleModels models;

        GhostInput<VehicleCommand> command;
        Vehicle vehicle;
        BumpCounter bumps;
        Ejection ejection;
        PowerUps powerUps;
        Balloon balloon;
        IVehicleControls bot;
        Func<IVehicleControls> callStandIn;
        IVehicleControls standIn;
        Contest race;
        bool isInRace;

        // Those that the Host has told about. None before it is known here.
        int? swaps;
        bool isSwapNew;

        /// <summary>One entry for each Player on this PC.</summary>
        public static IReadOnlyList<IVehicleControls> ControlsHere { get; set; } = new IVehicleControls[0];

        /// <summary>Counts up from 0 through all Vehicles in the game, and is the number of its Player Marker. Assigned by the Host.</summary>
        public int Place => place.Value;

        /// <summary>Counts from 0 through the Players on the PC that drives this Vehicle.</summary>
        public int LocalPlayer => localPlayer.Value;

        /// <summary>What all PCs are told that its Player or its Bot is called. Empty for a Player without a Player Name.</summary>
        public string Name => PlayerName.Clean(givenName.Value.ToString());

        /// <summary>What all PCs are told about the Award of its Player.</summary>
        public Award Award => (Award)award.Value;

        /// <summary>What all PCs are told that it has achieved in a Derby.</summary>
        public DerbyScore DerbyScore => derbyScore.Value;

        /// <summary>What all PCs are told about its Team in Autoball and what it has achieved there.</summary>
        public AutoballScore AutoballScore => autoballScore.Value;

        /// <summary>Whether a Player on this PC drives this Vehicle.</summary>
        public bool IsDrivenHere => Netcode.LocalConnection.IsValid() && Ghost.OwnerNetworkId.Value == Netcode.LocalConnection.NetworkId.Value;

        /// <summary>Raised before each simulated step, also when one is repeated to correct a prediction.</summary>
        public event Action<NetworkVehicle> StepStarted;

        public override void Awake()
        {
            base.Awake();
            vehicle = GetComponent<Vehicle>();
            bumps = GetComponent<BumpCounter>();
            ejection = GetComponent<Ejection>();
            powerUps = GetComponent<PowerUps>();
            balloon = GetComponent<Balloon>();
            race = FindAnyObjectByType<Contest>();
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            All.Clear();
            ControlsHere = new IVehicleControls[0];
        }

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        void Start()
        {
            GetComponent<MarkerBearer>().Wear(Place);
            AcceptBumps();
            if (!IsServer) Ghost.World.EntityManager.AddComponentData(Ghost.Entity, new SwappedPlaces());
            if (!race) return;
            isInRace = true;
            if (IsServer) return;
            vehicle.Model = models.Numbered(model.Value);
            race.Follow(vehicle, Place, playerNumber.Value > 0 ? playerNumber.Value : null, Name, cupPoints.Value);
            // What has happened to it before this PC came must not look new.
            TakeOver();
            swaps = powerUps.State.Swaps;
        }

        void Update() => AcceptBumps();

        // Any prediction of this frame has been corrected by now.
        void LateUpdate()
        {
            if (isSwapNew) TellWhetherSwapIsNew(false);
        }

        void TellWhetherSwapIsNew(bool isNew)
        {
            isSwapNew = isNew;
            Ghost.World.EntityManager.SetComponentData(Ghost.Entity, new SwappedPlaces { IsNew = isNew });
        }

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

        /// <summary>Tells the other PCs what they have to know about a Vehicle that has entered the Race on the Host.</summary>
        /// <param name="newPlayerNumber">Null for a Bot.</param>
        /// <param name="newName">A Player Name or that of a Bot. Empty if there is none.</param>
        /// <param name="newCupPoints">Those from the Races before in a Cup.</param>
        public void DescribeForRace(int? newPlayerNumber, string newName, int newCupPoints)
        {
            cupPoints.Value = newCupPoints;
            model.Value = models.NumberOf(vehicle.Model);
            playerNumber.Value = newPlayerNumber ?? 0;
            givenName.Value = newName;
        }

        /// <summary>Lets a Bot on the Host drive. The other PCs treat it like a Player on another PC.</summary>
        public void AssignToBot(int newPlace, IVehicleControls newBot)
        {
            Assign(newPlace, default, 0);
            bot = newBot;
        }

        /// <summary>Lets a Bot on the Host drive whenever nothing comes from the PC of the Player, for a moment or for good.</summary>
        /// <param name="newStandIn">Makes one that goes on from where the Vehicle is then.</param>
        public void AllowStandIn(Func<IVehicleControls> newStandIn) => callStandIn = newStandIn;

        public override void PredictionGatherInput(PredictionGatherInputContext context) =>
            command.Capture(VehicleCommand.From(localPlayer.Value < ControlsHere.Count ? ControlsHere[localPlayer.Value].ReadInput() : default, Netcode.Tick));

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            StepStarted?.Invoke(this);
            bumps.IsStepRepeated = !IsServer && !Netcode.Time.IsFirstTimeFullyPredictingTick;
            if (bot != null) lastCommand.Value = VehicleCommand.From(bot.ReadInput(), Netcode.Tick);
            else if (IsServer || IsDrivenHere)
            {
                var given = command.GetForCurrentTick();
                var isMissing = IsOutdated(given);
                if (!isMissing) DismissStandIn();
                // A Balloon just waits for its Player.
                lastCommand.Value = !isMissing ? given : callStandIn != null && !vehicle.IsOut ? CommandOfStandIn() : default;
            }
            if (!IsServer)
                // Of all of them, because a boxing glove depends on the others, which may not have started over yet.
                foreach (var other in All) other.TakeOver();
            vehicle.Step(lastCommand.Value.ToInput(), context.TickedDeltaTime);
            ejectionSnapshot.Value = EjectionSnapshot.Of(ejection);
            powerUpSnapshot.Value = PowerUpSnapshot.Of(powerUps);
            if (!IsServer) return;
            bumpsTaken.Value = bumps.BumpsTaken;
            if (!isInRace) return;
            progress.Value = race.ProgressOf(vehicle);
            position.Value = race.PositionOf(vehicle);
            balloonState.Value = balloon.State;
            tomatoesTaken.Value = vehicle.TomatoesTaken;
            if (race is Derby derby) derbyScore.Value = derby.ScoreOf(vehicle);
            if (race is Autoball autoball) autoballScore.Value = autoball.ScoreOf(vehicle);
            if (race.AwardOf(vehicle) is { } earned) (award.Value, awardNumber.Value) = ((int)earned.Award, earned.Number);
        }

        VehicleCommand CommandOfStandIn()
        {
            standIn ??= callStandIn();
            return VehicleCommand.From(standIn.ReadInput(), Netcode.Tick);
        }

        void DismissStandIn()
        {
            if (standIn is Bot onTrack) onTrack.HandOver();
            standIn = null;
        }

        void TakeOver()
        {
            ejectionSnapshot.Value.HandTo(ejection);
            powerUpSnapshot.Value.HandTo(powerUps);
            if (swaps is { } known && known != powerUps.State.Swaps)
            {
                swaps = powerUps.State.Swaps;
                TellWhetherSwapIsNew(true);
            }
            if (!isInRace) return;
            race.Accept(vehicle, progress.Value, position.Value);
            balloon.Accept(balloonState.Value);
            vehicle.AcceptTomatoes(tomatoesTaken.Value);
            if (race is Derby derby) derby.Accept(vehicle, derbyScore.Value);
            if (race is Autoball autoball) autoball.Accept(vehicle, autoballScore.Value);
            if (Award != Award.None) race.Accept(vehicle, new GivenAward(Award, awardNumber.Value));
        }

        static bool IsOutdated(VehicleCommand given) =>
            !given.GivenAt.IsValid || Netcode.Tick.TicksSince(given.GivenAt) > LongestWithoutInput;
    }
}
