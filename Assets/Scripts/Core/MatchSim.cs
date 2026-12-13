using System;
using System.Collections.Generic;

namespace SimpleTowerDefense.Core
{
    public enum MatchResult
    {
        Playing,
        Won,
        Lost
    }

    public enum ActionResult
    {
        Ok,
        MatchOver,
        UnknownTower,
        TowerLocked,
        NotEnoughGold,
        OutOfBounds,
        Blocked,
        Occupied,
        MaxRank,
        NoTower
    }

    public enum SimEventType
    {
        Shot,
        Killed,
        Leaked
    }

    public readonly struct SimEvent
    {
        public readonly SimEventType Type;
        public readonly int EnemyId;
        public readonly string EnemyStatsId;
        public readonly int TowerIndex;
        public readonly string TowerStatsId;
        public readonly Vec2 From;
        public readonly Vec2 To;

        public SimEvent(
            SimEventType type,
            int enemyId,
            string enemyStatsId,
            int towerIndex,
            string towerStatsId,
            Vec2 from,
            Vec2 to)
        {
            Type = type;
            EnemyId = enemyId;
            EnemyStatsId = enemyStatsId;
            TowerIndex = towerIndex;
            TowerStatsId = towerStatsId;
            From = from;
            To = to;
        }
    }

    public sealed class SimEnemy
    {
        public int Id;
        public string StatsId;
        public float Health;
        public float MaxHealth;
        public float Distance;
        public float Speed;
        public int Reward;
        public float BoltTaken;
        public float ArcaneTaken;
    }

    public sealed class SimTower
    {
        public Cell Cell;
        public string StatsId;
        public DamageKind Kind;
        public int Rank;
        public int Invested;
        public int Damage;
        public float Range;
        public float ShotsPerSecond;
        public int Targets;
        public float Splash;
        public int UpgradeCost;
        public float TimeUntilShot;
        public Vec2 Aim;
    }

    public sealed class MatchSim
    {
        readonly LevelSpec _level;
        readonly List<SimEnemy> _enemies = new List<SimEnemy>();
        readonly List<SimTower> _towers = new List<SimTower>();
        readonly List<PlannedSpawn> _spawns = new List<PlannedSpawn>();
        readonly List<SimEnemy> _targetBuffer = new List<SimEnemy>();
        int _nextSpawn;
        int _nextEnemyId = 1;
        float _time;
        float _preparationRemaining;

        public int Lives { get; private set; }
        public int Gold { get; private set; }
        public MatchResult Result { get; private set; }
        public int WaveCount { get; private set; }
        public int CurrentWave { get; private set; }
        public float PreparationRemaining { get { return _preparationRemaining; } }
        public bool IsPreparing { get { return _preparationRemaining > 0f; } }
        public IReadOnlyList<SimEnemy> Enemies { get { return _enemies; } }
        public IReadOnlyList<SimTower> Towers { get { return _towers; } }
        public LevelSpec Level { get { return _level; } }

        public MatchSim(LevelSpec level)
        {
            if (level == null)
                throw new ArgumentNullException(nameof(level));

            _level = level;
            Lives = level.StartingLives;
            Gold = level.StartingGold;
            WaveCount = level.Waves.Length;
            _preparationRemaining = level.PreparationTime;
            BuildSpawns();
            if (Lives <= 0)
                Result = MatchResult.Lost;
            else if (_preparationRemaining <= 0f)
                SpawnDue();
        }

        public void SkipPreparation()
        {
            _preparationRemaining = 0f;
        }

        public Vec2 EnemyPosition(SimEnemy enemy)
        {
            return _level.Route.GetPosition(enemy.Distance);
        }

        public Vec2 EnemyDirection(SimEnemy enemy)
        {
            return _level.Route.GetDirection(enemy.Distance);
        }

        public ActionResult CheckPlace(string towerId, Cell cell)
        {
            if (Result != MatchResult.Playing)
                return ActionResult.MatchOver;
            if (!_level.Towers.ContainsKey(towerId))
                return ActionResult.UnknownTower;
            if (!_level.Allows(towerId))
                return ActionResult.TowerLocked;
            if (!_level.InBounds(cell))
                return ActionResult.OutOfBounds;
            if (_level.Blocked.Contains(cell))
                return ActionResult.Blocked;

            for (int i = 0; i < _towers.Count; i++)
            {
                if (_towers[i].Cell.Equals(cell))
                    return ActionResult.Occupied;
            }

            if (TowerSpacing.NearRoad(_level, cell))
                return ActionResult.Blocked;
            for (int i = 0; i < _towers.Count; i++)
            {
                if (TowerSpacing.Near(_towers[i].Cell, cell))
                    return ActionResult.Occupied;
            }

            TowerStats stats = _level.Towers[towerId];
            if (Gold < stats.Cost)
                return ActionResult.NotEnoughGold;
            return ActionResult.Ok;
        }

