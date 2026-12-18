namespace Game.Logic
{
    public abstract class Skills
    {
        private double readyAt;

        public virtual double Cooldown(MobileEntity owner) => 0;
        public bool IsReady(MobileEntity owner) => owner.Room.Time + 1e-9 >= readyAt;
        internal void ResetCooldown() => readyAt = 0;
        internal void ReduceCooldown(double seconds) => readyAt = System.Math.Max(0,readyAt - seconds);

        public bool Use(MobileEntity owner, BaseEntity target)
        {
            if (owner == null || !owner.IsAlive || owner.Abilities.Status.Busy ||
                !owner.Room.IsActive(target) || !IsReady(owner))
                return false;

            long version = owner.SpawnVersion;
            readyAt = owner.Room.Time + Cooldown(owner);
            if (Apply(owner, target))
                return true;
            if (owner.SpawnVersion == version)
                readyAt = 0;
            return false;
        }

        protected abstract bool Apply(MobileEntity owner, BaseEntity target);
    }

    public abstract class PassiveSkill : Skills
    {
        protected sealed override bool Apply(MobileEntity owner, BaseEntity target) => false;
        public abstract void Modify(MobileEntity owner, ref AttackParameters parameters);
    }
}
