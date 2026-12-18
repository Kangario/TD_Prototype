using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Splines;

namespace Game.View
{
    [RequireComponent(typeof(CinemachineSplineDolly))]
    public sealed class MenuCameraMover : MonoBehaviour
    {
        [Tooltip("Seconds for one trip along the spline. Set to zero to pause.")]
        [SerializeField, Min(0)] private float travelSeconds = 60f;
        [Tooltip("Starting position along the spline, from start (0) to end (1).")]
        [SerializeField, Range(0, 1)] private float startPosition;
        [SerializeField] private bool reverse;

        private CinemachineSplineDolly dolly;
        private float phase;

        private void OnEnable()
        {
            dolly = GetComponent<CinemachineSplineDolly>();
            dolly.AutomaticDolly.Enabled = false;
            dolly.PositionUnits = PathIndexUnit.Normalized;
            dolly.CameraPosition = startPosition;
            phase = Mathf.Acos(1f - 2f * startPosition) / Mathf.PI;
        }

        private void Update()
        {
            if (travelSeconds <= 0f) return;

            // Ease into both turns on the open path without jumping back to its start.
            float step = Time.unscaledDeltaTime / travelSeconds;
            phase = Mathf.Repeat(phase + (reverse ? -step : step), 2f);
            dolly.CameraPosition = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI);
        }
    }
}
