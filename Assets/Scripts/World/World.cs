using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class World
    {
        private readonly bool[,] blocked;
        private readonly bool[,] visited;
        private readonly AStar pathfinder;
        private readonly Queue<Cell> frontier = new Queue<Cell>();

        public int Width => blocked.GetLength(0);
        public int Height => blocked.GetLength(1);

        public World(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            blocked = new bool[width, height];
            visited = new bool[width, height];
            pathfinder = new AStar(this);
        }

        public bool Contains(Cell cell)
        {
            return cell.X >= 0 && cell.X < Width && cell.Y >= 0 && cell.Y < Height;
        }

        public bool IsWalkable(Cell cell)
        {
            return Contains(cell) && !blocked[cell.X, cell.Y];
        }

        public void SetBlocked(Cell cell, bool value)
        {
            if (!Contains(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
            blocked[cell.X, cell.Y] = value;
        }

        public bool CanStep(Cell from, Cell to)
        {
            if (!Contains(from) || !IsWalkable(to) || from.Equals(to))
                return false;

            if (Math.Abs(to.X - from.X) > 1 || Math.Abs(to.Y - from.Y) > 1)
                return false;

            if (from.X == to.X || from.Y == to.Y)
                return true;

            return !blocked[from.X, to.Y] && !blocked[to.X, from.Y];
        }

        public Stack<Cell> FindPath(Cell start, Cell goal)
        {
            return pathfinder.FindPath(start, goal);
        }

        public List<Cell> FindGroupPositions(Cell center, int count)
        {
            var cells = new List<Cell>();
            if (!IsWalkable(center) || count <= 0)
                return cells;

            frontier.Clear();
            Array.Clear(visited, 0, visited.Length);
            Visit(center);
            while (frontier.Count > 0 && cells.Count < count)
            {
                Cell cell = frontier.Dequeue();
                cells.Add(cell);
                Visit(new Cell(cell.X + 1, cell.Y));
                Visit(new Cell(cell.X - 1, cell.Y));
                Visit(new Cell(cell.X, cell.Y + 1));
                Visit(new Cell(cell.X, cell.Y - 1));
            }

            return cells;
        }

        private void Visit(Cell next)
        {
            if (!IsWalkable(next) || visited[next.X, next.Y])
                return;

            visited[next.X, next.Y] = true;
            frontier.Enqueue(next);
        }
    }
}
