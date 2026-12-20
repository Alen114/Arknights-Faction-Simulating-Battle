Shader "Arknights/SpineDeathDissolve"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Main Texture", 2D) = "black" {}
        _DissolveTex ("Dissolve Noise", 2D) = "gray" {}
        [Toggle(_STRAIGHT_ALPHA_INPUT)] _StraightAlphaInput("Straight Alpha Texture", Int) = 0
        _Darken ("Darken Amount", Range(0, 1)) = 0
        _Dissolve ("Dissolve Amount", Range(0, 1)) = 0
        _FadeAlpha ("Overall Alpha", Range(0, 1)) = 1
        _DissolveScale ("Dissolve Scale", Float) = 0.85
        _DarkTint ("Charred Tint", Color) = (0.04, 0.04, 0.05, 1)
        _EdgeColor ("Dissolve Edge Ember", Color) = (0.65, 0.14, 0.12, 1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }

        Fog { Mode Off }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Lighting Off

        Pass
        {
            Name "Normal"

            CGPROGRAM
            #pragma shader_feature _ _STRAIGHT_ALPHA_INPUT
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _DissolveTex;
            float _Darken;
            float _Dissolve;
            float _FadeAlpha;
            float _DissolveScale;
            fixed4 _DarkTint;
            fixed4 _EdgeColor;

            struct VertexInput
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 vertexColor : COLOR;
            };

            struct VertexOutput
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 objPos : TEXCOORD1;
                float4 vertexColor : COLOR;
            };

            VertexOutput vert (VertexInput v)
            {
                VertexOutput o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.objPos = v.vertex.xy;
                o.vertexColor = v.vertexColor;
                return o;
            }

            fixed4 frag (VertexOutput i) : SV_Target
            {
                fixed4 texColor = tex2D(_MainTex, i.uv);

                #if defined(_STRAIGHT_ALPHA_INPUT)
                texColor.rgb *= texColor.a;
                #endif

                fixed4 baseCol = texColor * i.vertexColor;

                // PMA-safe darken toward deep obsidian-black silhouette (no white fringes!)
                fixed3 darkRgb = _DarkTint.rgb * baseCol.a;
                fixed3 shadedRgb = lerp(baseCol.rgb, darkRgb, _Darken);

                // Seamless object-space organic erosion using official Arknights flow_12 dissolve noise
                float2 noiseUv = i.objPos * _DissolveScale + float2(0.0, -_Dissolve * 0.28);
                fixed noise = tex2D(_DissolveTex, noiseUv).r;

                // Slightly bias bottom-to-top disintegration so upper embers linger a hair longer
                float heightBias = saturate((i.objPos.y + 0.5) * 0.14);
                float dissolveVal = saturate(noise + heightBias * 0.22);

                float cutoff = _Dissolve * 1.24 - 0.08;
                float mask = smoothstep(cutoff - 0.035, cutoff + 0.035, dissolveVal);
                float edge = smoothstep(cutoff - 0.09, cutoff, dissolveVal) * (1.0 - smoothstep(cutoff, cutoff + 0.08, dissolveVal));
                float hasDissolve = step(0.005, _Dissolve);

                float finalAlpha = baseCol.a * mask * _FadeAlpha;
                fixed3 emberRgb = _EdgeColor.rgb * (edge * hasDissolve * baseCol.a * _FadeAlpha * 0.90);
                fixed3 finalRgb = shadedRgb * (mask * _FadeAlpha) + emberRgb;

                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }
    }
}
