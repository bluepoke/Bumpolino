using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bumpolino.Controls;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Asks the Server which games there are, and for new ones.</summary>
    public sealed class ServerList
    {
        const float SecondsBetweenQuestions = 2f;
        const string OtherAddress = "-server";

        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        // A new game first has to start.
        static readonly HttpClient PatientHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };

        Task<(HttpStatusCode status, string text)> asked;
        float askedAt = float.NegativeInfinity;

        /// <summary>Of the service. Whoever has a Server of their own starts the game with "-server" and its address.</summary>
        public static string Address { get; set; } = FromCommandLine() ?? "https://bumpolino.schicht8.eu";

        /// <summary>In the order in which they were created, so that the list doesn't jump.</summary>
        public IReadOnlyList<OpenGame> Games { get; private set; } = new OpenGame[0];

        /// <summary>Whether the Server has answered, so that an empty list means that there are no games.</summary>
        public bool IsKnown { get; private set; }

        /// <summary>Why there is no list. Null if there is one, or if it is still on the way.</summary>
        public NetworkGameEnd? Problem { get; private set; }

        /// <param name="now">s</param>
        public void Update(float now)
        {
            if (asked is { IsCompleted: true })
            {
                Read(asked);
                asked = null;
            }
            if (asked != null || now - askedAt < SecondsBetweenQuestions) return;
            askedAt = now;
            asked = Task.Run(() => Send(Http, new HttpRequestMessage(HttpMethod.Get, $"{Address}/games")));
        }

        void Read(Task<(HttpStatusCode status, string text)> answer)
        {
            var list = answer.Status == TaskStatus.RanToCompletion && answer.Result.status == HttpStatusCode.OK ? Parse<SentList>(answer.Result.text) : null;
            Problem = list?.games == null ? NetworkGameEnd.ServerNotFound : list.version != Application.version ? NetworkGameEnd.DifferentVersion : (NetworkGameEnd?)null;
            IsKnown = Problem == null;
            var host = new Uri(Address).Host;
            Games = !IsKnown ? new OpenGame[0]
                : list.games.Select(game => new OpenGame(Rules.GameName.Clean(game.name), host, (ushort)game.port, game.players, game.isRaceRunning, game.id, game.isProtected)).ToArray();
        }

        /// <param name="givenUp">The Server then ends the game before it has begun.</param>
        /// <returns>The way to the new game, or why there is none.</returns>
        internal static Task<WayToGame> Create(string name, string joinCode, CancellationToken givenUp)
        {
            var wish = JsonUtility.ToJson(new SentWish { name = name, joinCode = joinCode, version = Application.version });
            return Task.Run(async () =>
            {
                var (status, text) = await Send(PatientHttp, new HttpRequestMessage(HttpMethod.Post, $"{Address}/games") { Content = new StringContent(wish, Encoding.UTF8, "application/json") }, givenUp);
                if (status == (HttpStatusCode)429) return new WayToGame { Problem = NetworkGameEnd.TooManyGames };
                var answer = Parse<SentAnswer>(text);
                if (status == HttpStatusCode.OK && answer != null) return await FindWay(new Uri(Address).Host, (ushort)answer.port, answer.id);
                return new WayToGame
                {
                    Problem = answer?.refusal switch
                    {
                        "NameTaken" => NetworkGameEnd.NameTaken,
                        "ServerFull" => NetworkGameEnd.ServerFull,
                        "TooManyGames" => NetworkGameEnd.TooManyGames,
                        "DifferentVersion" => NetworkGameEnd.DifferentVersion,
                        null or "" => NetworkGameEnd.ServerNotFound,
                        _ => NetworkGameEnd.CannotCreate
                    }
                };
            });
        }

        internal static Task<WayToGame> FindWay(OpenGame game) => Task.Run(() => FindWay(game.Address, game.Port, game.Id));

        static async Task<WayToGame> FindWay(string host, ushort port, string id)
        {
            var addresses = await Dns.GetHostAddressesAsync(host);
            return new WayToGame { Address = addresses.First(address => address.AddressFamily == AddressFamily.InterNetwork).ToString(), Port = port, GameId = id };
        }

        static async Task<(HttpStatusCode, string)> Send(HttpClient http, HttpRequestMessage question, CancellationToken givenUp = default)
        {
            using var answer = await http.SendAsync(question, givenUp);
            return (answer.StatusCode, await answer.Content.ReadAsStringAsync());
        }

        /// <returns>Null if it is something else, like the page of a proxy.</returns>
        static T Parse<T>(string text) where T : class
        {
            try { return JsonUtility.FromJson<T>(text); }
            catch (ArgumentException) { return null; }
        }

        static string FromCommandLine()
        {
            var all = Environment.GetCommandLineArgs();
            var place = Array.IndexOf(all, OtherAddress);
            return place >= 0 && place + 1 < all.Length ? all[place + 1].TrimEnd('/') : null;
        }

        // Named as the service names them.
        [Serializable]
        sealed class SentList
        {
            public string version;
            public SentGame[] games;
        }

        [Serializable]
        struct SentGame
        {
            public string id;
            public string name;
            public int port;
            public int players;
            public bool isRaceRunning;
            public bool isProtected;
        }

        [Serializable]
        sealed class SentWish
        {
            public string name;
            public string joinCode;
            public string version;
        }

        [Serializable]
        sealed class SentAnswer
        {
            public string id;
            public int port;
            public string refusal;
        }
    }

    /// <summary>Where a game on the Server is.</summary>
    struct WayToGame
    {
        public string Address;
        public ushort Port;
        public string GameId;

        /// <summary>Why there is no way. Null if there is one.</summary>
        public NetworkGameEnd? Problem;
    }
}
