Shader "ProjectF/Threefold painted flux"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _Source("Source blend",Float)=5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dest("Destination blend",Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Tags {"LightMode"="SRPDefaultUnlit"}
            Cull Off ZWrite Off ZTest LEqual
            Blend [_Source] [_Dest]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct In {float3 p:POSITION; float4 pigment:COLOR;};
            struct Out {float4 p:SV_POSITION; half4 pigment:COLOR;};
            Out vert(In v){Out o;o.p=TransformObjectToHClip(v.p);o.pigment=v.pigment;return o;}
            half4 frag(Out i):SV_Target{return i.pigment;}
            ENDHLSL
        }
    }
}
