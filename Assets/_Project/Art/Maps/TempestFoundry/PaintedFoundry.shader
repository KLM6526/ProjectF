Shader "ProjectF/Foundry painted surfaces"
{
    Properties
    {
        _BaseMap("Brush plate",2D)="gray"{}
        [NoScaleOffset] _MineralWash("Landscape mineral deposits",2D)="gray"{}
        _BaseColor("Body pigment",Color)=(.45,.55,.6,1)
        _CoolInk("Shadow pigment",Color)=(.12,.2,.3,1)
        _DryInk("Edge pigment",Color)=(.77,.78,.69,1)
        _PaintKind("Surface family",Float)=0
        _Lustre("Polished edge",Range(0,1))=.2
        _Glow("Glow",Range(0,1))=0
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _ZWrite("Depth write",Float)=1
        [HideInInspector] _AlphaToMask("Alpha coverage",Float)=0
        [HideInInspector] _Cutoff("Cutoff",Float)=.5
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "Painted forward"
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MineralWash); SAMPLER(sampler_MineralWash);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _CoolInk, _DryInk;
                half _PaintKind, _Lustre, _Glow;
            CBUFFER_END
            struct Input {float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0;};
            struct Output
            {
                float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2; half fog:TEXCOORD3;
            };
            Output vert(Input v)
            {
                Output o;
                VertexPositionInputs p=GetVertexPositionInputs(v.pos.xyz);
                o.clip=p.positionCS; o.world=p.positionWS; o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap); o.fog=ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal),view=GetWorldSpaceNormalizeViewDir(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(i.world);
                #endif
                Light sun=GetMainLight(shadowCoord,i.world,half4(1,1,1,1));
                half3 brush=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half wash=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*.247+float2(.251,.463)).r;
                bool stone=(_PaintKind<1.5 || _PaintKind>4.5);
                // Use the plate for joints and the fine chisel marks. Moving the broad
                // colour out of the tile suppresses the checkered floor at distance.
                if(stone) wash=lerp(.5,wash,.35);
                if(_PaintKind<.5 || _PaintKind>4.5)
                {
                    float3 eyeOffset=_WorldSpaceCameraPos-i.world;
                    half distanceFade=smoothstep(625,8100,dot(eyeOffset,eyeOffset));
                    brush.r=lerp(brush.r,.5,.56*distanceFade);
                }
                half ndl=dot(n,sun.direction);
                half direct=smoothstep(-.32,.66,ndl)*lerp(.20,1.0,sun.shadowAttenuation);
                half pigment=saturate(.20+direct*.57+(brush.r-.50)*.75+(wash-.50)*.42);
                half3 color=lerp(_CoolInk.rgb,_BaseColor.rgb,pigment);
                half edge=smoothstep(.22,.85,ndl)*.20+max(brush.r-.47,0)*.35;
                color=lerp(color,_DryInk.rgb,saturate(edge*direct+brush.b*(.22+.32*direct)));
                color=lerp(color,_CoolInk.rgb*.69,brush.g*.83);
                if(stone)
                {
                    float2 plan=i.world.xz+float2(.31,.57)*i.world.y;
                    half3 deposit=SAMPLE_TEXTURE2D(_MineralWash,sampler_MineralWash,plan/248.0+.5).rgb;
                    color*=deposit*2;
                }
                if(_PaintKind<.5 && n.y>.75)
                {
                    // In the plan of the city the two broad glazed avenues
                    // peel away from the central road and meet the relay courts.
                    float2 q=abs(i.world.xz);
                    float t=1-smoothstep(11,100,q.y);
                    float avenue=abs(q.x-lerp(8,58,t));
                    float fork=1-smoothstep(5.0,6.4,avenue);
                    float trim=(1-smoothstep(.11,.29,abs(avenue-6.3)))*.25;
                    float plaza=length(i.world.xz-float2(101,0));
                    float court=1-smoothstep(30.5,35,plaza);
                    float crest=length(float2(q.x*.86,(q.y-106)*1.1));
                    float compass=(1-smoothstep(.13,.38,abs(crest-16)))+
                        (1-smoothstep(.14,.32,abs(crest-19)))*.55;
                    half3 turquoise=lerp(color,color*half3(.69,1.14,1.16),fork*.66);
                    half west=smoothstep(41,99,-i.world.x);
                    turquoise=lerp(turquoise,turquoise*half3(1.35,1.01,.70),west*.81);
                    float batteryCourt=length(i.world.xz-float2(-56,0));
                    float batteryEdge=1-smoothstep(.17,.45,abs(batteryCourt-31.8));
                    color=lerp(turquoise,color*half3(1.37,.88,.82),court*.86);
                    color=lerp(color,_DryInk.rgb,.19*batteryEdge);
                    color=lerp(color,_DryInk.rgb,saturate(trim+compass*.21));
                }
                if(_PaintKind>2.5 && _PaintKind<3.5)
                {
                    float wave=.5+.5*sin(i.world.x*.082+i.world.z*.14+wash*10);
                    color=lerp(color,_DryInk.rgb,pow(wave,7)*(.12+.17*brush.r));
                }
                if(_PaintKind>3.5 && _PaintKind<4.5)
                {
                    // A split-wing crest is embroidered into the signal silk.
                    float2 p=i.uv/_BaseMap_ST.xy;
                    float2 q=(p-float2(.255,.455))*float2(1.8,1.0);
                    float ring=1-smoothstep(.016,.032,abs(length(q)-.17));
                    ring*=smoothstep(-.06,.07,q.y+q.x*.65);
                    float plume=abs(p.y-(.51-.29*sin(saturate((p.x-.27)*1.85)*2.5)));
                    float taper=saturate((.76-p.x)*4.5);
                    float wing=(1-smoothstep(.011,.052*taper+.016,plume))*smoothstep(.25,.32,p.x)*step(p.x,.76);
                    float shortWing=(1-smoothstep(.01,.033,abs(p.y-(.65-(p.x-.30)*.61))))*
                        smoothstep(.25,.32,p.x)*(1-smoothstep(.51,.59,p.x));
                    float braid=1-smoothstep(.01,.028,min(abs(p.y-.075),abs(p.y-.92)));
                    color=lerp(color,_DryInk.rgb,saturate(max(max(wing,shortWing),ring)*(.81+.1*brush.r)+braid*.67));
                }
                if(_PaintKind>4.5 && abs(i.world.x)<12.0 && abs(i.world.z)>40.0 && n.y>.75)
                {
                    // Repeating pieces of cool glazed ceramic, cut in a
                    // mirrored wind-plume pattern down each processional road.
                    float x=abs(i.world.x),y=frac((abs(i.world.z)-44)/17);
                    float bend=sin(y*3.141593);
                    float vane=x-(.48+5.4*bend*bend);
                    float join=1-smoothstep(.05,.13,abs(vane));
                    float spine=1-smoothstep(.07,.23,x);
                    float border=1-smoothstep(.08,.20,min(abs(x-8.7),abs(x-9.35)));
                    color=lerp(color,color*half3(.66,1.05,1.14),smoothstep(-.18,.24,vane)*.57);
                    color=lerp(color,_DryInk.rgb,saturate((join*.43+spine*.22+border*.45)*(.85+.23*brush.r)));
                }
                half rim=pow(saturate(1-dot(n,view)),3);
                half sheen=pow(saturate(dot(n,normalize(sun.direction+view))),11)*direct+rim*.37;
                color=lerp(color,_DryInk.rgb,saturate(sheen*_Lustre*.63));
                color+=_BaseColor.rgb*_Glow*.54;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
