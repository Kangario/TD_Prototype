using System;

namespace Game.Logic
{
    public sealed class DistanceCombat : CombatBase
    {
        public int Range { get; }

        public DistanceCombat(int range)
        {
            if (range < 1) throw new ArgumentOutOfRangeException(nameof(range));
            Range = range;
        }

        protected override bool InRange(Cell target)
        {
            long dx = target.X - Owner.Position.X;
            long dy = target.Y - Owner.Position.Y;
            return dx * dx + dy * dy <= (long)Range * Range;
        }
    }
}
