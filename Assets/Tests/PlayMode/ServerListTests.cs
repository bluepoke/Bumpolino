using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Bumpolino.Controls;
using Bumpolino.Networking;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What a PC makes of the answers of the Server. The Server itself is tested with the service.</summary>
    public class ServerListTests
    {
        string usual;
        HttpListener service;
        Func<string, (int status, string text)> answer;
        string asked;

        [UnitySetUp]
        public IEnumerator PretendToBeTheServer()
        {
            usual = ServerList.Address;
            ServerList.Address = $"http://localhost:{FreePort()}";
            service = new HttpListener();
            service.Prefixes.Add(ServerList.Address + "/");
            service.Start();
            Task.Run(Answer);
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
        }

        [TearDown]
        public void Close()
        {
            NetworkPlay.Current.Leave();
            service.Close();
            ServerList.Address = usual;
            TestSetup.Reset();
        }

        [UnityTest]
        public IEnumerator The_games_on_the_Server_are_in_the_list()
        {
            // Unity only tells its version on the main thread.
            var list = $"{{\"version\":\"{Application.version}\",\"games\":[{{\"id\":\"k1\",\"name\":\"<b>Kitchen\",\"port\":7980,\"players\":3,\"isRaceRunning\":true,\"isProtected\":true}}]}}";
            answer = _ => (200, list);
            yield return Look(() => NetworkPlay.Current.ServerGames != null);
            var game = NetworkPlay.Current.ServerGames[0];
            Assert.That((game.Name, game.Address, game.Port, game.Players), Is.EqualTo(("bKitchen", "localhost", (ushort)7980, 3)));
            Assert.That((game.IsRaceRunning, game.IsProtected, game.Id), Is.EqualTo((true, true, "k1")));
        }

        [UnityTest]
        public IEnumerator A_Server_that_can_not_be_used_is_a_problem([Values] bool hasOtherVersion)
        {
            answer = _ => hasOtherVersion ? (200, "{\"version\":\"0.0\",\"games\":[]}") : (502, "<html>Bad Gateway</html>");
            yield return Look(() => NetworkPlay.Current.ServerProblem != null);
            Assert.That(NetworkPlay.Current.ServerProblem, Is.EqualTo(hasOtherVersion ? NetworkGameEnd.DifferentVersion : NetworkGameEnd.ServerNotFound));
            Assert.That(NetworkPlay.Current.ServerGames, Is.Null);
        }

        [UnityTest]
        public IEnumerator Whoever_can_not_create_a_game_learns_why(
            [Values(NetworkGameEnd.NameTaken, NetworkGameEnd.ServerFull, NetworkGameEnd.TooManyGames, NetworkGameEnd.DifferentVersion)] NetworkGameEnd reason)
        {
            answer = _ => (409, $"{{\"refusal\":\"{reason}\"}}");
            NetworkPlay.Current.Create("Kitchen", "COW7", new GameOptions());
            Assert.That(NetworkPlay.Current.IsJoining, Is.True);
            yield return Wait(() => !NetworkPlay.Current.IsJoining);
            Assert.That(NetworkPlay.Current.LastEnd, Is.EqualTo(reason));
            Assert.That(asked, Does.Contain("\"name\":\"Kitchen\"").And.Contain("\"joinCode\":\"COW7\"").And.Contain($"\"version\":\"{Application.version}\""));
        }

        [UnityTest]
        public IEnumerator A_game_on_the_Server_is_open_without_Players_of_its_own()
        {
            var session = (NetworkSession)NetworkPlay.Current;
            Assert.That(session.Serve(FreePortForGames(), "", "COW7"), Is.True);
            yield return null;
            yield return null;
            Assert.That(session.Players, Is.Empty);
            Assert.That((session.IsLeader, session.IsInLobby), Is.EqualTo((false, true)));
        }

        static IEnumerator Look(Func<bool> isDone) => Wait(() =>
        {
            NetworkPlay.Current.LookForServerGames();
            return isDone();
        });

        static IEnumerator Wait(Func<bool> isDone)
        {
            var until = Time.realtimeSinceStartup + 8f;
            yield return new WaitUntil(() => isDone() || Time.realtimeSinceStartup > until);
            Assert.That(isDone(), Is.True, "takes too long");
        }

        async Task Answer()
        {
            while (service.IsListening)
            {
                HttpListenerContext question;
                try { question = await service.GetContextAsync(); }
                // It was closed.
                catch (Exception) { return; }
                using (var reader = new StreamReader(question.Request.InputStream)) asked = await reader.ReadToEndAsync();
                var (status, text) = answer(asked);
                question.Response.StatusCode = status;
                using var writer = new StreamWriter(question.Response.OutputStream);
                await writer.WriteAsync(text);
            }
        }

        /// <summary>Games use UDP, for which Windows keeps other ports to itself.</summary>
        static ushort FreePortForGames()
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(IPAddress.Any, 0));
            return (ushort)((IPEndPoint)socket.LocalEndPoint).Port;
        }

        static ushort FreePort()
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return (ushort)((IPEndPoint)socket.LocalEndPoint).Port;
        }
    }
}
