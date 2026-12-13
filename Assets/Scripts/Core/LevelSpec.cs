using System;
using System.Collections.Generic;

namespace SimpleTowerDefense.Core
{
    public enum DamageKind
    {
        Bolt,
        Arcane
    }

    public sealed class EnemyStats
    {
        public readonly string Id;
        public readonly float MaxHealth;
        public readonly float Speed;
        public readonly int Reward;
        public readonly float BoltTaken;
        public readonly float ArcaneTaken;

        public EnemyStats(string id, float maxHealth, float speed, int reward, float boltTaken, float arcaneTaken)
        {
            Id = id;
            MaxHealth = maxHealth;
            Speed = speed;
            Reward = reward;
            BoltTaken = boltTaken;
            ArcaneTaken = arcaneTaken;
        }

        public float Taken(DamageKind kind)
        {
            return kind == DamageKind.Bolt ? BoltTaken : ArcaneTaken;
        }
    }

    public sealed class TowerRankStats
    {
        public readonly int Damage;
        public readonly float Range;
        public readonly float ShotsPerSecond;
        public readonly int Targets;
        public readonly float Splash;
        public readonly int UpgradeCost;

        public TowerRankStats(int damage, float range, float shotsPerSecond, int targets, float splash, int upgradeCost)
        {
            Damage = damage;
            Range = range;
            ShotsPerSecond = shotsPerSecond;
            Targets = targets;
            Splash = splash;
            UpgradeCost = upgradeCost;
        }
    }

    public sealed class TowerStats
    {
        public readonly string Id;
        public readonly DamageKind Kind;
        public readonly int Cost;
        public readonly TowerRankStats[] Ranks;

        public TowerStats(string id, DamageKind kind, int cost, TowerRankStats[] ranks)
        {
            if (ranks == null || ranks.Length != 3)
                throw new ArgumentException("A tower has three ranks.");
            Id = id;
            Kind = kind;
            Cost = cost;
            Ranks = ranks;
        }
    }

    public readonly struct SpawnGroup
    {
        public readonly string EnemyId;
        public readonly int Count;
        public readonly float Gap;

        public SpawnGroup(string enemyId, int count, float gap)
        {
            EnemyId = enemyId;
            Count = count;
            Gap = gap;
        }
    }

    public sealed class WaveSpec
    {
        public readonly float StartDelay;
        public readonly SpawnGroup[] Groups;

        public WaveSpec(float startDelay, params SpawnGroup[] groups)
        {
            StartDelay = startDelay;
            Groups = groups ?? new SpawnGroup[0];
        }
    }

    public sealed class LevelSpec
    {
        public readonly string Name;
        public readonly int Width;
        public readonly int Height;
        public readonly int StartingLives;
        public readonly int StartingGold;
        public readonly Cell[] Path;
        public readonly Cell[] Water;
        public readonly Cell[] Trees;
        public readonly string[] AllowedTowers;
        public readonly WaveSpec[] Waves;
        public readonly Dictionary<string, EnemyStats> Enemies;
        public readonly Dictionary<string, TowerStats> Towers;
        public readonly PolylinePath Route;
        public readonly HashSet<Cell> Blocked;
        public readonly float PreparationTime;

        public LevelSpec(
            string name,
            int width,
            int height,
            int startingLives,
            int startingGold,
            Cell[] path,
            Cell[] water,
            Cell[] trees,
            string[] allowedTowers,
            WaveSpec[] waves,
            EnemyStats[] enemies,
            TowerStats[] towers,
            float preparationTime = 0f)
        {
            if (path == null || path.Length < 2)
                throw new ArgumentException("A level path needs at least two cells.");

            Name = name;
            Width = width;
            Height = height;
            StartingLives = startingLives;
            StartingGold = startingGold;
            Path = path;
            Water = water ?? new Cell[0];
            Trees = trees ?? new Cell[0];
            AllowedTowers = allowedTowers ?? new string[0];
            Waves = waves ?? new WaveSpec[0];
            PreparationTime = preparationTime < 0f ? 0f : preparationTime;
            Enemies = new Dictionary<string, EnemyStats>();
            Towers = new Dictionary<string, TowerStats>();
            for (int i = 0; i < enemies.Length; i++)
                Enemies.Add(enemies[i].Id, enemies[i]);
            for (int i = 0; i < towers.Length; i++)
                Towers.Add(towers[i].Id, towers[i]);

            var points = new Vec2[path.Length];
            for (int i = 1; i < path.Length; i++)
            {
                int dx = Math.Abs(path[i].X - path[i - 1].X);
                int dy = Math.Abs(path[i].Y - path[i - 1].Y);
                if (dx + dy != 1)
                    throw new ArgumentException("Path cells must be orthogonal neighbours.");
            }

            for (int i = 0; i < path.Length; i++)
                points[i] = GridMap.Center(path[i]);
            Route = new PolylinePath(points);
            Blocked = new HashSet<Cell>();
            for (int i = 0; i < path.Length; i++)
                Blocked.Add(path[i]);
            for (int i = 0; i < Water.Length; i++)
                Blocked.Add(Water[i]);
            for (int i = 0; i < Trees.Length; i++)
                Blocked.Add(Trees[i]);
        }

        public bool Allows(string towerId)
        {
            for (int i = 0; i < AllowedTowers.Length; i++)
            {
                if (AllowedTowers[i] == towerId)
                    return true;
            }

            return false;
        }

        public bool InBounds(Cell cell)
        {
            return cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;
        }
    }
}
