using System;

namespace Game.Logic
{
    public sealed class CoreLogic
    {
        private double pendingTicks;

        public Room Room { get; }
        public Room State => Room;
        // При запуске через Starter симуляция управляет волнами. В отдельной Room их нет.
        public Waves Waves { get; }
        public OrderStack Input { get; }
        public int TickRate { get; }
        public double PresentationTime => Room.Time + Math.Max(0, pendingTicks) / TickRate;
        public long TickIndex { get; private set; }
        private bool running = true;
        public bool IsRunning => running && !Room.IsGameOver;

        public CoreLogic(World world, int tickRate = 20, int startingGold = Room.DefaultGold)
        {
            if (tickRate <= 0) throw new ArgumentOutOfRangeException(nameof(tickRate));

            Room = new Room(world, startingGold: startingGold);
            Input = new OrderStack(Room);
            TickRate = tickRate;
        }

        internal CoreLogic(World world, Starter settings) : this(world, settings.TickRate, settings.StartingGold)
        {
            Waves = new Waves(settings, Room);
        }

        public void StartTicking() => running = true;
        public void StopTicking() => running = false;

        public float GetMoveProgress(MobileEntity entity)
        {
            if (!entity.IsMoving || entity.Position.Equals(entity.NextPosition))
                return 0;

            int length = AStar.Distance(entity.Position, entity.NextPosition);
            return (float)Math.Min(1, GetMoveDistance(entity) / length);
        }

        public (Cell previous, Cell from, Cell to, Cell following, float progress) SampleMovement(MobileEntity entity)
        {
            return entity.SampleMovement(GetMoveDistance(entity));
        }

        private double GetMoveDistance(MobileEntity entity)
        {
            double extra = Math.Max(0, pendingTicks) * entity.SpeedInCells * AStar.StraightCost;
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
                if (!IsRunning)
                {
                    // Подписчик мог остановить симуляцию на границе волны внутри длинного кадра.
                    pendingTicks = 0;
                    break;
                }
            }
        }

        public void Tick()
        {
            if (!IsRunning)
                return;
            TickIndex++;
            Room.AdvanceClock(TickRate);
            Input.ExecuteAll();
            Room.TickUnits(TickRate, recycleDead: Waves != null);
            if (Room.IsGameOver)
                return;
            if (Waves == null)
                Room.AdvancePortals(1.0 / TickRate, 0);
            else
                Waves.Tick();
        }
    }
}
