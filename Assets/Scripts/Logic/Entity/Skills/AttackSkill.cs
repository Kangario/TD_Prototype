namespace Game.Logic
{
    public sealed class AttackSkill : Skills
    {
        public override double Cooldown(MobileEntity owner) => owner.Combat.Parameters.AttackSkillCooldown;

        protected override bool Apply(MobileEntity owner, BaseEntity target)
        {
            return owner.Combat.AttackSkill(target);
        }
    }
}
