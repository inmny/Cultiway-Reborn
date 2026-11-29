Shader "Cultiway/CityRainEffects"
{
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

            struct FirePixel
            {
                float4 position : SV_POSITION;
                float2 pixel : TEXCOORD0;
                nointerpolation uint shape : TEXCOORD1;
            };

            StructuredBuffer<Shape> _RainShapes;
            StructuredBuffer<float2> _RainPoints;
            StructuredBuffer<float4> _RainCuts;
            float _RainLinearColor;
            float4 _RainTint;

            FirePixel Vertex(float4 position : POSITION, float2 samplePoint : TEXCOORD0, uint vertex : SV_VertexID)
            {
                FirePixel output;
                output.position = UnityObjectToClipPos(position);
                output.pixel = samplePoint;
                output.shape = vertex / 4u;
                return output;
            }

            float4 Paint(float3 color, float alpha)
            {
                if (_RainLinearColor > 0.5) color = GammaToLinearSpace(color);
                alpha *= _RainTint.a;
                return float4(color * _RainTint.rgb * alpha, alpha);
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
                float2 start = _RainPoints[first + count - 1u];
                bool inside = false;
                for (uint index = 0; index < count; index++)
                {
                    float2 end = _RainPoints[first + index];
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

            float4 Mouth(float2 pixel, Shape shape)
            {
                float2 offset = (pixel - shape.anchor.xy) / shape.detail.x;
                float u = dot(offset, shape.anchor.zw);
                float v = dot(offset, float2(-shape.anchor.w, shape.anchor.z));
                float age = shape.state.y;
                float grain;
                float split = MouthSplit(u, v, shape.state.x, age, shape.state.z, grain);
                clip(split + 0.42);
                float linger = 1.0 - smoothstep(0.17, 0.29, age);
                float flash = 1.0 - smoothstep(0.035, 0.145, age);
                float edge = smoothstep(-0.42, 0.13, split) * (1.0 - smoothstep(0.20, 0.62, split));
                float lick = smoothstep(0.25, 0.76, grain + (v > 0.0 ? 0.13 : 0.0));
                float alpha = shape.state.w * linger * edge * (0.24 + 0.72 * flash) * lick;
                return Paint(HeatColor(0.38 + flash * (0.19 + 0.36 * lick)), alpha);
            }

            float4 GroundFlash(float2 pixel, Shape shape)
            {
                float2 offset = pixel - shape.anchor.xy;
                float width = shape.detail.y;
                float cross = dot(offset, float2(-shape.anchor.w, shape.anchor.z));
                float distance = sqrt(max(0.0, dot(offset, offset) + cross * cross * (rcp(width * width) - 1.0)));
                float radius = shape.state.x, area = shape.state.y, age = shape.state.z;
                float flash = shape.detail.z > 0.5 ? 1.0 - smoothstep(0.09, 0.36, age) :
                    0.54 * (1.0 - smoothstep(0.035, 0.17, age));
                float hot = shape.detail.x;
                float heat = hot > age ? 0.16 * (1.0 - age / hot) : 0.0;
                float embers = heat > 0.0 ? min(area, radius) * 0.86 : 0.0;
                clip(max(flash > 0.005 ? area : 0.0, embers) - distance);
                float grain = FireNoise(float2(pixel.x * 0.23 + shape.state.w * 0.23, pixel.y * 0.25 - age));
                float roll = 1.0 - smoothstep(0.73, 1.0, distance / max(0.01, area));
                float glow = flash * roll * (0.16 + 0.29 * grain);
                if (embers > 0.01)
                    glow += heat * (1.0 - smoothstep(0.68, 1.0, distance / embers)) * (0.48 + 0.52 * grain);
                return Paint(HeatColor(0.29 + 0.30 * flash + 0.16 * grain), glow);
            }

            float4 Impact(float2 pixel, Shape shape)
            {
                float radius = shape.state.x, area = shape.state.y, age = shape.state.z, seed = shape.state.w;
                float2 offset = pixel - shape.anchor.xy;
                float force = 1.0 - smoothstep(0.092, 0.33, age);
                float first = 1.0 - smoothstep(0.019, 0.084, age);
                float rise = radius * shape.detail.x * smoothstep(0.018, 0.077, age);
                float spread = smoothstep(0.017, 0.15, age);
                float2 foot = offset + float2(0.0, rise * 0.63);
                float reach = length(offset) / area;
                clip(1.0 - min(reach, length(foot) / area));
                float fuse = 0.0;
                if (reach < 1.0)
                {
                    float stripe = FireNoise(offset / radius * float2(9.8, 8.9) + float2(seed * 0.31, -3.0 * age));
                    float driving = reach > 0.02 ? dot(offset, shape.anchor.zw) / (reach * area) : 0.0;
                    float rim = 1.0 - smoothstep(0.085, 0.29, abs(reach - lerp(0.40, 0.78, spread)));
                    fuse = smoothstep(0.28, 0.74, stripe + 0.23 * driving) * rim * (1.0 - smoothstep(0.86, 1.0, reach));
                }
                float forward = dot(foot, shape.anchor.zw) / area;
                float lateral = dot(foot, float2(-shape.anchor.w, shape.anchor.z)) / area;
                float curl = FireNoise(foot / radius * float2(4.7, 5.9) + float2(seed * 0.16, -12.0 * age));
                float grain = FireNoise(foot / radius * float2(10.6, 11.8) + float2(curl, seed * 0.12 - 14.0 * age));
                float lip = sqrt(forward * forward * 1.12 + lateral * lateral * 1.38) + 0.31 * (grain - 0.5);
                float trough = 1.0 - smoothstep(0.16, 0.60 + 0.17 * spread, lip);
                float splash = trough * smoothstep(0.35, 0.83, curl * 0.67 + grain * 0.33 + 0.24 * first);
                float alpha = force * max(splash, fuse * 0.88);
                clip(alpha - 0.028);
                return Paint(HeatColor(0.18 + 0.48 * splash + 0.19 * fuse + 0.22 * first + 0.16 * grain), alpha);
            }

            float4 Core(float2 pixel, Shape shape)
            {
                float2 offset = (pixel - shape.anchor.xy) / shape.state.x;
                float u = dot(offset, shape.anchor.zw);
                float v = dot(offset, float2(-shape.anchor.w, shape.anchor.z));
                float stretch = shape.state.y, phase = shape.state.z * 8.3;
                float drift = shape.detail.x;
                float trail = shape.detail.y, wake = shape.detail.z;
                clip(min(min(u + wake, 1.17 * stretch - u), 1.25 - abs(v)));
                float curl = FireNoise(float2(u * 2.3 + phase, v * 2.0 + drift));
                float grain = FireNoise(float2(u * 4.6 + phase * 1.7 + curl, v * 5.1 + drift));
                float tilt = (curl - 0.5) * 0.29;
                float coreEdge = length(float2((u - 0.03) / stretch, (v + tilt * 0.7) / 0.91));
                float rim = coreEdge + (grain - 0.5) * 0.22 + (curl - 0.5) * 0.15;
                float body = 1.0 - smoothstep(0.76, 1.08, rim);
                float tail = 0.0;
                if (trail > 0.001 && u < -0.36)
                {
                    float progress = saturate((-u - 0.36) / (wake - 0.36));
                    float bent = tilt * (0.6 + progress * 1.8);
                    float taper = lerp(0.82, 0.16, progress);
                    float bands = FireNoise(float2(u * 2.8 + phase * 1.38, (v + bent) * 6.8 + drift));
                    float sheet = 1.0 - smoothstep(taper * 0.38, taper, abs(v + bent) + 0.24 * (grain - 0.5));
                    tail = sheet * smoothstep(0.23, 0.72, bands + 0.21 * curl) * (1.0 - progress) * 0.88 * min(1.0, trail);
                }
                float alpha = max(body, tail) * shape.state.w;
                clip(alpha - 0.028);
                float centreHeat = 1.0 - smoothstep(0.10, 0.96, coreEdge);
                float wrap = smoothstep(0.39, 0.72, curl + grain * 0.15);
                float temperature = body > tail ? 0.31 + 0.61 * centreHeat + 0.19 * wrap - 0.075 * v :
                    0.23 + 0.52 * tail + 0.23 * wrap;
                return Paint(HeatColor(temperature), alpha);
            }

            float4 Ember(float2 pixel, Shape shape)
            {
                float2 offset = (pixel - shape.anchor.xy) / shape.detail.x;
                clip(1.0 - length(offset / float2(0.71, 0.62)));
                float fade = shape.state.x, wave = shape.state.y, beat = shape.state.z;
                float4 color = Paint(float3(134, 47, 32) / 255.0, fade * 0.83);
                if (length(offset / float2(0.45, 0.40)) < 1.0)
                    color = Over(color, Paint(float3(223, 83, 40) / 255.0, fade * (0.42 + wave * 0.34)));
                if (offset.x >= -0.36 && offset.x < 0.35 && abs(offset.y) < 0.10 + wave * 0.14)
                    color = Over(color, Paint(float3(255, 160, 69) / 255.0, fade * (0.69 + 0.25 * saturate(1.0 - beat * 6.0))));
                return color;
            }

            float4 Lightning(float2 pixel, Shape shape, bool trace)
            {
                float2 delta = shape.anchor.zw - shape.anchor.xy;
                float2 offset = pixel - shape.anchor.xy;
                float along = saturate(dot(offset, delta) / max(0.01, dot(delta, delta)));
                float distance = length(offset - delta * along);
                float radius = lerp(shape.state.x, shape.state.y, along);
                float intensity = shape.state.z;
                float heat = shape.state.w;
                float3 ink;
                float alpha;
                if (trace)
                {
                    float rim = radius + lerp(0.55, 1.45, intensity);
                    float halo = rim + lerp(0.6, 3.2, intensity);
                    clip(halo - distance);
                    if (distance < min(0.98, radius * 0.39) * heat) { ink = float3(243, 251, 255); alpha = 255.0; }
                    else if (distance < radius * 0.53) { ink = float3(109, 172, 255); alpha = 250.0; }
                    else if (distance < radius) { ink = float3(73, 102, 242); alpha = 245.0; }
                    else if (distance < rim) { ink = float3(36, 29, 99); alpha = 211.0; }
                    else { ink = float3(68, 99, 211); alpha = 47.0 * (1.0 - smoothstep(rim, halo, distance)); }
                }
                else
                {
                    float glow = lerp(0.85, 3.45, heat);
                    clip(radius + glow - distance);
                    float edge = shape.detail.x;
                    if (distance < min(shape.detail.y, radius * 0.73) * heat)
                    {
                        ink = float3(248, 253, 255);
                        alpha = 255.0;
                    }
                    else if (distance < radius)
                    {
                        float light = 1.0 - distance / radius;
                        ink = float3(lerp(94.0, 199.0, light), lerp(154.0, 237.0, light), 255);
                        alpha = lerp(220.0, 248.0, light);
                    }
                    else if (distance < radius + edge * 0.81 && offset.x * delta.y > offset.y * delta.x)
                    {
                        ink = float3(47, 72, 139);
                        alpha = edge * 188.0;
                    }
                    else
                    {
                        ink = float3(135, 200, 255);
                        alpha = (1.0 - smoothstep(radius, radius + glow, distance)) * lerp(70.0, 123.0, heat);
                    }
                }
                return Paint(floor(ink) / 255.0, floor(intensity * alpha) / 255.0);
            }

            float4 DistrictFront(float2 pixel, Shape shape)
            {
                const float3 sand[5] = { float3(68, 54, 46), float3(120, 98, 68), float3(169, 141, 91),
                    float3(207, 174, 114), float3(249, 217, 154) };
                const float3 fire[5] = { float3(84, 33, 35), float3(157, 43, 27), float3(224, 71, 27),
                    float3(251, 132, 36), float3(255, 220, 111) };
                float2 offset = (pixel - shape.anchor.xy) / shape.detail.z - 0.5;
                offset.y = -offset.y;
                float2 delta = shape.anchor.zw;
                float2 facing = delta / max(0.00001, length(delta));
                float2 world = delta + offset;
                float time = shape.state.y;
                float edge = shape.state.x - dot(offset, facing);
                clip(min(edge + 0.28, shape.state.z - edge));
                float cross = dot(world, float2(-facing.y, facing.x));
                float grain = sin(world.y * 2.7 + world.x * 1.4 - time * 12.0);
                float fold = sin(world.x * 3.2 - world.y * 2.1 + time * 17.0 + cross);
                if (edge > 1.35) clip(grain + fold + 0.9);
                float crest = saturate(1.0 - abs(edge - 0.46) / 1.3);
                float tail = saturate(1.0 - edge / shape.state.w);
                int index = (int)clamp(floor(1.25 + crest * 3.5 + grain * 0.90 + fold * 0.45), 0.0, 4.0);
                float alpha = saturate(crest * 0.55 + tail * lerp(0.61, 0.49, shape.detail.y) + fold * 0.075);
                return Paint(lerp(sand[index], fire[index], shape.detail.y) / 255.0, alpha * shape.detail.x);
            }

            float4 Pillar(float2 pixel, Shape shape)
            {
                const float3 palette[8] = { float3(80, 32, 31), float3(157, 48, 36), float3(216, 64, 33),
                    float3(247, 117, 34), float3(255, 166, 56), float3(255, 209, 112),
                    float3(255, 236, 157), float3(255, 248, 218) };
                float2 offset = (pixel - shape.anchor.xy) / shape.detail.x;
                float above = -offset.y;
                float height = shape.anchor.w;
                clip(min(above, height - above));
                float width = shape.state.x;
                float top = saturate(1.0 - (height - above) / shape.state.y);
                float roof = 1.0 - top;
                float beat = shape.anchor.z;
                float flow = above * 2.72 - beat;
                float axis = (0.14 + 0.15 * saturate(above / 3.0)) * sin(flow * 0.49) +
                    0.13 * sin(above * 0.91 + beat * 0.27);
                float shaft = width * (0.89 + 0.38 * exp(-above * 1.33) + 0.11 * sin(flow)) * lerp(1.0, 0.13, top * top);
                float horns = shape.state.z * top * (0.86 + 0.13 * sin(beat * 0.46));
                float hornWidth = max(0.04, width * (0.63 + 0.17 * sin(flow * 1.4)) * sqrt(roof));
                float across = offset.x - axis;
                float edge = min(abs(across) / shaft, abs(abs(across) - horns) / hornWidth + 0.12 * top);
                clip(1.0 - edge);
                float folds = sin(across * 5.2 + flow * 0.72) * cos(across * 3.3 - flow * 0.29);
                float threads = sin(across * 14.0 - flow * 2.1) * cos(flow * 1.35 + across * 3.8);
                float light = (1.0 - edge) * 5.7 + 0.48 + 0.88 * folds + 0.74 * threads * shape.detail.y +
                    roof * 0.61 - shape.state.w;
                return Paint(palette[(int)clamp(floor(light), 0.0, 7.0)] / 255.0, 1.0);
            }

            float4 PillarGlow(float2 pixel, Shape shape)
            {
                float2 offset = pixel - shape.anchor.xy;
                float2 ellipse = offset / shape.anchor.zw;
                float weight = 1.0 - dot(ellipse, ellipse);
                clip(weight);
                float flicker = 0.90 + 0.10 * sin(dot(offset, float2(2.9, -3.5)) / shape.detail.x - shape.state.y * 7.0);
                return Paint(float3(172, 76, 36) / 255.0, weight * shape.state.x * flicker * (104.0 / 255.0));
            }

            float4 Copper(float2 pixel, Shape shape)
            {
                float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0);
                int column = (int)floor(6.2 + dot(offset, shape.anchor.zw) / shape.state.z);
                int row = (int)floor(4.5 - dot(offset, shape.state.xy) / shape.state.w);
                clip(min(min(column, 10 - column), min(row, 8 - row)));
                float2 stamp = _RainPoints[(uint)shape.paint.x + (uint)row];
                uint bits = column < 6 ? (uint)stamp.x : (uint)stamp.y;
                const uint weights[6] = { 1u, 5u, 25u, 125u, 625u, 3125u };
                uint ink = (bits / weights[column % 6]) % 5u;
                clip((float)ink - 0.5);
                float3 dark = float3(48, 31, 28), side = float3(122, 65, 44), copper = float3(200, 112, 65);
                float3 color = ink == 1u ? dark : side;
                if (ink == 3u && !(shape.detail.y > 0.67 && row > 4)) color = copper;
                if (ink == 4u) color = shape.detail.y > 1.22 ? copper :
                    lerp(float3(243, 177, 109), float3(251, 207, 150), shape.detail.x);
                return Paint(color / 255.0, shape.paint.y);
            }

            float4 Dune(float2 pixel, Shape shape)
            {
                float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0) / shape.detail.x;
                float2 forward = shape.anchor.zw;
                float front = shape.state.x, progress = shape.state.y, settling = shape.state.z;
                float along = dot(offset, forward);
                clip(min(along, front - along));
                float lane = atan2(dot(offset, float2(-forward.y, forward.x)), along) / shape.detail.y;
                clip(1.0 - abs(lane));
                uint ray = (uint)round(saturate((lane + 1.0) * 0.5) * (shape.detail.z - 1.0));
                float2 stops = _RainPoints[(uint)shape.paint.x + ray / 2u];
                float limit = (ray & 1u) == 0u ? stops.x : stops.y;
                float distance = length(offset);
                clip(min(distance - shape.paint.z, limit - distance));
                int seed = (int)shape.state.w;
                float ripple = sin(lane * 13.0 + progress * 2.0 + SeededNoise(seed, 0) * 4.0);
                float bevel = 0.04 + 0.10 * (1.0 - ripple) + 0.13 * pow(abs(lane), 5.0);
                float behind = min(limit, front - bevel) - distance;
                float decay = max(settling, saturate((front - limit - 0.03) / 1.32));
                float depth = lerp(0.38, 1.70, progress) * (0.86 + 0.14 * ripple) *
                    (1.0 - 0.46 * abs(lane)) * (1.0 - 0.73 * decay);
                clip(min(min(behind, depth - behind), 0.9999 - decay));
                float grit = SeededNoise(seed, (int)pixel.x + ((int)shape.paint.y - 1 - (int)pixel.y) * 72 + 512);
                float ridge = behind / depth;
                float seam = sin(lane * 24.0 - ridge * 4.8 + ripple);
                if (decay > 0.12) clip(grit + 0.12 * seam - decay * 0.98);
                if (ridge > 0.74) clip(grit - (ridge - 0.74) * 1.75);
                float crest = 0.29 + ripple * 0.06 + seam * 0.055;
                float3 color = float3(91, 48, 34);
                if (ridge < 0.095 || ridge > 0.96) color = float3(55, 31, 28);
                else if (ridge < crest) color = grit > 0.91 || seam > 0.83 ? float3(244, 197, 131) : float3(226, 163, 96);
                else if (ridge < 0.49) color = seam > 0.05 ? float3(193, 126, 69) : float3(154, 88, 48);
                else if (ridge < 0.63 && grit > 0.28) color = float3(154, 88, 48);
                float opacity = saturate(progress * 8.0) * (1.0 - decay * 0.64) *
                    lerp(1.0, 0.65, saturate((ridge - 0.73) / 0.27));
                return Paint(color / 255.0, floor(255.0 * opacity) / 255.0);
            }

            float SunNoise(float2 coordinate)
            {
                int2 cell = (int2)floor(coordinate);
                float2 part = frac(coordinate);
                float2 blend = part * part * (3.0 - 2.0 * part);
                int left = cell.x & 63, right = (cell.x + 1) & 63;
                int low = (cell.y & 63) * 64, high = ((cell.y + 1) & 63) * 64;
                return lerp(lerp(SeededNoise(27863, low + left), SeededNoise(27863, low + right), blend.x),
                    lerp(SeededNoise(27863, high + left), SeededNoise(27863, high + right), blend.x), blend.y);
            }

            float3 SunColor(float heat)
            {
                const float3 colors[6] = { float3(67, 19, 15), float3(150, 43, 26), float3(228, 87, 31),
                    float3(255, 151, 60), float3(255, 218, 146), float3(255, 248, 222) };
                float value = floor(saturate(heat) * 255.0) * (5.0 / 255.0);
                int index = min(4, (int)value);
                return floor(lerp(colors[index], colors[index + 1], value - index)) / 255.0;
            }

            float4 SunGround(float2 pixel, Shape shape)
            {
                float2 uv = (pixel - shape.anchor.xy) / shape.anchor.z;
                float distance = length(uv);
                clip(1.0 - distance);
                float detail = SunNoise(uv * 10.0 + float2(shape.anchor.w, -shape.state.z * 1.4));
                float rim = 1.0 - smoothstep(0.04, 0.21, abs(distance - 0.88));
                float edge = 1.0 - smoothstep(0.94, 1.0, distance);
                float reflected = smoothstep(0.37, 0.7, detail);
                float flash = shape.state.x * (0.09 + 0.13 * reflected + 0.28 * rim);
                float heat = shape.state.y * (1.0 - smoothstep(0.74, 0.86, distance)) * (0.06 + 0.08 * reflected);
                return Paint(SunColor(0.36 + rim * 0.23 + detail * 0.15), (flash + heat) * edge);
            }

            float4 SunVolume(float2 pixel, Shape shape)
            {
                float2 uv = (pixel - shape.anchor.xy) / shape.anchor.z;
                float vertical = shape.state.x / shape.anchor.z;
                float age = shape.state.z, drift = shape.anchor.w;
                float flash = 1.0 - smoothstep(0.025, 0.13, age);
                float opening = smoothstep(0.05, 0.28, age);
                float start = 0.5 + (SunNoise(uv * 24.0 + float2(drift, 0.0)) - 0.5) * 0.73;
                float4 mix = 0.0;
                for (int layer = 9; layer >= 0 && mix.a < 0.97; layer--)
                {
                    float z = (layer + start) * 0.10;
                    float2 local = uv + float2(0.0, z * vertical);
                    float distance = length(local);
                    float reach = 1.0 - (0.26 + 0.17 * (1.0 - opening)) * z * z;
                    if (distance >= reach) continue;
                    float curl = SunNoise(local * 4.0 + float2(drift - z * 0.54, z * 1.2 - age * 3.8));
                    float spread = rcp(1.0 + z * (0.52 + opening * 0.40));
                    float roll = (curl - 0.44) * z * 0.89;
                    float2 swirl = local * spread + float2(local.y, -local.x) * roll;
                    float tongues = SunNoise(swirl * float2(12.3, 10.8) +
                        float2(curl * 1.85 + z * 2.1, drift + z * 1.54 - age * 7.0));
                    float streaks = SunNoise(swirl * float2(23.0, 20.0) + float2(curl * 3.0 + z * 0.91, -z * 2.8 - age * 11.0));
                    float band = 1.0 - smoothstep(0.06, 0.55, abs(distance - lerp(0.33, 0.72, opening)));
                    float density = curl * 0.35 + tongues * 0.49 + streaks * 0.16 + band * 0.14 - z * 0.17;
                    float intensity = smoothstep(0.53, 0.82, density);
                    float coverage = intensity * intensity * smoothstep(0.0, 0.21, reach - distance) * shape.state.y *
                        (0.72 + flash * 0.22);
                    if (coverage < 0.017) continue;
                    float temperature = 0.20 + coverage * 0.39 + (1.0 - z) * 0.18 +
                        smoothstep(0.48, 0.84, streaks) * 0.20 + (1.0 - distance) * flash * 0.36;
                    float visible = coverage * (1.0 - mix.a);
                    mix += float4(SunColor(temperature), 1.0) * visible;
                }
                clip(mix.a - 0.025);
                return Paint(mix.rgb / mix.a, mix.a);
            }

            float4 Scorch(float2 pixel, Shape shape)
            {
                float side = shape.anchor.z;
                int seed = (int)shape.anchor.w;
                float2 sample = pixel - shape.anchor.xy;
                sample.y = side - sample.y;
                float2 uv = sample * (2.0 / side) - 1.0;
                int2 cell = (int2)sample;
                float clump = SeededNoise(seed, cell.x / 2 + cell.y / 2 * 17);
                float grain = SeededNoise(seed + 23, cell.x + cell.y * (int)side);
                uint neighbours = (uint)shape.state.w;
                bool joinedX = uv.x < 0.0 ? shape.state.y > 0.0 : shape.state.z > 0.0;
                bool joinedY = uv.y < 0.0 ? (neighbours & 1u) != 0u : (neighbours & 2u) != 0u;
                float contour = dot(uv * uv, float2(joinedX ? 0.47 : 1.0, joinedY ? 0.47 : 1.0)) +
                    (clump - 0.5) * 0.53;
                float edge = 1.0 - smoothstep(0.22, 1.22, contour);
                float opacity = 1.0 - pow(1.0 - saturate(shape.state.x / 8.0), 1.46);
                float tone = saturate(0.42 * clump + 0.37 * grain + 0.22 * contour);
                float3 color = lerp(float3(33, 28, 24), float3(86, 72, 54), tone);
                return Paint(floor(color) / 255.0, opacity * edge * (0.78 + grain * 0.22));
            }

            float StormNoise(float2 coordinate, int seed)
            {
                int2 cell = (int2)floor(coordinate);
                float2 part = frac(coordinate);
                float2 weight = part * part * (3.0 - 2.0 * part);
                int index = cell.x + cell.y * 157;
                return lerp(lerp(SeededNoise(seed, index), SeededNoise(seed, index + 1), weight.x),
                    lerp(SeededNoise(seed, index + 157), SeededNoise(seed, index + 158), weight.x), weight.y);
            }

            float CloudMass(float2 position, Shape shape, out float tone)
            {
                int seed = (int)shape.anchor.w;
                float billow = StormNoise(position * float2(0.45, 0.47), seed);
                float folds = StormNoise(position * float2(1.06, 1.10) + float2(billow, 0.0), seed + 71);
                float fringe = StormNoise(position * float2(3.2, 2.78), seed + 11);
                float2 warp = position + float2((billow - 0.5) * 3.0, (folds - 0.5) * 1.4);
                float width = shape.paint.x / shape.paint.z;
                float margin = 1.0 - length((warp - float2(0.0, 1.85)) / float2(width * 0.42, 3.42));
                for (uint index = 0u; index < (uint)shape.paint.w; index++)
                {
                    float2 tip = _RainPoints[(uint)shape.detail.x + 2u * index] + float2(0.0, 0.35);
                    if (abs(warp.x - tip.x) > 4.0 + abs(tip.x * 0.32)) continue;
                    float2 stem = float2(tip.x * 0.68, 1.85) - tip;
                    float2 delta = warp - tip;
                    float along = saturate(dot(delta, stem) / max(0.001, dot(stem, stem)));
                    float2 cone = (delta - stem * along) / lerp(float2(2.22, 1.05), float2(3.52, 2.24), along);
                    margin = max(margin, 0.81 - length(cone));
                }
                float roughness = dot(float3(billow, folds, fringe) - 0.5, float3(0.36, 0.27, 0.11));
                tone = dot(float3(billow, folds, fringe), float3(0.40, 0.40, 0.20));
                return smoothstep(0.018, 0.50, margin + roughness);
            }

            float4 Storm(float2 pixel, Shape shape)
            {
                float opacity = shape.anchor.z;
                clip(opacity - 0.01);
                float2 size = shape.paint.xy;
                float pixelsPerTile = shape.paint.z;
                float stride = max(1.0, floor(pixelsPerTile * 0.25));
                pixel = floor(pixel / stride) * stride + stride * 0.5;
                float2 world = (pixel - size * 0.5) * float2(1.0, -1.0) / pixelsPerTile;
                float span = round((shape.anchor.x - shape.anchor.y) * 2.6 +
                    sin(world.y * 0.32 - shape.anchor.x * 2.1) * 2.5 * shape.state.w);
                float2 sample = world - float2(span / pixelsPerTile, 0.0);
                float tone, oldTone;
                float mass = CloudMass(sample, shape, tone);
                clip(mass * opacity - 0.01);
                float edge = mass - CloudMass(sample + float2(-2.0, 3.0) / pixelsPerTile, shape, oldTone);
                float baseLight = saturate(0.60 * tone + 0.22 * smoothstep(-1.7, 5.0, world.y) + edge * 0.36);
                float2 scatter = world - shape.state.xy;
                float light = shape.state.z * (1.0 - smoothstep(0.02, 1.0, dot(scatter * scatter, float2(1.0 / 47.0, 1.0 / 12.0))));
                for (uint index = 0u; index < (uint)shape.paint.w; index++)
                {
                    uint offset = (uint)shape.detail.x + 2u * index;
                    float strength = _RainPoints[offset + 1u].x;
                    if (strength < 0.01) continue;
                    float2 away = world - _RainPoints[offset] - float2(0.0, 0.7);
                    light += strength * (1.0 - smoothstep(0.02, 1.0, dot(away * away, float2(0.04, 1.0 / 6.8))));
                }
                light = saturate(light * lerp(0.54, 1.04, tone) * lerp(0.75, 1.0, mass));
                float3 color = lerp(float3(32, 40, 52) + baseLight * float3(51, 53, 60), float3(222, 232, 246), light);
                return Paint(floor(color) / 255.0, (1.0 - (1.0 - mass) * (1.0 - mass)) * opacity * 0.86);
            }

            float4 WaterCurrent(float2 pixel, Shape shape)
            {
                float2 offset = pixel - shape.anchor.xy;
                clip(shape.state.z * 0.5 - max(abs(offset.x), abs(offset.y)));
                float2 world = shape.anchor.zw + offset * float2(1.0, -1.0);
                float drift = shape.state.x * 17.0;
                float ripple = sin(world.y * 1.48 + sin(world.x * 0.20 + drift * 0.26) * 0.90 - drift);
                float ribbon = sin(world.x * 0.43 - world.y * 0.20 + drift * 0.26);
                float gleam = smoothstep(0.23, 0.96, ripple) * lerp(0.25, 1.0, smoothstep(-0.62, 0.85, ribbon));
                return Paint(float3(159, 208, 255) / 255.0, shape.state.y * (0.10 + gleam * 0.78));
            }

            #include "BasicSpellInk.cginc"
            #include "GroundHazardInk.cginc"

            static const float GroundHazardGrid = -0.5;

            float4 Fragment(FirePixel input) : SV_Target
            {
                Shape shape = _RainShapes[input.shape];
                uint selection = (uint)shape.detail.w;
                uint kind = selection & 31u, cut = selection >> 5u;
                float2 pixel = floor(input.pixel) + 0.5;
                float2 groundPoint = 0.0, groundDensity = 0.0;
                float groundEdge = 0.0;
                bool hasGroundGrid = false;
                if (cut != 0u)
                {
                    float4 rule = _RainCuts[cut - 1u];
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
                if (kind == 18u) return Scorch(pixel, shape);
                if (kind == 19u) return Storm(pixel, shape);
                if (kind == 20u) return WaterCurrent(pixel, shape);
                if (kind == 21u) return BasicSpellInk(pixel, shape);
                if (kind == 22u && hasGroundGrid) return GroundHazardInk(pixel, shape, groundPoint, groundEdge, groundDensity);
                return 0.0;
            }
            ENDCG
        }
    }
}
