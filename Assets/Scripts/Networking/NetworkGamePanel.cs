using Bumpolino.Controls;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Networking
{
    /// <summary>Stopgap for opening and joining a network game until the menu offers it.</summary>
    [RequireComponent(typeof(NetworkGame))]
    public sealed class NetworkGamePanel : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        NetworkGame game;
        PlayerDevices[] devices = new PlayerDevices[0];
        int playerCount = 1;
        string address = "127.0.0.1";
        string message = "";

        void Awake()
        {
            game = GetComponent<NetworkGame>();
            game.Ended += Explain;
        }

        void OnDestroy()
        {
            game.Ended -= Explain;
            ReleaseDevices();
        }

        void Explain(NetworkGameEnd end) => message = end switch
        {
            NetworkGameEnd.HostNotFound => $"No Host answers at {address}.",
            NetworkGameEnd.NoRoom => "There is no room for all Players of this PC.",
            NetworkGameEnd.DifferentVersion => "The Host has a different version of the game.",
            _ => "The connection to the Host is gone."
        };

        void OnGUI()
        {
            GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(1f, Screen.height / 720f));
            GUILayout.BeginArea(new Rect(10f, 10f, 260f, 200f));
            if (game.IsRunning) ShowRunningGame();
            else ShowChoices();
            GUILayout.EndArea();
        }

        void ShowRunningGame()
        {
            if (!game.IsConnected) GUILayout.Label($"Connecting to {address} ...");
            else if (Netcode.IsServerRole) GUILayout.Label("You are the Host");
            else GUILayout.Label($"Connected, {Netcode.LocalConnection.RTT:F0} ms");
            if (GUILayout.Button("Leave")) game.Leave();
        }

        void ShowChoices()
        {
            GUILayout.Label(message);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Players on this PC");
            for (var count = 1; count <= NetworkGame.MostPlayersPerPC; count++)
                if (GUILayout.Toggle(playerCount == count, count.ToString()) && playerCount != count) playerCount = count;
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Host") && ShareOutDevices() && !game.Host(NetworkGame.DefaultPort, devices))
                message = $"Port {NetworkGame.DefaultPort} is taken.";

            GUILayout.BeginHorizontal();
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Join", GUILayout.Width(80f)) && ShareOutDevices() && !game.Join(address, NetworkGame.DefaultPort, devices))
                message = "Enter the IP address of the Host.";
            GUILayout.EndHorizontal();
        }

        bool ShareOutDevices()
        {
            ReleaseDevices();
            message = "";
            devices = PlayerDevices.ShareOut(actions, playerCount);
            if (devices.Length == playerCount) return true;
            message = $"There are only enough devices for {devices.Length} Players.";
            return false;
        }

        void ReleaseDevices()
        {
            foreach (var device in devices) device.Dispose();
            devices = new PlayerDevices[0];
        }
    }
}
