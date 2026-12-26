Shader "Custom/UIBlurBackground"
{
    Properties
    {
        [HideInInspector] _MainTex ("Source", 2D) = "white" {}
        _BlurRawTex ("Original", 2D) = "black" {}
        _BlurBGTex ("Blurred", 2D) = "black" {}
        _BlurSaturation ("Blur Saturation", Range(0, 1)) = 1.0
        _MaskPower ("Mask Power", Range(0, 1)) = 0.35
        _BlurProgress ("Blur Progress", Range(0, 1)) = 1.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _BlendSrcFactor ("Blend SrcFactor", Float) = 5
        _BlendDstFactor ("Blend DstFactor", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
        }
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_TexelSize;
            float _BlurSaturation;
            float _MaskPower;
            float _BlurProgress;
        CBUFFER_END

        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        Varyings BakeVertex(float3 position : POSITION, float2 uv : TEXCOORD0)
        {
            Varyings output;
            output.position = TransformObjectToHClip(position);
            output.uv = uv;
            return output;
        }

        half3 ReadSource(float2 uv)
        {
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
        }
        ENDHLSL

        // 稳态只采样一次，压暗只在显示时应用，叠层截屏可切回未压暗的原图。
        Pass
        {
            Name "UIBlurDisplay"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Stencil
            {
                Ref [_Stencil]
                Comp [_StencilComp]
                Pass [_StencilOp]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
            }
            Blend [_BlendSrcFactor] [_BlendDstFactor], One One
            ColorMask [_ColorMask]

            HLSLPROGRAM
            #pragma vertex DisplayVertex
            #pragma fragment DisplayFragment
            #pragma multi_compile_local _ BLUR_FADE

            TEXTURE2D(_BlurRawTex);
            SAMPLER(sampler_BlurRawTex);
            TEXTURE2D(_BlurBGTex);
            SAMPLER(sampler_BlurBGTex);

            Varyings DisplayVertex(float3 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                // 正交舞台的屏幕坐标不受全屏控件越过安全区边缘的额外扩展影响。
                float4 screen = ComputeScreenPos(output.position);
                output.uv = screen.xy / screen.w;
                return output;
            }

            half4 DisplayFragment(Varyings input) : SV_Target
            {
                half3 rgb = SAMPLE_TEXTURE2D(_BlurBGTex, sampler_BlurBGTex, input.uv).rgb;
                #if defined(BLUR_FADE)
                    half3 original = SAMPLE_TEXTURE2D(_BlurRawTex, sampler_BlurRawTex, input.uv).rgb;
                    rgb = lerp(original, rgb, _BlurProgress);
                #endif
                return half4(rgb * (1.0 - _MaskPower * _BlurProgress), 1.0);
            }
            ENDHLSL
        }

        // 仅由显式 Blit 调用。偏移量以当前输入纹理的像素为单位。
        Pass
        {
            Name "UIBlurDown"
            Tags { "LightMode" = "UIBlurDown" }
            HLSLPROGRAM
            #pragma vertex BakeVertex
            #pragma fragment DownFragment

            half4 DownFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 d = _MainTex_TexelSize.xy;
                half3 sum = ReadSource(uv) * 4;
                sum += ReadSource(uv + d * float2(-1, -1));
                sum += ReadSource(uv + d * float2(-1,  1));
                sum += ReadSource(uv + d * float2( 1, -1));
                sum += ReadSource(uv + d * float2( 1,  1));
                return half4(sum / 8.0, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "UIBlurUp"
            Tags { "LightMode" = "UIBlurUp" }
            HLSLPROGRAM
            #pragma vertex BakeVertex
            #pragma fragment UpFragment

            half4 UpFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 d = _MainTex_TexelSize.xy;
                half3 sum = ReadSource(uv + d * float2(-2,  0));
                sum += ReadSource(uv + d * float2( 0,  2));
                sum += ReadSource(uv + d * float2( 2,  0));
                sum += ReadSource(uv + d * float2( 0, -2));
                sum += ReadSource(uv + d * float2(-1,  1)) * 2;
                sum += ReadSource(uv + d * float2( 1,  1)) * 2;
                sum += ReadSource(uv + d * float2( 1, -1)) * 2;
                sum += ReadSource(uv + d * float2(-1, -1)) * 2;
                half3 color = sum / 12.0;
                if (_BlurSaturation < 1.0)
                {
                    half luminance = dot(color, half3(0.2126, 0.7152, 0.0722));
                    color = lerp(luminance.xxx, color, _BlurSaturation);
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
