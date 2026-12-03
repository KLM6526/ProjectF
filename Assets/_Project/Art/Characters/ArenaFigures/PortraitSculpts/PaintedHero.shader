Shader "ProjectF/Painted Hero"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted albedo", 2D) = "white" {}
        _SashMap("Team cloth mask", 2D) = "black" {}
        _SurfaceMap("Occlusion, roughness, metal", 2D) = "white" {}
        _GearMap("Equipment pigment", 2D) = "white" {}
        _GearSurface("Equipment surface", 2D) = "white" {}
        [Normal] _BumpMap("Fur, feather and cloth relief", 2D) = "bump" {}
        [Normal] _GearNormal("Equipment relief", 2D) = "bump" {}
        _BumpScale("Surface relief", Range(0,1.5)) = 1
        [HideInInspector] _HasSurface("Authored surface", Float) = 0
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _DyeColor("Opposing team sash", Color) = (.86,.30,.20,1)
        _DyeAmount("Apply opposing team sash", Range(0,1)) = 0
        [HideInInspector] _Cutoff("Cutoff",Float)=0.5
        [HideInInspector] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Painted coat"
            Tags {"LightMode"="UniversalForward"}
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _HERO_REGALIA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            TEXTURE2D(_SashMap);
            TEXTURE2D(_SurfaceMap);
            TEXTURE2D(_GearMap);
            TEXTURE2D(_GearSurface);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_GearNormal);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _DyeColor;
                half _DyeAmount;
                half _HasSurface;
                half _BumpScale;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 region : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 shadow : TEXCOORD2;
                half fog : TEXCOORD3;
                float3 world : TEXCOORD4;
                half equipment : TEXCOORD5;
                half4 tangentWS : TEXCOORD7;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3 fill : TEXCOORD6;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p=GetVertexPositionInputs(input.positionOS);
                output.positionCS=p.positionCS;
                output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS=half4(TransformObjectToWorldDir(input.tangentOS.xyz),input.tangentOS.w*GetOddNegativeScale());
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                output.fill=VertexLighting(p.positionWS,output.normalWS);
                #endif
                output.shadow=GetShadowCoord(p);
                output.world=p.positionWS;
                output.equipment=input.region.x;
                output.fog=ComputeFogFactor(p.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv);
                half3 value=paint.rgb;
                half3 dyed=_DyeColor.rgb*(Luminance(value)/max(.045h,Luminance(_DyeColor.rgb)));
                half mask=SAMPLE_TEXTURE2D(_SashMap,sampler_BaseMap,input.uv).r;
                value=lerp(value,dyed,mask*_DyeAmount);
                half3 surface=lerp(half3(1,.82,0),SAMPLE_TEXTURE2D(_SurfaceMap,sampler_BaseMap,input.uv).rgb,_HasSurface);
                half4 relief=SAMPLE_TEXTURE2D(_BumpMap,sampler_BaseMap,input.uv);
                #if defined(_HERO_REGALIA)
                if(input.equipment>.5h)
                {
                    value=SAMPLE_TEXTURE2D(_GearMap,sampler_BaseMap,input.uv).rgb;
                    surface=SAMPLE_TEXTURE2D(_GearSurface,sampler_BaseMap,input.uv).rgb;
                    relief=SAMPLE_TEXTURE2D(_GearNormal,sampler_BaseMap,input.uv);
                }
                #endif
                Light sun=GetMainLight(input.shadow);
                half3 smoothN=normalize(input.normalWS);
                half3 t=SafeNormalize(input.tangentWS.xyz-smoothN*dot(input.tangentWS.xyz,smoothN));
                half3 b=cross(smoothN,t)*input.tangentWS.w;
                half3 localN=UnpackNormalScale(relief,_BumpScale);
                half3 n=normalize(t*localN.x+b*localN.y+smoothN*localN.z);
                half3 view=GetWorldSpaceNormalizeViewDir(input.world);
                half facing=dot(n,sun.direction);
                half direct=smoothstep(-.32h,.56h,facing)*sun.shadowAttenuation;
                half3 tint=lerp(half3(.64,.70,.82),half3(1.12,1.075,1.005),direct);
                half3 color=value*_BaseColor.rgb*tint*lerp(.78h,1.h,surface.r);
                half reliefLight=clamp(facing-dot(smoothN,sun.direction),-.35h,.35h);
                color*=1+.52h*reliefLight*sun.shadowAttenuation;
                half rough=clamp(surface.g,.13h,1.h),metal=saturate(surface.b);
                half shine=pow(saturate(dot(n,SafeNormalize(sun.direction+view))),lerp(110.h,5.h,rough*rough));
                half3 specTint=lerp(half3(.19,.19,.20),lerp(value,half3(1,.91,.77),.32h),metal);
                color+=specTint*sun.color*shine*(1-rough*.76h)*lerp(.12h,1.h,metal)*direct;
                half edge=pow(1-saturate(dot(smoothN,view)),3.h);
                color*=1-.16h*edge*(1-metal);
                color+=value*half3(.10,.13,.16)*edge*metal*direct;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=input.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,input.world);
                    half diffuse=saturate(dot(n,lamp.direction));
                    half glint=pow(saturate(dot(n,SafeNormalize(lamp.direction+view))),lerp(110.h,5.h,rough*rough));
                    half3 illumination=min(lamp.color*lamp.distanceAttenuation,4.h);
                    color+=illumination*diffuse*(value*.28h+specTint*glint*(1-rough*.76h)*lerp(.12h,1.h,metal));
                LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                color+=value*.28h*input.fill;
                #endif
                return half4(MixFog(color,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
