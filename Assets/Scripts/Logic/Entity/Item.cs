namespace Game.Logic
{
    public sealed class Item : BaseEntity
    {
        internal Item(string id, Room room, Cell cell, Stats stats) : base(room)
        {
            Initialize(id, cell, stats, new DistanceCombat());
        }
    }
}
