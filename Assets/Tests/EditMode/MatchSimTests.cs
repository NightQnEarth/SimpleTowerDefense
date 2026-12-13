using System.Collections.Generic;
using NUnit.Framework;
using SimpleTowerDefense.Core;

namespace SimpleTowerDefense.Tests
{
    public class MatchSimTests
    {
        [Test]
        public void Path_MeasuresStraightLineAndClampsEnds()
        {
            var path = new PolylinePath(new[] { new Vec2(0f, 0f), new Vec2(10f, 0f) });

            Assert.AreEqual(10f, path.Length, 0.001f);
            Assert.AreEqual(0f, path.GetPosition(0f).X, 0.001f);
            Assert.AreEqual(4f, path.GetPosition(4f).X, 0.001f);
            Assert.AreEqual(10f, path.GetPosition(25f).X, 0.001f);
        }

        [Test]
        public void Place_SpendsGoldAndRejectsRoadAndOccupiedCells()
        {
            MatchSim match = Match(80, new WaveSpec(5f, new SpawnGroup("bug", 1, 1f)));

            Assert.AreEqual(ActionResult.Blocked, match.TryPlace("arrow", new Cell(1, 0)));
            Assert.AreEqual(80, match.Gold);
            Assert.AreEqual(ActionResult.Ok, match.TryPlace("arrow", new Cell(1, 1)));
            Assert.AreEqual(60, match.Gold);
            Assert.AreEqual(ActionResult.Occupied, match.TryPlace("arrow", new Cell(1, 1)));
            Assert.AreEqual(ActionResult.OutOfBounds, match.TryPlace("arrow", new Cell(-1, 0)));
        }

        [Test]
        public void Place_RejectsLockedTowerAndPoorPurse()
        {
            MatchSim match = Match(10, new WaveSpec(5f, new SpawnGroup("bug", 1, 1f)));

            Assert.AreEqual(ActionResult.TowerLocked, match.TryPlace("splash", new Cell(1, 1)));
            Assert.AreEqual(ActionResult.NotEnoughGold, match.TryPlace("arrow", new Cell(1, 1)));
            Assert.AreEqual(10, match.Gold);
        }

        [Test]
        public void UpgradeAndSell_ChangeRankAndRefundHalf()
        {
            MatchSim match = Match(100, new WaveSpec(5f, new SpawnGroup("bug", 1, 1f)));
            Assert.AreEqual(ActionResult.Ok, match.TryPlace("arrow", new Cell(1, 1)));
            Assert.AreEqual(ActionResult.Ok, match.TryUpgrade(0));

            Assert.AreEqual(2, match.Towers[0].Rank);
            Assert.AreEqual(55, match.Gold);
            Assert.AreEqual(ActionResult.Ok, match.TrySell(0));
            Assert.AreEqual(0, match.Towers.Count);
            Assert.AreEqual(55 + 22, match.Gold);
        }

        [Test]
        public void Kill_PaysRewardAndWinWhenTheWaveIsOver()
        {
            MatchSim match = Match(30, new[] { new EnemyStats("bug", 10f, 0f, 5, 1f, 1f) }, new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)));
            Assert.AreEqual(1, match.Enemies.Count);
            match.TryPlace("arrow", new Cell(0, 1));

            var events = new List<SimEvent>();
            match.Tick(0.1f, events);

