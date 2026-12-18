using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public readonly struct EnemyType
    {
        public Stats Stats { get; }
        public int Cost { get; }
        public int FirstWave { get; }
        public bool HalfBudget { get; }
        public bool IsBeast { get; }

        public EnemyType(Stats stats, int cost, int firstWave = 1, bool halfBudget = false, bool isBeast = false)
        {
            if (stats.Health <= 0) throw new ArgumentOutOfRangeException(nameof(stats));
            if (cost <= 0) throw new ArgumentOutOfRangeException(nameof(cost));
            if (firstWave < 1) throw new ArgumentOutOfRangeException(nameof(firstWave));
            Stats = stats;
            Cost = cost;
            FirstWave = firstWave;
            HalfBudget = halfBudget;
            IsBeast = isBeast;
        }
    }

    public sealed class Portal : Buildings
    {
        private readonly EnemyType[] roster;
        private readonly int[] order;
        private readonly int[] remaining;
        private Cell[] route = Array.Empty<Cell>();
        private double elapsedSeconds;
        private long spawnNumber;
        private readonly int[] openingOrder;
        private PackPlanner planner;
        private int[] regular;
        private int reservedIndex = -1;
        private readonly List<EnemyPack> packs = new();
        public IReadOnlyList<EnemyPack> Packs => packs;
        public int NextPack { get; private set; }

        public double IntervalSeconds { get; }
        public int PlannedWave { get; private set; }
        internal int Difficulty { get; private set; }
        public Stats PlannedStats(int index) => roster[index].Stats.ForEnemyWave(Difficulty);
        public int Energy { get; private set; }
        public int Pending { get; private set; }
        public IReadOnlyList<int> SpawnOrder => order;
        public IReadOnlyList<int> Remaining => remaining;
        public event Action<Enemy, int> EnemySpawned;
        public event Action QueueChanged;

        internal Portal(string id, Room room, Cell position, Stats stats, int size, EnemyType[] roster, double intervalSeconds)
            : base(id, room, position, stats, size)
        {
            this.roster = roster;
            IntervalSeconds = intervalSeconds;
            remaining = new int[roster.Length];
            order = new int[roster.Length];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            Array.Sort(order, (a, b) => roster[a].Cost.CompareTo(roster[b].Cost));
            openingOrder = Array.FindAll(order, i => roster[i].FirstWave == 1 && !roster[i].HalfBudget);
            if (openingOrder.Length == 0)
                throw new ArgumentException("A portal needs an enemy available on wave one.", nameof(roster));
            if (Array.FindAll(order, i => roster[i].HalfBudget).Length > 1)
                throw new ArgumentException("Only one type can reserve half the wave budget.", nameof(roster));
        }

        public void SetRoute(IReadOnlyList<Cell> points)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));

            // На карте начало линии может быть в центре портала. Первые шаги начинаются за выходом.
            int first = 0;
            while (first < points.Count)
            {
                Cell point = points[first];
                Cell edge = ClosestCell(point);
                int distance = Math.Max(Math.Abs(point.X - edge.X), Math.Abs(point.Y - edge.Y));
                if (distance > Room.World.CellsPerUnit / 2)
                    break;
                first++;
            }

            var cells = new Cell[points.Count - first];
            for (int i = 0; i < cells.Length; i++)
            {
                Cell point = points[first + i];
                if (!Room.World.Contains(point))
                    throw new ArgumentOutOfRangeException(nameof(points));
                cells[i] = point;
            }
            route = cells;
        }

        internal bool OverlapsRoad(Cell center, int size)
        {
            double halfWidth = (size * .5 + 1.5) * Room.World.CellsPerUnit;
            Cell start = Position;
            foreach (Cell end in route)
            {
                double x = end.X - start.X, y = end.Y - start.Y;
                double lengthSquared = x * x + y * y;
                double t = lengthSquared == 0 ? 0 : Math.Clamp(
                    ((center.X - start.X) * x + (center.Y - start.Y) * y) / lengthSquared, 0, 1);
                if (Math.Abs(center.X - start.X - t * x) < halfWidth &&
                    Math.Abs(center.Y - start.Y - t * y) < halfWidth) return true;
                start = end;
            }
            return false;
        }

        internal void Prepare(int wave, int energy, int portalCount = 1, int portalIndex = 0, int? difficulty = null, int introCount = 0)
        {
            int level = difficulty ?? wave;
            if (Difficulty == 0 || level < Difficulty ||
                Array.Exists(roster, t => t.FirstWave > Difficulty && t.FirstWave <= level))
            {
                regular = Array.FindAll(order, i => roster[i].FirstWave <= level && !roster[i].HalfBudget);
                reservedIndex = Array.FindIndex(roster, t => t.HalfBudget && t.FirstWave <= level);
                planner = regular.Length == 0 ? null : new PackPlanner(roster, regular);
            }
            PlannedWave = wave;
            Difficulty = level;
            int Share(int total) => total / portalCount + (portalIndex < total % portalCount ? 1 : 0);
            Energy = Share(energy);
            Pending = 0;
            elapsedSeconds = 0;
            packs.Clear();
            NextPack = 0;
            Array.Clear(remaining, 0, remaining.Length);
            if (introCount > 0)
            {
                int index = openingOrder[0];
                Pending = remaining[index] = Share(introCount);
                Energy = Pending * roster[index].Cost;
                for (int left = Pending; left > 0; left -= 5)
                {
                    var group = new int[Math.Min(left, 5)];
                    Array.Fill(group, index);
                    packs.Add(new EnemyPack(group, group.Length * roster[index].Cost));
                }
                return;
            }
            int balance = Energy;
            if (reservedIndex >= 0)
            {
                // Divide whole trolls after applying the cap to the shared budget.
                int cost = roster[reservedIndex].Cost;
                int quota = Math.Min(Share(energy / 2 / cost), balance / cost);
                balance -= quota * cost;
                for (int i = 0; i < quota; i++)
                {
                    var group = new List<int>(3);
                    int price = cost;
                    for (int j = 0; j < 2 && regular.Length > 0; j++)
                    {
                        int escort = regular[j % regular.Length];
                        if (roster[escort].Cost > balance) escort = regular[0];
                        if (roster[escort].Cost > balance) break;
                        balance -= roster[escort].Cost;
                        price += roster[escort].Cost;
                        group.Add(escort);
                    }
                    group.Add(reservedIndex);
                    packs.Add(new EnemyPack(group.ToArray(), price));
                }
            }
            int heavyPacks = packs.Count;
            while (planner?.Buy(balance, Room.Random) is EnemyPack pack)
            {
                packs.Add(pack);
                balance -= pack.Cost;
            }
            // Release ordinary packs before the troll escorts.
            if (heavyPacks > 0) packs.Reverse();
            foreach (var pack in packs)
            {
                Pending += pack.Members.Count;
                foreach (var member in pack.Members) remaining[member.TypeIndex]++;
            }
        }

        internal void NotifyQueue() => QueueChanged?.Invoke();

        internal Enemy SpawnBoss(int wave)
        {
            if (!IsAlive || !TryFindSpawnCell(out var cell, Enemy.BossRadius)) return null;
            int index = Array.FindLast(order, i => roster[i].FirstWave <= wave);
            var basis = roster[index].Stats;
            int tier = wave / 5;
            int Scale(int value, double multiplier) => (int)Math.Min(int.MaxValue, Math.Round(value * multiplier));
            var stats = new Stats(Scale(basis.MaxHealth, 4d + tier), basis.MoveSpeed,
                Scale(basis.Damage, 1.5 + .25 * tier), basis.AggroRadius, Math.Max(2, basis.InteractionRadius),
                basis.AttackSpeed, Scale(basis.TownHallDamage, 2), lifeSteal: basis.LifeSteal);
            var boss = Room.SpawnEnemy($"{Id}-Boss-{wave}", cell, stats, wave: wave);
            boss.IsBoss = true;
            boss.IsBeast = roster[index].IsBeast;
            boss.Abilities.Origin = (this, index);
            boss.EnergyCost = Scale(roster[index].Cost, 3);
            boss.FollowRoute(route);
            EnemySpawned?.Invoke(boss, index);
            return boss;
        }

        internal void Advance(double seconds, int waveIndex)
        {
            bool standalone = waveIndex == 0;
            if (!standalone && (waveIndex != PlannedWave || Pending == 0)) return;
            elapsedSeconds += seconds;
            double due = Math.Floor(elapsedSeconds / IntervalSeconds + 1e-9);
            if (due < 1) return;
            elapsedSeconds = Math.Max(0, elapsedSeconds - due * IntervalSeconds);
            while (due-- > 0 && IsAlive && (standalone || Pending > 0))
            {
                var pack = standalone ? null : packs[NextPack];
                int batch = standalone ? Room.Random.Next(3, 6) : pack.Members.Count - pack.Released;
                for (int i = 0; i < batch; i++)
                {
                    if (!IsAlive || !TryFindSpawnCell(out Cell cell))
                    {
                        NotifyQueue();
                        return;
                    }
                    var member = standalone ? null : pack.Members[pack.Released];
                    int index = member?.TypeIndex ?? openingOrder[Room.Random.Next(openingOrder.Length)];
                    Enemy enemy = Room.SpawnEnemy($"{Id}-Enemy-{++spawnNumber}", cell, roster[index].Stats, wave: standalone ? 0 : Difficulty);
                    enemy.IsBeast = roster[index].IsBeast;
                    enemy.Abilities.Origin = (this, index);
                    enemy.EnergyCost = roster[index].Cost;
                    enemy.FollowRoute(route);
                    if (!standalone)
                    {
                        foreach (var id in member.Skills)
                        {
                            enemy.Abilities.AddSlot();
                            enemy.Abilities.Learn(id);
                        }
                        remaining[index]--;
                        Pending--;
                        if (++pack.Released == pack.Members.Count) NextPack++;
                    }
                    EnemySpawned?.Invoke(enemy, index);
                }
                NotifyQueue();
            }
        }
    }
}
