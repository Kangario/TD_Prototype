using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public class BaseEntity
    {
        private Stats stats;
        private Stack<Cell> path;
        private Cell destination;
        private Cell previousPosition;
        internal long MoveProgress { get; private set; }

        public string Id { get; }
        public Room Room { get; }
        public CombatBase Combat { get; }
        public Cell Position { get; private set; }
        public Stats Stats => stats;
        public bool IsAlive { get; private set; } = true;
        public bool IsMoving => IsAlive && path != null && path.Count > 0;
        public Cell NextPosition => IsMoving && Room.World.CanStep(Position, path.Peek()) ? path.Peek() : Position;
        public Skills[] Skills { get; } = { new AttackSkill(), new HealSkill(), new DrainSkill() };

        internal BaseEntity(string id, Room room, Cell position, Stats stats, CombatBase combat)
        {
            if (!room.World.IsWalkable(position)) throw new ArgumentOutOfRangeException(nameof(position));
            if (stats.Health <= 0) throw new ArgumentOutOfRangeException(nameof(stats));

            Id = id;
            Room = room;
            Position = position;
            previousPosition = position;
            this.stats = stats;
            Combat = combat;
            Combat.Attach(this);
        }

        public bool MoveTo(Cell goal)
        {
            if (!IsAlive || stats.MoveSpeed == 0)
                return false;

            Cell start = MoveProgress > 0 ? NextPosition : Position;
            Stack<Cell> route = Room.World.FindPath(start, goal);
            if (route == null)
                return false;

            if (!start.Equals(Position))
                route.Push(start);
            else if (!IsMoving)
                previousPosition = Position;

            path = route;
            destination = goal;
            if (!IsMoving)
                MoveProgress = 0;

            return true;
        }

        internal void Tick(int tickRate)
        {
            if (!IsAlive || !IsMoving)
                return;

            MoveProgress += (long)stats.MoveSpeed * AStar.StraightCost;
            while (IsMoving)
            {
                if (!Room.World.CanStep(Position, path.Peek()))
                {
                    path = Room.World.FindPath(Position, destination);
                    if (!IsMoving)
                        break;
                }

                long step = (long)tickRate * AStar.Distance(Position, path.Peek());
                if (MoveProgress < step)
                    break;

                previousPosition = Position;
                Position = path.Pop();
                MoveProgress -= step;
            }

            if (!IsMoving)
                MoveProgress = 0;
        }

        internal (Cell previous, Cell from, Cell to, Cell following, float progress) SampleMovement(double distance)
        {
            if (!IsMoving)
                return (Position, Position, Position, Position, 0);

            Cell previous = previousPosition;
            Cell from = Position;
            var steps = path.GetEnumerator();
            while (steps.MoveNext() && Room.World.CanStep(from, steps.Current))
            {
                Cell to = steps.Current;
                int length = AStar.Distance(from, to);
                if (distance < length)
                {
                    Cell following = steps.MoveNext() && Room.World.CanStep(to, steps.Current) ? steps.Current : to;
                    return (previous, from, to, following, (float)(distance / length));
                }

                distance -= length;
                previous = from;
                from = to;
            }

            return (from, from, from, from, 0);
        }

        internal void SetHealth(int health)
        {
            if (!IsAlive)
                return;

            stats.Health = health;
            if (health > 0)
                return;

            IsAlive = false;
            path = null;
            MoveProgress = 0;
        }

        public bool Attack(BaseEntity target)
        {
            return Combat.Attack(target) > 0;
        }

        public bool UseSkill(int slot, BaseEntity target)
        {
            if (!IsAlive || !Room.IsActive(target))
                return false;

            if (slot < 0 || slot >= Skills.Length || Skills[slot] == null)
                return false;

            return Skills[slot].Use(this, target);
        }
    }
}
