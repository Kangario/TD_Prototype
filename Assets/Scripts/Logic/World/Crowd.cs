using System;
using System.Collections.Generic;

namespace Game.Logic
{
    // Dynamic footprints stay separate from the map's static pathfinding grid.
    internal sealed class Crowd
    {
        private readonly Room room;
        private readonly World world;
        private readonly int scale;
        private readonly List<MobileEntity> nearby = new();
        private readonly Queue<Cell> frontier = new();
        private readonly Dictionary<(int, int), Cell> previous = new();

        internal Crowd(Room room)
        {
            this.room = room;
            world = room.World;
            scale = world.CellsPerUnit;
        }

        internal bool IsFree(Cell cell, MobileEntity self = null, double radius = .48)
        {
            if (!world.IsWalkable(cell)) return false;
            if (self != null) radius = self.BodyRadius;
            var entities = room.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                var other = entities[i];
                if (other == self || !other.IsAlive) continue;
                if (other is MobileEntity mobile)
                {
                    if (self is Enemy && mobile is Enemy) continue;
                    if (Overlaps(cell, radius, mobile)) return false;
                }
                else if (self == null && other.Position.Equals(cell)) return false;
            }
            return true;
        }

        private bool Overlaps(Cell cell, double radius, MobileEntity other)
        {
            double separation = scale * (radius + other.BodyRadius);
            return other.Position.DistanceSquared(cell) < separation * separation;
        }

        internal Cell SpawnPoint(Cell requested)
        {
            if (!world.IsWalkable(requested)) throw new ArgumentOutOfRangeException(nameof(requested));
            if (IsFree(requested)) return requested;
            foreach (var candidate in world.FindGroupPositions(requested, room.Entities.Count * 5 + 8))
                if (IsFree(candidate)) return candidate;
            throw new InvalidOperationException("No free spawn position near the requested cell.");
        }

        // Search on a coarse lattice, validating each intervening fine cell. Keep
        // the rest of the road intact, or finish at an open position around the victim.
        internal bool TryDetour(MobileEntity unit, Stack<Cell> path)
        {
            Cell start = unit.Position;
            var victim = unit.Target;
            int stride = Math.Max(1, scale / 4);
            double range = unit.ReachInCells(victim, unit.InteractionRadius);
            bool surround = victim != null && start.DistanceSquared(victim.Position) <=
                (range + 4 * scale) * (range + 4 * scale);
            Cell join = start;
            int skipped = 0;
            if (!surround)
            {
                foreach (Cell step in path)
                {
                    skipped++;
                    join = step;
                    if (skipped >= 2 * scale && IsFree(join, unit)) break;
                    if (skipped >= 5 * scale) break;
                }
                if (!IsFree(join, unit)) return false;
            }

            nearby.Clear();
            foreach (var entity in room.Entities)
                if (entity is MobileEntity other && other != unit && other.IsAlive &&
                    !(unit is Enemy && other is Enemy) &&
                    start.DistanceSquared(other.Position) <= 64L * scale * scale)
                    nearby.Add(other);

            previous.Clear();
            frontier.Clear();
            previous[(start.X, start.Y)] = start;
            frontier.Enqueue(start);
            while (frontier.Count > 0)
            {
                Cell current = frontier.Dequeue();
                if (surround && current.DistanceSquared(victim.Position) <= range * range &&
                    (unit.Combat is DistanceCombat || ClearLine(current, victim.Position, unit, false)))
                {
                    path.Clear();
                    Prepend(path, start, current);
                    return true;
                }
                if (!surround && current.DistanceSquared(join) <= 2L * stride * stride &&
                    ClearLine(current, join, unit, true))
                {
                    for (int i = 0; i < skipped; i++) path.Pop();
                    PushLine(path, current, join);
                    Prepend(path, start, current);
                    return true;
                }
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                {
                    var next = new Cell(current.X + x * stride, current.Y + y * stride);
                    if (previous.ContainsKey((next.X,next.Y)) || start.DistanceSquared(next) > 36L * scale * scale ||
                        !world.IsWalkable(next) || !ClearLine(current, next, unit, true)) continue;
                    previous[(next.X,next.Y)] = current;
                    frontier.Enqueue(next);
                }
            }
            return false;
        }

        private void Prepend(Stack<Cell> path, Cell start, Cell end)
        {
            while (!end.Equals(start))
            {
                Cell from = previous[(end.X,end.Y)];
                PushLine(path, from, end);
                end = from;
            }
        }

        private static Cell Along(Cell from, Cell to, int i, int length) =>
            new Cell(from.X + (int)Math.Round((to.X - from.X) * (double)i / length),
                     from.Y + (int)Math.Round((to.Y - from.Y) * (double)i / length));

        private static void PushLine(Stack<Cell> path, Cell from, Cell to)
        {
            int n = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
            for (int i = n; i > 0; i--) path.Push(Along(from, to, i, n));
        }

        private bool ClearLine(Cell from, Cell to, MobileEntity unit, bool bodies)
        {
            int n = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
            Cell last = from;
            for (int i = 1; i <= n; i++)
            {
                Cell next = Along(from, to, i, n);
                if (!world.CanStep(last, next)) return false;
                if (bodies)
                    foreach (var other in nearby)
                        if (Overlaps(next, unit.BodyRadius, other)) return false;
                last = next;
            }
            return true;
        }
    }
}
