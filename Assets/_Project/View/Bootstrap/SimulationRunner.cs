using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public sealed class SimulationRunner : MonoBehaviour
    {
        [SerializeField, Min(1)] private int width = 32;
        [SerializeField, Min(1)] private int height = 32;
        [SerializeField, Min(0.01f)] private float cellSize = 1f;
        [SerializeField] private Vector2Int[] blockedCells = new Vector2Int[0];
        [SerializeField] private Camera inputCamera;

        public CoreLogic Core { get; private set; }
        public SimulationInput Input { get; } = new SimulationInput();
        public float CellSize => cellSize;
        internal SimulationUnit[] Units { get; private set; }
        internal SelectionUI Selection { get; private set; }

        private void Awake()
        {
            if (inputCamera == null)
                inputCamera = Camera.main;

            var world = new World(width, height);
            foreach (Vector2Int cell in blockedCells)
                world.SetBlocked(new Cell(cell.x, cell.y), true);

            Core = new CoreLogic(world);
            Units = GetComponentsInChildren<SimulationUnit>();
            foreach (SimulationUnit unit in Units)
            {
                Cell cell = ToCell(unit.transform.position);
                if (world.IsWalkable(cell))
                    unit.Spawn(Core.Room, cell);
                else
                    Debug.LogWarning($"Нельзя разместить {unit.name} в клетке ({cell.X}, {cell.Y})", unit);
            }

            Selection = SelectionUI.Create(this, inputCamera);
        }

        private void Update()
        {
            if (!Core.IsRunning)
            {
                Input.CancelDrag();
                return;
            }

            if (inputCamera != null)
                Input.Capture(this, inputCamera);

            Core.Update(Time.deltaTime);
            foreach (SimulationUnit unit in Units)
            {
                if (unit != null && unit.isActiveAndEnabled && unit.Entity != null)
                    unit.Sync(this);
            }

            Input.RemoveInactive();
        }

        private void OnDisable()
        {
            Input.CancelDrag();
            if (Selection != null)
                Selection.enabled = false;
        }

        private void OnEnable()
        {
            if (Selection != null)
                Selection.enabled = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Input.CancelDrag();
        }

        public Cell ToCell(Vector3 point)
        {
            Vector3 offset = (point - transform.position) / cellSize;
            int x = Mathf.RoundToInt(offset.x) + width / 2;
            int y = Mathf.RoundToInt(offset.z) + height / 2;
            return new Cell(x, y);
        }

        public Vector3 ToPoint(Cell cell)
        {
            float x = (cell.X - width / 2) * cellSize;
            float z = (cell.Y - height / 2) * cellSize;
            return transform.position + new Vector3(x, 0, z);
        }
    }
}
