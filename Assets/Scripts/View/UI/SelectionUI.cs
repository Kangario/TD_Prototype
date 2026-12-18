using UnityEngine;
using UnityEngine.UIElements;

namespace Game.View
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class SelectionUI : MonoBehaviour
    {
        private static readonly Color Gold = new Color32(255, 222, 151, 255);
        private static readonly Color Shadow = new Color32(36, 20, 11, 210);
        private static readonly Color Health = new Color32(225, 103, 65, 255);
        private const float PulseDuration = 0.65f;

        private SimulationInput input;
        private Camera view;
        private VisualElement overlay;
        private Transform destination;
        private float pulseStart = -PulseDuration;
        private bool hadContent;

        public void Bind(SimulationInput controls, Camera camera)
        {
            input = controls;
            view = camera;
        }

        private void OnEnable()
        {
            overlay = GetComponent<UIDocument>().rootVisualElement.Q("selection");
            overlay.generateVisualContent += Draw;
        }

        private void OnDisable()
        {
            if (overlay == null)
                return;
            overlay.generateVisualContent -= Draw;
            overlay.MarkDirtyRepaint();
            overlay = null;
            if (destination) Destroy(destination.gameObject);
        }

        internal void ShowDestination(Vector3 point)
        {
            if (!destination)
            {
                var library = Resources.Load<SkillVfxLibrary>(SkillVfxLibrary.ResourceName);
                if (!library || !library.destination) return;
                destination = Instantiate(library.destination).transform;
                foreach (var ps in destination.GetComponentsInChildren<ParticleSystem>())
                {
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    main.useUnscaledTime = true;
                }
            }
            destination.position = point + Vector3.up * .055f;
            destination.gameObject.SetActive(true);
            pulseStart = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            if (destination && destination.gameObject.activeSelf)
            {
                float t = (Time.unscaledTime - pulseStart) / PulseDuration;
                if (t >= 1) destination.gameObject.SetActive(false);
                else destination.localScale = Vector3.one * Mathf.SmoothStep(.5f, 0, t);
            }
            bool active = input != null && (input.Selected.Count > 0 || input.Area.HasValue);
            if (active || hadContent)
                overlay.MarkDirtyRepaint();
            hadContent = active;
        }

        private Vector2 ToLocal(Vector2 screen)
        {
            float height = view.targetTexture != null ? view.targetTexture.height : Screen.height;
            screen.y = height - screen.y;
            return overlay.WorldToLocal(RuntimePanelUtils.ScreenToPanel(overlay.panel, screen));
        }

        private void Draw(MeshGenerationContext context)
        {
            if (view == null || input == null)
                return;

            var pen = context.painter2D;
            foreach (SimulationUnit unit in input.Selected)
            {
                if (unit == null || !unit.IsAlive)
                    continue;

                Vector3 point = unit.transform.position;
                if (view.WorldToScreenPoint(point).z <= 0)
                    continue;

                // кольцо под выделенным - частицы Matthew Guz (Fx/SkillVfx), здесь только полоска здоровья
                Vector3 head = point + Vector3.up * unit.Bounds.size.y;
                Vector2 top = ToLocal(view.WorldToScreenPoint(head));
                Vector2 edge = ToLocal(view.WorldToScreenPoint(head + view.transform.right * unit.Radius));
                float width = Mathf.Clamp((edge.x - top.x) * 1.7f, 6f, 42f);
                float hp = (float)unit.Entity.Stats.Health / unit.Entity.Stats.MaxHealth;
                float left = top.x - width / 2;
                Box(pen, new Rect(left, top.y - 10, width, 5), Shadow);
                Box(pen, new Rect(left + 1, top.y - 9, (width - 2) * hp, 3), Health);
            }

            if (input.Area.HasValue)
            {
                Rect area = input.Area.Value;
                Vector2 a = ToLocal(area.min);
                Vector2 b = ToLocal(area.max);
                Box(pen, Rect.MinMaxRect(a.x, b.y, b.x, a.y), new Color(1f, 0.84f, 0.55f, 0.14f), true);
            }
        }

        private static void Box(Painter2D pen, Rect rect, Color color, bool outline = false)
        {
            pen.BeginPath();
            pen.MoveTo(rect.min);
            pen.LineTo(new Vector2(rect.xMax, rect.yMin));
            pen.LineTo(rect.max);
            pen.LineTo(new Vector2(rect.xMin, rect.yMax));
            pen.ClosePath();
            pen.fillColor = color;
            pen.Fill();
            if (!outline)
                return;
            pen.strokeColor = Gold;
            pen.lineWidth = 2;
            pen.Stroke();
        }
    }
}
