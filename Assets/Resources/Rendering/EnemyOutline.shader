Shader "Magic Cats/Enemy Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _OutlineColor ("Outline", Color) = (1, 0.7, 0.4, 1)
        _UvBounds ("Sprite UV bounds", Vector) = (0, 0, 1, 1)
        _Width ("Source pixels", Float) = 2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _UvBounds;
            fixed4 _OutlineColor;
            float _Width;

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Input input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            float SpriteAlpha(float2 uv)
            {
                float2 within = step(_UvBounds.xy, uv) * step(uv, _UvBounds.zw);
                return tex2D(_MainTex, uv).a * within.x * within.y;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 d = _MainTex_TexelSize.xy * _Width;
                float2 diagonal = d * 0.7071;
                float edge = max(
                    max(SpriteAlpha(uv + float2(d.x, 0)), SpriteAlpha(uv - float2(d.x, 0))),
                    max(SpriteAlpha(uv + float2(0, d.y)), SpriteAlpha(uv - float2(0, d.y))));
                edge = max(edge, max(SpriteAlpha(uv + diagonal), SpriteAlpha(uv - diagonal)));
                diagonal.x *= -1;
                edge = max(edge, max(SpriteAlpha(uv + diagonal), SpriteAlpha(uv - diagonal)));
                return fixed4(_OutlineColor.rgb, _OutlineColor.a * saturate(edge - SpriteAlpha(uv)));
            }
            ENDCG
        }
    }
}
