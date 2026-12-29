using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Asks below the results whether to race on or to go back to the menu. Anyone on this PC may answer. In a network game
    /// that is up to the Leader, and the others can only wait or leave.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class WhatNext : MonoBehaviour
    {
        // The handbrake is the same button as the one to confirm.
        const float SecondsToLetGo = 3f;

        [SerializeField] Race race;
        [SerializeField, Tooltip("Nobody is asked before it. None if there is no such thing")] CupCeremony ceremony;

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
            var isAsked = race.Clock.Phase == RacePhase.Over && race.Clock.SecondsInPhase >= SecondsToLetGo && !SplitScreen.IsFinishShown && !(ceremony && ceremony.IsAwaited);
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

        static string Again => RaceSetup.Current?.Stage is not { } stage ? "race.again" : stage.IsLastRace ? "cup.again" : "cup.next";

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
