namespace Game.Logic
{
    public sealed class CloseCombat : CombatBase
    {
        protected override bool InRange(Cell target)
        {
            return Owner.Position.Equals(target) || Owner.Room.World.CanStep(Owner.Position, target);
        }
    }
}
