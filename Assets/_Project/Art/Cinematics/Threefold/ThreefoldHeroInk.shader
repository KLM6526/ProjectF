Shader "Hidden/ProjectF/Foundry hero cel"
{
    Properties { _BaseMap("Illustration",2D)="white"{} }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct In {float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
            struct Screen {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 world:TEXCOORD1;float2 uv:TEXCOORD2;};
            Screen vert(In v)
            {
                Screen o;o.world=TransformObjectToWorld(v.p);o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n);o.uv=v.uv;return o;
            }
            half4 frag(Screen i):SV_Target
            {
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.world);
                float fac=dot(n,normalize(float3(-.52,.69,.61)));
                float lit=smoothstep(-.13,-.085,fac),top=smoothstep(.63,.67,fac);
                float edge=1-saturate(dot(n,v));
                half3 tone=lerp(half3(.52,.55,.81),half3(1.10,1.01,.94),lit);
                half3 color=base*tone*(.92+.15*top);
                float hot=smoothstep(.79,.87,edge)*smoothstep(.20,.36,dot(n,normalize(float3(.75,.15,-.61))));
                float cool=smoothstep(.83,.91,edge)*smoothstep(.25,.49,dot(n,normalize(float3(-.75,.24,.51))));
                color=lerp(color,color*.44+half3(.83,.28,.077),hot*.81);
                color=lerp(color,color*.45+half3(.22,.42,.68),cool*.67);
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
