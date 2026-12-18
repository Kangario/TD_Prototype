using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class Room
    {
        private const int InitialCharacters = 50;
        private const int InitialEnemies = 100;
        public const int DefaultGold = 150;
        public long Gold { get; private set; }
        private readonly List<Farm> farms = new();
        private int farmId;
        private int bonusGoldPercent;
        public IReadOnlyList<Farm> Farms => farms;
        internal bool TradingAllowed => !IsGameOver;
        private readonly List<string> unusedNames = new();

        internal string DrawName()
        {
            if (unusedNames.Count == 0) unusedNames.AddRange(VikingNames.All);
            int index = Random.Next(unusedNames.Count);
            string name = unusedNames[index];
            unusedNames.RemoveAt(index);
            return name;
        }

        internal bool SpendGold(long price)
        {
            if (!TradingAllowed || price <= 0 || Gold < price) return false;
            Gold -= price;
            return true;
        }
        private const double DeathAnimationSeconds = 2;
        private readonly List<BaseEntity> entities = new(InitialCharacters + InitialEnemies);
        private readonly MobileEntityPool<Characters> characters;
        private readonly MobileEntityPool<Enemy> enemies;
        private readonly List<Portal> portals = new();
        private readonly List<TownHall> halls = new();
        private readonly List<Barricade> walls = new();
        private bool lastEnemyKilled;
        private Portal bossGate;
        public event Action<Enemy> BossSpawned;
        internal int BattleNumber { get; private set; }
        public bool BossPending => bossGate != null;

        public bool IsGameOver { get; private set; }
        public event Action GameOver;
        public double Time { get; private set; }
        public SkillInventory Inventory { get; }
        public WeaponInventory Weapons { get; }
        public SkillEffects Effects { get; }
        internal Random Random { get; }
        internal double TickDuration { get; private set; }

        public World World { get; }
        internal Crowd Crowd { get; }
        public IReadOnlyList<BaseEntity> Entities => entities;
        public Item SpawnItem(string id, Cell position, Stats stats) =>
            Register(new Item(id, this, position, stats));

        public void RemoveItem(Item item)
        {
            if (item != null && entities.Remove(item) && item.IsAlive)
                item.Combat.Execute(item);
        }
        public int AvailableCharacters => characters.Count;
        public int AvailableEnemies => enemies.Count;

        public Room(World world, int? seed = null, int startingGold = DefaultGold)
        {
            if (startingGold < 0) throw new ArgumentOutOfRangeException(nameof(startingGold));
            Gold = startingGold;
            World = world ?? throw new ArgumentNullException(nameof(world));
            Crowd = new Crowd(this);
            Random = seed.HasValue ? new Random(seed.Value) : new Random();
            Inventory = new SkillInventory(this);
            Weapons = new WeaponInventory(this);
            Effects = new SkillEffects(this);
            characters = new MobileEntityPool<Characters>(InitialCharacters, () => new Characters(this), growth: 50);
            enemies = new MobileEntityPool<Enemy>(InitialEnemies, () => new Enemy(this));
        }

        public Characters Spawn(string id, Cell position, Stats stats, CombatBase combat = null)
        {
            return Register(characters.Rent(id, Crowd.SpawnPoint(position), stats, combat));
        }

        public Enemy SpawnEnemy(string id, Cell position, Stats stats, CombatBase combat = null, int wave = 0)
        {
            var enemy = Register(enemies.Rent(id, Crowd.SpawnPoint(position), stats.ForEnemyWave(wave), combat));
            enemy.SpawnWave = wave;
            enemy.ResetArrival();
            lastEnemyKilled = false;
            enemy.Combat.Died += CheckEnemies;
            return enemy;
        }

        internal void CheckEnemies() =>
            lastEnemyKilled = !entities.Exists(e => e is Enemy enemy && enemy.IsAlive && !enemy.PermanentAlly);

        internal void RewardKill(Enemy victim, BaseEntity attacker, bool? friendlySource)
        {
            // A wound can outlive its attacker or a temporary conversion.
            bool activeAlly = IsActive(attacker) && !attacker.IsHostile;
            if (victim.ReachedTownHall || !victim.IsHostile || !(friendlySource ?? activeAlly))
                return;

            Gold += victim.EnergyCost;
            if (activeAlly)
            {
                long bonus = bonusGoldPercent + (long)victim.EnergyCost * (5 * attacker.Abilities.Count(SkillId.Survival) +
                    (victim.Abilities.Has(SkillId.TrueNameRune) ? 25 : 0));
                Gold += bonus / 100;
                bonusGoldPercent = (int)(bonus % 100);
            }
            if (!activeAlly) return;

            // Nearby supports share the reward. A long-range killer always participates.
            long radius = 10L * World.CellsPerUnit;
            bool Participates(Characters hero) => hero.Progression.Eligible &&
                (hero == attacker || hero.Position.DistanceSquared(victim.Position) <= radius * radius);
            int count = 0;
            foreach (var entity in entities)
                if (entity is Characters hero && Participates(hero)) count++;
            if (count == 0) return;
            double share = 10d * victim.EnergyCost / count;
            foreach (var entity in entities)
                if (entity is Characters hero && Participates(hero)) hero.Progression.Gain(share);
        }

        // В автономной Room возврат в пул явный. В игре с волнами он происходит после анимации.
        public bool Despawn(MobileEntity entity)
        {
            if (entity == null || entity.Room != this || !entities.Remove(entity))
                return false;

            if (entity is Characters character)
                characters.Return(character);
            else
                enemies.Return((Enemy)entity);
            return true;
        }

        internal Characters Recruit(string id, Cell position, Stats stats)
        {
            int price = TownHall.HirePrice;
            if (!TradingAllowed || Gold < price) return null;
            var hero = Spawn(id, position, stats);
            hero.SetWeapon(WeaponType.None);
            Gold -= price;
            return hero;
        }

        internal bool FarmSiteFree(Cell cell)
        {
            if (!CanPlaceBuilding(cell, Farm.Size, out var min, out var max)) return false;
            foreach (var portal in portals)
                if (portal.IsAlive && portal.OverlapsRoad(cell, Farm.Size)) return false;
            foreach (var entity in entities)
            {
                if (entity is not MobileEntity unit || !unit.IsAlive) continue;
                var nearest = new Cell(Math.Clamp(unit.Position.X, min.X, max.X),
                    Math.Clamp(unit.Position.Y, min.Y, max.Y));
                double radius = unit.BodyRadius * World.CellsPerUnit;
                if (unit.Position.DistanceSquared(nearest) < radius * radius) return false;
            }
            return true;
        }

        internal Farm BuyFarm(TownHall hall, Cell cell)
        {
            if (!IsActive(hall) || !hall.CanBuildFarm(cell)) return null;
            var farm = Register(new Farm($"Farm-{++farmId}", this, cell));
            farms.Add(farm);
            Gold -= Farm.Price;
            return farm;
        }

        internal bool SellFarm(Farm farm)
        {
            if (!TradingAllowed || !IsActive(farm) || !farms.Remove(farm)) return false;
            farm.Combat.Execute(farm);
            entities.Remove(farm);
            Gold += farm.SaleValue;
            return true;
        }

        public Buildings SpawnBuilding(string id, Cell position, Stats stats, CombatBase combat = null, int size = 1)
        {
            return Register(new Buildings(id, this, position, stats, size, combat));
        }

        internal Barricade SpawnBarricade(string id, Cell position, bool hostile, bool acrossX)
        {
            var wall = Register(new Barricade(id, this, position, hostile, acrossX));
            walls.Add(wall);
            return wall;
        }

        private bool AttackWall(MobileEntity unit)
        {
            foreach (var wall in walls)
            {
                if (!wall.IsAlive || unit.IsHostile == wall.Hostile || !unit.Combat.CanAttack(wall)) continue;
                unit.Attack(wall);
                return true;
            }
            return false;
        }

        public TownHall SpawnTownHall(string id, Cell position, Stats stats, int size = 1)
        {
            var hall = Register(new TownHall(id, this, position, stats, size));
            hall.Combat.Died += EndGame;
            halls.Add(hall);
            return hall;
        }

        private void EndGame()
        {
            if (IsGameOver)
                return;
            IsGameOver = true;
            GameOver?.Invoke();
        }

        internal bool TryEnterTownHall(Enemy enemy)
        {
            if (!enemy.IsHostile) return false;
            foreach (TownHall hall in halls)
            {
                if (!hall.InInteractionRange(enemy))
                    continue;
                foreach (var unit in entities)
                    if (unit.IsAlive && !unit.IsHostile && unit.Position.DistanceSquared(enemy.Position) <=
                        25L * World.CellsPerUnit * World.CellsPerUnit && unit.Abilities.Contingency())
                        return true;
                enemy.ReachTownHall(hall);
                return true;
            }
            return false;
        }

        public Portal SpawnPortal(string id, Cell position, Stats stats, Stats enemyStats, double intervalSeconds, int size = 1)
        {
            return SpawnPortal(id, position, stats, intervalSeconds, new[] { new EnemyType(enemyStats, 1) }, size);
        }

        public Portal SpawnPortal(string id, Cell position, Stats stats, double intervalSeconds, IReadOnlyList<EnemyType> roster, int size = 1)
        {
            if (intervalSeconds <= 0 || double.IsNaN(intervalSeconds) || double.IsInfinity(intervalSeconds))
                throw new ArgumentOutOfRangeException(nameof(intervalSeconds));
            if (roster == null || roster.Count == 0)
                throw new ArgumentException("Порталу нужен хотя бы один тип врага.", nameof(roster));

            var types = new EnemyType[roster.Count];
            for (int i = 0; i < types.Length; i++)
            {
                if (roster[i].Cost <= 0)
                    throw new ArgumentOutOfRangeException(nameof(roster));
                types[i] = roster[i];
            }
            var portal = new Portal(id, this, position, stats, size, types, intervalSeconds);
            portals.Add(portal);
            return Register(portal);
        }

        public bool CanPlaceBuilding(Cell position, int size)
        {
            return CanPlaceBuilding(position, size, out _, out _);
        }

        internal bool CanPlaceBuilding(Cell position, int size, out Cell min, out Cell max)
        {
            int side = checked(size * World.CellsPerUnit);
            min = new Cell(position.X - side / 2, position.Y - side / 2);
            max = new Cell(min.X + side - 1, min.Y + side - 1);
            if (size < 1 || !World.Contains(min) || !World.Contains(max))
                return false;

            foreach (BaseEntity entity in entities)
            {
                Cell cell = entity.Position;
                if (entity.IsAlive && cell.X >= min.X && cell.X <= max.X && cell.Y >= min.Y && cell.Y <= max.Y)
                    return false;
            }

            for (int x = min.X; x <= max.X; x++)
            for (int y = min.Y; y <= max.Y; y++)
                if (!World.IsWalkable(new Cell(x, y)))
                    return false;

            return true;
        }

        private T Register<T>(T entity) where T : BaseEntity
        {
            entities.Add(entity);
            return entity;
        }

        internal bool IsActive(BaseEntity entity)
        {
            return entity != null && entity.Room == this && entity.IsAlive;
        }

        internal int DealDamage(BaseEntity attacker, BaseEntity target, int amount)
        {
            if (!IsActive(attacker) || !IsActive(target) || attacker == target || amount <= 0)
                return 0;

            return target.Combat.ReceiveDamage(attacker, amount);
        }

        internal int Heal(BaseEntity source, BaseEntity target, int amount)
        {
            if (!IsActive(source) || !IsActive(target) || amount <= 0)
                return 0;

            return target.Combat.ReceiveHealing(source, amount);
        }

        public BaseEntity GetEntityAt(Cell cell)
        {
            foreach (BaseEntity entity in entities)
            {
                if (entity.IsAlive && entity.ClosestCell(cell).Equals(cell))
                    return entity;
            }

            return null;
        }

        internal void AdvanceClock(int tickRate)
        {
            TickDuration = 1d / tickRate;
            Time += TickDuration;
            for (int i = farms.Count - 1; i >= 0; i--)
            {
                var farm = farms[i];
                if (!farm.IsAlive)
                {
                    farms.RemoveAt(i);
                    entities.Remove(farm);
                    continue;
                }
                Gold += farm.Collect(Time);
            }
        }

        internal void TickUnits(int tickRate, bool recycleDead)
        {
            Effects.Tick();
            for (int i = walls.Count - 1; i >= 0; i--)
            {
                if (walls[i].IsAlive) continue;
                entities.Remove(walls[i]);
                walls.RemoveAt(i);
            }
            // Сначала принимаем решения, затем двигаем всех по одной и той же сетке.
            for (int i = 0; i < entities.Count && !IsGameOver; i++)
            {
                if (entities[i] is not MobileEntity mobile || !mobile.IsAlive)
                    continue;
                mobile.FightingWall = false;
                if (mobile.Abilities.Status.Busy) continue;
                if (mobile is Enemy enemy && TryEnterTownHall(enemy))
                    continue;
                if (mobile.Engagement.CanFightWall && AttackWall(mobile))
                {
                    mobile.FightingWall = true;
                    continue;
                }
                mobile.Engagement.Think();
            }
            for (int i = 0; i < entities.Count && !IsGameOver; i++)
            {
                if (entities[i] is MobileEntity mobile && mobile.IsAlive && !mobile.Abilities.Status.Busy && !mobile.FightingWall)
                    mobile.Tick(tickRate);
            }
            for (int i = entities.Count - 1; i >= 0; i--)
            {
                if (entities[i] is not MobileEntity mobile || mobile.IsAlive)
                    continue;
                if (mobile is Enemy { ReachedTownHall: true } ||
                    (recycleDead && Time + 1e-9 >= mobile.DeathTime + DeathAnimationSeconds))
                    Despawn(mobile);
            }
        }

        internal int PreparePortals(int wave, int energy, int? difficulty = null, int introCount = 0)
        {
            BattleNumber = wave;
            lastEnemyKilled = false;
            bossGate = null;
            int count = 0;
            foreach (Portal portal in portals)
                if (portal.IsAlive)
                    count++;
            if (count == 0)
                return energy;

            int level = difficulty ?? wave;
            if (Waves.IsBossWave(level))
                bossGate = portals.FindAll(p => p.IsAlive)[Random.Next(count)];

            int portalIndex = 0;
            var candidates = new List<EnemyPack.Member>();
            foreach (Portal portal in portals)
            {
                if (!portal.IsAlive) continue;
                portal.Prepare(wave, energy, count, portalIndex++, level, introCount);
                if (introCount > 0) energy += portal.Energy;
                foreach (var pack in portal.Packs)
                    candidates.AddRange(pack.Members);
            }
            if (level % 3 == 0)
                EnemyPack.AssignSkills(candidates, level / 3, Random);
            foreach (Portal portal in portals)
                if (portal.IsAlive) portal.NotifyQueue();
            return energy;
        }

        internal void AdvancePortals(double seconds, int waveIndex)
        {
            bool ready = BossPending && !portals.Exists(p => p.IsAlive && p.Pending > 0);
            foreach (Portal portal in portals)
                if (portal.IsAlive)
                    portal.Advance(seconds, waveIndex);
            if (!ready) return;
            if (!bossGate.IsAlive) bossGate = portals.Find(p => p.IsAlive);
            if (bossGate == null) return;
            var boss = bossGate.SpawnBoss(bossGate.Difficulty);
            if (boss == null) return;
            bossGate = null;
            BossSpawned?.Invoke(boss);
        }

        internal bool BattleCleared()
        {
            return !BossPending && lastEnemyKilled && !portals.Exists(p => p.IsAlive && p.Pending > 0);
        }
    }
}
