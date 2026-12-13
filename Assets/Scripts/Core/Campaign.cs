using System.Collections.Generic;

namespace SimpleTowerDefense.Core
{
    public static class Campaign
    {
        public const string Ballista = "ballista";
        public const string Portal = "portal";
        public const string Leafbug = "leafbug";
        public const string Firebug = "firebug";
        public const string Scorpion = "scorpion";
        public const string Crab = "crab";

        public static int LevelCount { get { return 6; } }

        public static bool EnemySideFacesLeft(string id)
        {
            return id == Scorpion || id == Crab;
        }

        public static LevelSpec GetLevel(int index)
        {
            switch (index)
            {
                case 0: return Level1();
                case 1: return Level2();
                case 2: return Level3();
                case 3: return Level4();
                case 4: return Level5();
                default: return Level6();
            }
        }

        public static EnemyStats[] Enemies()
        {
            return new[]
            {
                new EnemyStats(Leafbug, 12f, 1.15f, 4, 1f, 1f),
                new EnemyStats(Firebug, 34f, 1f, 8, 1f, 1f),
                new EnemyStats(Scorpion, 85f, 0.65f, 14, 0.5f, 1f),
                new EnemyStats(Crab, 170f, 0.45f, 22, 1f, 0.45f)
            };
        }

        public static TowerStats[] Towers()
        {
            return new[]
            {
                new TowerStats(Ballista, DamageKind.Bolt, 20, new[]
                {
                    new TowerRankStats(6, 1.7f, 0.9f, 1, 0f, 30),
                    new TowerRankStats(11, 1.95f, 1.05f, 1, 0f, 45),
                    new TowerRankStats(8, 2.2f, 1f, 3, 0f, 0)
                }),
                new TowerStats(Portal, DamageKind.Arcane, 35, new[]
                {
                    new TowerRankStats(18, 1.65f, 0.6f, 1, 0.9f, 40),
                    new TowerRankStats(28, 1.85f, 0.65f, 1, 1.2f, 55),
                    new TowerRankStats(40, 2.05f, 0.7f, 1, 1.6f, 0)
                })
            };
        }

        static LevelSpec Make(
            string name,
            int width,
            int height,
            int lives,
            int gold,
            Cell[] path,
            Cell[] water,
            Cell[] trees,
            string[] towers,
            WaveSpec[] waves)
        {
            return new LevelSpec(name, width, height, lives, gold, path, water, trees, towers, waves, Enemies(), Towers(), 15f);
        }

        static Cell[] Line(int x0, int y0, int x1, int y1)
        {
            var cells = new List<Cell>();
            int x = x0;
            int y = y0;
            cells.Add(new Cell(x, y));
            while (x != x1 || y != y1)
            {
                if (x != x1)
                    x += x < x1 ? 1 : -1;
                else
                    y += y < y1 ? 1 : -1;
                cells.Add(new Cell(x, y));
            }

            return cells.ToArray();
        }

        static Cell[] Join(params Cell[][] parts)
        {
            var cells = new List<Cell>();
            for (int p = 0; p < parts.Length; p++)
            {
                int start = p == 0 ? 0 : 1;
                for (int i = start; i < parts[p].Length; i++)
                    cells.Add(parts[p][i]);
            }

            return cells.ToArray();
        }

        static LevelSpec Level1()
        {
            Cell[] path = Join(Line(0, 2, 4, 2), Line(4, 2, 4, 4), Line(4, 4, 10, 4));
            return Make(
                "Поворот",
                12, 7, 5, 80,
                path,
                new Cell[0],
                new[] { new Cell(1, 5), new Cell(8, 1) },
                new[] { Ballista },
                new[]
                {
                    new WaveSpec(0f, new SpawnGroup(Leafbug, 8, 0.9f)),
                    new WaveSpec(3f, new SpawnGroup(Leafbug, 10, 0.7f)),
                    new WaveSpec(3f, new SpawnGroup(Leafbug, 10, 0.55f))
                });
        }

        static LevelSpec Level2()
        {
            Cell[] path = Join(Line(0, 1, 8, 1), Line(8, 1, 8, 5), Line(8, 5, 2, 5), Line(2, 5, 2, 3), Line(2, 3, 11, 3));
            return Make(
                "Длинная дорога",
                13, 7, 4, 60,
                path,
                new Cell[0],
                new[] { new Cell(5, 3), new Cell(10, 5) },
                new[] { Ballista },
                new[]
                {
                    new WaveSpec(0f, new SpawnGroup(Leafbug, 8, 0.7f)),
                    new WaveSpec(3f, new SpawnGroup(Leafbug, 12, 0.45f)),
                    new WaveSpec(3f, new SpawnGroup(Leafbug, 14, 0.35f))
                });
        }

