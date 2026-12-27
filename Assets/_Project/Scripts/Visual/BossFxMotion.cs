using UnityEngine;

namespace ArknightsPlinko.Visual
{
    // Shared materials stay immutable when several knights play the same effect out of phase.
    public sealed class BossFxMotion : MonoBehaviour
    {
        [System.Serializable]
        public class Track
        {
            public Renderer target;
            public Transform node;
            public string property;
            // Sample all channels together so RGB and alpha never overwrite each other.
            public float duration;
            public bool loop;
            public Vector4[] samples;
        }

        public Track[] tracks;
        private float _time;
        private MaterialPropertyBlock _block;

        private void OnEnable()
        {
            _time = 0;
            if (tracks != null) Animate();
        }

        private void LateUpdate()
        {
            _time += Time.deltaTime;
            Animate();
        }

        private void Animate()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            foreach (var track in tracks)
            {
                var node = track.node != null ? track.node : track.target != null ? track.target.transform : null;
                if (node == null || track.duration <= 0f) continue;
                float t = _time / track.duration;
                float index = (track.loop ? Mathf.Repeat(t, 1) : Mathf.Clamp01(t)) * (track.samples.Length - 1);
                int lower = (int)index;
                Vector4 value = Vector4.Lerp(track.samples[lower],
                    track.samples[Mathf.Min(track.samples.Length - 1, lower + 1)], index - lower);
                if (track.property == "localScale")
                {
                    node.localScale = value;
                    continue;
                }
                if (track.property == "localEulerAngles")
                {
                    node.localEulerAngles = value;
                    continue;
                }
                if (track.property == "localPosition") { node.localPosition = value; continue; }
                if (track.property == "active") { node.gameObject.SetActive(value.x > .5f); continue; }
                if (track.property == "shapeRadius")
                {
                    var shape = node.GetComponent<ParticleSystem>().shape;
                    shape.radius = Mathf.Max(0, value.x);
                    continue;
                }
                if (track.target == null) continue;
                track.target.GetPropertyBlock(_block);
                if (track.property == "_Amount") _block.SetFloat(track.property, value.x);
                else _block.SetVector(track.property, value);
                track.target.SetPropertyBlock(_block);
            }
        }
    }
}