        public ActionResult TryPlace(string towerId, Cell cell)
        {
            ActionResult result = CheckPlace(towerId, cell);
            if (result != ActionResult.Ok)
                return result;

            TowerStats stats = _level.Towers[towerId];
            Gold -= stats.Cost;
            var tower = new SimTower();
            tower.Cell = cell;
            tower.StatsId = stats.Id;
            tower.Kind = stats.Kind;
            tower.Rank = 1;
            tower.Invested = stats.Cost;
            tower.Aim = GridMap.Center(cell);
            ApplyRank(tower, stats.Ranks[0]);
            _towers.Add(tower);
            return ActionResult.Ok;
        }

        public ActionResult TryUpgrade(int towerIndex)
        {
            if (Result != MatchResult.Playing)
                return ActionResult.MatchOver;
            if (towerIndex < 0 || towerIndex >= _towers.Count)
                return ActionResult.NoTower;

            SimTower tower = _towers[towerIndex];
            if (tower.Rank >= 3)
                return ActionResult.MaxRank;
            if (Gold < tower.UpgradeCost)
                return ActionResult.NotEnoughGold;

            Gold -= tower.UpgradeCost;
            tower.Invested += tower.UpgradeCost;
            tower.Rank += 1;
            ApplyRank(tower, _level.Towers[tower.StatsId].Ranks[tower.Rank - 1]);
            return ActionResult.Ok;
        }

        public ActionResult TrySell(int towerIndex)
        {
            if (Result != MatchResult.Playing)
                return ActionResult.MatchOver;
            if (towerIndex < 0 || towerIndex >= _towers.Count)
                return ActionResult.NoTower;

            Gold += _towers[towerIndex].Invested / 2;
            _towers.RemoveAt(towerIndex);
            return ActionResult.Ok;
        }

        public void Tick(float deltaTime, List<SimEvent> events)
        {
            if (deltaTime < 0f)
                deltaTime = 0f;
            if (Result != MatchResult.Playing)
                return;

            if (_preparationRemaining > 0f)
            {
                _preparationRemaining -= deltaTime;
                if (_preparationRemaining > 0f)
                    return;
                _preparationRemaining = 0f;
            }

            _time += deltaTime;
            SpawnDue();
            Move(deltaTime, events);
            if (Result != MatchResult.Playing)
                return;

            Shoot(deltaTime, events);
            if (Result == MatchResult.Playing && _nextSpawn >= _spawns.Count && _enemies.Count == 0)
                Result = MatchResult.Won;
        }

        static void ApplyRank(SimTower tower, TowerRankStats rank)
        {
            tower.Damage = rank.Damage;
            tower.Range = rank.Range;
            tower.ShotsPerSecond = rank.ShotsPerSecond;
            tower.Targets = rank.Targets;
            tower.Splash = rank.Splash;
            tower.UpgradeCost = rank.UpgradeCost;
        }

        void BuildSpawns()
        {
            float time = 0f;
            for (int w = 0; w < _level.Waves.Length; w++)
            {
                WaveSpec wave = _level.Waves[w];
                time += wave.StartDelay;
                for (int g = 0; g < wave.Groups.Length; g++)
                {
                    SpawnGroup group = wave.Groups[g];
                    for (int i = 0; i < group.Count; i++)
                    {
                        _spawns.Add(new PlannedSpawn(time, group.EnemyId, w + 1));
                        bool moreInGroup = i < group.Count - 1;
                        bool moreGroups = g < wave.Groups.Length - 1;
                        if (moreInGroup || moreGroups)
                            time += group.Gap;
                    }
                }
            }
        }

        void SpawnDue()
        {
            while (_nextSpawn < _spawns.Count && _spawns[_nextSpawn].Time <= _time)
            {
                PlannedSpawn spawn = _spawns[_nextSpawn];
                _nextSpawn += 1;
                CurrentWave = spawn.Wave;
                if (!_level.Enemies.ContainsKey(spawn.EnemyId))
                    throw new InvalidOperationException("Unknown enemy " + spawn.EnemyId);

                EnemyStats stats = _level.Enemies[spawn.EnemyId];
                var enemy = new SimEnemy();
                enemy.Id = _nextEnemyId;
                _nextEnemyId += 1;
                enemy.StatsId = stats.Id;
                enemy.MaxHealth = stats.MaxHealth;
                enemy.Health = stats.MaxHealth;
                enemy.Speed = stats.Speed;
                enemy.Reward = stats.Reward;
                enemy.BoltTaken = stats.BoltTaken;
                enemy.ArcaneTaken = stats.ArcaneTaken;
                _enemies.Add(enemy);
            }
        }

