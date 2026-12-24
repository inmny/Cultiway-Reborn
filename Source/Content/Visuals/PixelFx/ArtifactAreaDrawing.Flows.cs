using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    private static readonly ArtPalette IntakeMist = new("#31534c", "#76b3a6", "#bcebd7", "#f0fff2");
    private static readonly ArtPalette IntakeGrit = new("#47382b", "#886345", "#ddba80", "#fff4c5");

    /// <summary>雾和碎屑从各自的外缘出发，最后沿同一条加速轨迹进入实际器口。</summary>
    private static void PaintIntake(PixelWorldCanvas ground, PixelWorldCanvas behind, PixelWorldCanvas front,
        Area area, Vector3 anchor, float age, float opacity)
    {
        float radius = area.Radius;
        float emitUntil = area.Closing ? (float)(area.Ended - area.Started) : age;
        float closing = Clamp01((age - emitUntil) / FieldTail);
        var colors = area.Palette;
        int lanes = Clamp(CeilToInt(radius * 1.1f), 7, 12);
        float mouthLight = 0f;
        for (int index = 0; index < lanes; index++)
        {
            int pathSeed = unchecked((int)area.Id * 251 + index * 13);
            float grain = PixelMotion.Noise(pathSeed, 0);
            float cadence = Lerp(1.13f, 1.47f, grain);
            float clock = emitUntil - (area.BodyProfile == null ? 0f : .14f) - index * .025f - grain * .073f;
            if (clock < 0f) continue;
            int packet = FloorToInt(clock / cadence);
            float phase = (clock - packet * cadence) / (cadence * .82f);
            if (closing > 0f) phase = Lerp(phase, 1.17f, closing * closing);
            float turn = (index + grain * .68f + packet * .31f) * 2f * PI / lanes;
            Vector2 launch = area.Center + Polar(turn, radius * Lerp(.80f, .94f, grain));
            IntakeLane(ground, behind, launch, anchor, Clamp(radius * .115f, .48f, 1.62f),
                phase, age, pathSeed, colors, opacity);
            float swallow = 1f - Clamp01(Abs(phase - 1.04f) / .095f);
            mouthLight = Max(mouthLight, swallow);
        }
        PaintAperture(front, area, age, opacity, mouthLight);
        if (area.Frame.Sampled)
        {
            // 小股气流先从开口前方进入，远处的雾开始移动时已有明确来处。
            Vector3 normal = area.Frame.Normal;
            float first = (age - .086f) / .36f;
            for (int strand = 0; strand < 3; strand++)
            {
                float phase = first - strand * .16f;
                if (phase is <= 0f or >= 1f) continue;
                Vector3 start = anchor + normal * (area.Body.ReferenceHeight * (1.14f + strand * .12f)) +
                    Vector3.right * ((strand - 1f) * area.Body.ReferenceHeight * .38f);
                var path = new IntakePath(start, anchor, .35f, .22f);
                Vector3 head = path.At(phase), tail = path.At(phase - .16f);
                float alpha = opacity * Sin(phase * PI);
                Mist(front, head, head - tail, .24f, .12f, phase, colors, alpha * .82f);
            }
        }
        // 器口中心保持暗色，大股气流在下方的器身背层结束。
        if (mouthLight > 0f && !area.Frame.Sampled)
            Spark(front, anchor, .16f * mouthLight, colors.Core, opacity * mouthLight);
    }

    /// <summary>器口与阵旗共用的单股吸入。起点、终点、宽度和相位由真实来源给出。</summary>
    internal static void IntakeLane(PixelWorldCanvas ground, PixelWorldCanvas behind, Vector3 launch, Vector3 anchor,
        float size, float phase, float age, int pathSeed, ArtPalette colors, float opacity)
    {
        float grain = PixelMotion.Noise(pathSeed, 0);
        var path = new IntakePath(launch, anchor, Lerp(.78f, 1.07f, grain), .46f + grain * .38f);
        size *= Lerp(.83f, 1.14f, grain);

        // 宽雾先翻滚，中段在来向上拉长，临近器口时挤成小股。
        if (phase < 1f)
        {
            float gathered = SmoothStep(0f, 1f, Clamp01((phase - .46f) / .54f));
            float shape = Lerp(1f, .16f, gathered);
            float pull = SmoothStep(0f, 1f, Clamp01(phase / .17f));
            float fade = opacity * pull * (1f - SmoothStep(0f, 1f, Clamp01((phase - .91f) / .09f)));
            Vector3 head = path.At(phase);
            Vector3 tail = path.At(phase - .14f);
            Vector3 thrust = head - tail;
            float length = Max(size * .61f, thrust.magnitude * .58f) * Lerp(1f, .42f, gathered);
            Mist(ground, new Vector2(head.x, head.y), thrust, size * .87f * shape, size * .63f * shape,
                age + grain * 7f, IntakeMist, fade * .56f * (1f - gathered));
            Spark(behind, head - thrust * .37f, size * shape * .67f, IntakeMist.Mid, fade * .32f);
            Mist(behind, head - thrust * .27f, thrust, length, size * shape,
                age + grain * 7f, IntakeMist, fade * 1.41f);
        }
        // 几片带重量的碎屑落后于雾头，靠近时拖影变长，亮块缩到器口。
        for (int shard = 0; shard < 5; shard++)
        {
            float grainShard = PixelMotion.Noise(pathSeed, shard + 5);
            float travel = phase - Lerp(.025f, .10f, grainShard) - shard * .013f;
            if (travel <= 0f || travel > 1f) continue;
            Vector3 head = path.At(travel);
            Vector3 tail = path.At(travel - .055f);
            Vector2 across = Vector2.Perpendicular((Vector2)(head - tail)).normalized;
            Vector3 offset = (Vector3)across * ((grainShard - .48f) * size * 1.56f * (1f - travel));
            head += offset;
            tail += offset;
            float spin = (grainShard + travel) * 12f;
            float scale = Lerp(.13f, .30f, grainShard) * Lerp(1f, .49f, travel);
            float fade = opacity * SmoothStep(0f, 1f, Clamp01(travel * 12f)) * (1f - Pow(travel, 10f));
            if (travel > .29f)
                Line(behind, tail, head, scale * .77f, colors.Bright, fade * (travel - .07f));
            IntakeShard(behind, head, spin, scale, fade, shard % 2 == 0 ? IntakeGrit : colors);
        }
    }

    /// <summary>一片能看见翻转和亮边的浮尘碎屑。</summary>
    private static void IntakeShard(PixelWorldCanvas canvas, Vector3 point, float turn, float size, float opacity,
        ArtPalette colors)
    {
        Vector3 longEdge = Polar(turn, size);
        Vector3 shortEdge = Polar(turn + PI * .5f, size * .62f);
        Vector3 tip = point + longEdge, basePoint = point - longEdge;
        Quad(canvas, basePoint, point - shortEdge, tip, point + shortEdge * .76f, colors.Dark, opacity);
        Triangle(canvas, basePoint, tip, point + shortEdge * .65f, colors.Bright, opacity);
    }

    /// <summary>真正抽到的真元也沿加速轨迹进器口，起点来自结算。</summary>
    private static void PaintIntakeDrain(PixelWorldCanvas air, Vector3 from, Vector3 mouth, float phase,
        ArtPalette colors, float amount)
    {
        var path = new IntakePath(from, mouth, .45f, .59f);
        float power = Clamp(.57f + .10f * Sqrt(amount), .58f, 1f);
        for (int index = 2; index >= 0; index--)
        {
            float travel = phase * 1.20f - index * .096f;
            if (travel is <= 0f or >= 1f) continue;
            Vector3 head = path.At(travel);
            Vector3 tail = path.At(travel - .13f);
            float scale = Lerp(.28f, .105f, travel) * power;
            float alpha = (1f - Pow(travel, 12f)) * (1f - index * .22f);
            Mist(air, head, head - tail, Max(.17f, (head - tail).magnitude * .47f), scale,
                travel * 2f, colors, alpha);
            Spark(air, head, scale * .51f, colors.Core, alpha * power);
        }
    }

    /// <summary>先从外缘偏转，再越收越快，末端沿原挂点抬升。</summary>
    private readonly struct IntakePath(Vector3 start, Vector3 end, float bend, float lift)
    {
        internal Vector3 At(float time)
        {
            float t = Clamp01(time);
            float advance = t * (.34f + t * (.26f + .40f * t));
            Vector2 side = Vector2.Perpendicular((Vector2)(end - start)) * (bend * advance * (1f - advance));
            Vector3 point = Vector3.LerpUnclamped(start, end, advance);
            point += (Vector3)side;
            point.z = Lerp(start.z, end.z, advance * advance) + lift * Sin(advance * PI);
            return point;
        }
    }

    /// <summary>用炎柱已有的逐像素火体画矮炉火，火心和回落的炭块各有自己的时点。</summary>
    private static void PaintFurnace(PixelWorldCanvas ground, PixelWorldCanvas behind, PixelWorldCanvas front,
        Area area, Vector3 anchor, float age, float opacity, float beat)
    {
        float radius = area.Radius;
        float open = SmoothStep(.15f, 1f, Clamp01(age / .39f));
        int beds = Clamp(CeilToInt(radius * 1.35f), 7, 20);
        for (int index = 0; index < beds; index++)
        {
            float seed = PixelMotion.Noise((int)area.Id, index);
            Vector2 foot = area.Center + Polar(index * 2.399963f, radius * .84f * Sqrt((index + .4f) / beds) * open);
            float scale = Min(1.4f, radius * .29f) * Lerp(.54f, 1.14f, seed);
            float lift = .4f + .6f * Pow(.5f + .5f * Sin(age * 5.8f + seed * 23f), 1.7f);
            float heat = lift * (.59f + beat * .41f);
            float grow = SmoothStep(0f, 1f, Clamp01((age - index * .008f) / .28f)) * opacity;
            float coal = scale * (.72f + .25f * heat);
            Spark(ground, foot, coal, "#432420", grow * .76f);
            Spark(ground, (Vector3)foot + Vector3.left * (coal * .16f), coal * .71f, "#893e28", grow * .83f);
            for (int ember = 0; ember < 5; ember++)
            {
                float grain = PixelMotion.Noise(index * 173, ember);
                Vector2 spot = foot + Polar(ember * 2.4f + seed, coal * (.24f + grain * .53f));
                Spark(ground, spot, .059f + grain * .095f, ember % 2 == 0 ? Fire.Bright : Fire.Mid,
                    grow * (.35f + grain * .53f) * lift);
            }
            for (int tongue = 0; tongue < 3; tongue++)
            {
                Vector3 root = foot + Polar(seed * 5f + tongue * 2.4f, .37f * scale);
                float crown = scale * (.68f + .72f * heat) * Lerp(.56f, 1.15f, (tongue + 1) / 3f);
                Flame(behind, root, scale * (.22f + .055f * tongue) * grow, crown * grow,
                    Sin(age * 3.7f + seed * 8f + tongue) * scale * .44f, age + seed, heat);
            }
            float rising = Repeat(age * .67f + seed, 1f);
            Vector3 mote = foot + Polar(seed * PI * 2f, rising * .88f);
            mote.z = scale * (.64f + rising * 1.68f);
            if (index % 3 == 0)
                Mist(behind, mote, new Vector3(.42f, 0f, .80f), scale * .91f, scale * .56f,
                    age + seed * 11f, Ash, grow * (.36f + rising * .14f));
            Spark(behind, mote, .061f + seed * .076f, Fire.Core, grow * (1f - rising));
        }
        Flame(front, anchor, .56f * open * opacity, (1.05f + 1.25f * beat) * open * opacity,
            Sin(age * 5f) * .51f, age, .57f + beat * .43f);
    }

    /// <summary>让贴地与离地的云都复用触地扬尘的翻卷层次。</summary>
    internal static void Mist(PixelWorldCanvas canvas, Vector3 center, Vector3 direction, float length,
        float width, float age, ArtPalette palette, float opacity)
    {
        if (opacity < .015f || length < .055f || width < .055f) return;
        Vector2 point = Pixel(center);
        Vector2 axis = (Pixel(center + direction) - point).normalized;
        if (axis.sqrMagnitude < .01f) axis = Vector2.right;
        Vector2 along = axis * (Density * length);
        Vector2 across = Vector2.Perpendicular(axis) * (Density * width);
        float curl = .5f + .5f * Sin(age * 3.7f);
        PixelMistFold.Draw(canvas, point, along, across, along * .24f, palette.Dark, palette.Mid,
            palette.Bright, opacity, curl);
        PixelMistFold.Draw(canvas, point - along * .37f + across * .50f, along * .53f, across * -.74f,
            along * .12f, palette.Dark, palette.Bright, palette.Core, opacity * .60f, 1f - curl);
    }

    /// <summary>器炉和阵域共用炎柱的火舌，宽度和高度按世界格计算。</summary>
    internal static void Flame(PixelWorldCanvas canvas, Vector3 root, float halfWidth, float height,
        float lean, float age, float heat, float density = Density)
    {
        if (height < .11f || halfWidth < .05f) return;
        Vector2 point = Pixel(root) * (density / Density);
        float reach = (halfWidth * 2.1f + Abs(lean)) * density + 2f;
        float pixels = height * density;
        canvas.SpellInk(PixelSpellInk.PillarBody, new Rect(point.x - reach, point.y - pixels,
            reach * 2f, pixels + 1.5f), new Vector4(point.x, point.y, pixels, halfWidth * density),
            new Vector4(lean * density, .5f - heat * .4f, heat * .53f, age));
    }
}