        static LevelSpec Level3()
        {
            Cell[] path = Join(Line(0, 3, 11, 3));
            return Make(
                "Пруд",
                13, 7, 4, 80,
                path,
                new[] { new Cell(3, 1), new Cell(4, 1), new Cell(3, 2), new Cell(4, 2), new Cell(8, 5), new Cell(9, 5) },
                new[] { new Cell(1, 5), new Cell(11, 1) },
                new[] { Ballista, Portal },
                new[]
                {
                    new WaveSpec(0f, new SpawnGroup(Leafbug, 8, 0.7f)),
                    new WaveSpec(3f, new SpawnGroup(Firebug, 6, 0.8f), new SpawnGroup(Leafbug, 8, 0.45f)),
                    new WaveSpec(3f, new SpawnGroup(Firebug, 10, 0.55f))
                });
        }

        static LevelSpec Level4()
        {
            Cell[] path = Join(Line(0, 5, 5, 5), Line(5, 5, 5, 1), Line(5, 1, 12, 1));
            return Make(
                "Мост",
                14, 7, 3, 110,
                path,
                new[] { new Cell(6, 4), new Cell(7, 4), new Cell(8, 4), new Cell(6, 3), new Cell(7, 3) },
                new[] { new Cell(1, 2), new Cell(10, 5) },
                new[] { Ballista, Portal },
                new[]
                {
                    new WaveSpec(0f, new SpawnGroup(Leafbug, 8, 0.6f)),
                    new WaveSpec(3f, new SpawnGroup(Scorpion, 4, 1.1f), new SpawnGroup(Leafbug, 8, 0.4f)),
                    new WaveSpec(4f, new SpawnGroup(Scorpion, 6, 0.9f))
                });
        }

        static LevelSpec Level5()
        {
            Cell[] path = Join(Line(0, 3, 3, 3), Line(3, 3, 3, 1), Line(3, 1, 8, 1), Line(8, 1, 8, 5), Line(8, 5, 12, 5));
            return Make(
                "Теснина",
                14, 7, 3, 120,
                path,
                new Cell[0],
                new[] { new Cell(2, 2), new Cell(4, 2), new Cell(7, 2), new Cell(9, 4), new Cell(10, 4) },
                new[] { Ballista, Portal },
                new[]
                {
                    new WaveSpec(0f, new SpawnGroup(Firebug, 6, 0.8f)),
                    new WaveSpec(3f, new SpawnGroup(Crab, 2, 2f), new SpawnGroup(Firebug, 5, 0.6f)),
                    new WaveSpec(4f, new SpawnGroup(Crab, 3, 1.6f), new SpawnGroup(Scorpion, 3, 1f))
                });
        }

        static LevelSpec Level6()
        {
            Cell[] path = Join(
                Line(0, 1, 6, 1),
                Line(6, 1, 6, 5),
                Line(6, 5, 12, 5),
                Line(12, 5, 12, 2),
                Line(12, 2, 16, 2));
            return Make(
                "Финал",
                18, 8, 3, 150,
                path,
                new[] { new Cell(2, 4), new Cell(3, 4), new Cell(2, 5), new Cell(14, 5), new Cell(15, 5) },
                new[] { new Cell(1, 6), new Cell(8, 3), new Cell(10, 1), new Cell(15, 6) },
                new[] { Ballista, Portal },
                new[]
                {
                    new WaveSpec(0f, new SpawnGroup(Leafbug, 10, 0.45f)),
                    new WaveSpec(3f, new SpawnGroup(Firebug, 8, 0.55f), new SpawnGroup(Scorpion, 3, 1.2f)),
                    new WaveSpec(4f, new SpawnGroup(Crab, 2, 1.8f), new SpawnGroup(Leafbug, 8, 0.35f)),
                    new WaveSpec(4f, new SpawnGroup(Scorpion, 4, 0.9f), new SpawnGroup(Crab, 3, 1.5f), new SpawnGroup(Firebug, 6, 0.4f))
                });
        }
    }
}
