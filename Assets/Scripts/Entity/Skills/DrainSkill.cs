namespace Game.Logic
{
    public sealed class DrainSkill : Skills
    {
        protected override bool Apply(BaseEntity owner, BaseEntity target)
        {
            int damage = owner.Combat.Attack(target);
            if (damage == 0)
                return false;

            owner.Combat.Heal(owner, damage);
            return true;
        }
    }
}
