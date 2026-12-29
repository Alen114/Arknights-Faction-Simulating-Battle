Shader "ArknightsPlinko/BossParticles"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _TintColor ("Tint", Color) = (0.5,0.5,0.5,0.5)
        _MainColor ("Main color", Color) = (1,1,1,1)
        _DissolveTex ("Dissolve", 2D) = "white" {}
        _DisturTex ("Distortion", 2D) = "gray" {}
        _UVTween ("Texture scroll", Vector) = (0,0,0,0)
        _Amount ("Threshold", Float) = 0
        _BorderWidth ("Softness", Float) = 0.1
        _IntensityU ("U distortion", Float) = 0
        _IntensityV ("V distortion", Float) = 0
        _Distort ("Distort", Float) = 0
        _Dissolve ("Dissolve", Float) = 0
        _DstBlend ("Blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex, _DissolveTex, _DisturTex;
            float4 _MainTex_ST, _DissolveTex_ST, _DisturTex_ST, _TintColor, _MainColor, _UVTween;
            half _Amount, _BorderWidth, _IntensityU, _IntensityV, _Distort, _Dissolve;

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 uv = TRANSFORM_TEX(i.uv, _MainTex) + _UVTween.xy * _Time.y;
                float2 flow = TRANSFORM_TEX(i.uv, _DisturTex) + _Time.y * float2(.08, -.21);
                float2 delta = tex2D(_DisturTex, flow).rg - 0.5;
                uv += delta * float2(_IntensityU,_IntensityV) * _Distort;
                half4 color = tex2D(_MainTex, uv) * i.color * _TintColor * 2 * _MainColor;
                half mask = tex2D(_DissolveTex, TRANSFORM_TEX(i.uv, _DissolveTex) + _UVTween.zw * _Time.y).r;
                color.a *= lerp(1, smoothstep(max(0, _Amount - _BorderWidth * .5), _Amount + max(.001, _BorderWidth * .5), mask), _Dissolve);
                color.a = saturate(color.a);
                return color;
            }
            ENDCG
        }
    }
}
