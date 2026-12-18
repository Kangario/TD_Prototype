using System;

namespace Game.Logic
{
    public enum BuildingSide { North, East, South, West }

    public class Buildings : BaseEntity
    {
        private readonly Cell min;
        private readonly Cell max;
        public BuildingSide ExitSide { get; set; } = BuildingSide.South;

        internal Buildings(string id, Room room, Cell position, Stats stats, int size, CombatBase combat = null)
            : base(room)
        {
            if (!room.CanPlaceBuilding(position, size, out min, out max))
                throw new ArgumentOutOfRangeException(nameof(position), "Площадка для здания занята или выходит за границы карты.");

            Initialize(id, position, stats.Stationary(), combat ?? new CloseCombat());
            room.World.SetBuilding(min, max, true);
            Combat.Died += ReleaseArea;
        }

        protected internal bool TryFindSpawnCell(out Cell cell, double radius = .48)
        {
            // Центры соседних мест идут с шагом в одну игровую единицу при любом разрешении.
            int step = Room.World.CellsPerUnit;
            int left = min.X - (step + 1) / 2;
            int bottom = min.Y - (step + 1) / 2;
            int right = max.X + 1 + step / 2;
            int top = max.Y + 1 + step / 2;

            while (left >= 0 || bottom >= 0 || right < Room.World.Width || top < Room.World.Height)
            {
                // Идём в обе стороны от середины фасада. Каждая сторона включает один угол.
                int side = (right - left) / step;
                int perimeter = side * 4;
                int exit = (int)ExitSide * side + side / 2;
                for (int i = 0; i < perimeter; i++)
                {
                    int shift = i % 2 == 0 ? -i / 2 : (i + 1) / 2;
                    int point = (exit + shift + perimeter) % perimeter;
                    int offset = point % side * step;
                    cell = (BuildingSide)(point / side) switch
                    {
                        BuildingSide.North => new Cell(left + offset, top),
                        BuildingSide.East => new Cell(right, top - offset),
                        BuildingSide.South => new Cell(right - offset, bottom),
                        _ => new Cell(left, bottom + offset)
                    };
                    if (Room.Crowd.IsFree(cell, radius: radius))
                        return true;
                }

                left -= step;
                bottom -= step;
                right += step;
                top += step;
            }

            cell = default;
            return false;
        }

        private void ReleaseArea()
        {
            Room.World.SetBuilding(min, max, false);
        }

        internal override Cell ClosestCell(Cell point)
        {
            return new Cell(Math.Clamp(point.X, min.X, max.X), Math.Clamp(point.Y, min.Y, max.Y));
        }
    }
}
