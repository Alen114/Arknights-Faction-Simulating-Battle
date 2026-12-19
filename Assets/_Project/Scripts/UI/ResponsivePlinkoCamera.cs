using UnityEngine;

namespace ArknightsPlinko.UI
{
    [RequireComponent(typeof(Camera))]
    public sealed class ResponsivePlinkoCamera : MonoBehaviour
    {
        [SerializeField] private float targetWorldWidth = 24.4f;
        [SerializeField] private float minOrthoSize = 3.30f;

        private Camera _camera;
        private int _lastWidth;
        private int _lastHeight;

        public void Configure(float worldWidth, float minimumOrthoSize)
        {
            targetWorldWidth = Mathf.Max(10f, worldWidth);
            minOrthoSize = Mathf.Max(2f, minimumOrthoSize);
            ApplyFraming();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ApplyFraming();
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                ApplyFraming();
            }
        }

        public void ApplyFraming()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null) return;

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;

            float aspect = Mathf.Max(0.5f, _camera.aspect);
            float requiredOrtho = targetWorldWidth / (2f * aspect);
            _camera.orthographicSize = Mathf.Max(minOrthoSize, requiredOrtho);
        }
    }
}
