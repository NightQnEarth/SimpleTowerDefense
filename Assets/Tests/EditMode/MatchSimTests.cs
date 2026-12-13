using System.Collections.Generic;
using NUnit.Framework;
using SimpleTowerDefense.Core;
using SimpleTowerDefense.Game;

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
            Assert.AreEqual(ActionResult.Ok, match.TryPlace("arrow", new Cell(1, 2)));
            Assert.AreEqual(60, match.Gold);
            Assert.AreEqual(ActionResult.Occupied, match.TryPlace("arrow", new Cell(1, 2)));
            Assert.AreEqual(ActionResult.OutOfBounds, match.TryPlace("arrow", new Cell(-1, 0)));
        }

        [Test]
        public void Place_RejectsLockedTowerAndPoorPurse()
        {
            MatchSim match = Match(10, new WaveSpec(5f, new SpawnGroup("bug", 1, 1f)));

            Assert.AreEqual(ActionResult.TowerLocked, match.TryPlace("splash", new Cell(1, 1)));
            Assert.AreEqual(ActionResult.NotEnoughGold, match.TryPlace("arrow", new Cell(1, 2)));
            Assert.AreEqual(10, match.Gold);
        }

        [Test]
        public void UpgradeAndSell_ChangeRankAndRefundHalf()
        {
            MatchSim match = Match(100, new WaveSpec(5f, new SpawnGroup("bug", 1, 1f)));
            Assert.AreEqual(ActionResult.Ok, match.TryPlace("arrow", new Cell(1, 2)));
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
            match.TryPlace("arrow", new Cell(0, 2));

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
            match.TryPlace("arrow", new Cell(0, 2));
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
            match.TryPlace("splash", new Cell(0, 2));
            match.Tick(0.1f, new List<SimEvent>());

            Assert.AreEqual(16f, match.Enemies[0].Health, 0.001f);
            Assert.AreEqual(16f, match.Enemies[1].Health, 0.001f);
        }

        [Test]
        public void Volley_DoesNotShootAlreadyDeadTargets()
        {
            TowerStats volley = new TowerStats("arrow", DamageKind.Bolt, 20, new[]
            {
                new TowerRankStats(50, 3f, 1f, 3, 1.5f, 0),
                new TowerRankStats(50, 3f, 1f, 3, 1.5f, 0),
                new TowerRankStats(50, 3f, 1f, 3, 1.5f, 0)
            });
            MatchSim match = Match(
                40,
                new[] { new EnemyStats("bug", 10f, 0f, 1, 1f, 1f) },
                new[] { volley },
                new[] { "arrow" },
                new WaveSpec(0f, new SpawnGroup("bug", 2, 0f)));
            Assert.AreEqual(ActionResult.Ok, match.TryPlace("arrow", new Cell(0, 2)));

            var events = new List<SimEvent>();
            match.Tick(0.1f, events);

            Assert.AreEqual(0, match.Enemies.Count);
            Assert.AreEqual(1, Count(events, SimEventType.Shot));
            Assert.AreEqual(2, Count(events, SimEventType.Killed));
        }

        [Test]
        public void Shoot_EmitsNoShotsWhenTheFieldIsEmpty()
        {
            MatchSim match = Match(
                40,
                new[] { new EnemyStats("bug", 5f, 0f, 1, 1f, 1f) },
                new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)));
            match.TryPlace("arrow", new Cell(0, 2));
            var first = new List<SimEvent>();
            match.Tick(0.1f, first);
            Assert.AreEqual(MatchResult.Won, match.Result);
            Assert.AreEqual(1, Count(first, SimEventType.Shot));

            var later = new List<SimEvent>();
            match.Tick(1f, later);
            Assert.AreEqual(0, Count(later, SimEventType.Shot));
        }

        [Test]
        public void Scorpion_TakesHalfDamageFromBolts()
        {
            MatchSim match = Match(
                40,
                new[] { new EnemyStats("bug", 20f, 0f, 1, 0.5f, 1f) },
                new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)));
            match.TryPlace("arrow", new Cell(0, 2));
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
        public void Preparation_HoldsTheFirstSpawn()
        {
            var path = new Cell[9];
            for (int i = 0; i < path.Length; i++)
                path[i] = new Cell(i, 0);
            var level = new LevelSpec(
                "prep",
                9,
                3,
                5,
                40,
                path,
                new Cell[0],
                new Cell[0],
                new[] { "arrow" },
                new[] { new WaveSpec(0f, new SpawnGroup("bug", 1, 1f)) },
                new[] { new EnemyStats("bug", 20f, 0f, 5, 1f, 1f) },
                new[]
                {
                    new TowerStats("arrow", DamageKind.Bolt, 20, new[]
                    {
                        new TowerRankStats(10, 2f, 1f, 1, 0f, 0),
                        new TowerRankStats(10, 2f, 1f, 1, 0f, 0),
                        new TowerRankStats(10, 2f, 1f, 1, 0f, 0)
                    })
                },
                15f);
            var events = new List<SimEvent>();
            MatchSim waiting = new MatchSim(level);
            waiting.Tick(10f, events);
            Assert.AreEqual(0, waiting.Enemies.Count);
            Assert.IsTrue(waiting.IsPreparing);

            MatchSim skipped = new MatchSim(level);
            skipped.SkipPreparation();
            skipped.Tick(0.1f, events);
            Assert.IsFalse(skipped.IsPreparing);
            Assert.AreEqual(1, skipped.Enemies.Count);
        }

        [Test]
        public void Campaign_EverySpawnedEnemyHasStats()
        {
            var known = new HashSet<string>();
            EnemyStats[] enemies = Campaign.Enemies();
            for (int i = 0; i < enemies.Length; i++)
                known.Add(enemies[i].Id);

            for (int level = 0; level < Campaign.LevelCount; level++)
            {
                LevelSpec spec = Campaign.GetLevel(level);
                for (int w = 0; w < spec.Waves.Length; w++)
                {
                    WaveSpec wave = spec.Waves[w];
                    for (int g = 0; g < wave.Groups.Length; g++)
                    {
                        string id = wave.Groups[g].EnemyId;
                        Assert.IsTrue(known.Contains(id), spec.Name + " wave " + (w + 1) + " spawns unknown enemy '" + id + "'");
                    }
                }
            }
        }

        [Test]
        public void Campaign_IdlePlayLosesEveryLevel()
        {
            for (int i = 0; i < Campaign.LevelCount; i++)
            {
                LevelSpec level = Campaign.GetLevel(i);
                Assert.GreaterOrEqual(CountSpawns(level), level.StartingLives, level.Name);

                MatchSim match = new MatchSim(level);
                match.SkipPreparation();
                int steps = 0;
                while (match.Result == MatchResult.Playing && steps < 4000)
                {
                    match.Tick(0.5f, null);
                    steps += 1;
                }

                Assert.AreEqual(MatchResult.Lost, match.Result, level.Name);
            }
        }

        [Test]
        public void Campaign_EveryLevelAllowsATowerPlacement()
        {
            for (int i = 0; i < Campaign.LevelCount; i++)
            {
                LevelSpec level = Campaign.GetLevel(i);
                Assert.Greater(LevelBuild.CountOpenCells(level), 0, level.Name);
                Assert.IsTrue(LevelBuild.TryFindOpenCell(level, out Cell cell), level.Name);
                Assert.IsFalse(level.Blocked.Contains(cell), level.Name);

                string towerId = level.AllowedTowers[0];
                Assert.GreaterOrEqual(level.StartingGold, level.Towers[towerId].Cost, level.Name);

                MatchSim match = new MatchSim(level);
                Assert.AreEqual(ActionResult.Ok, match.TryPlace(towerId, cell), level.Name);
                Assert.AreEqual(1, match.Towers.Count, level.Name);
            }
        }

        [Test]
        public void Place_KeepsTowerSpritesOffEachOtherAndTheRoad()
        {
            LevelSpec level = Campaign.GetLevel(0);
            MatchSim match = new MatchSim(level);

            Assert.AreEqual(ActionResult.Blocked, match.TryPlace(Campaign.Ballista, new Cell(2, 3)));
            Assert.AreEqual(ActionResult.Blocked, match.TryPlace(Campaign.Ballista, new Cell(3, 3)));
            Assert.AreEqual(ActionResult.Ok, match.TryPlace(Campaign.Ballista, new Cell(2, 0)));
            Assert.AreEqual(ActionResult.Occupied, match.TryPlace(Campaign.Ballista, new Cell(3, 0)));
            Assert.AreEqual(ActionResult.Occupied, match.TryPlace(Campaign.Ballista, new Cell(1, 0)));
            Assert.AreEqual(ActionResult.Ok, match.TryPlace(Campaign.Ballista, new Cell(4, 0)));
        }

        [Test]
        public void Campaign_BridgeLevelRejectsPathWaterAndTree()
        {
            LevelSpec level = Campaign.GetLevel(3);
            MatchSim match = new MatchSim(level);
            Assert.AreEqual(ActionResult.Blocked, match.TryPlace(Campaign.Ballista, level.Path[0]));
            Assert.AreEqual(ActionResult.Blocked, match.TryPlace(Campaign.Ballista, level.Water[0]));
            Assert.AreEqual(ActionResult.Blocked, match.TryPlace(Campaign.Ballista, level.Trees[0]));
        }

        [Test]
        public void Campaign_Level1CanBeWonWithBallistas()
        {
            LevelSpec level = Campaign.GetLevel(0);
            MatchSim match = new MatchSim(level);
            match.SkipPreparation();
            PlaceAlongPath(match, Campaign.Ballista, 8);
            Assert.Greater(match.Towers.Count, 0);

            int steps = 0;
            while (match.Result == MatchResult.Playing && steps < 8000)
            {
                match.Tick(0.25f, null);
                steps += 1;
            }

            Assert.AreEqual(MatchResult.Won, match.Result);
        }

        [Test]
        public void CampaignProgress_UnlockAndReset()
        {
            Assert.AreEqual(1, CampaignProgress.ResetValue());
            Assert.AreEqual(1, CampaignProgress.ClampUnlocked(0, 6));
            Assert.AreEqual(2, CampaignProgress.AfterWin(1, 0, 6));
            Assert.AreEqual(2, CampaignProgress.AfterWin(2, 0, 6));
            Assert.AreEqual(6, CampaignProgress.AfterWin(5, 4, 6));
            Assert.AreEqual(6, CampaignProgress.AfterWin(6, 5, 6));
        }

        [Test]
        public void CampaignProgress_MatchEndTitleAnnouncesCampaignClear()
        {
            Assert.AreEqual("Поражение", CampaignProgress.MatchEndTitle(false, 5, 6));
            Assert.AreEqual("Победа", CampaignProgress.MatchEndTitle(true, 0, 6));
            Assert.AreEqual("Победа", CampaignProgress.MatchEndTitle(true, 4, 6));
            Assert.AreEqual("Победа\nВы прошли кампанию!", CampaignProgress.MatchEndTitle(true, 5, 6));
        }

        [Test]
        public void CampaignPaths_StepToNeighborsAndTurnAtRightAngles()
        {
            for (int level = 0; level < Campaign.LevelCount; level++)
            {
                Cell[] path = Campaign.GetLevel(level).Path;
                Assert.Greater(path.Length, 2, "Level " + (level + 1));
                for (int i = 1; i < path.Length; i++)
                {
                    int stepX = path[i].X - path[i - 1].X;
                    int stepY = path[i].Y - path[i - 1].Y;
                    Assert.AreEqual(1, System.Math.Abs(stepX) + System.Math.Abs(stepY),
                        "Level " + (level + 1) + " leaves a gap or a diagonal at " + path[i].X + "," + path[i].Y);
                }

                for (int i = 1; i < path.Length - 1; i++)
                {
                    int inX = path[i - 1].X - path[i].X;
                    int inY = path[i - 1].Y - path[i].Y;
                    int outX = path[i + 1].X - path[i].X;
                    int outY = path[i + 1].Y - path[i].Y;
                    int cross = RoadTurns.Cross(inX, inY, outX, outY);
                    int dot = inX * outX + inY * outY;
                    bool straight = cross == 0 && dot == -1;
                    bool rightAngle = System.Math.Abs(cross) == 1 && dot == 0;
                    Assert.IsTrue(straight || rightAngle,
                        "Level " + (level + 1) + " bend at " + path[i].X + "," + path[i].Y + " is not a straight cell or a right angle");
                }
            }
        }

        [Test]
        public void RoadPieces_LineMouthsUpWithTheNeighborCorner()
        {
            float k = RoadTurns.MouthShift;
            Cell[] first = Campaign.GetLevel(0).Path;
            Assert.AreEqual(RoadPiece.NorthWest, RoadTurns.PieceAt(first, FindCell(first, 4, 2)));
            Assert.AreEqual(RoadPiece.SouthEast, RoadTurns.PieceAt(first, FindCell(first, 4, 4)));
            Assert.AreEqual(RoadPiece.EastWest, RoadTurns.PieceAt(first, FindCell(first, 0, 2)));

            RoadTurns.StraightEnds(first, FindCell(first, 4, 3), out float south, out float north);
            Assert.AreEqual(k, south, 0.0001f);
            Assert.AreEqual(-k, north, 0.0001f);
            RoadTurns.StraightEnds(first, FindCell(first, 2, 2), out float entranceWest, out float entranceEast);
            Assert.AreEqual(-k, entranceWest, 0.0001f);
            Assert.AreEqual(-k, entranceEast, 0.0001f);
            RoadTurns.StraightEnds(first, FindCell(first, 7, 4), out float exitWest, out float exitEast);
            Assert.AreEqual(k, exitWest, 0.0001f);
            Assert.AreEqual(k, exitEast, 0.0001f);

            Cell[] second = Campaign.GetLevel(1).Path;
            RoadTurns.StraightEnds(second, FindCell(second, 2, 4), out float columnSouth, out float columnNorth);
            Assert.AreEqual(-k, columnSouth, 0.0001f);
            Assert.AreEqual(-k, columnNorth, 0.0001f);
        }

        [Test]
        public void RoadCenterline_FollowsThePaintedRoadOnEveryLevel()
        {
            float k = RoadTurns.MouthShift;
            Cell[] first = Campaign.GetLevel(0).Path;
            Vec2 entrance = RoadTurns.Along(first, FindCell(first, 2, 2));
            Assert.AreEqual(2.5f, entrance.X, 0.001f);
            Assert.AreEqual(2.5f - k, entrance.Y, 0.001f);
            Vec2 entranceSim = GridMap.Center(new Cell(2, 2));
            Assert.AreEqual(entrance.Y, RoadTurns.PlaceOnRoad(first, entranceSim).Y, 0.001f);
            Assert.Greater(System.Math.Abs(entranceSim.Y - entrance.Y), 0.1f);

            Vec2 bendIn = RoadTurns.CellPoint(first, FindCell(first, 4, 2), 0f);
            Vec2 bendOut = RoadTurns.CellPoint(first, FindCell(first, 4, 2), 1f);
            Assert.AreEqual(4f, bendIn.X, 0.001f);
            Assert.AreEqual(2.5f - k, bendIn.Y, 0.001f);
            Assert.AreEqual(4.5f + k, bendOut.X, 0.001f);
            Assert.AreEqual(3f, bendOut.Y, 0.001f);

            Vec2 exit = RoadTurns.Along(first, FindCell(first, 7, 4));
            Assert.AreEqual(7.5f, exit.X, 0.001f);
            Assert.AreEqual(4.5f + k, exit.Y, 0.001f);

            Cell[] straight = Campaign.GetLevel(2).Path;
            Vec2 plain = GridMap.Center(straight[5]);
            Vec2 plainDrawn = RoadTurns.PlaceOnRoad(straight, plain);
            Assert.AreEqual(plain.X, plainDrawn.X, 0.001f);
            Assert.AreEqual(plain.Y, plainDrawn.Y, 0.001f);

            for (int level = 0; level < Campaign.LevelCount; level++)
            {
                Cell[] path = Campaign.GetLevel(level).Path;
                for (int i = 0; i < path.Length; i++)
                {
                    RoadPiece piece = RoadTurns.PieceAt(path, i);
                    if (RoadTurns.IsStraight(piece))
                    {
                        AssertStraightCenterline(path, i, level);
                        AssertWalkerFeetStayOnTheStrip(path, i, level);
                    }
                    else
                        AssertCornerArc(path, i, level);
                }

                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vec2 leaving = RoadTurns.CellPoint(path, i, 1f);
                    Vec2 entering = RoadTurns.CellPoint(path, i + 1, 0f);
                    string joint = "Level " + (level + 1) + " joint " + path[i].X + "," + path[i].Y;
                    Assert.AreEqual(leaving.X, entering.X, 0.001f, joint);
                    Assert.AreEqual(leaving.Y, entering.Y, 0.001f, joint);
                    Vec2 walked = RoadTurns.OnRoad(path, i, 0.5f);
                    Assert.AreEqual(leaving.X, walked.X, 0.001f, joint);
                    Assert.AreEqual(leaving.Y, walked.Y, 0.001f, joint);
                    Vec2 atDistance = RoadTurns.Along(path, i + 0.5f);
                    Assert.AreEqual(leaving.X, atDistance.X, 0.001f, joint);
                    Assert.AreEqual(leaving.Y, atDistance.Y, 0.001f, joint);
                }
            }
        }

        static void AssertWalkerFeetStayOnTheStrip(Cell[] path, int index, int level)
        {
            float height = GamePresenter.EnemyDrawHeight;
            Vec2 center = RoadTurns.Along(path, index);
            Vec2 drawn = RoadTurns.PlaceWalker(path, index, height);
            string where = "Level " + (level + 1) + " walker " + path[index].X + "," + path[index].Y;
            bool horizontal = RoadTurns.PieceAt(path, index) == RoadPiece.EastWest;
            if (!horizontal)
            {
                Assert.Less(System.Math.Abs(drawn.Y - center.Y), RoadTurns.FootLift(height) * 0.5f, where);
                return;
            }

            float foot = drawn.Y - height * 0.5f;
            float roadBottom = center.Y - RoadTurns.HalfWidth;
            Assert.GreaterOrEqual(foot, roadBottom - 0.02f, where);
            Assert.Less(System.Math.Abs(drawn.X - center.X), 0.001f, where);
        }

        static void AssertStraightCenterline(Cell[] path, int index, int level)
        {
            RoadTurns.StraightEnds(path, index, out float low, out float high);
            Cell cell = path[index];
            Vec2 start = RoadTurns.CellPoint(path, index, 0f);
            Vec2 end = RoadTurns.CellPoint(path, index, 1f);
            Vec2 mid = RoadTurns.CellPoint(path, index, 0.5f);
            string where = "Level " + (level + 1) + " straight " + cell.X + "," + cell.Y;
            if (RoadTurns.PieceAt(path, index) == RoadPiece.EastWest)
            {
                Vec2 west = start.X <= end.X ? start : end;
                Vec2 east = start.X <= end.X ? end : start;
                Assert.AreEqual(cell.X, west.X, 0.001f, where);
                Assert.AreEqual(cell.X + 1f, east.X, 0.001f, where);
                Assert.AreEqual(cell.Y + 0.5f + low, west.Y, 0.001f, where);
                Assert.AreEqual(cell.Y + 0.5f + high, east.Y, 0.001f, where);
                Assert.AreEqual(cell.X + 0.5f, mid.X, 0.001f, where);
                Assert.AreEqual((west.Y + east.Y) * 0.5f, mid.Y, 0.001f, where);
                return;
            }

            Vec2 south = start.Y <= end.Y ? start : end;
            Vec2 north = start.Y <= end.Y ? end : start;
            Assert.AreEqual(cell.Y, south.Y, 0.001f, where);
            Assert.AreEqual(cell.Y + 1f, north.Y, 0.001f, where);
            Assert.AreEqual(cell.X + 0.5f + low, south.X, 0.001f, where);
            Assert.AreEqual(cell.X + 0.5f + high, north.X, 0.001f, where);
            Assert.AreEqual(cell.Y + 0.5f, mid.Y, 0.001f, where);
            Assert.AreEqual((south.X + north.X) * 0.5f, mid.X, 0.001f, where);
        }

        static void AssertCornerArc(Cell[] path, int index, int level)
        {
            RoadPiece piece = RoadTurns.PieceAt(path, index);
            Cell cell = path[index];
            Vec2 center = RoadTurns.ArcCenter(piece, cell);
            string where = "Level " + (level + 1) + " corner " + cell.X + "," + cell.Y;
            for (int s = 0; s <= 4; s++)
            {
                Vec2 point = RoadTurns.CellPoint(path, index, s / 4f);
                Assert.AreEqual(RoadTurns.ArcRadius, Vec2.Distance(center, point), 0.002f, where);
            }

            Vec2 middle = RoadTurns.CellPoint(path, index, 0.5f);
            Assert.GreaterOrEqual(middle.X, cell.X - 0.02f, where);
            Assert.LessOrEqual(middle.X, cell.X + 1.02f, where);
            Assert.GreaterOrEqual(middle.Y, cell.Y - 0.02f, where);
            Assert.LessOrEqual(middle.Y, cell.Y + 1.02f, where);
        }

        static int FindCell(Cell[] path, int x, int y)
        {
            for (int i = 0; i < path.Length; i++)
            {
                if (path[i].X == x && path[i].Y == y)
                    return i;
            }

            Assert.Fail("No cell " + x + "," + y);
            return -1;
        }

        [Test]
        public void Campaign_SideSpritesFaceRight()
        {
            Assert.IsFalse(Campaign.EnemySideFacesLeft(Campaign.Leafbug));
            Assert.IsFalse(Campaign.EnemySideFacesLeft(Campaign.Firebug));
            Assert.IsFalse(Campaign.EnemySideFacesLeft(Campaign.Scorpion));
            Assert.IsFalse(Campaign.EnemySideFacesLeft(Campaign.Crab));
        }

        [Test]
        public void BoardFraming_KeepsMapLargeOnPhoneAspects()
        {
            LevelSpec level = Campaign.GetLevel(0);
            float[] aspects = { 16f / 9f, 19.5f / 9f, 18f / 9f };
            for (int i = 0; i < aspects.Length; i++)
            {
                BoardFraming.Compute(level.Width, level.Height, aspects[i], out float size, out _);
                float fill = BoardFraming.MapFillRatio(level.Width, level.Height, aspects[i], size);
                Assert.GreaterOrEqual(fill, 0.60f, "aspect " + aspects[i]);
            }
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

        static void PlaceAlongPath(MatchSim match, string towerId, int maxTowers)
        {
            LevelSpec level = match.Level;
            int placed = 0;
            for (int i = 0; i < level.Path.Length && placed < maxTowers; i++)
            {
                Cell pathCell = level.Path[i];
                for (int dy = -2; dy <= 2 && placed < maxTowers; dy++)
                {
                    for (int dx = -2; dx <= 2 && placed < maxTowers; dx++)
                    {
                        int adx = dx < 0 ? -dx : dx;
                        int ady = dy < 0 ? -dy : dy;
                        if ((adx > ady ? adx : ady) != 2)
                            continue;
                        if (match.TryPlace(towerId, new Cell(pathCell.X + dx, pathCell.Y + dy)) == ActionResult.Ok)
                            placed += 1;
                    }
                }
            }
        }

        static int CountSpawns(LevelSpec level)
        {
            int count = 0;
            for (int w = 0; w < level.Waves.Length; w++)
            {
                SpawnGroup[] groups = level.Waves[w].Groups;
                for (int g = 0; g < groups.Length; g++)
                    count += groups[g].Count;
            }

            return count;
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
