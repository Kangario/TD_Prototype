using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.View
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraMover : MonoBehaviour
    {
        [Header("Движение у края экрана")]
        [SerializeField, Min(0)] private float edgePixels = 24f;
        [SerializeField, Min(0)] private float moveSpeed = 12f;

        [Header("Зум колёсиком")]
        [Tooltip("Высота над землёй для перспективной камеры или размер ортографической камеры.")]
        [SerializeField, Min(0.1f)] private float minZoom = 5f;
        [SerializeField, Min(0.1f)] private float maxZoom = 26f;
        [SerializeField, Range(0.01f, 0.5f)] private float zoomStep = 0.12f;
        [SerializeField, Min(0.1f)] private float zoomResponse = 14f;

        [Header("Карта")]
        [SerializeField] private float groundHeight;
        [SerializeField] private bool limitToMap = true;
        [Tooltip("Границы центра обзора на плоскости XZ.")]
        [SerializeField] private Rect mapBounds = new Rect(-16, -16, 32, 32);

        private Camera view;
        [SerializeField] private GameHUD hud;
        private float targetZoom;
        private Vector3 zoomAxis;

        private float Zoom => view.orthographic ? view.orthographicSize : transform.position.y - groundHeight;

        private void OnValidate()
        {
            maxZoom = Mathf.Max(minZoom, maxZoom);
        }

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            targetZoom = Zoom;
        }

        private void LateUpdate()
        {
            Mouse mouse = Mouse.current;
            if (!Application.isFocused || !view.isActiveAndEnabled || mouse == null ||
                Cursor.lockState == CursorLockMode.Locked)
            {
                targetZoom = Zoom;
                return;
            }

            Vector2 cursor = mouse.position.ReadValue();
            if (!view.pixelRect.Contains(cursor) || (hud != null && hud.IsOverMenu(cursor)) ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
                return;

            Move(cursor, mouse.scroll.ReadValue().y, Time.unscaledDeltaTime);
        }

        private void Move(Vector2 cursor, float scroll, float deltaTime)
        {
            Vector3 position = transform.position;
            Vector3 forward = transform.forward;
            if (forward.y >= -0.001f || position.y <= groundHeight)
                return;

            float zoom = Zoom;
            if (scroll != 0)
            {
                var ground = new Plane(Vector3.up, Vector3.up * groundHeight);
                Ray ray = view.ScreenPointToRay(cursor);
                if (ground.Raycast(ray, out float distance))
                {
                    // Запоминаем направление при прокрутке, чтобы движение мыши не смещало цель зума.
                    Vector3 pivot = view.orthographic ? GroundCenter(position, forward) : position;
                    zoomAxis = (pivot - ray.GetPoint(distance)) / zoom;
                    targetZoom = Mathf.Clamp(targetZoom * Mathf.Pow(1f + zoomStep, -scroll), minZoom, maxZoom);
                }
            }

            Vector2 pan = EdgeDirection(cursor, view.pixelRect);
            if (pan == Vector2.zero && zoom == targetZoom)
                return;

            Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 ahead = Vector3.Cross(right, Vector3.up);
            position += (right * pan.x + ahead * pan.y) * (moveSpeed * deltaTime);

            float nextZoom = Mathf.Lerp(zoom, targetZoom, 1f - Mathf.Exp(-zoomResponse * deltaTime));
            if (Mathf.Abs(nextZoom - targetZoom) < 0.0001f)
                nextZoom = targetZoom;
            position += zoomAxis * (nextZoom - zoom);
            if (view.orthographic)
                view.orthographicSize = nextZoom;
            else
                position.y = groundHeight + nextZoom;

            if (limitToMap)
            {
                Vector3 center = GroundCenter(position, forward);
                position.x += Mathf.Clamp(center.x, mapBounds.xMin, mapBounds.xMax) - center.x;
                position.z += Mathf.Clamp(center.z, mapBounds.yMin, mapBounds.yMax) - center.z;
            }

            transform.position = position;
        }

        private Vector3 GroundCenter(Vector3 position, Vector3 forward)
        {
            return position + forward * ((groundHeight - position.y) / forward.y);
        }

        private Vector2 EdgeDirection(Vector2 cursor, Rect rect)
        {
            float width = Mathf.Min(edgePixels, Mathf.Min(rect.width, rect.height) * 0.5f);
            if (width <= 0)
                return Vector2.zero;

            Vector2 offset = cursor - rect.center;
            Vector2 inner = rect.size * 0.5f - Vector2.one * width;
            float x = offset.x - Mathf.Clamp(offset.x, -inner.x, inner.x);
            float y = offset.y - Mathf.Clamp(offset.y, -inner.y, inner.y);
            return Vector2.ClampMagnitude(new Vector2(x, y) / width, 1f);
        }
    }
}
