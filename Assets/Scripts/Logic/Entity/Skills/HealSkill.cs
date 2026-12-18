namespace Game.Logic
{
    public sealed class HealSkill : Skills
    {
        public override double Cooldown(MobileEntity owner) => owner.Combat.Parameters.HealCooldown;

        protected override bool Apply(MobileEntity owner, BaseEntity target)
        {
            return !owner.Abilities.Active(SkillId.Rage) && owner.Combat.HealSkill(target);
        }
    }
}
