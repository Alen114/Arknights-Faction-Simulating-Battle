using UnityEngine;
using ArknightsPlinko.Plinko;

namespace ArknightsPlinko.UI
{
    [RequireComponent(typeof(Camera))]
    public sealed class ResponsivePlinkoCamera : MonoBehaviour
    {
        [SerializeField] private float targetWorldWidth = 24.4f;
        [SerializeField] private float minOrthoSize = 3.30f;

        private Camera _camera;
        private Vector3 _origin;
        private float _lastAspect;
        public Camera RightCamera { get; private set; }

        public void Configure(float worldWidth, float minimumOrthoSize)
        {
            targetWorldWidth = Mathf.Max(10f, worldWidth);
            minOrthoSize = Mathf.Max(2f, minimumOrthoSize);
            ApplyFraming();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _origin = transform.position;

            // The rigs and their rigidbodies stay at their authored coordinates. Only the
            // views move, so a wider Game view opens a larger space between the two boards.
            var view = _camera.rect;
            var right = new GameObject("RightPlinkoView");
            right.transform.SetParent(transform, false);
            RightCamera = right.AddComponent<Camera>();
            RightCamera.CopyFrom(_camera);
            RightCamera.cullingMask = LayerMask.GetMask("PlinkoBoardRight", "PlinkoBallRight");
            _camera.cullingMask = LayerMask.GetMask("PlinkoBoardLeft", "PlinkoBallLeft");
            view.width *= .5f;
            _camera.rect = view;
            view.x += view.width;
            RightCamera.rect = view;
            ApplyFraming();
        }

        private void LateUpdate()
        {
            if (!Mathf.Approximately(_camera.aspect, _lastAspect)) ApplyFraming();
        }

        public void ApplyFraming()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null) return;

            // The scene generator also calls Configure in edit mode, before the split.
            float aspect = Mathf.Max(.25f, _camera.aspect);
            _lastAspect = aspect;
            float halfWidth = targetWorldWidth / (RightCamera == null ? 2f : 4f);
            // Use the old horizontal framing in the shorter viewport, including on narrow screens.
            float designAspect = aspect * PlinkoLayout.HeightScale;
            float halfHeight = Mathf.Max(minOrthoSize, halfWidth / designAspect);
            _camera.orthographicSize = halfHeight;
            if (RightCamera == null) return;

            RightCamera.aspect = aspect;
            RightCamera.orthographicSize = halfHeight;
            RightCamera.backgroundColor = _camera.backgroundColor;
            float halfView = designAspect * halfHeight;
            _camera.projectionMatrix = RightCamera.projectionMatrix = Matrix4x4.Ortho(
                -halfView, halfView, -halfHeight, halfHeight, _camera.nearClipPlane, _camera.farClipPlane);
            // Keep the original 16:9 outer gutter, even on ultrawide screens.
            float designHalfView = Mathf.Max(halfWidth, minOrthoSize * (16f / 9f) * .5f / PlinkoLayout.OriginalHeight);
            float leftX = halfView - 2f * Mathf.Min(halfView, designHalfView);
            transform.position = _origin + Vector3.right * leftX;
            RightCamera.transform.position = _origin - Vector3.right * leftX;
        }
    }
}
