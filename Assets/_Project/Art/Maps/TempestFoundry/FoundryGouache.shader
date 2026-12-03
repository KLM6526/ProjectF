Shader "ProjectF/Foundry painted garden"
{
    Properties
    {
        _Flow ("Water flow", Range(0,1)) = 0
        [Toggle(_WOVEN_CREST)] _UseCrest ("Woven crest", Float) = 0
        _Crest ("Woven crest design", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Flow;
            float _UseCrest;
        CBUFFER_END
        TEXTURE2D(_Crest);
        SAMPLER(sampler_Crest);
        struct Attributes
        {
            float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        float3 Wind(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.position.xyz);
            float phase = dot(p.xz,float2(.23,.13)) + _Time.y * 1.25;
            p.xz += float2(1,.34) * (.12 * sin(phase) + .045 * sin(2.4*phase)) * v.color.a;
            return p;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _WOVEN_CREST
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1;
                half3 paint : COLOR; float2 uv : TEXCOORD2; half fog : TEXCOORD3;
            };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = Wind(v); o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.paint = v.color.rgb; o.uv = v.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 normal = normalize(i.normal) * IS_FRONT_VFACE(face,1,-1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half key = saturate(dot(normal,sun.direction)*.5+.5) * lerp(.52,1.,sun.shadowAttenuation);
                half3 tone = lerp(half3(.65,.72,.91),half3(1.13,1.04,.88),smoothstep(.22,.91,key));
                half stroke = sin(i.uv.x*83 + sin(i.uv.y*15)*1.8) * .013;
                half3 paint = saturate(i.paint * tone + stroke);
                float moving = i.uv.y * 11 + _Time.y * 1.8 + 3 * sin(i.uv.x * 42);
                half streak = smoothstep(.65,.98,sin(moving)) * smoothstep(.06,.68,sin(i.uv.x*125 + i.uv.y*1.3));
                paint = lerp(paint,half3(.79,.95,.91),_Flow * (.16+.30*streak));
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint = SRGBToLinear(paint);
                #endif
                #ifdef _WOVEN_CREST
                    paint *= SAMPLE_TEXTURE2D(_Crest,sampler_Crest,i.uv).rgb;
                #endif
                return half4(MixFog(paint,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            float4 vertShadow(Attributes v) : SV_POSITION
            { UNITY_SETUP_INSTANCE_ID(v); return TransformWorldToHClip(Wind(v)); }
            half4 fragShadow() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
