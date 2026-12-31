using UnityEngine;

namespace SheepCrossing.Geometry
{
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraShortSideFitter : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float shortSideWorldUnits = 10f;
        private Camera targetCamera;

        private void OnEnable()
        {
            targetCamera = GetComponent<Camera>();
            Fit();
        }

        private void LateUpdate()
        {
            Fit();
        }

        private void Fit()
        {
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>();

            if (targetCamera == null || !targetCamera.orthographic)
                return;

            Rect pixelRect = targetCamera.pixelRect;
            float aspect = pixelRect.height > 0f
                ? pixelRect.width / pixelRect.height
                : targetCamera.aspect;

            if (aspect <= 0f)
                return;

            // Keep min(viewport width, viewport height) equal to shortSideWorldUnits.
            targetCamera.orthographicSize =
                (shortSideWorldUnits * 0.5f) / Mathf.Min(1f, aspect);
        }

        public void SetShortSide(float value)
        {
            shortSideWorldUnits = Mathf.Max(1f, value);
            Fit();
        }
    }
}
