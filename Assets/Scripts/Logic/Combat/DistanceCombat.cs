using System;

namespace Game.Logic
{
    public sealed class DistanceCombat : CombatBase
    {
        private readonly double? fixedRange;

        // Обычный дальний бой использует радиус текущего владельца из пула.
        public DistanceCombat() { }

        public DistanceCombat(int range)
        {
            if (range < 1) throw new ArgumentOutOfRangeException(nameof(range));
            fixedRange = range;
        }

        protected override double BaseRange => fixedRange ?? base.BaseRange;

        protected override bool InRange(BaseEntity target, double range) => Owner.InInteractionRange(target, range);
    }
}
