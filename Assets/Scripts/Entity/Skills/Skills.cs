namespace Game.Logic
{
    public abstract class Skills
    {
        public bool Use(BaseEntity owner, BaseEntity target)
        {
            if (owner == null || !owner.IsAlive || !owner.Room.IsActive(target))
                return false;

            return Apply(owner, target);
        }

        protected abstract bool Apply(BaseEntity owner, BaseEntity target);
    }
}
