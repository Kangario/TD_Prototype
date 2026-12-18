namespace Game.Logic
{
    public readonly struct Cell
    {
        public readonly int X;
        public readonly int Y;

        public Cell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(Cell other)
        {
            return X == other.X && Y == other.Y;
        }

        public long DistanceSquared(Cell other)
        {
            long dx = X - other.X;
            long dy = Y - other.Y;
            return dx * dx + dy * dy;
        }
    }
}
