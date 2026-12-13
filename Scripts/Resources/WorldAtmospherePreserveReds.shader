Shader "Hidden/SilentHill/AtmospherePreserveReds"
{
    Properties
    {
        _MainTex ("Graded world", 2D) = "white" {}
        _OriginalWorld ("Original world", 2D) = "white" {}
    }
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
            sampler2D _OriginalWorld;
            float4 _MainTex_TexelSize;
            float4 _OriginalWorld_TexelSize;
            float4 _RedSettings; // saturation factor, hue half-width in degrees, min saturation, strength
            float4 _RedLighting; // exposure and vignette for the dark-red visibility floor
            static const float3 Luma = float3(.2126, .7152, .0722);

            float4 frag(v2f_img i) : SV_Target
            {
                float4 graded = tex2D(_MainTex, i.uv);
                float2 originalUV = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y * _OriginalWorld_TexelSize.y < 0)
                    originalUV.y = 1 - originalUV.y;
                #endif
                float3 original = saturate(tex2D(_OriginalWorld, originalUV).rgb);

                // Detect hue and saturation in display RGB; an orange/sepia
                // background should not become more colorful just because red
                // is its largest channel. Use the ungraded image as the mask.
                float3 display = original;
                #ifndef UNITY_COLORSPACE_GAMMA
                display = LinearToGammaSpace(original);
                #endif
                float maximum = max(display.r, max(display.g, display.b));
                float minimum = min(display.r, min(display.g, display.b));
                float chroma = maximum - minimum;
                if (display.r < maximum || maximum < .02 || chroma < .001)
                    return graded;
                float sat = chroma / max(maximum, .001);
                float hue = abs(60 * (display.g - display.b) / max(chroma, .001));
                float hueMask = 1 - smoothstep(_RedSettings.y * .65, _RedSettings.y, hue);
                float satMask = smoothstep(_RedSettings.z, min(1.001, _RedSettings.z + .12), sat);
                float mask = hueMask * satMask * _RedSettings.w;
                if (mask <= 0) return graded;

                // Restore original red chroma at the *graded* luminance, so
                // vignette, exposure, contrast and luminance grain still apply.
                float originalLuma = dot(original, Luma);
                float gradedLuma = dot(graded.rgb, Luma);
                // Bleak can crush the original very dark red mark to black,
                // especially in a linear-color project. Keep a small floor
                // proportional to its original brightness and world lighting.
                float vignette = 1 - smoothstep(.15, .72, length(i.uv - .5)) * _RedLighting.y;
                gradedLuma = max(gradedLuma, originalLuma * .85 * exp2(_RedLighting.x) * vignette);
                float3 red = max(0, originalLuma + (original - originalLuma) * _RedSettings.x);
                red *= max(0, gradedLuma) / max(.001, dot(red, Luma));
                // Compress the restored chroma towards neutral if needed to
                // keep highlights in gamut without clipping individual channels.
                float peak = max(red.r, max(red.g, red.b));
                float gray = saturate(gradedLuma);
                if (peak > 1) red = lerp(gray.xxx, red, saturate((1 - gray) / max(.001, peak - gray)));
                return float4(lerp(graded.rgb, saturate(red), saturate(mask)), graded.a);
            }
            ENDCG
        }
    }
}
