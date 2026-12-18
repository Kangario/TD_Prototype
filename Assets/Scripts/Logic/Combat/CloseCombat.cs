using System;

namespace Game.Logic
{
    public sealed class CloseCombat : CombatBase
    {
        protected override bool InRange(BaseEntity target, double range)
        {
            World world = Owner.Room.World;
            Cell from = Owner.ClosestCell(target.Position);
            Cell to = target.ClosestCell(from);
            int dx = to.X - from.X;
            int dy = to.Y - from.Y;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (!Owner.InInteractionRange(target, range))
                return false;

            // Удар по зданию заканчивается на занятой им клетке. Углы срезать нельзя.
            Cell previous = from;
            for (int i = 1; i <= steps; i++)
            {
                var next = new Cell(from.X + (int)Math.Round((double)dx * i / steps),
                                    from.Y + (int)Math.Round((double)dy * i / steps));
                if (i == steps && target is Buildings)
                    return world.CanCrossEdge(previous, next);
                if (!world.CanStep(previous, next))
                    return false;
                previous = next;
            }

            return true;
        }
    }
}
