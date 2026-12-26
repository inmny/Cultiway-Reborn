Shader "Cultiway/WorldEffects"
{
    Properties { [HideInInspector] _FormAtlas ("Form atlas", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "DisableBatching" = "True" }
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

            struct Shape
            {
                float4 anchor;
                float4 state;
                float4 paint;
                float4 detail;
            };

            struct EffectPixel
            {
                float4 position : SV_POSITION;
                float2 pixel : TEXCOORD0;
                nointerpolation uint shape : TEXCOORD1;
            };

            StructuredBuffer<Shape> _EffectsShapes;
            StructuredBuffer<float2> _EffectsPoints;
            StructuredBuffer<float4> _EffectsCuts;
            StructuredBuffer<uint> _EffectsPixels;
            Texture2D<float4> _FormAtlas;
            float _EffectsLinearColor;
            float4 _EffectsTint;

            EffectPixel Vertex(float4 position : POSITION, float2 samplePoint : TEXCOORD0, uint vertex : SV_VertexID)
            {
                EffectPixel output;
                output.position = UnityObjectToClipPos(position);
                output.pixel = samplePoint;
                output.shape = vertex / 4u;
                return output;
            }

            float4 Paint(float3 color, float alpha)
            {
                if (_EffectsLinearColor > 0.5) color = GammaToLinearSpace(color);
                alpha *= _EffectsTint.a;
                return float4(color * _EffectsTint.rgb * alpha, alpha);
            }

            float4 Over(float4 bottom, float4 top)
            {
                return top + bottom * (1.0 - top.a);
            }

            float4 PaintStroke(float2 pixel, Shape shape)
            {
                float3 color = shape.paint.rgb;
                if (shape.detail.z > 0.0)
                {
                    float2 world = shape.detail.xy + pixel * float2(1.0, -1.0) / shape.detail.z;
                    float2 forward = shape.state.xy;
                    float age = shape.state.z, detail = shape.state.w;
                    float along = dot(world, forward);
                    float across = dot(world, float2(-forward.y, forward.x));
                    float ripple = sin(world.y * 1.66 + age * 1.2);
                    float curl = sin(along * 4.2 + ripple * 1.1 + sin(across * 1.4) * 1.35 - age * 9.7);
                    float bands = sin(along * 7.86 + across * 2.4 + curl * 0.65 - age * 14.2);
                    float grain = sin(dot(world, float2(13.7, 5.8))) * cos(dot(world, float2(-7.6, 15.2)) + age * 3.4);
                    color = saturate(color + round(12.0 * curl + 11.0 * bands + detail * (10.0 * grain + 7.0 * bands)) / 255.0);
                }
                return Paint(color, shape.paint.a);
            }

            float4 Polygon(float2 pixel, Shape shape)
            {
                uint first = (uint)shape.anchor.x;
                uint count = (uint)shape.anchor.y;
                float2 start = _EffectsPoints[first + count - 1u];
                bool inside = false;
                for (uint index = 0; index < count; index++)
                {
                    float2 end = _EffectsPoints[first + index];
                    if ((start.y > pixel.y) != (end.y > pixel.y))
                    {
                        float crossX = start.x + (end.x - start.x) * (pixel.y - start.y) / (end.y - start.y);
                        if (pixel.x < crossX) inside = !inside;
                    }
                    start = end;
                }
                clip(inside ? 1.0 : -1.0);
                return PaintStroke(pixel, shape);
            }

            #include "WorldEffectFire.cginc"
            #include "WorldEffectThunder.cginc"
            #include "WorldEffectEarthAndSun.cginc"
            #include "WorldEffectWeather.cginc"
            #include "BasicSpellInk.cginc"
            #include "GroundHazardInk.cginc"

            static const float GroundHazardGrid = -0.5;

            float4 Fragment(EffectPixel input) : SV_Target
            {
                Shape shape = _EffectsShapes[input.shape];
                uint selection = (uint)shape.detail.w;
                uint kind = selection & 31u, cut = selection >> 5u;
                float2 pixel = floor(input.pixel) + 0.5;
                float2 groundPoint = 0.0, groundDensity = 0.0;
                float groundEdge = 0.0;
                bool hasGroundGrid = false;
                if (cut != 0u)
                {
                    float4 rule = _EffectsCuts[cut - 1u];
                    hasGroundGrid = rule.w == GroundHazardGrid;
                    if (hasGroundGrid)
                        CutGroundHazard(pixel, (uint)rule.z, groundPoint, groundEdge, groundDensity);
                    else
                        CutSpellInk(pixel, rule);
                }
                if (kind == 0u) return PaintStroke(pixel, shape);
                if (kind == 1u)
                {
                    float2 offset = floor(input.pixel) - shape.anchor.xy;
                    clip(shape.anchor.w - abs(offset.y));
                    float2 relative = offset / float2(shape.anchor.z, max(1.0, shape.anchor.w));
                    clip(1.0 - dot(relative, relative));
                    return PaintStroke(pixel, shape);
                }
                if (kind == 2u) return Polygon(pixel, shape);
                if (kind == 3u) return Mouth(floor(input.pixel * 0.5) * 2.0 + 1.0, shape);
                if (kind == 4u) return GroundFlash(pixel, shape);
                if (kind == 5u) return Impact(pixel, shape);
                if (kind == 6u) return Core(pixel, shape);
                if (kind == 7u) return Ember(pixel, shape);
                if (kind == 9u || kind == 10u) return Lightning(pixel, shape, kind == 10u);
                if (kind == 11u) return DistrictFront(pixel, shape);
                if (kind == 12u) return Pillar(pixel, shape);
                if (kind == 13u) return PillarGlow(pixel, shape);
                if (kind == 14u) return Copper(pixel, shape);
                if (kind == 15u) return Dune(pixel, shape);
                if (kind == 16u) return SunGround(pixel, shape);
                if (kind == 17u) return SunVolume(pixel, shape);
                if (kind == 19u) return Storm(pixel, shape);
                if (kind == 20u) return WaterCurrent(pixel, shape);
                if (kind == 21u) return BasicSpellInk(pixel, shape);
                if (kind == 22u && hasGroundGrid) return GroundHazardInk(pixel, shape, groundPoint, groundEdge, groundDensity);
                if (kind == 26u)
                {
                    uint2 p=(uint2)clamp(floor(input.pixel),0.0,shape.anchor.xy-1.0);
                    float4 color=_FormAtlas.Load(int3(p+(uint2)shape.anchor.zw,0));
                    return Paint(color.rgb*shape.paint.rgb,color.a*shape.paint.a);
                }
                if (kind == 24u)
                {
                    uint2 sampleAt = (uint2)clamp(floor(input.pixel), 0.0, shape.anchor.xy - 1.0);
                    uint packed = _EffectsPixels[(uint)shape.anchor.z + sampleAt.x + sampleAt.y * (uint)shape.anchor.x];
                    float4 color = float4(packed & 255u, (packed >> 8u) & 255u, (packed >> 16u) & 255u, packed >> 24u) / 255.0;
                    float4 result = Paint(color.rgb * shape.paint.rgb, color.a * shape.paint.a);
                    // 叠加亮光仍贡献颜色，保留后方素材原有的透明度。
                    if (shape.anchor.w > 0.5) result.a = 0.0;
                    return result;
                }
                if (kind == 25u) return Landscape(pixel, shape);
                return 0.0;
            }
            ENDCG
        }
    }
}
