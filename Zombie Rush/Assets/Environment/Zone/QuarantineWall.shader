// The fight zone's edge: a tall quarantine energy curtain. A hot base line and a hazard-striped band at the ground,
// a translucent sheet that thins out toward the top, a hexagon grid drifting slowly up it, faint energy streaks
// rising, and a band of QUARANTINE ZONE warning text running round the ring (readable from both sides). Warms to the
// danger colour as the player nears it (_Proximity), flashes gold when the zone grows (_Flash), fades in (_Fade):
// ZoneBoundaryFX drives those three. The wall mesh's UVs are metres: x round the ring, y up the wall.
Shader "ZombieRush/QuarantineWall"
{
    Properties
    {
        [HDR] _Color ("Zone Colour", Color) = (1.0, 0.32, 0.08, 1)
        [HDR] _DangerColor ("Danger Colour (player near)", Color) = (1.0, 0.06, 0.03, 1)
        [HDR] _FlashColor ("Expand Flash Colour", Color) = (1.0, 0.85, 0.35, 1)
        _Intensity ("Intensity", Range(0, 6)) = 1.4
        _WallHeight ("Wall Height (m)", Float) = 30
        _StripeHeight ("Hazard Stripe Height (m)", Float) = 1.4
        _ScrollSpeed ("Stripe Scroll Speed", Float) = 0.35
        _Sheen ("Curtain Strength", Range(0, 1)) = 0.2
        _HexSize ("Hexagon Size (m)", Float) = 2.6
        _HexLine ("Hexagon Line Width (share of a cell)", Range(0.01, 0.2)) = 0.06
        _HexRise ("Hexagon Rise Speed (m/s)", Float) = 0.35
        _HexStrength ("Hexagon Strength", Range(0, 2)) = 0.6
        _StreakStrength ("Rising Streaks Strength", Range(0, 2)) = 0.5
        _TextTex ("Warning Text (white on clear)", 2D) = "black" {}
        _TextY ("Text Band Bottom (m)", Float) = 2.6
        _TextHeight ("Text Band Height (m)", Float) = 1.6
        _TextLength ("Text Strip Length (m)", Float) = 26
        _TextSpeed ("Text Scroll (m/s)", Float) = 0.6
        _TextStrength ("Text Strength", Range(0, 3)) = 1.3
        _FogKeep ("Keeps This Much Of Itself Through Fog", Range(0, 1)) = 0.55
        _Proximity ("Proximity", Range(0, 1)) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _Fade ("Fade", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "QuarantineWall"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TextTex); SAMPLER(sampler_TextTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _DangerColor, _FlashColor;
                half _Intensity;
                float _WallHeight, _StripeHeight, _ScrollSpeed, _Sheen;
                float _HexSize, _HexLine, _HexRise, _HexStrength, _StreakStrength;
                float4 _TextTex_ST;
                float _TextY, _TextHeight, _TextLength, _TextSpeed, _TextStrength, _FogKeep;
                half _Proximity, _Flash, _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Band(float x, float width)
            {
                float f = frac(x);
                float aa = max(fwidth(x), 1e-4) * 1.5;
                return smoothstep(0.0, aa, f) * (1.0 - smoothstep(width, width + aa, f));
            }

            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            // distance to the nearest hexagon edge, in cell units (0 on an edge, 0.5 at the centre)
            float HexEdge(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 c = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - c.xy * s, p - (c.zw + 0.5) * s);
                float2 q = dot(h.xy, h.xy) < dot(h.zw, h.zw) ? h.xy : h.zw;
                q = abs(q);
                return 0.5 - max(dot(q, s * 0.5), q.x);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float t = _Time.y;
                float u = i.uv.x;
                float y = max(i.uv.y, 0.0);
                float h = saturate(y / _WallHeight);
                float fade = pow(1.0 - h, 1.6);

                float baseLine = exp(-y * 4.0) * 1.6;
                float stripes = Band((u + y) * 0.45 - t * _ScrollSpeed, 0.5) * (1.0 - smoothstep(_StripeHeight * 0.7, _StripeHeight, y)) * 0.7;
                float sheen = _Sheen * fade;

                float2 hp = float2(u, y - t * _HexRise) / _HexSize;
                float edge = HexEdge(hp);
                float aa = max(fwidth(edge), 1e-4);
                float hex = (1.0 - smoothstep(_HexLine - aa, _HexLine + aa, edge)) * _HexStrength * fade * smoothstep(_StripeHeight, _StripeHeight + 1.0, y);

                float col = floor(u / 1.7);
                float streak = exp(-pow((frac(y / (_WallHeight * 0.6) - t * (0.12 + 0.1 * Hash(col)) + Hash(col + 3.0)) - 0.5) * 9.0, 2.0));
                streak *= Band(u / 1.7, 0.12) * _StreakStrength * fade;

                // the warning text: one strip every _TextLength metres, read the right way round from either side
                float text = 0.0;
                float ty = (y - _TextY) / _TextHeight;
                if (ty > 0.0 && ty < 1.0)
                {
                    float tu = (front ? u : -u) / _TextLength - t * _TextSpeed / _TextLength;
                    text = SAMPLE_TEXTURE2D(_TextTex, sampler_TextTex, float2(tu, ty)).a * _TextStrength;
                    float rule = Band(ty * 1.0, 0.04) + Band(ty * 1.0 + 0.04, 0.04);   // thin rules above and below
                    text += rule * 0.35;
                }

                float flicker = 0.94 + 0.06 * sin(t * 19.0 + u * 1.3);
                float alpha = (baseLine + stripes + sheen + hex + streak + text) * flicker;

                half3 tint = lerp(_Color.rgb, _DangerColor.rgb, _Proximity);
                tint = lerp(tint, _FlashColor.rgb, _Flash);
                float pulse = 1.0 + _Proximity * (0.7 + 0.4 * sin(t * 8.0)) + _Flash * 1.5;

                half3 c = tint * _Intensity * pulse * alpha * _Fade;
                // keep part of itself through the fog: the edge must read from across the city
                float fogF = i.fogFactor * (1.0 - _FogKeep);   // URP's fog factor grows with distance: shrink it
                c = MixFogColor(c, half3(0, 0, 0), fogF);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
