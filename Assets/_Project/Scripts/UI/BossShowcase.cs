using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;
using UnityEngine.UI;

namespace ArknightsPlinko.UI
{
    // Render the two idle skeletons together, away from the physics boards and battle cameras.
    internal sealed class BossShowcase
    {
        private const int Layer = 31;
        private readonly Camera _camera;
        private float _aspect;
        private readonly RenderTexture _target;
        private readonly GameObject[] _actors = new GameObject[2];
        private readonly UnitDefinitionSO[] _units = new UnitDefinitionSO[2];

        public BossShowcase(RawImage output)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                output.enabled = false;
                return;
            }
            var studio = new GameObject("BossShowcaseCamera");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(studio, output.gameObject.scene);
            studio.transform.position = new Vector3(0, 100, -10);
            _camera = studio.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 1.21f;
            _camera.cullingMask = 1 << Layer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.allowHDR = false;
            _camera.depth = -3;
            _target = new RenderTexture(1228, 484, 16, RenderTextureFormat.ARGB32) { name = "LiveBossPortraits" };
            _camera.targetTexture = _target;
            output.texture = _target;
        }

        public bool Show(FactionDefinitionSO faction, bool right)
        {
            if (_camera == null || UnitStandeeRegistry.CreateStandee == null) return false;
            var unit = faction.roster != null && faction.roster.Length >= 4 ? faction.roster[3] : null;
            int i = right ? 1 : 0;
            if (_units[i] == unit && _actors[i] != null) return true;
            if (_actors[i] != null)
            {
                _actors[i].SetActive(false);
                Object.Destroy(_actors[i]);
            }
            _units[i] = unit;
            _actors[i] = unit == null ? null : UnitStandeeRegistry.CreateStandee(
                _camera.transform, unit, Layer, 1.2f, 1, right);
            var actor = _actors[i];
            _camera.enabled = _actors[0] != null || _actors[1] != null;
            if (actor == null) return false;
            // A_Idle reaches 6.34 skeleton units at the uppermost tendril. The
            // default 0.408 standee scale leaves room for its full sway above the face.
            if (unit.ability != UnitAbility.Maritus) actor.transform.localScale *= 1.43f;
            _aspect = 0f; // Position new actors on the next layout pass, including faction swaps.
            return true;
        }

        public void Fit(float aspect)
        {
            if (_camera == null || Mathf.Approximately(_aspect, aspect)) return;
            _aspect = aspect;
            // Render a wider section of the portrait stage instead of stretching the actors.
            _camera.aspect = aspect;
            float offset = _camera.orthographicSize * aspect * .63f;
            for (int i = 0; i < _actors.Length; i++)
            {
                if (_actors[i] == null) continue;
                _actors[i].transform.localPosition = new Vector3(i == 0 ? -offset : offset, -1.60f, 10f);
            }
        }

        public void Dispose()
        {
            if (_camera != null)
            {
                _camera.targetTexture = null;
                Object.Destroy(_camera.gameObject);
            }
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
            }
        }
    }
}
