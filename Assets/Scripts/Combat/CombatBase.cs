using System;

namespace Game.Logic
{
    public abstract class CombatBase
    {
        public BaseEntity Owner { get; private set; }

        public event Action<BaseEntity, int> Attacked;
        public event Action<BaseEntity, int> Damaged;
        public event Action<BaseEntity, int> Healed;
        public event Action Died;

        internal void Attach(BaseEntity owner)
        {
            if (Owner != null)
                throw new InvalidOperationException("У этого компонента боя уже есть владелец.");

            Owner = owner;
        }

        public bool CanAttack(BaseEntity target)
        {
            return Owner != null && Owner.IsAlive && Owner.Room.IsActive(target)
                && Owner != target && Owner.Stats.Damage > 0 && InRange(target.Position);
        }

        protected abstract bool InRange(Cell target);

        public int Attack(BaseEntity target)
        {
            if (!CanAttack(target))
                return 0;

            int damage = Owner.Room.DealDamage(Owner, target, Owner.Stats.Damage);
            if (damage > 0)
                Attacked?.Invoke(target, damage);

            return damage;
        }

        internal int Heal(BaseEntity target, int amount)
        {
            return Owner.Room.Heal(Owner, target, amount);
        }

        internal int ReceiveDamage(BaseEntity attacker, int amount)
        {
            int damage = Math.Min(amount, Owner.Stats.Health);
            int remaining = Owner.Stats.Health - damage;
            Owner.SetHealth(remaining);
            Damaged?.Invoke(attacker, damage);
            if (remaining == 0)
                Died?.Invoke();

            return damage;
        }

        internal int ReceiveHealing(BaseEntity source, int amount)
        {
            int restored = Math.Min(amount, Owner.Stats.MaxHealth - Owner.Stats.Health);
            if (restored > 0)
            {
                Owner.SetHealth(Owner.Stats.Health + restored);
                Healed?.Invoke(source, restored);
            }

            return restored;
        }
    }
}
