namespace Game.Logic
{
    public sealed class Barricade : Buildings
    {
        public bool Hostile { get; }
        public bool Force { get; internal set; }
        public bool AcrossX { get; }

        internal Barricade(string id, Room room, Cell cell, bool hostile, bool acrossX)
            : base(id, room, cell, new Stats(50, 0, 0), 1)
        {
            Hostile = hostile;
            AcrossX = acrossX;
            Abilities.Expires = room.Time + SkillId.Barricade.Duration();
        }
    }
}
