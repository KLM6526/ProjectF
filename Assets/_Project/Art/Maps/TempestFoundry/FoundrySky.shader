Shader "ProjectF/Foundry sky"
{
    Properties { _Panorama ("Painted sky", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Panorama;
            struct Varyings { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                // Mirrored hemispheres meet at the same painted edge. The clouds stay
                // still relative to the canyon when the camera moves around the arena.
                float u = 1 - abs(frac(atan2(d.x,d.z) / 6.2831853 + .16) * 2 - 1);
                float v = clamp(.30 + asin(clamp(d.y,-1,1)) * .64, .01, .995);
                return tex2D(_Panorama,float2(u,v));
            }
            ENDCG
        }
    }
}
