Shader "ProjectF/Cinema/Midnight foundry"
{
    Properties
    {
        _Backdrop ("Painted horizon", 2D) = "white" {}
        _Mode ("Stone / iron / fire / horizon", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Midnight"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Backdrop); SAMPLER(sampler_Backdrop);
            CBUFFER_START(UnityPerMaterial)
                float4 _Origin, _Wolf, _Fox, _Owl;
                float _Mode;
            CBUFFER_END
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Vary { float4 vertex:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; float3 norm:TEXCOORD2; float4 color:COLOR; };
            Vary vert(Input v)
            {
                Vary o;
                o.ws=TransformObjectToWorld(v.vertex.xyz); o.vertex=TransformWorldToHClip(o.ws);
                o.norm=TransformObjectToWorldNormal(v.normal); o.uv=v.uv; o.color=v.color;
                return o;
            }
            float hash21(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float noise21(float2 p)
            {
                float2 a=floor(p), b=frac(p);
                b=b*b*(3-2*b);
                return lerp(lerp(hash21(a),hash21(a+float2(1,0)),b.x),
                            lerp(hash21(a+float2(0,1)),hash21(a+1),b.x),b.y);
            }
            float3 paintToOutput(float3 rgb)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                return rgb;
                #else
                return SRGBToLinear(max(rgb,0));
                #endif
            }
            float contactShadow(float3 ws,float4 joint)
            {
                float elevation=max(0,joint.y-_Origin.y);
                float2 p=(ws.xz-joint.xz-float2(.11,.06)*elevation)/
                         (float2(.59,.38)*(1+elevation*.27));
                return exp2(-1.7*dot(p,p))*exp2(-elevation*.72);
            }
            half4 frag(Vary i):SV_Target
            {
                if(_Mode>2.5)
                {
                    float u=1-abs(frac(i.uv.x*.5)*2-1);
                    half3 sky=SAMPLE_TEXTURE2D(_Backdrop,sampler_Backdrop,clamp(float2(u,i.uv.y),.001,.999)).rgb;
                    float overhead=smoothstep(.96,1.37,i.uv.y);
                    sky=lerp(sky,paintToOutput(float3(.087,.079,.146)),overhead);
                    return half4(sky*.89,1);
                }
                float3 local=i.ws-_Origin.xyz;
                float2 g=local.xz;
                float broad=noise21(g*.28);
                if(_Mode>1.5)
                {
                    float flick=noise21(g*3.8+local.y*.52);
                    return half4(paintToOutput(i.color.rgb)*lerp(.72,1.24,broad*.6+flick*.4),1);
                }
                float3 pigment=i.color.rgb;
                if(_Mode<.5)
                {
                    float2 brush=float2(g.x*.61+g.y*.42,g.y*7.6-g.x*3.0);
                    float grain=noise21(brush)+.40*noise21(brush*2.57);
                    float stratum=noise21(g*.85+noise21(g*.23)*2);
                    float hair=abs(noise21(g*1.4+stratum*2.3)-.51);
                    float ink=(1-smoothstep(.005,.035+min(.04,fwidth(hair)),hair))*smoothstep(.52,.78,broad);
                    pigment*=.79+.21*broad+.19*stratum+.105*grain-.26*ink;
                    float warm=smoothstep(.49,.83,broad)*(.45+.55*grain);
                    pigment+=float3(.054,.017,.008)*warm;
                    float2 warden=(g-float2(0,1.7))/float2(5.1,3.8);
                    float occlusion=exp2(-1.5*dot(warden,warden))*.30;
                    occlusion+=.48*max(contactShadow(i.ws,_Wolf),max(contactShadow(i.ws,_Fox),contactShadow(i.ws,_Owl)));
                    pigment*=1-saturate(occlusion);
                    Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                    pigment*=lerp(.75,1,sun.shadowAttenuation);
                }
                else
                {
                    float brush=noise21(float2(g.x*.85+g.y*1.7,local.y*12+g.x*2.7));
                    pigment*=.83+.20*brush+.10*saturate(dot(normalize(i.norm),float3(-.55,.68,-.48)));
                }
                // Bring the far masonry into the purple smoke in the painted horizon.
                float distanceFade=smoothstep(29,82,length(g-float2(0,8)));
                pigment=lerp(pigment,float3(.186,.148,.20),distanceFade*.46);
                return half4(paintToOutput(pigment),1);
            }
            ENDHLSL
        }
    }
}
