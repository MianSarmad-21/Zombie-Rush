// Searchlight shaft for the Zombie Rush guard towers (URP): an additive open cone (Blender/build_perimeter_props.py
// ZR_SearchlightBeam, uv.y = 0 at the lamp, 1 at the far end). Bright at the lamp, fading out along its length, soft
// at the silhouette edges (view angle), with a slow drifting haze, and faded out close to the camera. Cheap: no lighting, no depth write.
Shader "ZombieRush/LightBeam"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.92, 0.8, 1)
        _Intensity ("Intensity", Float) = 0.6
        _LengthFade ("Fade Along Length (power)", Float) = 1.6
        _EdgeSoftness ("Edge Softness (power)", Float) = 2.0
        _Haze ("Haze Amount", Range(0, 1)) = 0.35
        _HazeScale ("Haze Scale", Float) = 6
        _HazeSpeed ("Haze Speed", Float) = 0.15
        _NearFade ("Fade Out Within (m)", Float) = 14
        _NearSoft ("Near Fade Softness (m)", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LightBeam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _LengthFade;
                half _EdgeSoftness;
                half _Haze;
                float _HazeScale;
                float _HazeSpeed;
                float _NearFade;
                float _NearSoft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; float camDist : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                o.camDist = length(o.viewWS);
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float along = saturate(1 - i.uv.y);
                float lengthFade = pow(along, _LengthFade) * smoothstep(0, 0.04, i.uv.y);
                float facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float edge = pow(facing, _EdgeSoftness);
                float haze = noise(float2(i.uv.x * _HazeScale, i.uv.y * _HazeScale * 0.5 - _Time.y * _HazeSpeed));
                float near = saturate((i.camDist - _NearFade) / max(0.01, _NearSoft));   // no white smear when a shaft sweeps past the camera
                float a = lengthFade * edge * lerp(1, haze * 1.6, _Haze) * _Intensity * near;
                return half4(_Color.rgb * a, 1);
            }
            ENDHLSL
        }
    }
}
