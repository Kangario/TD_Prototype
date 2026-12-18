using System;
using System.Collections.Generic;

namespace Game.Logic
{
    internal sealed class AStar
    {
        internal const int StraightCost = 1000;
        private const int DiagonalCost = 1414;

        private readonly World world;
        private readonly bool[,] corners;
        private readonly int[] rowCorners;
        private readonly int[] columnCorners;
        private readonly Dictionary<(int, int), (int cost, Cell previous)> reached = new();
        private readonly SortedSet<(int score, int remaining, int x, int y)> open = new();

        public AStar(World world)
        {
            this.world = world;
            corners = new bool[world.Width, world.Height];
            rowCorners = new int[world.Height];
            columnCorners = new int[world.Width];
        }

        // Изменение проходимости затрагивает саму область и соседние клетки.
        internal void RefreshCorners(Cell min, Cell max)
        {
            for (int x = Math.Max(0, min.X - 1); x <= Math.Min(world.Width - 1, max.X + 1); x++)
            for (int y = Math.Max(0, min.Y - 1); y <= Math.Min(world.Height - 1, max.Y + 1); y++)
            {
                bool corner = IsCorner(x, y);
                if (corner == corners[x, y])
                    continue;

                corners[x, y] = corner;
                rowCorners[y] += corner ? 1 : -1;
                columnCorners[x] += corner ? 1 : -1;
            }
        }

        private bool IsCorner(int x, int y)
        {
            if (!world.IsWalkable(new Cell(x, y)))
                return false;

            for (int dx = -1; dx <= 1; dx += 2)
            for (int dy = -1; dy <= 1; dy += 2)
                if (!world.IsWalkable(new Cell(x + dx, y + dy))
                    && world.IsWalkable(new Cell(x + dx, y)) && world.IsWalkable(new Cell(x, y + dy)))
                    return true;

            return false;
        }

        public Stack<Cell> FindPath(Cell start, Cell goal)
        {
            if (!world.IsWalkable(start) || !world.IsWalkable(goal))
                return null;

            open.Clear();
            reached.Clear();
            reached[(start.X, start.Y)] = (0, start);
            int estimate = Distance(start, goal);
            open.Add((estimate, estimate, start.X, start.Y));

            while (open.Count > 0)
            {
                var best = open.Min;
                open.Remove(best);
                var current = new Cell(best.x, best.y);
                int traveled = reached[(best.x, best.y)].cost;
                if (best.score != traveled + best.remaining)
                    continue;

                if (current.Equals(goal))
                    return BuildPath(start, goal);

                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if ((dx == 0 && dy == 0) || !Jump(current, dx, dy, goal, out Cell next))
                        continue;

                    int nextCost = traveled + Distance(current, next);
                    var key = (next.X, next.Y);
                    if (reached.TryGetValue(key, out var known) && nextCost >= known.cost)
                        continue;

                    reached[key] = (nextCost, current);
                    int remaining = Distance(next, goal);
                    open.Add((nextCost + remaining, remaining, next.X, next.Y));
                }
            }

            return null;
        }

        // Между углами препятствий можно идти сначала по диагонали, потом по прямой.
        // На диагонали оставляем точки поворота на строку или столбец угла либо цели.
        private bool Jump(Cell from, int dx, int dy, Cell goal, out Cell next)
        {
            bool diagonal = dx != 0 && dy != 0;
            next = from;
            if ((dx == 0 && from.X != goal.X && columnCorners[from.X] == 0) ||
                (dy == 0 && from.Y != goal.Y && rowCorners[from.Y] == 0))
                return false;

            while (true)
            {
                next = new Cell(from.X + dx, from.Y + dy);
                if (!world.CanStep(from, next))
                    return false;
                if (next.Equals(goal) || corners[next.X, next.Y])
                    return true;
                if (diagonal && (next.X == goal.X || next.Y == goal.Y ||
                                 columnCorners[next.X] > 0 || rowCorners[next.Y] > 0))
                    return true;
                from = next;
            }
        }

        internal static int Distance(Cell from, Cell to)
        {
            int dx = Math.Abs(from.X - to.X);
            int dy = Math.Abs(from.Y - to.Y);
            return Math.Min(dx, dy) * DiagonalCost + Math.Abs(dx - dy) * StraightCost;
        }

        private Stack<Cell> BuildPath(Cell start, Cell cell)
        {
            var path = new Stack<Cell>();
            while (!cell.Equals(start))
            {
                Cell previous = reached[(cell.X, cell.Y)].previous;
                int dx = Math.Sign(previous.X - cell.X);
                int dy = Math.Sign(previous.Y - cell.Y);
                while (!cell.Equals(previous))
                {
                    path.Push(cell);
                    cell = new Cell(cell.X + dx, cell.Y + dy);
                }
            }

            return path;
        }
    }
}