            Assert.AreEqual(MatchResult.Won, match.Result);
            Assert.AreEqual(15, match.Gold);
            Assert.AreEqual(1, Count(events, SimEventType.Killed));
        }

        [Test]
        public void Leak_RemovesALifeAndLosesAtZero()
        {
            var fast = new EnemyStats("bug", 100f, 100f, 5, 1f, 1f);
            MatchSim match = MatchLives(1, 30, new[] { fast }, new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)));
            var events = new List<SimEvent>();
            match.Tick(1f, events);

            Assert.AreEqual(MatchResult.Lost, match.Result);
            Assert.AreEqual(0, match.Lives);
            Assert.AreEqual(1, Count(events, SimEventType.Leaked));
            Assert.AreEqual(30, match.Gold);
        }

        [Test]
        public void Volley_HitsEachEnemyInRangeOnce()
        {
            TowerStats volley = new TowerStats("arrow", DamageKind.Bolt, 20, new[]
            {
                new TowerRankStats(5, 2f, 1f, 3, 0f, 0),
                new TowerRankStats(5, 2f, 1f, 3, 0f, 0),
                new TowerRankStats(5, 2f, 1f, 3, 0f, 0)
            });
            MatchSim match = Match(
                40,
                new[] { new EnemyStats("bug", 20f, 0f, 1, 1f, 1f) },
                new[] { volley },
                new[] { "arrow" },
                new WaveSpec(0f, new SpawnGroup("bug", 2, 0f)));
            match.TryPlace("arrow", new Cell(0, 1));
            match.Tick(0.1f, new List<SimEvent>());

            Assert.AreEqual(2, match.Enemies.Count);
            Assert.AreEqual(15f, match.Enemies[0].Health, 0.001f);
            Assert.AreEqual(15f, match.Enemies[1].Health, 0.001f);
        }

        [Test]
        public void Splash_DamagesANeighbour()
        {
            TowerStats splash = new TowerStats("splash", DamageKind.Arcane, 10, new[]
            {
                new TowerRankStats(4, 2f, 1f, 1, 1f, 0),
                new TowerRankStats(4, 2f, 1f, 1, 1f, 0),
                new TowerRankStats(4, 2f, 1f, 1, 1f, 0)
            });
            MatchSim match = Match(
                20,
                new[] { new EnemyStats("bug", 20f, 0f, 1, 1f, 1f) },
                new[] { splash },
                new[] { "splash" },
                new WaveSpec(0f, new SpawnGroup("bug", 2, 0f)));
            match.TryPlace("splash", new Cell(0, 1));
            match.Tick(0.1f, new List<SimEvent>());

            Assert.AreEqual(16f, match.Enemies[0].Health, 0.001f);
            Assert.AreEqual(16f, match.Enemies[1].Health, 0.001f);
        }

        [Test]
        public void Scorpion_TakesHalfDamageFromBolts()
        {
            MatchSim match = Match(
                40,
                new[] { new EnemyStats("bug", 20f, 0f, 1, 0.5f, 1f) },
                new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)));
            match.TryPlace("arrow", new Cell(0, 1));
            match.Tick(0.1f, new List<SimEvent>());

            Assert.AreEqual(15f, match.Enemies[0].Health, 0.001f);
        }

        [Test]
        public void SecondWave_WaitsForItsDelay()
        {
            MatchSim match = Match(
                40,
                new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)),
                new WaveSpec(5f, new SpawnGroup("bug", 1, 1f)));

            Assert.AreEqual(1, match.Enemies.Count);
            match.Tick(4f, new List<SimEvent>());
            Assert.AreEqual(1, match.Enemies.Count);
            match.Tick(1f, new List<SimEvent>());
            Assert.AreEqual(2, match.Enemies.Count);
            Assert.AreEqual(2, match.CurrentWave);
        }

        [Test]
        public void Campaign_OpensPortalOnTheThirdLevel()
        {
            Assert.IsFalse(Campaign.GetLevel(0).Allows(Campaign.Portal));
            Assert.IsFalse(Campaign.GetLevel(1).Allows(Campaign.Portal));
            Assert.IsTrue(Campaign.GetLevel(2).Allows(Campaign.Portal));
            Assert.AreEqual(6, Campaign.LevelCount);
            Assert.AreEqual(3, Campaign.GetLevel(5).Towers[Campaign.Ballista].Ranks[2].Targets);
        }

        static int Count(List<SimEvent> events, SimEventType type)
        {
            int count = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == type)
                    count += 1;
            }

            return count;
        }

        static MatchSim Match(int gold, params WaveSpec[] waves)
        {
            return Match(gold, new[] { new EnemyStats("bug", 20f, 0f, 5, 1f, 1f) }, waves);
        }

        static MatchSim Match(int gold, EnemyStats[] enemies, params WaveSpec[] waves)
        {
            TowerStats arrow = new TowerStats("arrow", DamageKind.Bolt, 20, new[]
            {
                new TowerRankStats(10, 2f, 1f, 1, 0f, 25),
                new TowerRankStats(10, 2f, 1f, 1, 0f, 0),
                new TowerRankStats(10, 2f, 1f, 1, 0f, 0)
            });
            TowerStats splash = new TowerStats("splash", DamageKind.Arcane, 10, new[]
            {
                new TowerRankStats(4, 2f, 1f, 1, 1f, 0),
                new TowerRankStats(4, 2f, 1f, 1, 1f, 0),
                new TowerRankStats(4, 2f, 1f, 1, 1f, 0)
            });
            return Match(gold, enemies, new[] { arrow, splash }, new[] { "arrow" }, waves);
        }

        static MatchSim MatchLives(int lives, int gold, EnemyStats[] enemies, params WaveSpec[] waves)
        {
            TowerStats arrow = new TowerStats("arrow", DamageKind.Bolt, 20, new[]
            {
                new TowerRankStats(10, 2f, 1f, 1, 0f, 25),
                new TowerRankStats(10, 2f, 1f, 1, 0f, 0),
                new TowerRankStats(10, 2f, 1f, 1, 0f, 0)
            });
            return Build(lives, gold, enemies, new[] { arrow }, new[] { "arrow" }, waves);
        }

        static MatchSim Match(int gold, EnemyStats[] enemies, TowerStats[] towers, string[] allowed, params WaveSpec[] waves)
        {
            return Build(5, gold, enemies, towers, allowed, waves);
        }

        static MatchSim Build(int lives, int gold, EnemyStats[] enemies, TowerStats[] towers, string[] allowed, params WaveSpec[] waves)
        {
            var path = new Cell[9];
            for (int i = 0; i < path.Length; i++)
                path[i] = new Cell(i, 0);

            var level = new LevelSpec(
                "test",
                9,
                3,
                lives,
                gold,
                path,
                new Cell[0],
                new Cell[0],
                allowed,
                waves,
                enemies,
                towers);
            return new MatchSim(level);
        }
    }
}
