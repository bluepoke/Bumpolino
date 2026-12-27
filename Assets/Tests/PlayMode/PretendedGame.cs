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

        public OpenGame[] Games = new OpenGame[0];
        public GameOptions SetByHost;
        public NetworkGameEnd? End;
        public bool IsIn;
        public bool IsHere;
        public bool IsServed;
        public OpenGame[] OnServer;
        public NetworkGameEnd? Problem;
        public (string name, string code)? Created;
        public string GivenCode;
        public bool IsRaceOn;
        public int StartedRaces;

        LobbyPlayer[] here = new LobbyPlayer[0];

        public override bool IsJoining => false;
        public override bool IsInLobby => IsIn;
        public override bool IsLeader => IsHere;
        public override (int number, string name)? Leader => IsHere ? (Others.Length + 1, here.FirstOrDefault().Name) : Others.Length > 0 ? (1, Others[0].Name) : null;
        public override bool IsOnServer => IsServed;
        public override string GameName => Created?.name ?? "Kitchen";
        public override string JoinCode => Created?.code ?? GivenCode;
        public override IReadOnlyList<OpenGame> ServerGames => OnServer;
        public override NetworkGameEnd? ServerProblem => Problem;
        public override bool IsTravelling => false;
        public override bool IsMissingRace => IsRaceOn;
        public override IReadOnlyList<LobbyPlayer> Players => Others.Concat(here).ToArray();
        public override bool AreAllReady => Players.All(player => player.IsReady);
        public override GameOptions Options => SetByHost;
        public override NetworkGameEnd? LastEnd => End;
        public override IReadOnlyList<OpenGame> LanGames => Games;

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

        public override void LookForServerGames() { }

        public override void Create(string name, string joinCode, GameOptions options)
        {
            Created = (name, joinCode);
            SetByHost = options;
            IsIn = IsHere = IsServed = true;
        }

        public override bool Open(PlayerChoices choices, GameOptions options)
        {
            SetByHost = options;
            return IsIn = IsHere = true;
        }

        public override void Join(OpenGame game, string joinCode = "")
        {
            GivenCode = joinCode;
            IsIn = true;
            IsServed = game.IsOnServer;
        }

        public override void Leave()
        {
            IsIn = IsHere = IsServed = false;
            End = null;
        }

        public override void Share(PlayerChoices choices)
        {
            here = IsIn ? choices.Players.Select(player => new LobbyPlayer { PC = int.MaxValue, Marker = player.Marker, IsReady = player.IsReady, Name = player.Name }).ToArray() : new LobbyPlayer[0];
            choices.Settle(null, IsIn ? Others.Select(player => player.Marker).ToArray() : new int[0]);
        }

        public override void StartRace(Cup cup) => StartedRaces++;

        public override void EndRace() => throw new NotSupportedException();
    }
}
