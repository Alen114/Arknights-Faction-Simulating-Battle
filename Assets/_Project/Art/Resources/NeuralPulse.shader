Shader "ArknightsPlinko/NeuralPulse"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Wave ("Mode, opacity, phase, strike or wave extent", Vector) = (0,1,0,0)
        _Drift ("Wave displacement", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Lighting Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Wave, _Drift;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                if (_Wave.x > .5 && _Wave.x < 1.5)
                {
                    float left = 1 - saturate((_Time.y - _Wave.z) / .87);
                    o.pos += mul(UNITY_MATRIX_VP, _Drift) * (1 - left*left);
                }
                o.uv = v.texcoord * 2 - 1;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p);
                float a = atan2(p.y,p.x + .00001);
                float t = _Time.y * 5.4 + _Wave.z;
                float flicker = sin(a*7 + t) * .037 + sin(a*16 - t*3) * .026 + sin(29*a + t*4) * .012;
                float3 violet = float3(.52,.14,1);
                float3 pale = float3(.95,.88,1);
                if (_Wave.x > .5 && _Wave.x < 1.5)
                {
                    float extent = max(1, _Wave.w);
                    r *= extent;
                    float age = saturate((_Time.y - _Wave.z) / .87);
                    float radius = 1 - (1-age)*(1-age);
                    float d = abs(r - radius + flicker*.24);
                    float crest = exp2(-d*100);
                    float wake = exp2(-abs(d-.075)*60)*.4 + exp2(-d*16)*.6;
                    float fade = 1 - smoothstep(extent - .12, extent, r);
                    return float4(lerp(violet,pale,crest),saturate(crest+wake)*(1-age*age)*.86*fade);
                }
                float pulse = .5+.5*sin(t);
                float arc = r - .63 - .055*pulse - flicker;
                float branch = smoothstep(-.5,.65,sin(3*a - t + flicker*7));
                float edge = exp2(-abs(arc)*38)*branch;
                float glow = exp2(-abs(arc)*10)*(.38+.35*branch);
                float core = exp2(-r*r*19)*(.78+.22*pulse);
                float spike = exp2(-abs(p.y)*35-abs(p.x)*3);
                float k = edge + core + spike*.8;
                float alpha = saturate(k+glow) * _Wave.y;
                float3 rgb = lerp(violet, pale,saturate(k*.88+_Wave.w*.4));
                return float4(rgb,alpha * (1-smoothstep(.84,1,r)));
            }
            ENDCG
        }
    }
}
