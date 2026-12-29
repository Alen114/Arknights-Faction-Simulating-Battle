Shader "ArknightsPlinko/PlinkoSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WidthScale ("Width scale", Float) = 1
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        // Per-sprite pivots are needed after rotation, so keep vertices in object space.
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex BoardVert
            #pragma fragment SpriteFrag
            #include "UnitySprites.cginc"
            float _WidthScale;
            v2f BoardVert(appdata_t input)
            {
                v2f output = SpriteVert(input);
                float pivotX = UnityObjectToClipPos(float3(0, 0, 0)).x;
                output.vertex.x = lerp(pivotX, output.vertex.x, _WidthScale);
                return output;
            }
            ENDCG
        }
    }
}
