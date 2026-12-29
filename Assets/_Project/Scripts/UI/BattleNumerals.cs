using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ArknightsPlinko.UI
{
    internal static class BattleNumerals
    {
        private static TMP_FontAsset _score, _hit;

        public static TMP_FontAsset Score => _score != null ? _score :
            (_score = Load("Medium", "LiberationSans SDF"));
        public static TMP_FontAsset Hit => _hit != null ? _hit :
            (_hit = Load("Bold", "Roboto-Bold SDF"));

        // Build a small shared atlas per weight. The optional native files stay local to this project.
        private static TMP_FontAsset Load(string weight, string fallback)
        {
            var font = Resources.Load<Font>("BattleFonts/Novecentowide-" + weight);
            if (font != null)
            {
                var asset = TMP_FontAsset.CreateFontAsset(font, 100, 12, GlyphRenderMode.SDFAA, 512, 512);
                if (asset != null && asset.TryAddCharacters("0123456789+"))
                {
                    asset.name = font.name + " Numerals";
                    return asset;
                }
                if (asset != null) Object.Destroy(asset);
            }
            return Resources.Load<TMP_FontAsset>("Fonts & Materials/" + fallback);
        }
    }
}
