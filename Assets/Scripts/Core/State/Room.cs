using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class Room
    {
        private readonly List<BaseEntity> entities = new List<BaseEntity>();

        public World World { get; }
        public IReadOnlyList<BaseEntity> Entities => entities;

        public Room(World world)
        {
            World = world ?? throw new ArgumentNullException(nameof(world));
        }

        public BaseEntity Spawn(string id, Cell position, Stats stats, CombatBase combat = null)
        {
            var entity = new BaseEntity(id, this, position, stats, combat ?? new CloseCombat());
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
                if (entity.IsAlive && entity.Position.Equals(cell))
                    return entity;
            }

            return null;
        }

        internal void Tick(int tickRate)
        {
            foreach (BaseEntity entity in entities)
            {
                if (entity.IsAlive)
                    entity.Tick(tickRate);
            }
        }
    }
}
