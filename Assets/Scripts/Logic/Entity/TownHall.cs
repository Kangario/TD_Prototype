namespace Game.Logic
{
    public sealed class TownHall : Buildings
    {
        internal TownHall(string id, Room room, Cell position, Stats stats, int size)
            : base(id, room, position, stats, size) { }

        public const int HirePrice = 50;

        public bool BuyWeapon(WeaponType type) => IsAlive && Room.Weapons.Buy(type);

        public bool CanBuildFarm(Cell position) => IsAlive && Room.TradingAllowed &&
            Room.Gold >= Farm.Price && Room.FarmSiteFree(position);

        public Farm BuildFarm(Cell position) => Room.BuyFarm(this, position);

        public Characters Hire(string id, Stats stats)
        {
            if (!IsAlive || !Room.TradingAllowed || Room.Gold < HirePrice ||
                !TryFindSpawnCell(out Cell cell))
                return null;

            return Room.Recruit(id, cell, stats);
        }
    }
}