        void Move(float deltaTime, List<SimEvent> events)
        {
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                SimEnemy enemy = _enemies[i];
                enemy.Distance += enemy.Speed * deltaTime;
                if (enemy.Distance < _level.Route.Length)
                    continue;

                Vec2 at = _level.Route.GetPosition(_level.Route.Length);
                _enemies.RemoveAt(i);
                Lives -= 1;
                if (events != null)
                    events.Add(new SimEvent(SimEventType.Leaked, enemy.Id, enemy.StatsId, -1, null, at, at));
                if (Lives <= 0)
                {
                    Result = MatchResult.Lost;
                    return;
                }
            }
        }

        void Shoot(float deltaTime, List<SimEvent> events)
        {
            for (int t = 0; t < _towers.Count; t++)
            {
                SimTower tower = _towers[t];
                float interval = tower.ShotsPerSecond <= 0f ? 0f : 1f / tower.ShotsPerSecond;
                tower.TimeUntilShot -= deltaTime;
                int guard = 0;
                while (tower.TimeUntilShot <= 0f && guard < 8)
                {
                    CollectTargets(tower);
                    if (_targetBuffer.Count == 0)
                    {
                        tower.TimeUntilShot = 0f;
                        break;
                    }

                    bool fired = false;
                    for (int i = 0; i < _targetBuffer.Count; i++)
                    {
                        SimEnemy target = _targetBuffer[i];
                        if (target.Health <= 0f)
                            continue;
                        if (!fired)
                        {
                            tower.Aim = EnemyPosition(target);
                            fired = true;
                        }

                        Hit(tower, t, target, events);
                    }

                    if (!fired)
                    {
                        tower.TimeUntilShot = 0f;
                        break;
                    }

                    guard += 1;
                    if (interval <= 0f)
                    {
                        tower.TimeUntilShot = 0f;
                        break;
                    }

                    tower.TimeUntilShot += interval;
                }
            }
        }

        void CollectTargets(SimTower tower)
        {
            _targetBuffer.Clear();
            Vec2 origin = GridMap.Center(tower.Cell);
            int wanted = tower.Targets < 1 ? 1 : tower.Targets;
            while (_targetBuffer.Count < wanted)
            {
                SimEnemy best = null;
                float bestDistance = tower.Range;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    SimEnemy enemy = _enemies[i];
                    if (enemy.Health <= 0f || ContainsTarget(enemy))
                        continue;
                    float distance = Vec2.Distance(origin, EnemyPosition(enemy));
                    if (distance <= bestDistance)
                    {
                        bestDistance = distance;
                        best = enemy;
                    }
                }

                if (best == null)
                    break;
                _targetBuffer.Add(best);
            }
        }

        bool ContainsTarget(SimEnemy enemy)
        {
            for (int i = 0; i < _targetBuffer.Count; i++)
            {
                if (_targetBuffer[i] == enemy)
                    return true;
            }

            return false;
        }

        void Hit(SimTower tower, int towerIndex, SimEnemy primary, List<SimEvent> events)
        {
            if (primary == null || primary.Health <= 0f)
                return;

            Vec2 from = GridMap.Center(tower.Cell);
            Vec2 to = EnemyPosition(primary);
            if (events != null)
            {
                events.Add(new SimEvent(
                    SimEventType.Shot,
                    primary.Id,
                    primary.StatsId,
                    towerIndex,
                    tower.StatsId,
                    from,
                    to));
            }

            ApplyDamage(tower, primary, events);
            if (tower.Splash <= 0f)
                return;

            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                SimEnemy other = _enemies[i];
                if (other == primary || other.Health <= 0f)
                    continue;
                if (Vec2.Distance(to, EnemyPosition(other)) <= tower.Splash)
                    ApplyDamage(tower, other, events);
            }
        }

        void ApplyDamage(SimTower tower, SimEnemy enemy, List<SimEvent> events)
        {
            if (enemy.Health <= 0f)
                return;

            float taken = tower.Kind == DamageKind.Bolt ? enemy.BoltTaken : enemy.ArcaneTaken;
            enemy.Health -= tower.Damage * taken;
            if (enemy.Health > 0f)
                return;

            Gold += enemy.Reward;
            Vec2 at = EnemyPosition(enemy);
            _enemies.Remove(enemy);
            if (events != null)
            {
                events.Add(new SimEvent(
                    SimEventType.Killed,
                    enemy.Id,
                    enemy.StatsId,
                    -1,
                    tower.StatsId,
                    at,
                    at));
            }
        }

        struct PlannedSpawn
        {
            public readonly float Time;
            public readonly string EnemyId;
            public readonly int Wave;

            public PlannedSpawn(float time, string enemyId, int wave)
            {
                Time = time;
                EnemyId = enemyId;
                Wave = wave;
            }
        }
    }
}
