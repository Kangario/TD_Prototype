using System.Collections.Generic;

namespace Game.Logic
{
    public abstract class MobileEntity : BaseEntity
    {
        private readonly CloseCombat melee = new CloseCombat();
        private readonly Skills[] defaultSkills = { new AttackSkill(), new HealSkill(), new DrainSkill() };
        private readonly System.Action onDeath;
        private Stack<Cell> path;
        private Stack<Cell> pausedPath;
        private Cell pausedDestination;
        private Cell destination;
        private Cell previousPosition;
        private double retryDetour;
        internal bool FightingWall;
        public virtual double BodyRadius => .48;

        internal long MoveProgress { get; private set; }
        internal double DeathTime { get; private set; }
        public double MoveSpeed => Stats.MoveSpeed * Abilities.MoveFactor;
        internal double SpeedInCells => MoveSpeed * Room.World.CellsPerUnit;
        public bool IsMoving => IsAlive && path != null && path.Count > 0;
        public Cell NextPosition => IsMoving && Room.World.CanStep(Position, path.Peek()) ? path.Peek() : Position;
        public Skills[] Skills { get; }
        internal Engagement Engagement { get; }
        public Cell Anchor => Engagement.Anchor;
        public BaseEntity Target => Engagement.Target;
        public bool IsReturning => Engagement.IsReturning;

        internal MobileEntity(Room room) : base(room)
        {
            Skills = new Skills[defaultSkills.Length];
            Engagement = new Engagement(this);
            onDeath = OnDeath;
        }

        private void OnDeath()
        {
            Room.Effects.RecordDeath(this);
            DeathTime = Room.Time;
            StopMoving();
        }

        protected virtual CombatBase DefaultCombat(Stats stats) => melee;

        internal void Activate(string id, Cell position, Stats stats, CombatBase combat)
        {
            Initialize(id, position, stats, combat ?? DefaultCombat(stats));
            previousPosition = position;
            DeathTime = 0;
            retryDetour = 0;
            FightingWall = false;
            Engagement.Reset(position);
            defaultSkills.CopyTo(Skills, 0);
            foreach (Skills skill in Skills)
                skill.ResetCooldown();
            Combat.Died += onDeath;
        }

        internal virtual void Release()
        {
            StopMoving();
            previousPosition = destination = default;
            System.Array.Clear(Skills, 0, Skills.Length);
            Reset();
        }

        protected virtual void StopMoving()
        {
            Engagement.Reset(Position);
            pausedPath = null;
            Halt();
        }

        internal void Halt()
        {
            path = null;
            MoveProgress = 0;
        }

        internal void PauseRoute()
        {
            pausedPath = path;
            pausedDestination = destination;
            Halt();
        }

        internal void ResumeRoute()
        {
            previousPosition = Position;
            BeginSegment(pausedDestination, pausedPath);
            pausedPath = null;
        }

        public bool MoveTo(Cell goal)
        {
            if (!Navigate(goal))
                return false;
            Engagement.MovingTo(goal);
            return true;
        }

        internal bool PushAway(Cell from, int cells)
        {
            Cell origin = Position;
            int x = origin.X - from.X, y = origin.Y - from.Y;
            int length = System.Math.Max(System.Math.Abs(x), System.Math.Abs(y));
            if (Abilities.Immune || Abilities.Has(SkillId.BastionRune) || length == 0 || Abilities.Summon == SummonKind.Ballista) return false;
            for (int i = 1; i <= cells; i++)
            {
                var next = new Cell(origin.X + (int)System.Math.Round((double)x * i / length),
                    origin.Y + (int)System.Math.Round((double)y * i / length));
                if (!Room.World.CanStep(Position, next) || !Room.Crowd.IsFree(next, this)) break;
                if (IsMoving) path.Push(Position);
                previousPosition = Position;
                Position = next;
                MoveProgress = 0;
                if (this is Enemy enemy && Room.TryEnterTownHall(enemy)) break;
            }
            return !origin.Equals(Position);
        }

        internal bool Navigate(Cell goal)
        {
            if (!IsAlive || Stats.MoveSpeed == 0)
                return false;

            Cell start = MoveProgress > 0 && Room.Crowd.IsFree(NextPosition, this) ? NextPosition : Position;
            Stack<Cell> route = Room.World.FindPath(start, goal);
            if (route == null)
                return false;

            if (!start.Equals(Position))
                route.Push(start);
            else if (!IsMoving)
                previousPosition = Position;

            BeginSegment(goal, route);
            if (!IsMoving)
                MoveProgress = 0;

            return true;
        }

        protected void BeginSegment(Cell goal, Stack<Cell> steps)
        {
            destination = goal;
            path = steps;
        }

        protected virtual void OnSegmentComplete() { }

        internal void Tick(int tickRate)
        {
            if (!IsMoving)
                return;

            MoveProgress += (long)System.Math.Round(SpeedInCells * AStar.StraightCost);
            while (IsMoving)
            {
                if (!Room.World.CanStep(Position, path.Peek()))
                {
                    var bypass = Room.World.FindPath(Position, destination);
                    if (bypass == null && (Room.GetEntityAt(path.Peek()) is Barricade ||
                        Room.GetEntityAt(destination) is Barricade))
                    {
                        MoveProgress = 0;
                        return;
                    }
                    path = bypass;
                    if (!IsMoving)
                        break;
                }

                if (!Room.Crowd.IsFree(path.Peek(), this))
                {
                    if (this is Enemy runner && runner.TryRoundCorner(destination)) continue;
                    if (Room.Time < retryDetour || !Room.Crowd.TryDetour(this, path))
                    {
                        if (Room.Time >= retryDetour) retryDetour = Room.Time + .25;
                        MoveProgress = 0;
                        break;
                    }
                    if (!IsMoving) break;
                }

                long step = (long)tickRate * AStar.Distance(Position, path.Peek());
                if (MoveProgress < step)
                    break;

                if (!Engagement.AllowStep(path.Peek()))
                    break;

                previousPosition = Position;
                Position = path.Pop();
                MoveProgress -= step;
                if (this is Enemy enemy && Room.TryEnterTownHall(enemy))
                    return;

                Engagement.AfterStep();
                // Остаток хода в этом тике можно потратить на следующий отрезок.
                if (Engagement.OnPatrol && path.Count == 0)
                    OnSegmentComplete();
            }

            if (!IsMoving)
                Halt();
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
                if (!Room.Crowd.IsFree(to, this))
                    return (previous, from, from, from, 0);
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

        public bool UseSkill(int slot, BaseEntity target)
        {
            if (!IsAlive || Abilities.Status.Busy || !Room.IsActive(target))
                return false;

            if (slot < 0 || slot >= Skills.Length || Skills[slot] == null)
                return false;

            return Skills[slot].Use(this, target);
        }
    }
}
