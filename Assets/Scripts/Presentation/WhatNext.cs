using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Asks below the results, once the Awards have been seen, whether to race on or to go back to the menu. Anyone on this
    /// PC may answer. In a network game that is up to the Leader, and the others can only wait or leave.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(AwardsScreen))]
    public sealed class WhatNext : MonoBehaviour
    {
        // The handbrake is the same button as the one to confirm.
        const float SecondsToLetGo = 3f;

        [SerializeField] Contest race;
        [SerializeField, Tooltip("Nobody is asked before it. None if there is no such thing")] CupCeremony ceremony;

        AwardsScreen awards;
        VisualElement question;
        Label again;
        Label menu;
        bool isMenuSelected;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            awards = GetComponent<AwardsScreen>();
            question = root.Q("what-next");
            again = root.Q<Label>("again");
            menu = root.Q<Label>("menu");
        }

        void Update()
        {
            var isAsked = SplitScreen.AreResultsDue(race) && race.Clock.SecondsInPhase >= SecondsToLetGo && !(ceremony && ceremony.IsAwaited) && !awards.IsAwaited;
            Show(question, isAsked);
            if (!isAsked) return;

            foreach (var share in DeviceShare.Connected())
            {
                if (share.Pressed(MenuButton.Left)) isMenuSelected = false;
                if (share.Pressed(MenuButton.Right)) isMenuSelected = true;
                if (!share.Pressed(MenuButton.Confirm)) continue;
                if (NetworkPlay.Together is not { } together) LeadOn();
                else if (together.IsLeader) LeadOn(together);
                else if (isMenuSelected) together.Leave();
                else continue;
                enabled = false;
                return;
            }
            again.text = NetworkPlay.Together is not { IsLeader: false } waiting ? Texts.Get(Again)
                : waiting is { IsOnServer: true, Leader: var (number, name) } ? Texts.Get("race.wait-for", Texts.NameOf(name, number)) : Texts.Get("race.wait");
            menu.text = Texts.Get(NetworkPlay.Together is not { } game ? "race.menu" : game.IsLeader ? "race.lobby" : "race.leave");
            again.EnableInClassList("selected", !isMenuSelected);
            menu.EnableInClassList("selected", isMenuSelected);
        }

        // There is no Cup of Autoball.
        string Again => race is Autoball ? "autoball.again" : (RaceSetup.Current?.Stage, race is Derby) switch
        {
            (null, false) => "race.again",
            (null, true) => "derby.again",
            ({ IsLastRace: true }, _) => "cup.again",
            (_, false) => "cup.next",
            (_, true) => "cup.next-derby"
        };

        void LeadOn()
        {
            if (isMenuSelected) RaceSetup.GoToMenu();
            else RaceSetup.RaceOn(race);
        }

        void LeadOn(NetworkPlay together)
        {
            if (isMenuSelected)
            {
                together.EndRace();
                return;
            }
            var cup = RaceSetup.CountRace(race);
            together.StartRace(cup);
        }
    }
}
