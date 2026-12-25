// 重印：把一张版画按明暗换成四档新墨，只留下一种颜色不动。配色在 Inks.cs
Shader "Crucible/Reprint"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Ink0, _Ink1, _Ink2, _Ink3, _Keep; // 墨色都是 sRGB 原值；_Keep = 色相中心、半宽、力度

            float3 ToSrgb(float3 c) { return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(max(c, 1e-6), 1.0 / 2.4) - 0.055; }
            float3 ToLin(float3 c) { return c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4); }

            float4 frag (v2f_img i) : SV_Target
            {
                float4 s = tex2D(_MainTex, i.uv);
                #ifdef UNITY_COLORSPACE_GAMMA
                float3 c = s.rgb;
                #else
                float3 c = ToSrgb(s.rgb);
                #endif
                float l = dot(c, float3(0.30, 0.55, 0.15));
                float3 q = lerp(_Ink0.rgb, _Ink1.rgb, saturate((l - 0.02) / 0.24));
                q = lerp(q, _Ink2.rgb, saturate((l - 0.26) / 0.34));
                q = lerp(q, _Ink3.rgb, saturate((l - 0.60) / 0.33));

                float hi = max(c.r, max(c.g, c.b)), d = hi - min(c.r, min(c.g, c.b)), h = 0;
                if (d > 1e-4) h = hi == c.r ? (c.g - c.b) / d : hi == c.g ? 2 + (c.b - c.r) / d : 4 + (c.r - c.g) / d;
                float off = abs(frac((h * 60 - _Keep.x) / 360 + 0.5) * 360 - 180), sat = hi > 1e-4 ? d / hi : 0;
                float keep = saturate((_Keep.y - off) / 6 + 0.5) * saturate((sat - 0.42) / 0.16) * _Keep.z;
                q = lerp(q, c, keep);
                #ifndef UNITY_COLORSPACE_GAMMA
                q = ToLin(q);
                #endif
                return float4(q, s.a);
            }
            ENDCG
        }
    }
}
