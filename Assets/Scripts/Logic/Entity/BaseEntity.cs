using System;

namespace Game.Logic
{
    public abstract class BaseEntity
    {
        private Stats stats;

        public string Id { get; private set; }
        public long SpawnVersion { get; private set; }
        public Room Room { get; }
        public CombatBase Combat { get; private set; }
        public Cell Position { get; protected set; }
        public Stats Stats => stats;
        public double InteractionRadius => Combat?.Range ?? stats.InteractionRadius;
        public bool IsAlive => stats.Health > 0;
        public AbilityBook Abilities { get; }
        public bool IsHostile => this is Enemy enemy && !enemy.Controlled || this is Barricade { Hostile: true };
        public bool IsOpponent(BaseEntity other) => other is MobileEntity && other.IsAlive &&
            other.IsHostile != IsHostile && (!other.Abilities.Invisible || Abilities.Count(SkillId.Perception) > 0);

        internal BaseEntity(Room room)
        {
            Room = room;
            Abilities = new AbilityBook(this);
        }

        protected void Initialize(string id, Cell position, Stats stats, CombatBase combat)
        {
            if (!Room.World.IsWalkable(position)) throw new ArgumentOutOfRangeException(nameof(position));
            if (stats.Health <= 0) throw new ArgumentOutOfRangeException(nameof(stats));

            combat.Attach(this);
            SpawnVersion++;
            Id = id;
            Position = position;
            this.stats = stats;
            Combat = combat;
        }

        protected void ChangeCombat(CombatBase next, double reach)
        {
            stats.InteractionRadius = reach;
            if (next == Combat) return;
            Combat.TransferTo(next);
            Combat = next;
        }

        protected void Reset()
        {
            Combat.Detach();
            Abilities.Reset();
            Combat = null;
            Id = null;
            Position = default;
            stats = default;
            SpawnVersion++;
        }

        internal virtual Cell ClosestCell(Cell point) => Position;

        public bool InInteractionRange(BaseEntity target) => InInteractionRange(target, InteractionRadius);

        internal double ReachInCells(BaseEntity target, double range)
        {
            int scale = Room.World.CellsPerUnit;
            double radius = range * scale;
            if (range > 0 && this is MobileEntity a && target is MobileEntity b)
                radius = Math.Max(radius, Math.Ceiling((a.BodyRadius + b.BodyRadius) * scale));
            return radius;
        }

        internal bool InInteractionRange(BaseEntity target, double range)
        {
            if (!IsAlive || !Room.IsActive(target))
                return false;
            Cell from = ClosestCell(target.Position);
            double radius = ReachInCells(target, range);
            return from.DistanceSquared(target.ClosestCell(from)) <= radius * radius;
        }

        internal void SetHealth(int health)
        {
            if (IsAlive)
                stats.Health = health;
        }

        internal void AdjustBonusHealth(int amount)
        {
            int max = stats.MaxHealth + amount;
            stats.Health = Math.Clamp((int)Math.Floor((double)stats.Health * max / stats.MaxHealth),1,max);
            stats.MaxHealth = max;
        }

        internal void AddHealthCapacity(int amount)
        {
            stats.MaxHealth += amount;
            stats.Health += amount;
        }

        public bool Attack(BaseEntity target)
        {
            return IsAlive && (Combat.Attack(target, out bool fired) > 0 || fired);
        }
    }
}
