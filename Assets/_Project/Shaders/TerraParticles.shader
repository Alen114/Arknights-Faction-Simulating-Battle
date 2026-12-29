Shader "ArknightsPlinko/TerraParticles"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _TintColor ("Particle tint", Color) = (0.5,0.5,0.5,0.5)
        _MainColor ("Flow tint", Color) = (1,1,1,1)
        _MainColorACtrl ("Attenuation", Float) = 1
        _Opacity ("Opacity", Float) = 1
        _DstBlend ("Destination blend", Float) = 10
        _UVTween ("Texture and flow speeds", Vector) = (0,0,0,0)
        _MainUSpeed ("Main U speed", Float) = 0
        _MainVSpeed ("Main V speed", Float) = 0
        _DissolveUSpeed ("Mask U speed", Float) = 0
        _DissolveVSpeed ("Mask V speed", Float) = 0
        _UseDissolveTex ("Custom data mask", Float) = 1
        _DissolveIntensity ("Particle threshold", Float) = 0
        _DissolveTex ("Dissolve", 2D) = "white" {}
        _Amount ("Threshold", Float) = 0
        _BorderWidth ("Edge width", Float) = 0.1
        _DissolveTex_01 ("First mask", 2D) = "white" {}
        _DissolveTex_02 ("Second mask", 2D) = "white" {}
        _Amount_01 ("First threshold", Float) = 0
        _Amount_02 ("Second threshold", Float) = 0
        _BorderWidth_01 ("First edge width", Float) = 0.1
        _BorderWidth_02 ("Second edge width", Float) = 0.1
        _ToggleUseDissolve ("Mask on distorted UV", Float) = 0
        _Weight ("Weight enabled", Float) = 0
        _WeightTex ("Distortion weight", 2D) = "white" {}
        _DisturTex ("Flow", 2D) = "gray" {}
        _DisturbTex ("Sea flow", 2D) = "gray" {}
        _RamTex ("Sea mask", 2D) = "white" {}
        _DisturbUSpeed ("Flow U speed", Float) = 0
        _DisturbVSpeed ("Flow V speed", Float) = 0
        _DisturbInfluenceDissolveUV ("Flow on mask", Float) = 0
        _DisturbInfluenceMainUV ("Flow on texture", Float) = 0
        _SeaLink ("Maritus link", Float) = 0
        _SeaField ("Maritus background", Float) = 0
        _HalberdSlash ("Halberd ink", Float) = 0
        _IntensityU ("Flow U", Float) = 0
        _IntensityV ("Flow V", Float) = 0
        _AnchorU ("Flow U center", Float) = .5
        _AnchorV ("Flow V center", Float) = .5
        _ToggleUseDisturb2 ("Second flow enabled", Float) = 0
        _DisturTex_02 ("Second flow", 2D) = "gray" {}
        _IntensityU_02 ("Second flow U", Float) = 0
        _IntensityV_02 ("Second flow V", Float) = 0
        _AnchorU_02 ("Second flow U center", Float) = .5
        _AnchorV_02 ("Second flow V center", Float) = .5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ TERRA_DISSOLVE TERRA_SCROLL TERRA_VERTEX TERRA_DOUBLE TERRA_ANCHOR TERRA_ORIGIN TERRA_CUSTOM TERRA_RAM TERRA_MARK
            #include "UnityCG.cginc"

            sampler2D _MainTex, _DissolveTex, _DissolveTex_01, _DissolveTex_02;
            sampler2D _DisturTex, _DisturTex_02, _WeightTex;
            sampler2D _DisturbTex, _RamTex;
            float4 _DisturbTex_ST, _RamTex_ST;
            float _DisturbUSpeed, _DisturbVSpeed, _DisturbInfluenceDissolveUV, _DisturbInfluenceMainUV;
            float _SeaLink, _SeaField, _HalberdSlash;
            float4 _MainTex_ST, _DissolveTex_ST, _DissolveTex_01_ST, _DissolveTex_02_ST;
            float4 _MainTex_TexelSize;
            float4 _DisturTex_ST, _DisturTex_02_ST, _WeightTex_ST, _UVTween;
            float4 _MainColor, _TintColor;
            float _MainColorACtrl, _Opacity, _UseDissolveTex, _DissolveIntensity;
            float _MainUSpeed, _MainVSpeed, _DissolveUSpeed, _DissolveVSpeed;
            float _Amount, _BorderWidth, _Amount_01, _BorderWidth_01, _Amount_02, _BorderWidth_02;
            float _Weight, _ToggleUseDissolve, _ToggleUseDisturb2;
            float _IntensityU, _IntensityV, _AnchorU, _AnchorV;
            float _IntensityU_02, _IntensityV_02, _AnchorU_02, _AnchorV_02;

            struct Input
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                #if defined(TERRA_CUSTOM)
                float4 custom : TEXCOORD1;
                #endif
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                #if defined(TERRA_CUSTOM)
                float2 threshold : TEXCOORD1;
                #endif
            };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                #if defined(TERRA_CUSTOM)
                    // Particle stream packing after UV.xy is Custom1.xyzw, Custom2.xy.
                    o.uv.xy = TRANSFORM_TEX(v.uv, _MainTex) + v.uv.zw + _Time.y * float2(_MainUSpeed, _MainVSpeed);
                    o.uv.zw = TRANSFORM_TEX(v.uv, _DissolveTex) + v.custom.xy + _Time.y * float2(_DissolveUSpeed, _DissolveVSpeed);
                    o.threshold = v.custom.zw + float2(_DissolveIntensity, _BorderWidth);
                #endif
                return o;
            }

            // Zero leaves the image intact. At one even white mask pixels must disappear.
            float dissolve(float value, float amount, float width)
            {
                return saturate((value - amount) / max(width, 0.0001) + (amount <= 0 ? 1 : 0));
            }

            half4 frag(Output i) : SV_Target
            {
                float2 uv = i.uv.xy;
                half4 c;
                #if defined(TERRA_CUSTOM)
                    c = 2 * i.color * _MainColor * tex2D(_MainTex, uv);
                    float d = tex2D(_DissolveTex, i.uv.zw).r;
                    c.a *= _Opacity * lerp(1, dissolve(d, i.threshold.x, saturate(i.threshold.y)), _UseDissolveTex);
                    if (_DisturbInfluenceDissolveUV > .5)
                    {
                        // Static meshes have no Custom2 threshold. Their native material
                        // stores the moving silhouette in the dissolve mask's red channel.
                        float2 flowUV = TRANSFORM_TEX(i.uv.zw, _DisturbTex) + _Time.y * float2(_DisturbUSpeed, _DisturbVSpeed);
                        float2 delta = (tex2D(_DisturbTex, flowUV).r - .5) * float2(_IntensityU, _IntensityV);
                        float coverage = tex2D(_DissolveTex, i.uv.zw + delta).r;
                        c.a = _Opacity * i.color.a * _MainColor.a * dissolve(coverage, _Amount, _BorderWidth);
                    }
                #elif defined(TERRA_MARK)
                    // The native white triangle needs a fine rim over the pale lane.
                    float2 texel = _MainTex_TexelSize.xy * 3;
                    float2 mainUV = TRANSFORM_TEX(uv, _MainTex);
                    float center = tex2D(_MainTex, mainUV).a;
                    float border = max(tex2D(_MainTex, mainUV + texel.xy).a, tex2D(_MainTex, mainUV - texel.xy).a);
                    border = max(border, max(tex2D(_MainTex, mainUV + float2(texel.x, -texel.y)).a,
                                             tex2D(_MainTex, mainUV + float2(-texel.x, texel.y)).a));
                    c.rgb = lerp(half3(.025,.34,.75), half3(.92,1,1), center);
                    c.a = max(center,border) * lerp(.87, 1, i.color.a);
                #elif defined(TERRA_RAM)
                    // Maritus' ribbon and meshes carry no custom particle attributes.
                    float2 flowUV = TRANSFORM_TEX(uv, _DisturbTex) + _Time.y * float2(_DisturbUSpeed, _DisturbVSpeed);
                    float2 offset = (tex2D(_DisturbTex, flowUV).r - .5) * float2(_IntensityU, _IntensityV);
                    float2 colorUV = TRANSFORM_TEX(uv, _MainTex) + _Time.y * float2(_MainUSpeed, _MainVSpeed);
                    float2 maskUV = TRANSFORM_TEX(uv, _DissolveTex) + _Time.y * float2(_DissolveUSpeed, _DissolveVSpeed);
                    c = i.color * _MainColor * tex2D(_MainTex, colorUV + offset * _DisturbInfluenceMainUV);
                    float mask = tex2D(_DissolveTex, maskUV + offset * _DisturbInfluenceDissolveUV).r;
                    half4 ram = tex2D(_RamTex, TRANSFORM_TEX(uv, _RamTex));
                    c.a *= _Opacity * ram.r * ram.a * dissolve(mask, _Amount, _BorderWidth);
                    if (_SeaLink > .5)
                    {
                        // Stretch the source flow along the curved tether. Pale and
                        // dark grounds both need a cool edge around the moving pulse.
                        float wave = tex2D(_MainTex, colorUV + offset).r;
                        float distanceToCore = abs(uv.y * 2 - 1 + (wave - .25) * .23);
                        float core = 1 - smoothstep(.04, .52, distanceToCore);
                        float travel = frac(uv.x - _Time.y * .82);
                        float pulse = 1 - smoothstep(0, .115, abs(travel - .5));
                        float taper = smoothstep(0, .21, uv.x) * smoothstep(0, .16, 1 - uv.x);
                        float reveal = saturate((1 - _Amount) / .758);
                        float dissolveEdge = smoothstep(uv.x - .19, uv.x + .05, reveal * 1.26 - .2);
                        c.rgb = lerp(half3(.095, .10, .47), half3(.43, .86, 1), core);
                        c.rgb += wave * half3(.22, .39, .83) + pulse * half3(.58, .58, .66);
                        c.a = (i.color.a + .09 * core * (1 - i.color.a)) * dissolveEdge * taper *
                              (1 - smoothstep(.48 + .18 * pulse, 1, distanceToCore)) * (.83 + .17 * mask);
                    }
                    else if (_SeaField > .5)
                    {
                        // The source screen pass is now a soft world-space backdrop.
                        float2 p = uv * 2 - 1;
                        float shape = 1 - smoothstep(.1, .97, dot(p,p));
                        c.a = shape * saturate((1 - _Amount) * 2.2) * (.10 + .32 * mask);
                        c.rgb = half3(.085, .14, .36) + c.rgb * .61;
                    }
                #elif defined(TERRA_ANCHOR)
                    float4 shift = frac(_UVTween * _Time.y);
                    float flow = tex2D(_DisturTex, TRANSFORM_TEX(uv, _DisturTex) + shift.zw).r;
                    float2 displacement = (flow - float2(_AnchorU, _AnchorV)) * float2(_IntensityU, _IntensityV);
                    if (_ToggleUseDisturb2 > .5)
                    {
                        float second = tex2D(_DisturTex_02, TRANSFORM_TEX(uv, _DisturTex_02)).r;
                        displacement += (second - float2(_AnchorU_02, _AnchorV_02)) * float2(_IntensityU_02, _IntensityV_02);
                    }
                    if (_Weight > .5) displacement *= tex2D(_WeightTex, TRANSFORM_TEX(uv, _WeightTex)).rg;
                    uv += displacement;
                    c = 2 * i.color * _MainColor * tex2D(_MainTex, TRANSFORM_TEX(uv, _MainTex) + shift.xy);
                    c *= lerp(1, _MainColor.a, _MainColorACtrl);
                    if (_ToggleUseDissolve > .5)
                        c.a *= dissolve(tex2D(_DissolveTex, TRANSFORM_TEX(uv, _DissolveTex)).r, _Amount, _BorderWidth);
                #elif defined(TERRA_ORIGIN)
                    float flow = tex2D(_DisturTex, TRANSFORM_TEX(uv, _DisturTex)).r;
                    uv += flow * float2(_IntensityU, _IntensityV);
                    c = 2 * i.color * _MainColor * _MainColor.a * tex2D(_MainTex, TRANSFORM_TEX(uv, _MainTex));
                #elif defined(TERRA_VERTEX)
                    float d = tex2D(_DissolveTex, TRANSFORM_TEX(uv, _DissolveTex)).r;
                    c = tex2D(_MainTex, TRANSFORM_TEX(uv, _MainTex));
                    c.rgb *= 2 * i.color.rgb;
                    c.a *= _TintColor.a * saturate((d + i.color.a - 1) / max(.0001, _BorderWidth) + i.color.a);
                #else
                    float2 mainUV = TRANSFORM_TEX(uv, _MainTex);
                    float2 maskUV = TRANSFORM_TEX(uv, _DissolveTex);
                    #if defined(TERRA_SCROLL)
                        mainUV = frac(mainUV + _UVTween.xy * _Time.y);
                        maskUV = frac(maskUV + _UVTween.zw * _Time.y);
                    #endif
                    c = 2 * i.color * _TintColor * tex2D(_MainTex, mainUV);
                    if (_HalberdSlash > .5) c.rgb = _TintColor.rgb;
                    #if defined(TERRA_DISSOLVE) || defined(TERRA_SCROLL)
                        c.a *= dissolve(tex2D(_DissolveTex, maskUV).r, _Amount, _BorderWidth);
                    #elif defined(TERRA_DOUBLE)
                        float d1 = tex2D(_DissolveTex_01, TRANSFORM_TEX(uv, _DissolveTex_01)).r;
                        float d2 = tex2D(_DissolveTex_02, TRANSFORM_TEX(uv, _DissolveTex_02)).r;
                        c.a *= dissolve(d1, _Amount_01, _BorderWidth_01) * dissolve(d2, _Amount_02, _BorderWidth_02);
                    #endif
                #endif
                c.a = saturate(c.a);
                return c;
            }
            ENDCG
        }
    }
}
