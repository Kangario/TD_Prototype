using UnityEngine;
using UnityEngine.UI;

namespace Game.View
{
    public sealed class SelectionUI : Graphic
    {
        private static readonly Color Mint = new Color32(97, 255, 202, 255);
        private static readonly Color Shadow = new Color32(9, 28, 37, 190);
        private const float PulseDuration = 0.65f;

        private SimulationRunner runner;
        private Camera view;
        private Vector3 destination;
        private float pulseStart = -PulseDuration;

        internal static SelectionUI Create(SimulationRunner runner, Camera camera)
        {
            var root = new GameObject("Selection", typeof(Canvas));
            root.transform.SetParent(runner.transform, false);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var overlay = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer));
            overlay.transform.SetParent(root.transform, false);
            var ui = overlay.AddComponent<SelectionUI>();
            ui.raycastTarget = false;
            ui.runner = runner;
            ui.view = camera;
            ui.rectTransform.anchorMin = Vector2.zero;
            ui.rectTransform.anchorMax = Vector2.one;
            ui.rectTransform.pivot = Vector2.zero;
            ui.rectTransform.sizeDelta = Vector2.zero;
            ui.rectTransform.anchoredPosition = Vector2.zero;
            return ui;
        }

        internal void ShowDestination(Vector3 point)
        {
            destination = point;
            pulseStart = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (view == null || runner == null)
                return;

            foreach (SimulationUnit unit in runner.Input.Selected)
            {
                if (unit == null || !unit.IsAlive)
                    continue;

                Vector3 point = unit.transform.position;
                if (view.WorldToScreenPoint(point).z <= 0)
                    continue;

                float radius = unit.Radius * (1.05f + 0.04f * Mathf.Sin(Time.unscaledTime * 4));
                Ring(mesh, point, radius, 5, Shadow);
                Ring(mesh, point, radius, 2.5f, Mint);

                Vector2 top = view.WorldToScreenPoint(point + Vector3.up * unit.Bounds.size.y);
                float hp = (float)unit.Entity.Stats.Health / unit.Entity.Stats.MaxHealth;
                Box(mesh, new Rect(top.x - 21, top.y + 6, 42, 6), Shadow);
                Box(mesh, new Rect(top.x - 20, top.y + 7, 40 * hp, 4), Mint);
            }

            float t = (Time.unscaledTime - pulseStart) / PulseDuration;
            if (t < 1 && view.WorldToScreenPoint(destination).z > 0)
            {
                float size = runner.CellSize;
                var gold = new Color(1, 0.82f, 0.28f, 1 - t * t);
                Ring(mesh, destination, size * (0.2f + t * 0.7f), 3, gold);
                Ring(mesh, destination, size * (0.32f - t * 0.25f), 2, gold);
            }

            if (runner.Input.Area.HasValue)
                DrawArea(mesh, runner.Input.Area.Value);
        }

        private static void DrawArea(VertexHelper mesh, Rect area)
        {
            Box(mesh, area, new Color(0.1f, 0.95f, 0.8f, 0.14f));
            Box(mesh, new Rect(area.x, area.y, area.width, 2), Mint);
            Box(mesh, new Rect(area.x, area.yMax - 2, area.width, 2), Mint);
            Box(mesh, new Rect(area.x, area.y, 2, area.height), Mint);
            Box(mesh, new Rect(area.xMax - 2, area.y, 2, area.height), Mint);
        }

        private void Ring(VertexHelper mesh, Vector3 center, float radius, float width, Color color)
        {
            const int segments = 32;
            Vector2 origin = view.WorldToScreenPoint(center);
            int first = mesh.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                Vector2 edge = view.WorldToScreenPoint(center + offset);
                Vector2 half = (edge - origin).normalized * (width / 2);
                mesh.AddVert(edge - half, color, Vector2.zero);
                mesh.AddVert(edge + half, color, Vector2.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = first + 2 * i;
                int b = first + 2 * ((i + 1) % segments);
                mesh.AddTriangle(a, b, a + 1);
                mesh.AddTriangle(b, b + 1, a + 1);
            }
        }

        private static void Box(VertexHelper mesh, Rect rect, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(rect.min, color, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin, rect.yMax), color, Vector2.zero);
            mesh.AddVert(rect.max, color, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMin), color, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
