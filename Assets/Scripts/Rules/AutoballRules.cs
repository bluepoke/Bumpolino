using System;

namespace Bumpolino.Rules
{
    /// <summary>Decides how Autoball goes on after a Goal and how it ends. Repeatable like the other race rules.</summary>
    public static class AutoballRules
    {
        /// <summary>From the green light to the end, unless it is a tie.</summary>
        public const float SecondsOfGame = 180f;

        /// <summary>In which the next Goal wins.</summary>
        public const float SecondsOfExtraTime = 120f;

        const float SecondsToCheer = 2f;
        const float SecondsOfKickOff = 3f;

        /// <param name="goal">The Team that has scored in this step, if any.</param>
        /// <param name="seconds">How long the step lasted.</param>
        public static AutoballGame Step(AutoballGame game, RaceClock clock, Team? goal, float seconds)
        {
            if (!clock.IsRunning) return game;
            if (game.Stage == AutoballStage.Playing && goal is { } team)
            {
                if (team == Team.Stripes) game.GoalsOfStripes++;
                else game.GoalsOfDots++;
                return Begin(AutoballStage.Cheering);
            }
            game.SecondsInStage += seconds;
            if (game.Stage == AutoballStage.Playing) game.SecondsPlayed += seconds;
            if (HasCheered(game) && !IsOver(game)) return Begin(AutoballStage.KickOff);
            if (game.Stage == AutoballStage.KickOff && SecondsToKickOff(game) <= 0f) return Begin(AutoballStage.Playing);
            return game;

            AutoballGame Begin(AutoballStage stage)
            {
                (game.Stage, game.SecondsInStage) = (stage, 0f);
                return game;
            }
        }

        /// <summary>Begins like a Race, but ends for everybody at once.</summary>
        public static RaceClock StepClock(RaceClock clock, AutoballGame game, RaceFacts facts, float seconds)
        {
            // Nobody finishes earlier than the others.
            facts.Finished = 0;
            return clock.Phase == RacePhase.Underway && IsOver(game) ? new RaceClock { Phase = RacePhase.Over } : RaceRules.StepClock(clock, facts, seconds);
        }

        /// <summary>Whether the usual time is over and the next Goal wins.</summary>
        public static bool IsExtraTime(AutoballGame game) => game.SecondsPlayed >= SecondsOfGame;

        /// <summary>Of the usual time or of the extra time. Stands still between a Goal and the next kick-off.</summary>
        public static float SecondsLeft(AutoballGame game) =>
            IsOver(game) ? 0f : (IsExtraTime(game) ? SecondsOfGame + SecondsOfExtraTime : SecondsOfGame) - game.SecondsPlayed;

        /// <summary>Until it goes on after a Goal. 0 unless everybody waits for that.</summary>
        public static float SecondsToKickOff(AutoballGame game) =>
            game.Stage == AutoballStage.KickOff ? Math.Max(0f, SecondsOfKickOff - game.SecondsInStage) : 0f;

        static bool HasCheered(AutoballGame game) => game.Stage == AutoballStage.Cheering && game.SecondsInStage >= SecondsToCheer;

        static bool IsOver(AutoballGame game)
        {
            // The last Goal is cheered as well.
            if (!IsExtraTime(game) || game.Stage == AutoballStage.Cheering && !HasCheered(game)) return false;
            return game.Leading != null || game.SecondsPlayed >= SecondsOfGame + SecondsOfExtraTime;
        }
    }
}
