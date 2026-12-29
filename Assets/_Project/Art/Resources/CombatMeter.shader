Shader "ArknightsPlinko/CombatMeter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Meter ("Health, trail, width, height", Vector) = (1,1,1.38,.117)
        _Padding ("Shadow margin, both edges", Float) = .16
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Lighting Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"

            float4 _Meter;
            float _Padding;

            fixed4 frag(v2f i) : SV_Target
            {
                // Work in lane coordinates, keeping the outline and shadow the
                // same thickness for elites, bosses, and a nearly empty meter.
                float2 p = (i.texcoord - .5) * (_Meter.zw + _Padding);
                float2 halfSize = _Meter.zw * .5;
                float aa = max(.002, .58 * fwidth(p.y));
                float2 edge = abs(p) - halfSize;
                float d = max(edge.x, edge.y);
                float frame = 1 - smoothstep(.013 - aa, .013 + aa, d);
                float surface = 1 - smoothstep(-aa, aa, d);
                float2 shadowEdge = abs(p + float2(0,.012)) - halfSize;
                float shadow = .48 * (1-smoothstep(.006,.063,length(max(0,shadowEdge))));

                float x = p.x + halfSize.x;
                float y = saturate(p.y / _Meter.w + .5);
                float remaining = _Meter.x * _Meter.z - x;
                float trail = _Meter.y * _Meter.z - x;
                float3 track = lerp(float3(.25,.28,.30), float3(.17,.19,.21), y);
                track = lerp(track, float3(.88,.91,.92), smoothstep(-aa,aa,trail));

                // Cool the blue faction towards sea green. Keep the orange
                // faction warm, with a narrow reflected highlight on both.
                float3 tint = i.color.rgb;
                float cool = saturate((tint.b-tint.r)*2);
                tint *= lerp(float3(.98,.99,.85), float3(.66,.86,.74),cool);
                float3 enamel = tint * (.84 + y*.17);
                enamel = lerp(enamel, 1, .24*smoothstep(.72,.98,y));
                float glint = (1 - smoothstep(.0,.021,abs(remaining-.009))) * step(.001,_Meter.x);
                enamel = lerp(enamel, 1, .30*glint);
                float3 bar = lerp(track, enamel, smoothstep(-aa,aa,remaining));
                float3 rgb = lerp(float3(.08,.11,.13), bar, surface);
                float alpha = lerp(shadow, lerp(.75, .98, surface), frame);
                return fixed4(rgb, alpha*i.color.a);
            }
            ENDCG
        }
    }
}
