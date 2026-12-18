using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class World
    {
        private readonly bool[,] blocked;
        private readonly bool[,] buildings;
        private readonly HashSet<(int, int)> visited = new();
        private readonly AStar pathfinder;
        private readonly Queue<Cell> frontier = new Queue<Cell>();

        public int Width => blocked.GetLength(0);
        public int Height => blocked.GetLength(1);

        public int CellsPerUnit { get; }

        public World() : this(1024, 1024, 32) { }

        public World(int width, int height, int cellsPerUnit = 1)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (cellsPerUnit <= 0) throw new ArgumentOutOfRangeException(nameof(cellsPerUnit));

            CellsPerUnit = cellsPerUnit;
            blocked = new bool[width, height];
            buildings = new bool[width, height];
            pathfinder = new AStar(this);
        }

        public bool Contains(Cell cell)
        {
            return cell.X >= 0 && cell.X < Width && cell.Y >= 0 && cell.Y < Height;
        }

        public bool IsWalkable(Cell cell)
        {
            return Contains(cell) && !blocked[cell.X, cell.Y] && !buildings[cell.X, cell.Y];
        }

        public void SetBlocked(Cell cell, bool value)
        {
            if (!Contains(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
            blocked[cell.X, cell.Y] = value;
            pathfinder.RefreshCorners(cell, cell);
        }

        internal void SetBuilding(Cell min, Cell max, bool occupied)
        {
            for (int x = min.X; x <= max.X; x++)
            for (int y = min.Y; y <= max.Y; y++)
                buildings[x, y] = occupied;

            pathfinder.RefreshCorners(min, max);
        }

        public bool CanStep(Cell from, Cell to)
        {
            return IsWalkable(to) && CanCrossEdge(from, to);
        }

        internal bool CanCrossEdge(Cell from, Cell to)
        {
            if (!Contains(from) || !Contains(to) || from.Equals(to))
                return false;

            if (Math.Abs(to.X - from.X) > 1 || Math.Abs(to.Y - from.Y) > 1)
                return false;

            if (from.X == to.X || from.Y == to.Y)
                return true;

            return IsWalkable(new Cell(from.X, to.Y)) && IsWalkable(new Cell(to.X, from.Y));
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
            visited.Clear();
            Visit(center);
            while (frontier.Count > 0 && cells.Count < count)
            {
                Cell cell = frontier.Dequeue();
                cells.Add(cell);
                VisitNeighbor(cell, 1, 0);
                VisitNeighbor(cell, -1, 0);
                VisitNeighbor(cell, 0, 1);
                VisitNeighbor(cell, 0, -1);
            }

            return cells;
        }

        private void VisitNeighbor(Cell cell, int dx, int dy)
        {
            for (int i = 1; i <= CellsPerUnit; i++)
            {
                cell = new Cell(cell.X + dx, cell.Y + dy);
                if (!IsWalkable(cell))
                    return;
            }

            Visit(cell);
        }

        private void Visit(Cell cell)
        {
            if (visited.Add((cell.X, cell.Y)))
                frontier.Enqueue(cell);
        }
    }
}
