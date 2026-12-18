namespace Game.Logic
{
    public sealed class DrainSkill : PassiveSkill
    {
        public override void Modify(MobileEntity owner, ref AttackParameters parameters)
        {
            parameters.LifeSteal += owner.Stats.LifeSteal;
        }
    }
}
