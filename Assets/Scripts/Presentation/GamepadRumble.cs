using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the gamepad of a Player on this PC rumble at a Crash in which their Vehicle is involved, and less when it hits
    /// something hard. Not if that is switched off in the menu.
    /// </summary>
    [RequireComponent(typeof(LocalPlayers))]
    public sealed class GamepadRumble : MonoBehaviour
    {
        readonly Dictionary<Vehicle, Hands> hands = new Dictionary<Vehicle, Hands>();
        LocalPlayers players;
        bool isWanted;

        void Awake()
        {
            players = GetComponent<LocalPlayers>();
            // That of this PC, not that of the Leader in a network game.
            isWanted = GameOptions.Load().HasRumble;
        }

        /// <summary>Also when the Track goes away or the game is closed, because the motors would go on.</summary>
        void OnDisable()
        {
            foreach (var one in hands.Values) one.Close();
            hands.Clear();
        }

        void LateUpdate()
        {
            if (!isWanted) return;
            foreach (var vehicle in players.Vehicles)
                if (vehicle && !hands.ContainsKey(vehicle) && players.GamepadOf(vehicle) is { } gamepad) hands[vehicle] = new Hands(vehicle, players.Contest, new GamepadMotors(gamepad));
            // In a network game they vanish together with the connection.
            foreach (var gone in hands.Keys.Where(vehicle => !vehicle).ToArray())
            {
                hands[gone].Close();
                hands.Remove(gone);
            }
            foreach (var one in hands.Values) one.MoveOn(Time.deltaTime);
        }

        /// <summary>Those of one Player, and what they feel of their Vehicle.</summary>
        sealed class Hands
        {
            readonly Vehicle vehicle;
            readonly Contest race;
            readonly BumpCounter bumps;
            readonly CrashWatch crashes;
            readonly Rumble rumble;

            public Hands(Vehicle vehicle, Contest race, IRumbleMotors motors)
            {
                this.vehicle = vehicle;
                this.race = race;
                bumps = vehicle.GetComponent<BumpCounter>();
                crashes = new CrashWatch(vehicle);
                rumble = new Rumble(motors);
                bumps.HitSomething += Feel;
            }

            public void Close()
            {
                if (bumps) bumps.HitSomething -= Feel;
                crashes.Close();
                rumble.Stop();
            }

            /// <summary>Not in the Pause Menu, nor once their Player has finished or everything is over.</summary>
            bool IsDriving => !PlayerDevices.AreHandsOff && race.Clock.Phase != RacePhase.Over && !race.ProgressOf(vehicle).HasFinished;

            public void MoveOn(float deltaTime)
            {
                var hasCrashed = crashes.HasCrashed(out var jolt);
                if (!IsDriving)
                {
                    rumble.Stop();
                    return;
                }
                rumble.Step(deltaTime);
                if (hasCrashed) rumble.FeelCrash(jolt);
            }

            // At once. Whether it was a Crash may only turn out later.
            void Feel(BumpCounter.Hit hit)
            {
                if (IsHard(hit) && IsDriving) rumble.FeelHit(hit.Speed);
            }

            /// <summary>Not the ground, nor anything that gives way, such as a Loose Obstacle or the Ball.</summary>
            static bool IsHard(BumpCounter.Hit hit) => hit.Other
                ? hit.Other.TryGetComponent<Vehicle>(out _) || hit.Other.TryGetComponent<Obstacle>(out var obstacle) && obstacle is not LooseObstacle
                : !hit.IsOnGround;
        }
    }
}
