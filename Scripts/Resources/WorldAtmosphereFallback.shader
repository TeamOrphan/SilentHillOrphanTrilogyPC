Shader "Hidden/SilentHill/AtmosphereFallback"
{
    Properties { _MainTex ("World", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Grade; // temperature, tint, saturation, contrast
            float4 _Effects; // exposure, vignette, grain, bloom
            float _Aberration, _NoiseTime;
            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898,78.233))) * 43758.5453); }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 d = i.uv - .5;
                float2 shift = d * dot(d,d) * _Aberration * .025;
                float3 c = tex2D(_MainTex, i.uv).rgb;
                c.r = tex2D(_MainTex, saturate(i.uv + shift)).r;
                c.b = tex2D(_MainTex, saturate(i.uv - shift)).b;
                float3 b = 0;
                float2 px = abs(_MainTex_TexelSize.xy) * 3;
                b += max(0, tex2D(_MainTex, i.uv + float2(px.x,0)).rgb - .65);
                b += max(0, tex2D(_MainTex, i.uv - float2(px.x,0)).rgb - .65);
                b += max(0, tex2D(_MainTex, i.uv + float2(0,px.y)).rgb - .65);
                b += max(0, tex2D(_MainTex, i.uv - float2(0,px.y)).rgb - .65);
                c += b * _Effects.w * .25;
                c *= exp2(_Effects.x);
                c *= float3(1 + _Grade.x*.30 + _Grade.y*.10, 1 - _Grade.y*.20, 1 - _Grade.x*.30 + _Grade.y*.10);
                float luminance = dot(c,float3(.2126,.7152,.0722));
                c = lerp(float3(luminance,luminance,luminance),c,1+_Grade.z);
                c = (c-.5)*(1+_Grade.w)+.5;
                c *= 1 - smoothstep(.15,.72,length(d))*_Effects.y;
                float noise = hash(floor(i.uv * abs(_MainTex_TexelSize.zw)) + _NoiseTime*float2(13,7))-.5;
                c += noise * _Effects.z * .45;
                return float4(saturate(c),1);
            }
            ENDCG
        }
    }
}
