using Game.Logic;
using UnityEngine;

namespace Game.View
{
    [DisallowMultipleComponent]
    public sealed class EnemyPath : MonoBehaviour
    {
        [SerializeField] private Color color = Color.cyan;

        // Порядок маршрута совпадает с порядком дочерних объектов в Hierarchy.
        public Cell[] ReadPoints(SimulationGrid grid)
        {
            var points = new Cell[transform.childCount];
            for (int i = 0; i < points.Length; i++)
            {
                Transform point = transform.GetChild(i);
                points[i] = grid.ToCell(point.position);
                if (!grid.Core.Room.World.Contains(points[i]))
                {
                    Debug.LogError($"Маршрут {name} отключён. Точка {point.name} выходит за границы сетки.", point);
                    return System.Array.Empty<Cell>();
                }
            }
            return points;
        }

        private void OnDrawGizmos()
        {
            Color saved = Gizmos.color;
            Gizmos.color = color;
            Vector3 previous = default;
            for (int i = 0; i < transform.childCount; i++)
            {
                Vector3 point = transform.GetChild(i).position + Vector3.up * 0.18f;
                Gizmos.DrawSphere(point, 0.13f);
                if (i > 0)
                {
                    Gizmos.DrawLine(previous, point);
                    Vector3 middle = (previous + point) * 0.5f;
                    Vector3 forward = (point - previous).normalized * 0.38f;
                    Vector3 side = Vector3.Cross(Vector3.up, forward) * 0.55f;
                    Gizmos.DrawLine(middle, middle - forward + side);
                    Gizmos.DrawLine(middle, middle - forward - side);
                }
                previous = point;
            }
            Gizmos.color = saved;
        }
    }
}
