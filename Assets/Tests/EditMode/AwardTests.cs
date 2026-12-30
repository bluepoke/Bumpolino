using System;
using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Who gets which Award.</summary>
    public class AwardTests
    {
        static readonly (Award award, AwardCounts counts, int number)[] StandingOut =
        {
            (Award.BatteringRam, new AwardCounts { BumpsCaused = 12 }, 12),
            (Award.ChampionSwearer, new AwardCounts { BumpsTaken = 11 }, 11),
            (Award.WreckingBall, new AwardCounts { CrashesCaused = 5 }, 5),
            (Award.CrashTestDummy, new AwardCounts { Ejections = 7, HardestJolt = 15f }, 7),
            (Award.Collector, new AwardCounts { PowerUpsUsed = 14 }, 14),
            // 40 m/s are 144 km/h.
            (Award.FlightCaptain, new AwardCounts { Ejections = 1, HardestJolt = 40f }, 144),
            (Award.ThirstyTank, new AwardCounts { SecondsLimping = 41.7f }, 41),
            (Award.Bather, new AwardCounts { SecondsInWater = 30f }, 30),
            (Award.OffRoader, new AwardCounts { SecondsBesideRoad = 70f }, 70),
            (Award.LostSoul, new AwardCounts { CheckpointsMissed = 6 }, 6),
            (Award.TomatoThrower, new AwardCounts { DriversHit = 5 }, 5),
            (Award.TopScorer, new AwardCounts { Goals = 4 }, 4),
            (Award.BrickWall, new AwardCounts { ShotsStopped = 7 }, 7),
            (Award.OwnGoalHero, new AwardCounts { OwnGoals = 2 }, 2)
        };

        [Test]
        public void There_is_an_Award_for_everything_that_somebody_can_stand_out_with([Range(0, 13)] int kind, [Values(1, 2, 8)] int players)
        {
            var (award, counts, number) = StandingOut[kind];
            var given = AwardRules.Give(new[] { counts }.Concat(new AwardCounts[players - 1]).ToArray());
            Assert.That((given[0].Award, given[0].Number), Is.EqualTo((award, number)));
            Assert.That(given.Skip(1).Select(other => (other.Award, other.Number)), Is.All.EqualTo((Award.CleanDriver, 0)), "nothing has happened to the others");
        }

        [Test]
        public void Eight_who_each_stand_out_with_something_else_all_get_the_Award_for_it([Values(0, 2, 5)] int first)
        {
            var some = StandingOut.Skip(first).Take(8).ToArray();
            Assert.That(AwardRules.Give(some.Select(one => one.counts).ToArray()).Select(given => given.Award), Is.EqualTo(some.Select(one => one.award)));
        }

        [Test]
        public void Everybody_is_a_Clean_Driver_when_nothing_happens([Range(1, 8)] int players)
        {
            var given = AwardRules.Give(new AwardCounts[players]);
            Assert.That(given.Select(one => (one.Award, one.Number)), Is.EqualTo(Enumerable.Repeat((Award.CleanDriver, 0), players)));
        }

        [Test]
        public void Whoever_leads_in_several_things_leaves_the_others_to_the_next_ones()
        {
            var given = AwardRules.Give(new[]
            {
                new AwardCounts { BumpsCaused = 20, BumpsTaken = 4, PowerUpsUsed = 6 },
                new AwardCounts { BumpsCaused = 2, BumpsTaken = 3, PowerUpsUsed = 5 },
                new AwardCounts()
            });
            Assert.That(given.Select(one => (one.Award, one.Number)), Is.EqualTo(new[] { (Award.BatteringRam, 20), (Award.Collector, 5), (Award.CleanDriver, 0) }));
        }

        [Test]
        public void Having_the_most_of_something_counts_more_than_coming_second()
        {
            // The one in the middle has used far more Power-Ups than the last one, but not the most.
            var given = AwardRules.Give(new[]
            {
                new AwardCounts { Ejections = 9, PowerUpsUsed = 10 },
                new AwardCounts { PowerUpsUsed = 9, SecondsLimping = 5f },
                new AwardCounts { PowerUpsUsed = 3 }
            });
            Assert.That(given.Select(one => (one.Award, one.Number)), Is.EqualTo(new[] { (Award.CrashTestDummy, 9), (Award.ThirstyTank, 5), (Award.Collector, 3) }));
        }

        [Test]
        public void The_fewest_Bumps_make_a_Clean_Driver_and_several_can_share_that()
        {
            var given = AwardRules.Give(new[]
            {
                new AwardCounts { BumpsCaused = 9, BumpsTaken = 4 },
                new AwardCounts { BumpsCaused = 1, PowerUpsUsed = 1 },
                new AwardCounts { BumpsCaused = 4, BumpsTaken = 9 },
                new AwardCounts { BumpsTaken = 1 }
            });
            Assert.That(given.Select(one => (one.Award, one.Number)), Is.EqualTo(new[]
            {
                (Award.BatteringRam, 9), (Award.CleanDriver, 1), (Award.ChampionSwearer, 9), (Award.CleanDriver, 1)
            }));
        }

        [Test]
        public void The_Tomato_Thrower_is_whoever_has_hit_the_most_Drivers()
        {
            var given = AwardRules.Give(new[] { new AwardCounts { DriversHit = 2 }, new AwardCounts { DriversHit = 4 }, new AwardCounts() });
            Assert.That(given.Select(one => (one.Award, one.Number)), Is.EqualTo(new[] { (Award.CleanDriver, 0), (Award.TomatoThrower, 4), (Award.CleanDriver, 0) }));
        }

        [Test]
        public void Less_than_a_second_is_nothing()
        {
            var given = AwardRules.Give(new[] { new AwardCounts { SecondsInWater = 0.9f, SecondsLimping = 0.9f, SecondsBesideRoad = 0.9f, BumpsTaken = 1 }, new AwardCounts() });
            Assert.That(given[0].Award, Is.EqualTo(Award.ChampionSwearer));
        }

        [Test]
        public void The_first_one_wins_a_tie()
        {
            var same = new AwardCounts { CrashesCaused = 3, BumpsTaken = 2 };
            Assert.That(AwardRules.Give(new[] { same, same }).Select(one => one.Award), Is.EqualTo(new[] { Award.WreckingBall, Award.ChampionSwearer }));
        }

        [Test]
        public void Whatever_happens_everybody_gets_one_that_is_true_and_nobody_else_has([Range(1, 8)] int players)
        {
            for (var seed = 0; seed < 300; seed++)
            {
                var random = new Random(seed);
                var counts = Enumerable.Range(0, players).Select(_ => SomeCounts(random)).ToArray();
                var given = AwardRules.Give(counts);
                Assert.That(given.Count, Is.EqualTo(players));
                Assert.That(given.Select(one => one.Award), Has.No.Member(Award.None));
                Assert.That(given.Where(one => one.Award != Award.CleanDriver).Select(one => one.Award), Is.Unique);
                for (var i = 0; i < players; i++)
                {
                    Assert.That(given[i].Number, Is.EqualTo(NumberOf(given[i].Award, counts[i])));
                    if (given[i].Award != Award.CleanDriver) Assert.That(given[i].Number, Is.GreaterThan(0));
                }
                Assert.That(AwardRules.Give(counts), Is.EqualTo(given), "the same again");
            }
        }

        /// <summary>Often nothing at all, so that not everybody can have something.</summary>
        static AwardCounts SomeCounts(Random random)
        {
            int Some(int most) => Math.Max(0, random.Next(-most, most + 1));
            var ejections = Some(3);
            return new AwardCounts
            {
                BumpsCaused = Some(9), BumpsTaken = Some(9), CrashesCaused = Some(3), Ejections = ejections, HardestJolt = ejections > 0 ? 14 + Some(20) : 0,
                PowerUpsUsed = Some(8), SecondsLimping = Some(30), SecondsInWater = Some(20), SecondsBesideRoad = Some(50), CheckpointsMissed = Some(3), DriversHit = Some(4), Goals = Some(5), OwnGoals = Some(2), ShotsStopped = Some(5)
            };
        }

        static int NumberOf(Award award, AwardCounts counts) => award switch
        {
            Award.BatteringRam => counts.BumpsCaused,
            Award.ChampionSwearer => counts.BumpsTaken,
            Award.WreckingBall => counts.CrashesCaused,
            Award.CrashTestDummy => counts.Ejections,
            Award.Collector => counts.PowerUpsUsed,
            Award.FlightCaptain => (int)Math.Round(counts.HardestJolt * 3.6),
            Award.ThirstyTank => (int)counts.SecondsLimping,
            Award.Bather => (int)counts.SecondsInWater,
            Award.OffRoader => (int)counts.SecondsBesideRoad,
            Award.LostSoul => counts.CheckpointsMissed,
            Award.TomatoThrower => counts.DriversHit,
            Award.TopScorer => counts.Goals,
            Award.BrickWall => counts.ShotsStopped,
            Award.OwnGoalHero => counts.OwnGoals,
            _ => counts.BumpsCaused + counts.BumpsTaken
        };
    }
}
