using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets anyone on this PC interrupt the Race or the Derby. Without other PCs everything stands still meanwhile. A network game goes on,
    /// and only the Players here take their hands off.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseMenu : MonoBehaviour
    {
        enum Choice
        {
            Continue,
            Restart,
            Menu,
            Lobby,
            Leave
        }

        [SerializeField] Contest race;

        VisualElement menu;
        Label heading;
        VisualElement options;
        Choice[] offered = new Choice[0];
        Choice selected;
        bool isOpen;
        bool isLeaving;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            menu = root.Q("pause-menu");
            heading = root.Q<Label>("pause-heading");
            options = root.Q("pause-options");
        }

        /// <summary>Also when the Track goes away, so that the next one does not stand still.</summary>
        void OnDisable() => Close();

        void Update()
        {
            // Everything stays as it is until the next scene is there.
            if (isLeaving) return;
            if (!CanBeOpen)
            {
                Close();
                return;
            }

            var shares = DeviceShare.Connected().ToArray();
            // On a gamepad it is also one of the buttons to confirm.
            if (shares.Any(share => share.Pressed(MenuButton.Pause)))
            {
                if (isOpen) Close();
                else Open();
            }
            else if (isOpen) Choose(shares);
            if (isOpen && !isLeaving) Display();
        }

        /// <summary>From the moment that everybody is on the Track until the results are there.</summary>
        bool CanBeOpen => RaceSetup.Current is { IsForShow: false } && NetworkPlay.Together is not { IsTravelling: true } && !SplitScreen.AreResultsDue(race);

        void Open()
        {
            isOpen = true;
            selected = Choice.Continue;
            PlayerDevices.AreHandsOff = true;
            if (NetworkPlay.Together) return;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            PlayerDevices.AreHandsOff = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Show(menu, false);
        }

        void Choose(IEnumerable<DeviceShare> shares)
        {
            var choices = Choices;
            // Somebody else may have taken the lead.
            if (!choices.Contains(selected)) selected = Choice.Continue;
            foreach (var share in shares)
            {
                var steps = (share.Pressed(MenuButton.Down) ? 1 : 0) - (share.Pressed(MenuButton.Up) ? 1 : 0);
                selected = choices[(System.Array.IndexOf(choices, selected) + steps + choices.Length) % choices.Length];
                if (!share.Pressed(MenuButton.Confirm)) continue;
                Confirm();
                return;
            }
        }

        static Choice[] Choices => NetworkPlay.Together is not { } together ? new[] { Choice.Continue, Choice.Restart, Choice.Menu }
            : together.IsLeader ? new[] { Choice.Continue, Choice.Lobby, Choice.Leave }
            : new[] { Choice.Continue, Choice.Leave };

        void Confirm()
        {
            switch (selected)
            {
                case Choice.Restart:
                    isLeaving = true;
                    // The Cup has not counted this Race yet.
                    RaceSetup.Current.StartRace();
                    break;
                case Choice.Menu:
                    isLeaving = true;
                    RaceSetup.GoToMenu();
                    break;
                case Choice.Lobby:
                    Close();
                    NetworkPlay.Together.EndRace();
                    break;
                case Choice.Leave:
                    Close();
                    NetworkPlay.Together.Leave();
                    break;
                default:
                    Close();
                    break;
            }
        }

        void Display()
        {
            var choices = Choices;
            if (!choices.SequenceEqual(offered) || options.childCount == 0)
            {
                offered = choices;
                options.Clear();
                foreach (var _ in choices) Add(options, new Label(), "pause-option").AddToClassList("plate");
            }
            heading.text = Texts.Get(NetworkPlay.Together ? "race.goes-on" : "race.paused");
            for (var i = 0; i < choices.Length; i++)
            {
                var option = (Label)options[i];
                option.text = TextFor(choices[i]);
                option.EnableInClassList("selected", choices[i] == selected);
            }
            Show(menu, true);
        }

        string TextFor(Choice choice) => Texts.Get(choice switch
        {
            Choice.Restart => race is Autoball ? "autoball.restart" : race is Derby ? "derby.restart" : "race.restart",
            Choice.Menu => "race.menu",
            Choice.Lobby => "race.lobby",
            // Without the Host it is over for everybody.
            Choice.Leave => NetworkPlay.Together is { IsLeader: true, IsOnServer: false } ? "menu.close-game" : "race.leave",
            _ => "race.continue"
        });
    }
}
