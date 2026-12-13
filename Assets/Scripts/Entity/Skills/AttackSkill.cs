namespace Game.Logic
{
    public sealed class AttackSkill : Skills
    {
        protected override bool Apply(BaseEntity owner, BaseEntity target)
        {
            return owner.Attack(target);
        }
    }
}
