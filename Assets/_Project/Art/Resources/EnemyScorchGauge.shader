Shader "ArknightsPlinko/EnemyScorchGauge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Enemy shadow", 2D) = "black" {}
        _Plate ("Enemy colour", 2D) = "black" {}
        _Track ("Enemy track", 2D) = "black" {}
        _Ring ("Enemy fill", 2D) = "black" {}
        _BreakSpread ("Break spread", 2D) = "black" {}
        _BreakHint ("Break", 2D) = "black" {}
        [PerRendererData] _EpState ("Fill, recovery, break", Vector) = (0,0,0,0)
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Fragment
            #pragma target 3.0
            #include "UnitySprites.cginc"
            sampler2D _Plate, _Track, _Ring, _BreakSpread, _BreakHint;
            float4 _EpState;

            // Reassemble the individual BattleCommon masks in the 51 px shadow's
            // coordinate system. Clip the edge texels of the tightly cropped sprites.
            half4 Layer(sampler2D image, float2 p, float2 size)
            {
                float2 edge = .5 * size + .5 - abs(p);
                half4 pixel = tex2D(image, p / size + .5);
                pixel.a *= saturate(min(edge.x, edge.y));
                return pixel;
            }

            half4 Over(half4 under, half3 colour, half opacity)
            {
                return lerp(under, half4(colour, 1), opacity);
            }

            half4 Fragment(v2f i) : SV_Target
            {
                float2 p = (i.texcoord - .5) * 51;
                half4 col = half4(0, 0, 0, tex2D(_MainTex, i.texcoord).a);
                // panel_enemy_boss_info/ep_slider. The enemy version has no operator
                // icon, and its third element palette entry is burn (#E3531A).
                half3 heat = lerp(half3(227, 83, 26), half3(69, 157, 222), _EpState.w) / 255;
                half3 tint = lerp(heat, half3(.49, .49, .49), _EpState.y);
                col = Over(col, tint, Layer(_Plate, p, 27).a);
                half4 track = Layer(_Track, p, 17);
                col = Over(col, track.rgb, track.a);

                float angle = frac(atan2(p.x, p.y + .0001) / (2 * UNITY_PI) + 1);
                half arc = saturate((_EpState.x - angle) * 48 + .5);
                half4 ring = Layer(_Ring, p, 12);
                col = Over(col, ring.rgb * .835, ring.a * arc);
                float scale = lerp(1, .50, _EpState.z);
                col = Over(col, heat, Layer(_BreakSpread, p, float2(41, 42) * scale).a * _EpState.z);
                return Over(col, half3(1, 1, 1), Layer(_BreakHint, p, 33 * scale).a * _EpState.z);
            }
            ENDCG
        }
    }
}
