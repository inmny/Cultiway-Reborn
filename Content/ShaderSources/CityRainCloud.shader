Shader "Cultiway/CityRainCloud"
{
    Properties
    {
        [HideInInspector] _RainLinearColor ("Linear color", Float) = 0
        [HideInInspector] _RainCloudDensity ("World pixel density", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"
            #include "CityRainFire.cginc"

            struct CloudVertex
            {
                float4 position : POSITION;
                float4 startAxis : TEXCOORD0;
                float4 motion : TEXCOORD1;
                float3 heat : TEXCOORD2;
                float2 mouths : TEXCOORD3;
            };

            struct CloudPixel
            {
                float4 position : SV_POSITION;
                float2 world : TEXCOORD0;
                nointerpolation float4 startAxis : TEXCOORD1;
                nointerpolation float4 motion : TEXCOORD2;
                nointerpolation float3 heat : TEXCOORD3;
                nointerpolation float2 mouths : TEXCOORD4;
            };

            StructuredBuffer<float4> _RainMouths;
            float _RainLinearColor;
            float _RainCloudDensity;

            CloudPixel Vertex(CloudVertex input)
            {
                CloudPixel output;
                output.position = UnityObjectToClipPos(input.position);
                output.world = mul(unity_ObjectToWorld, input.position).xy;
                output.startAxis = input.startAxis;
                output.motion = input.motion;
                output.heat = input.heat;
                output.mouths = input.mouths;
                return output;
            }

            float UnbrokenCloud(float2 world, float2 range)
            {
                float remaining = 1.0;
                for (uint index = (uint)range.x; index < (uint)range.y; index += 2)
                {
                    float4 anchor = _RainMouths[index];
                    float4 state = _RainMouths[index + 1];
                    float2 offset = world - anchor.xy;
                    float reach = 3.05 + state.x * 1.85;
                    if (any(abs(offset) > reach)) continue;
                    float u = dot(offset, anchor.zw);
                    float v = dot(offset, float2(anchor.w, -anchor.z));
                    float grain;
                    float split = MouthSplit(u, v, state.x, state.y, state.z, grain);
                    remaining *= 1.0 - smoothstep(0.025, 0.63, split) * 0.96 *
                        (1.0 - smoothstep(0.17, 0.29, state.y));
                }
                return remaining;
            }

            float4 Fragment(CloudPixel input) : SV_Target
            {
                float2 world = (floor(input.world * _RainCloudDensity) + 0.5) / _RainCloudDensity;
                float2 offset = world - input.startAxis.xy;
                float2 axis = input.startAxis.zw;
                float u = dot(offset, axis);
                float v = dot(offset, float2(axis.y, -axis.x));
                float trailLength = input.motion.x;
                float time = input.motion.y;
                float releaseAge = input.motion.z;
                float along = saturate((u + 4.0) / (trailLength + 8.0));
                float form = smoothstep(0.16 + 0.23 * along, 0.49 + 0.30 * along, time);
                float ends = smoothstep(-5.7, 0.2, u) * (1.0 - smoothstep(trailLength - 0.5, trailLength + 7.4, u));
                clip(form * ends - 0.025);
                float drain = smoothstep(0.23, 0.63, releaseAge - 0.76 * along);
                float presence = form * input.motion.w * (1.0 - 0.83 * drain);
                clip(presence - 0.025);

                float phase = input.heat.z;
                float drift = time * 1.4;
                float roll = FireNoise(float2(u * 0.24 - drift + phase, phase + v * 0.19));
                float folds = FireNoise(float2(u * 0.57 - drift * 0.8, v * 0.68 + phase));
                float across = v - (roll - 0.5) * 1.75 - sin(u * 0.42 - drift) * 0.47;
                float depth = (1.6 + roll * 3.55 + folds * 0.84) * lerp(0.52, 1.0, form) * (1.0 - 0.26 * drain);
                depth *= ends * (across < 0.0 ? 1.12 : 0.75);
                float cover = 1.0 - smoothstep(depth * 0.50, depth + 0.1, abs(across + (folds - 0.5) * 0.86));
                clip(cover - 0.025);

                float ridge = smoothstep(0.29, 0.78, roll * 0.65 + folds * 0.45 - across * 0.059);
                float vein = across + sin(u * 0.64 + phase) * 0.64 + (folds - 0.5) * 1.30;
                float seam = 1.0 - smoothstep(0.22, lerp(0.74, 1.72, roll), abs(vein));
                float pressure = input.heat.x, pause = input.heat.y;
                float firstHeat = pressure * (0.36 - 0.26 * pause) * (1.0 - smoothstep(0.01, 0.36, releaseAge));
                float sweep = releaseAge - 0.18 * along;
                float flash = smoothstep(-0.02, 0.025, sweep) * (1.0 - smoothstep(0.055, 0.17, sweep));
                float breakHeat = flash * smoothstep(0.23, 0.72, folds + 0.20 * roll);
                float heat = seam * (firstHeat * (0.4 + 0.6 * ridge) + breakHeat * 0.92);
                float hotColor = 0.35 + flash * (0.21 + 0.40 * seam * folds);
                float3 dark = lerp(float3(55, 24, 33), float3(135, 47, 37), ridge * (1.0 - 0.31 * drain)) / 255.0;
                float3 color = lerp(dark, HeatColor(hotColor), saturate(heat));
                float darkBeat = lerp(1.0, 0.72, pause * (1.0 - smoothstep(-0.015, 0.09, releaseAge)));
                float alpha = presence * cover * (0.67 + 0.28 * cover) * darkBeat *
                    UnbrokenCloud(world, input.mouths);
                clip(alpha - 0.012);
                if (_RainLinearColor > 0.5)
                    color = GammaToLinearSpace(color);
                return float4(color * alpha, alpha);
            }
            ENDCG
        }
    }
}
