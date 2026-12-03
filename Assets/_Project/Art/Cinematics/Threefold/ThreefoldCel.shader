Shader "Hidden/ProjectF/Drawn contact"
{
    Properties { _MainTex("Four keys",2D)="white"{} }
    SubShader { Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;float4 _Framing;float _Strike;
            float4 frag(v2f_img i):SV_Target
            {
                float t=_Framing.z, facing=_Framing.w;
                float2 screen=i.uv-.5;
                // Near metal crosses faster than the face and distant furnace.
                float lower=1-smoothstep(-.48,.62,screen.y);
                float2 uv=screen*(.935-.047*t-.015*_Strike)+.5;
                uv.x+=(t-.5)*(.021+.023*lower)*facing;
                uv.y+=(t-.5)*.014+sin(t*3.14159)*.010*screen.x*facing;
                uv=clamp(uv,.012,.988);
                float3 color=tex2D(_MainTex,(_Framing.xy+uv)*.5).rgb;
                return float4(color*(1+.04*_Strike),1);
            }
        ENDCG }
    }
}
