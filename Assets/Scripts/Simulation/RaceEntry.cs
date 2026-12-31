using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>One Vehicle in a Race or a Derby and how far it has got.</summary>
    sealed class RaceEntry
    {
        // More than the room in a tight spot, less than a Vehicle that is free covers in a moment.
        const float MetresToGetFree = 1.5f;

        Vector3 lastPosition;
        StepFacts facts;
        Vector3? placeToGetAwayFrom;

        public readonly Vehicle Vehicle;
        public readonly Rigidbody Body;
        public readonly PowerUps PowerUps;

        /// <summary>The number of its Player Marker.</summary>
        public readonly int Marker;

        /// <summary>Counted from 1 through all Players. Null for a Bot.</summary>
        public readonly int? PlayerNumber;

        /// <summary>That of its Player. Empty if they have none, and for a Bot.</summary>
        public readonly string PlayerName;

        /// <summary>The number of the PC on which its Player sits. Only known on the Host, and means nothing for a Bot.</summary>
        public readonly int PC;

        /// <summary>Whether that PC is gone for good, so that a Bot drives on in the place of the Player. Only known on the Host.</summary>
        public bool HasLeft { get; set; }

        /// <summary>By what a Cup recognises whoever drives it. Null in a single Race, and on a PC that follows the Host.</summary>
        public readonly string Racer;

        /// <summary>Those from the Races before in a Cup.</summary>
        public readonly int CupPoints;

        /// <summary>The one that its Player has chosen for Autoball. Null for a Bot, and on a PC that follows the Host.</summary>
        public Team? ChosenTeam { get; set; }

        /// <summary>1 for the first one. Only known on a PC that follows the Host.</summary>
        public int Position { get; set; }

        public RaceProgress Progress { get; private set; }

        /// <summary>For the Awards, with those from the Races before in a Cup. Only known on the Host.</summary>
        public AwardCounts Counts;

        /// <summary>Null until the end of the Race, and for a Bot.</summary>
        public GivenAward? Award { get; set; }

        public Vector3 Place => Body.position;

        public RaceEntry(Vehicle vehicle, int marker, int? playerNumber, string playerName, string racer, int cupPoints, int pc = 0)
        {
            PC = pc;
            Racer = racer;
            CupPoints = cupPoints;
            Marker = marker;
            PlayerNumber = playerNumber;
            PlayerName = playerName;
            Vehicle = vehicle;
            Body = vehicle.GetComponent<Rigidbody>();
            PowerUps = vehicle.GetComponent<PowerUps>();
            vehicle.IsHeld = true;
        }

        /// <summary>Puts the Vehicle there without passing anything on the way.</summary>
        public void PlaceAt(Pose pose)
        {
            Vehicle.PlaceAt(pose.position, pose.rotation);
            lastPosition = pose.position;
        }

        /// <summary>Each goes on from where the other one is and as far as that has got, without passing anything on the way.</summary>
        public void SwapPlacesWith(RaceEntry other)
        {
            Vehicle.SwapPlacesWith(other.Vehicle);
            PowerUps.UseSwap(other.Place);
            other.PowerUps.TakeSwap(Place);
            (Progress, other.Progress) = RaceRules.SwapPlaces(Progress, other.Progress);
            foreach (var entry in new[] { this, other }) (entry.lastPosition, entry.placeToGetAwayFrom) = (entry.Place, null);
        }

        /// <summary>Settles which Checkpoints it has to pass on the way to the start line, so that it does not miss them there.</summary>
        /// <param name="checkpoints">How many of them there are.</param>
        public void StartBehind(int checkpoints)
        {
            var progress = Progress;
            progress.CheckpointsGoneBack = checkpoints;
            Progress = progress;
        }

        /// <summary>Looks at what has happened since the last step.</summary>
        /// <returns>The share of the step after which the Vehicle has passed a Checkpoint, or 1.</returns>
        public float Observe(Venue venue)
        {
            facts = venue.FactsOfMoving(lastPosition, Place, out var share);
            facts.Mobility = MobilityOn(venue);
            facts.MetresDriven = Vector3.Distance(lastPosition, Place);
            facts.Accelerates = Vehicle.WantsToAccelerate;
            lastPosition = Place;
            return share;
        }

        /// <summary>Lets the race rules decide what the last observation means.</summary>
        /// <param name="finished">How many Vehicles have so far.</param>
        public RaceEvents Step(RaceConfiguration configuration, RaceClock clock, int finished, float deltaTime)
        {
            facts.AlreadyFinished = finished;
            RaceEvents events;
            (Progress, events) = RaceRules.Step(configuration, clock, Progress, facts, deltaTime);
            if (events.HasFlag(RaceEvents.CheckpointMissed)) Counts.CheckpointsMissed++;
            // Whoever has finished may wait wherever they like.
            if (clock.IsRunning && !Progress.HasFinished && !Progress.IsOut) CountSeconds(deltaTime);
            AffectVehicle(clock);
            return events;
        }

        void CountSeconds(float deltaTime)
        {
            if (Progress.IsLimping) Counts.SecondsLimping += deltaTime;
            if (Vehicle.IsInWater) Counts.SecondsInWater += deltaTime;
            if (Vehicle.IsBesideRoad) Counts.SecondsBesideRoad += deltaTime;
        }

        /// <summary>Takes over what the Host or the rules of the Knockout have decided.</summary>
        public void Accept(RaceProgress progress, RaceClock clock)
        {
            Progress = progress;
            AffectVehicle(clock);
        }

        void AffectVehicle(RaceClock clock)
        {
            Vehicle.IsHeld = !clock.IsRunning;
            Vehicle.IsBoosted = Progress.SecondsLeftOfStartBoost > 0f;
            Vehicle.IsLimping = Progress.IsLimping;
        }

        /// <summary>Takes the Vehicle out of the contest, or back into it if it was not out after all.</summary>
        public void ShowWhetherOut(double secondsSinceGreen) =>
            Vehicle.SecondsOut = Progress.IsOut ? Mathf.Max(0f, (float)(secondsSinceGreen - Progress.WentOutAt)) : (float?)null;

        /// <summary>How far it has got since the last Checkpoint that counts. A shortcut gains nothing.</summary>
        public float MetresGained(Track track, RaceConfiguration configuration)
        {
            var checkpoint = Progress.LastCheckpoint(configuration);
            var isElsewhere = Progress.HasMissedCheckpoint && !track.IsRightAfter(checkpoint, Place);
            return isElsewhere ? 0f : track.MetresPast(checkpoint, Place);
        }

        Mobility MobilityOn(Venue venue)
        {
            if (Vehicle.IsOverturned || venue.IsLost(Place))
            {
                placeToGetAwayFrom = null;
                return Mobility.Helpless;
            }
            if (placeToGetAwayFrom is { } place && Vector3.Distance(place, Place) < MetresToGetFree)
                return Vehicle.WantsToDrive && !Vehicle.IsHeld ? Mobility.Helpless : Mobility.Waiting;

            placeToGetAwayFrom = Place;
            return Mobility.Free;
        }
    }
}
