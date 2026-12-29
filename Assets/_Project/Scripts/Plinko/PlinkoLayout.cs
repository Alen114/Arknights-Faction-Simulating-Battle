using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public static class PlinkoLayout
    {
        public const float OriginalHeight = 0.38f;
        public const float HeightScale = 0.875f;
        public const float BoardHeight = OriginalHeight * HeightScale;
        public const float BattleHeight = 1f - BoardHeight;

        // Board positions compress vertically. Keep artwork isotropic without scaling physics bodies.
        internal static readonly Vector3 ArtScale = new Vector3(HeightScale, 1f, 1f);
        private static Material _spriteMaterial;

        internal static void FitRotatingSprite(SpriteRenderer renderer)
        {
            if (_spriteMaterial == null)
            {
                var shader = Resources.Load<Shader>("PlinkoSprite");
                if (shader == null || !shader.isSupported) return;
                _spriteMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _spriteMaterial.SetFloat("_WidthScale", HeightScale);
            }
            renderer.sharedMaterial = _spriteMaterial;
        }
    }
}
