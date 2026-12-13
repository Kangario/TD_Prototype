using System;

namespace Game.Logic
{
    public sealed class CoreLogic
    {
        private double pendingTicks;

        public Room Room { get; }
        public Room State => Room;
        public OrderStack Input { get; }
        public int TickRate { get; }
        public long TickIndex { get; private set; }
        public bool IsRunning { get; private set; } = true;

        public CoreLogic(World world, int tickRate = 20)
        {
            if (tickRate <= 0) throw new ArgumentOutOfRangeException(nameof(tickRate));

            Room = new Room(world);
            Input = new OrderStack(Room);
            TickRate = tickRate;
        }

        public void StartTicking() => IsRunning = true;
        public void StopTicking() => IsRunning = false;

        public float GetMoveProgress(BaseEntity entity)
        {
            if (!entity.IsMoving || entity.Position.Equals(entity.NextPosition))
                return 0;

            int length = AStar.Distance(entity.Position, entity.NextPosition);
            return (float)Math.Min(1, GetMoveDistance(entity) / length);
        }

        public (Cell previous, Cell from, Cell to, Cell following, float progress) SampleMovement(BaseEntity entity)
        {
            return entity.SampleMovement(GetMoveDistance(entity));
        }

        private double GetMoveDistance(BaseEntity entity)
        {
            double extra = Math.Max(0, pendingTicks) * entity.Stats.MoveSpeed * AStar.StraightCost;
            return (entity.MoveProgress + extra) / TickRate;
        }

        public void Update(double deltaTime)
        {
            if (!IsRunning || deltaTime <= 0)
                return;

            double elapsed = deltaTime * TickRate;
            if (double.IsNaN(elapsed) || elapsed > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));

            pendingTicks += elapsed;
            while (pendingTicks >= 1 - 1e-9)
            {
                pendingTicks--;
                Tick();
            }
        }

        public void Tick()
        {
            TickIndex++;
            Input.ExecuteAll();
            Room.Tick(TickRate);
        }
    }
}
