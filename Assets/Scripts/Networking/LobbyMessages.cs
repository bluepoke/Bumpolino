using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Collections;
using Unity.Netcode;

namespace Bumpolino.Networking
{
    /// <summary>Tells the Host or the Server who sits at a PC and what they have chosen. Sent whenever that changes.</summary>
    public struct PlayersMessage : ICustomMessage
    {
        /// <summary>Counts up from 1, so that the PC knows which answer belongs to it.</summary>
        public int Number;

        public FixedList512Bytes<SentPlayer> Players;

        /// <summary>The one from <see cref="Controls.GameOptions.IdOfPC"/>.</summary>
        public FixedString64Bytes IdOfPC;

        /// <summary>Only on the Server.</summary>
        public FixedString32Bytes JoinCode;

        /// <summary>The id of the game that it wants to join. Another one may have the same port by now. Only on the Server.</summary>
        public FixedString64Bytes Game;
    }

    /// <summary>Tells a PC everything about the network game. Sent whenever something changes.</summary>
    public struct LobbyMessage : ICustomMessage
    {
        /// <summary>The number of the last <see cref="PlayersMessage"/> of this PC that is considered here.</summary>
        public int Answered;

        public FixedList512Bytes<SentPlayer> Players;

        /// <summary>The PC that sets the options and starts the Races.</summary>
        public int Leader;

        /// <summary>With the Track or the Arena of the Race while there is one.</summary>
        public SentOptions Options;

        public bool IsRaceRunning;

        /// <summary>That of the Race, as the Host or the Server has drawn it.</summary>
        public Weather Weather;

        /// <summary>Counts up from 1 through the Races. 0 as long as this PC takes part in none.</summary>
        public int Race;

        // From CupStage. 0 in a single Race. Netcode only sends what is public.
        public int CupRace;
        public int CupRaces;

        /// <summary>How far the Cup has got that the Race belongs to. Null in a single Race.</summary>
        public CupStage? Stage
        {
            get => CupRace > 0 ? new CupStage(CupRace, CupRaces) : null;
            set => (CupRace, CupRaces) = value is { } stage ? (stage.Race, stage.Races) : (0, 0);
        }

        public bool IsSameAs(LobbyMessage other) => Answered == other.Answered && Leader == other.Leader && Players.Equals(other.Players) && Options.Equals(other.Options)
            && IsRaceRunning == other.IsRaceRunning && Weather == other.Weather && Race == other.Race && CupRace == other.CupRace && CupRaces == other.CupRaces;
    }

    /// <summary>Tells the Server what the Leader wants.</summary>
    public struct LeadMessage : ICustomMessage
    {
        public LeaderWish Wish;
        public SentOptions Options;
    }

    /// <summary>What a Race will be like, on the way to another PC.</summary>
    public struct SentOptions
    {
        public bool IsCup;
        public ContestKind Contest;
        public FixedString64Bytes Track;
        public FixedString64Bytes Arena;

        /// <summary>What was chosen, which may be to draw it at random.</summary>
        public WeatherChoice Weather;

        public int Laps;

        /// <summary>The choice of their levels, or -1 without Bots.</summary>
        public int Bots;

        public bool HasRefuelling;

        /// <param name="venue">The Track or the Arena that counts now. In a Cup it is another one than was chosen.</param>
        public static SentOptions Of(GameOptions options, string venue) => new SentOptions
        {
            IsCup = options.IsCup,
            Contest = options.Contest,
            // In Autoball neither of them counts.
            Track = options.Contest is ContestKind.Derby or ContestKind.Autoball ? options.Track : venue,
            Arena = options.Contest == ContestKind.Derby ? venue : options.Arena,
            Weather = options.Weather,
            Laps = options.Laps,
            Bots = (int?)options.Bots ?? -1,
            HasRefuelling = options.HasRefuelling
        };

        /// <summary>Whether there is such a Race. Another PC can send anything.</summary>
        public bool IsPossible(IReadOnlyCollection<string> tracks, IReadOnlyCollection<string> arenas) =>
            tracks.Contains(Track.ToString()) && arenas.Contains(Arena.ToString()) && System.Enum.IsDefined(typeof(ContestKind), Contest) && System.Enum.IsDefined(typeof(WeatherChoice), Weather) && Laps is >= 1 and <= GameOptions.MostLaps && (Bots == -1 || System.Enum.IsDefined(typeof(BotChoice), Bots));

        public GameOptions ToOptions() => new GameOptions
        {
            IsCup = IsCup,
            Contest = Contest,
            Track = Track.ToString(),
            Arena = Arena.ToString(),
            Weather = Weather,
            Laps = Laps,
            Bots = Bots < 0 ? null : (BotChoice)Bots,
            HasRefuelling = HasRefuelling
        };
    }

    public enum LeaderWish
    {
        SetOptions,

        /// <summary>The first Race, or the next one when one is over.</summary>
        StartRace,
        EndRace
    }

    /// <summary>Tells a PC why it can't come into a game on the Server.</summary>
    public struct RefusalMessage : ICustomMessage
    {
        public NetworkGameEnd Reason;
    }

    /// <summary>Tells the Host or the Server that a PC has loaded the Track and is ready for the Vehicles.</summary>
    public struct TrackLoadedMessage : ICustomMessage
    {
        public int Race;
    }

    /// <summary>A <see cref="LobbyPlayer"/> on the way to another PC.</summary>
    public struct SentPlayer
    {
        public int PC;
        public int Model;
        public int Marker;
        public bool IsReady;

        /// <summary>That for Autoball, or -1 without a wish.</summary>
        public int Team;

        /// <summary>Whatever another PC has sent. Only <see cref="PlayerName.Clean"/> makes sure that it is one.</summary>
        public FixedString32Bytes Name;

        public static SentPlayer Of(LobbyPlayer player) => new SentPlayer
        {
            PC = player.PC,
            Model = player.Model,
            Marker = player.Marker,
            IsReady = player.IsReady,
            Team = (int?)player.Team ?? -1,
            Name = PlayerName.Clean(player.Name)
        };

        public LobbyPlayer ToPlayer() => new LobbyPlayer { PC = PC, Model = Model, Marker = Marker, IsReady = IsReady, Team = System.Enum.IsDefined(typeof(Team), Team) ? (Team)Team : null, Name = PlayerName.Clean(Name.ToString()) };
    }

    static class PlayerLists
    {
        /// <summary>There are never more of them than a message has room for.</summary>
        public static FixedList512Bytes<SentPlayer> ToMessage(this IEnumerable<LobbyPlayer> players)
        {
            var list = new FixedList512Bytes<SentPlayer>();
            foreach (var player in players.Take(Lobby.MostPlayers)) list.Add(SentPlayer.Of(player));
            return list;
        }

        public static LobbyPlayer[] ToPlayers(this FixedList512Bytes<SentPlayer> list)
        {
            var players = new LobbyPlayer[list.Length];
            for (var i = 0; i < players.Length; i++) players[i] = list[i].ToPlayer();
            return players;
        }
    }
}
