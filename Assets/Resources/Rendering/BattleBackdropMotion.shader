Shader "MagicCats/BattleBackdropMotion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Arena", 2D) = "white" {}
        _MotionAtlas ("Backdrop pixels", 2D) = "black" {}
        _MotionFrame ("Frame", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_MotionAtlas);
            CBUFFER_START(UnityPerMaterial)
                float _MotionFrame;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color * unity_SpriteColor;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // battle-atlas.mjs packs the 160 x 90 block map for each frame
                // first, then the unique 4 x 4 pixels. Zero means unchanged.
                uint2 px = min((uint2)(saturate(input.uv) * float2(640, 360)), uint2(639, 359));
                uint key = ((uint)_MotionFrame * 90 + px.y / 4) * 160 + px.x / 4;
                float3 bytes = LOAD_TEXTURE2D(_MotionAtlas, uint2(key % 4096, key / 4096)).rgb;
                uint id = (uint)dot(round(bytes * 255.0), float3(1, 256, 65536));
                if (id != 0)
                {
                    uint2 tile = uint2(id % 1024, id / 1024);
                    half4 fx = LOAD_TEXTURE2D(_MotionAtlas, tile * 4 + px % 4);
                    // The pixel engines light in display space, before the battle tint.
                    #ifndef UNITY_COLORSPACE_GAMMA
                    base.rgb = LinearToSRGB(base.rgb);
                    #endif
                    base.rgb = saturate(base.rgb * (1.0h - fx.a) + fx.rgb);
                    #ifndef UNITY_COLORSPACE_GAMMA
                    base.rgb = SRGBToLinear(base.rgb);
                    #endif
                }
                return base * input.color;
            }
            ENDHLSL
        }
    }
}
