using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Asks below the results whether to race again or to go back to the menu. Anyone on this PC may answer. In a network
    /// game that is up to the Host, and the others can only wait or leave.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class WhatNext : MonoBehaviour
    {
        // The handbrake is the same button as the one to confirm.
        const float SecondsToLetGo = 3f;

        [SerializeField] Race race;

        VisualElement question;
        Label again;
        Label menu;
        bool isMenuSelected;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            question = root.Q("what-next");
            again = root.Q<Label>("again");
            menu = root.Q<Label>("menu");
        }

        void Update()
        {
            var isAsked = race.Clock.Phase == RacePhase.Over && race.Clock.SecondsInPhase >= SecondsToLetGo;
            Show(question, isAsked);
            if (!isAsked) return;

            foreach (var share in DeviceShare.Connected())
            {
                if (share.Pressed(MenuButton.Left)) isMenuSelected = false;
                if (share.Pressed(MenuButton.Right)) isMenuSelected = true;
                if (!share.Pressed(MenuButton.Confirm)) continue;
                if (NetworkPlay.Together is not { } together) LeadOn();
                else if (together.IsHost) LeadOn(together);
                else if (isMenuSelected) together.Leave();
                else continue;
                enabled = false;
                return;
            }
            again.text = Texts.Get(NetworkPlay.Together is { IsHost: false } ? "race.wait" : "race.again");
            menu.text = Texts.Get(NetworkPlay.Together is not { } game ? "race.menu" : game.IsHost ? "race.lobby" : "race.leave");
            again.EnableInClassList("selected", !isMenuSelected);
            menu.EnableInClassList("selected", isMenuSelected);
        }

        void LeadOn()
        {
            if (isMenuSelected) RaceSetup.GoToMenu();
            else RaceSetup.RaceAgain();
        }

        void LeadOn(NetworkPlay together)
        {
            if (isMenuSelected) together.EndRace();
            else together.StartRace();
        }
    }
}
