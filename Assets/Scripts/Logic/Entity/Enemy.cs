using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class Enemy : MobileEntity
    {
        private readonly Stack<Cell> segment = new();
        private IReadOnlyList<Cell> route;
        private int nextPoint;
        public bool ReachedTownHall { get; private set; }
        public int EnergyCost { get; internal set; }
        internal int SpawnWave { get; set; }
        public bool IsBoss { get; internal set; }
        public bool IsBeast { get; internal set; }
        public const double BossRadius = .84;
        public override double BodyRadius => IsBoss ? BossRadius : base.BodyRadius;
        private double controlledUntil;
        public bool Controlled => controlledUntil > 0;
        public bool PermanentAlly => double.IsPositiveInfinity(controlledUntil);

        internal void Convert(double duration)
        {
            if (!Controlled)
                Engagement.BeginControl();
            controlledUntil = Room.Time + duration;
            if (PermanentAlly)
                Room.CheckEnemies();
        }

        internal void CheckControl()
        {
            if (Controlled && Room.Time + 1e-8 >= controlledUntil)
            {
                controlledUntil = 0;
                Engagement.EndControl();
            }
        }

        internal Enemy(Room room) : base(room) { }

        internal void ReachTownHall(TownHall hall)
        {
            long version = SpawnVersion;
            ReachedTownHall = true;
            Combat.HitTownHall(hall);
            if (version == SpawnVersion && IsAlive)
                Combat.Execute(hall);
        }

        internal void ResetArrival()
        {
            EnergyCost = 1;
            IsBoss = IsBeast = false;
            ReachedTownHall = false;
            controlledUntil = 0;
        }

        internal void FollowRoute(IReadOnlyList<Cell> points)
        {
            StopMoving();
            if (!IsAlive || Stats.MoveSpeed == 0 || points == null)
                return;

            route = points;
            OnSegmentComplete();
        }

        internal void ShareRoute(Enemy slime)
        {
            if (route == null || route.Count == 0) return;
            int first = Math.Max(0, nextPoint - 1);
            var remaining = new Cell[route.Count - first];
            for (int i = 0; i < remaining.Length; i++) remaining[i] = route[first + i];
            slime.FollowRoute(remaining);
        }

        protected override void OnSegmentComplete()
        {
            while (route != null && nextPoint < route.Count)
            {
                Cell goal = route[nextPoint++];
                if (goal.Equals(Position))
                    continue;

                if (Room.World.IsWalkable(goal) || Room.GetEntityAt(goal) is Barricade)
                {
                    BeginSegment(goal, LineTo(goal));
                    return;
                }

                // Занятая точка не должна приводить к проходу сквозь здание.
                StopMoving();
                return;
            }
        }

        internal bool TryRoundCorner(Cell waypoint)
        {
            if (!Engagement.OnPatrol || route == null || nextPoint == 0 || nextPoint >= route.Count ||
                !route[nextPoint - 1].Equals(waypoint)) return false;
            double reach = (BodyRadius + 1) * Room.World.CellsPerUnit;
            if (Position.DistanceSquared(waypoint) > reach * reach) return false;
            OnSegmentComplete();
            return IsMoving;
        }

        private Stack<Cell> LineTo(Cell goal)
        {
            // Стек заполняется от цели. Для произвольного наклона держимся в пределах полклетки от линии.
            int dx = goal.X - Position.X;
            int dy = goal.Y - Position.Y;
            int length = Math.Max(Math.Abs(dx), Math.Abs(dy));
            segment.Clear();
            for (int i = length; i > 0; i--)
            {
                segment.Push(new Cell(Position.X + (int)Math.Round((double)dx * i / length),
                                      Position.Y + (int)Math.Round((double)dy * i / length)));
            }
            return segment;
        }

        protected override void StopMoving()
        {
            base.StopMoving();
            route = null;
            nextPoint = 0;
            segment.Clear();
        }
    }
}
