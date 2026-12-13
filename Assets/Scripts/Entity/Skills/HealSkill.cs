namespace Game.Logic
{
    public sealed class HealSkill : Skills
    {
        protected override bool Apply(BaseEntity owner, BaseEntity target)
        {
            return owner.Combat.Heal(target, owner.Stats.Damage) > 0;
        }
    }
}
