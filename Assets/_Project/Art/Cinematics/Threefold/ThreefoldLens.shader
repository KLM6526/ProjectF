Shader "Hidden/ProjectF/Threefold lens"
{
    Properties { _MainTex("Scene", 2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment grade
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Accent;
            float _Rush, _Contact, _Night, _FilmTime;
            float luminance(float3 c){return dot(c,float3(.2126,.7152,.0722));}
            float4 grade(v2f_img i):SV_Target
            {
                float2 uv=i.uv;
                float2 d=abs(_MainTex_TexelSize.xy)*1.35;
                float3 scene=tex2D(_MainTex,uv).rgb;
                float l=luminance(scene);
                float gx=luminance(tex2D(_MainTex,uv+float2(d.x,0)).rgb)-luminance(tex2D(_MainTex,uv-float2(d.x,0)).rgb);
                float gy=luminance(tex2D(_MainTex,uv+float2(0,d.y)).rgb)-luminance(tex2D(_MainTex,uv-float2(0,d.y)).rgb);
                float edge=smoothstep(.028,.19,abs(gx)+abs(gy));
                float2 radial=(uv-float2(.51,.51))*float2(1.6,1);
                float radius=length(radial);
                float surround=smoothstep(.26,1.0,radius);
                float ink=edge*(1-smoothstep(.48,.86,l));
                float3 c=lerp(scene,scene*.29+float3(.005,.004,.013),.63*ink);
                float perceptual=sqrt(max(.001,l));
                float bands=perceptual*8;
                float cel=(floor(bands)+smoothstep(.31,.73,frac(bands)))/8;
                c*=lerp(1,clamp(cel*cel/max(.002,l),.72,1.28),.32);
                c*=lerp(float3(.98,1.01,1.04),float3(1.07,1.015,.96),smoothstep(.06,.64,l));
                c*=1-surround*(.13+_Night*.14);
                c=lerp(c,c*float3(.74,.83,1.08),_Night*.50);
                float angle=atan2(radial.y,radial.x);
                float w=angle*38.0+.31*sin(angle*17.0)+.18*sin(angle*67.0);
                float strokes=pow(saturate(.5+.5*cos(w*2.0)),16.0)*(.36+.64*pow(saturate(.5+.5*cos(w*5.0)),4.0));
                float extent=.33+.26*(.5+.5*sin(angle*19+floor(_FilmTime*12)*.71));
                float rays=strokes*smoothstep(extent,extent+.32,radius)*_Rush;
                c=lerp(c,c*.29+_Accent.rgb*.47,rays*.58);
                float3 impact=lerp(float3(.085,.095,.18),lerp(float3(.99,.84,.58),_Accent.rgb,.48),smoothstep(.04,.47,l+.33*edge));
                return float4(lerp(c,impact,_Contact*.72),1);
            }
            ENDCG
        }
    }
}
