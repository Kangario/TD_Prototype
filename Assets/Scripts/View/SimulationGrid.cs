using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public readonly struct SimulationGrid
    {
        public CoreLogic Core { get; }
        public Vector3 Origin { get; }
        private World World => Core.Room.World;
        public float CellSize => 1f / World.CellsPerUnit;

        public SimulationGrid(CoreLogic core, Vector3 origin)
        {
            Core = core;
            Origin = origin;
        }

        public Cell ToCell(Vector3 point)
        {
            Vector3 offset = (point - Origin) * World.CellsPerUnit;
            return new Cell(Mathf.RoundToInt(offset.x) + World.Width / 2,
                            Mathf.RoundToInt(offset.z) + World.Height / 2);
        }

        public Vector3 ToPoint(Cell cell)
        {
            float x = (cell.X - World.Width / 2) * CellSize;
            float z = (cell.Y - World.Height / 2) * CellSize;
            return Origin + new Vector3(x, 0, z);
        }
    }
}
