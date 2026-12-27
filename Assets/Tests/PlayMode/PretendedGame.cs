using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>A network game with others who are not there, to see what the menu makes of it.</summary>
    sealed class PretendedGame : NetworkPlay
    {
        /// <summary>The ones on the other PCs. Those here follow after them.</summary>
        public LobbyPlayer[] Others = new LobbyPlayer[0];

        public LanGame[] Games = new LanGame[0];
        public GameOptions SetByHost;
        public NetworkGameEnd? End;
        public bool IsIn;
        public bool IsHere;
        public bool IsRaceOn;
        public int StartedRaces;

        LobbyPlayer[] here = new LobbyPlayer[0];

        public override bool IsJoining => false;
        public override bool IsInLobby => IsIn;
        public override bool IsHost => IsHere;
        public override bool IsTravelling => false;
        public override bool IsMissingRace => IsRaceOn;
        public override IReadOnlyList<LobbyPlayer> Players => Others.Concat(here).ToArray();
        public override bool AreAllReady => Players.All(player => player.IsReady);
        public override GameOptions Options => SetByHost;
        public override NetworkGameEnd? LastEnd => End;
        public override IReadOnlyList<LanGame> LanGames => Games;

        /// <summary>Takes the place of the real one until the next scene.</summary>
        public static PretendedGame Begin()
        {
            if (Current) DestroyImmediate(Current.gameObject);
            var game = new GameObject("Pretended Game").AddComponent<PretendedGame>();
            Current = game;
            return game;
        }

        void OnDestroy() => Current = null;

        public override void LookForLanGames() { }

        public override bool Open(PlayerChoices choices, GameOptions options)
        {
            SetByHost = options;
            return IsIn = IsHere = true;
        }

        public override void Join(LanGame game) => IsIn = true;

        public override void Leave() => IsIn = IsHere = false;

        public override void Share(PlayerChoices choices)
        {
            here = IsIn ? choices.Players.Select(player => new LobbyPlayer { PC = int.MaxValue, Marker = player.Marker, IsReady = player.IsReady, Name = player.Name }).ToArray() : new LobbyPlayer[0];
            choices.Settle(null, IsIn ? Others.Select(player => player.Marker).ToArray() : new int[0]);
        }

        public override void StartRace(Cup cup) => StartedRaces++;

        public override void EndRace() => throw new NotSupportedException();
    }
}
