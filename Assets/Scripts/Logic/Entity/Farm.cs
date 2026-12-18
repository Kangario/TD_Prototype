namespace Game.Logic
{
    public sealed class Farm : Buildings
    {
        public const int Price = 50;
        public const int Income = 10;
        public const int Interval = 30;
        private double nextPayout;
        public double SecondsLeft => System.Math.Max(0, nextPayout - Room.Time);
        public int Level { get; private set; } = 1;
        public int Yield => Income * Level;
        public long UpgradePrice => Level < 57 ? (long)Price << Level : long.MaxValue;
        public long SaleValue => ((long)Price << (Level - 1)) - Price / 2;
        public bool CanUpgrade => Level < 57 && Room.IsActive(this) && Room.TradingAllowed && Room.Gold >= UpgradePrice;
        public bool Upgrade()
        {
            if (!CanUpgrade || !Room.SpendGold(UpgradePrice)) return false;
            Level++;
            return true;
        }
        public const int Size = 3;

        internal Farm(string id, Room room, Cell position)
            : base(id, room, position, new Stats(100, 0, 0), Size)
        {
            nextPayout = room.Time + Interval;
        }

        internal int Collect(double now)
        {
            if (now + 1e-8 < nextPayout) return 0;
            nextPayout += Interval;
            return Yield;
        }

        public bool Sell() => Room.SellFarm(this);
    }
}
