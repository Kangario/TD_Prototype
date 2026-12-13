using System;
using System.Collections.Generic;

namespace Game.Logic
{
    internal sealed class AStar
    {
        internal const int StraightCost = 1000;
        private const int DiagonalCost = 1414;

        private readonly World world;
        private readonly int[] cost;
        private readonly Cell[,] previous;
        private readonly SortedSet<(int score, int remaining, int x, int y)> open = new();

        public AStar(World world)
        {
            this.world = world;
            cost = new int[world.Width * world.Height];
            previous = new Cell[world.Width, world.Height];
        }

        public Stack<Cell> FindPath(Cell start, Cell goal)
        {
            if (!world.IsWalkable(start) || !world.IsWalkable(goal))
                return null;

            open.Clear();
            Array.Fill(cost, int.MaxValue);
            cost[Index(start)] = 0;
            int estimate = Distance(start, goal);
            open.Add((estimate, estimate, start.X, start.Y));

            while (open.Count > 0)
            {
                var best = open.Min;
                open.Remove(best);
                var current = new Cell(best.x, best.y);
                int traveled = cost[Index(current)];
                if (best.score != traveled + best.remaining)
                    continue;

                if (current.Equals(goal))
                    return BuildPath(start, goal);

                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var next = new Cell(current.X + dx, current.Y + dy);
                    if (!world.CanStep(current, next))
                        continue;

                    int nextCost = traveled + Distance(current, next);
                    int index = Index(next);
                    if (nextCost >= cost[index])
                        continue;

                    cost[index] = nextCost;
                    previous[next.X, next.Y] = current;
                    int remaining = Distance(next, goal);
                    open.Add((nextCost + remaining, remaining, next.X, next.Y));
                }
            }

            return null;
        }

        internal static int Distance(Cell from, Cell to)
        {
            int dx = Math.Abs(from.X - to.X);
            int dy = Math.Abs(from.Y - to.Y);
            return Math.Min(dx, dy) * DiagonalCost + Math.Abs(dx - dy) * StraightCost;
        }

        private int Index(Cell cell) => cell.Y * world.Width + cell.X;

        private Stack<Cell> BuildPath(Cell start, Cell cell)
        {
            var path = new Stack<Cell>();
            while (!cell.Equals(start))
            {
                path.Push(cell);
                cell = previous[cell.X, cell.Y];
            }

            return path;
        }
    }
}
