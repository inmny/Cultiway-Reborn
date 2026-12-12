using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>接触闪光退掉以后，翻土和裂痕再留一会。</summary>
    private const float ImpactTraceLife = 1.18f;
    /// <summary>每段回旋只在扫过地表后的短时间里扬尘和留印。</summary>
    private const float SweepTraceLife = .63f;
    /// <summary>沿兵器路径每隔固定距离采一处，避免帧率决定碎屑密度。</summary>
    private const float SweepSpacing = .22f;

    /// <summary>用实际地表选出暗痕、本色和碎屑亮边。</summary>
    private readonly struct GroundColor(string dark, string soil, string rim, string dust)
    {
        internal readonly string Dark = dark, Soil = soil, Rim = rim, Dust = dust;
    }
    /// <summary>两种常见地表的亮暗材料色。</summary>
    private static readonly GroundColor Road = new("#544035", "#92755F", "#E6CAA9", "#D7B694");
    private static readonly GroundColor Turf = new("#4A3821", "#815831", "#C6A163", "#BC9F65");
    /// <summary>每束裂痕或尘浪都有自己的方向和障碍限制。</summary>
    private readonly struct GroundRay(Vector2 direction, float reach, GroundColor color)
    {
        internal readonly Vector2 Direction = direction;
        internal readonly float Reach = reach;
        internal readonly GroundColor Color = color;
    }
    /// <summary>只在落点确认时采集地形，后续余势沿当时可达的范围展开。</summary>
    private sealed class GroundImpact(Vector2 point, Vector2 forward, double at, GroundColor color, GroundRay[] rays)
    {
        internal readonly Vector2 Point = point, Forward = forward;
        internal readonly double At = at;
        internal readonly GroundColor Color = color;
        internal readonly GroundRay[] Rays = rays;
    }
    /// <summary>一段低扫留下的地表和兵器的实际行进方向。</summary>
    private readonly struct GroundTrace(Vector2 point, Vector2 along, float at, float strength, GroundColor color)
    {
        internal readonly Vector2 Point = point, Along = along;
        internal readonly float At = at, Strength = strength;
        internal readonly GroundColor Color = color;
    }

    /// <summary>从已经确认的一次兵器触地读取，不随人物移动。</summary>
    private GroundImpact impactSurface;
    /// <summary>只在实际出现近地扫动时才占用地面留痕缓冲。</summary>
    private List<GroundTrace> groundTraces;
    /// <summary>上一次有效扫动和还没足够下一格取样的距离。</summary>
    private StrokeSample? previousGroundSample;
    private float sweepRemainder;
    /// <summary>录像每个作用段只标记第一次确有尘屑的时间。</summary>
    private int reportedGroundStage = int.MinValue;
    /// <summary>碎片与浪头共用同一份顶点草稿，画布在提交时复制。</summary>
    private readonly Vector2[] chipFace = new Vector2[3];

    /// <summary>按落点、攻势和可达地块冻结冲击范围。盾只向前，斜坠的锤集中在印坑边上。</summary>
    private static float RadiusFor(string weapon, bool dive) => weapon switch
        {
            "shield" => KnightShieldImpact.Radius,
            "hammer" => dive ? KnightHammerImpact.DiveRadius : KnightHammerImpact.Radius,
            _ => dive ? KnightLancerTechniques.SkyfallRadius : KnightSpearChain.GroundRadius,
        };

    internal float GroundRadius => RadiusFor(weapon, maneuver == KnightManeuver.Skyfall);

    internal void CaptureGroundImpact(Vector2 point, Vector2 forward, double time, Core.SubWorlds.Runtime.SubWorldCombat scene = null)
    {
        bool shield = weapon == "shield", dive = maneuver == KnightManeuver.Skyfall;
        float radius = GroundRadius;
        forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector2.right;
        int count = shield ? 10 : 14;
        float halfAngle = shield ? KnightShieldImpact.HalfAngle * Mathf.Deg2Rad : Mathf.PI;
        float heading = Mathf.Atan2(forward.y, forward.x);
        var rays = new GroundRay[count];
        for (int index = 0; index < count; index++)
        {
            float angle = heading + halfAngle * (2f * (index + .3f + Grain(index) * .4f) / count - 1f);
            Vector2 outward = new(Mathf.Cos(angle), Mathf.Sin(angle));
            float wanted = radius * Mathf.Lerp(.65f, 1f, Grain(index + 23));
            float reach = 0f;
            if (scene != null)
            {
                for (float step = .2f; step <= wanted; step += .2f)
                {
                    if (scene.Wall(Vector2Int.FloorToInt(point + outward * step))) break;
                    reach = step;
                }
                rays[index] = new GroundRay(outward, reach, Turf);
                continue;
            }
            WorldTile tile = GroundCoverageV4.At(point);
            int samples = Mathf.CeilToInt(wanted / .20f);
            for (int step = 1; step <= samples; step++)
            {
                float distance = wanted * step / samples;
                var next = GroundCoverageV4.At(point + outward * distance);
                if (!GroundCoverageV4.OpenGround(next) || next.Type.damage_units) break;
                reach = distance;
                tile = next;
            }
            rays[index] = new GroundRay(outward, reach, GroundColorAt(tile));
        }
        impactSurface = new GroundImpact(point, forward, time, scene != null ? Turf : GroundColorAt(GroundCoverageV4.At(point)), rays);
    }

    /// <summary>先压出暗痕，再让地表短片与碎屑依次起落。长一点的裂痕仍贴在原落点。</summary>
    private void DrawGroundImpact(float age)
    {
        var impact = impactSurface;
        bool shield = weapon == "shield";
        bool plunge = maneuver == KnightManeuver.Skyfall;
        bool spear = weapon == "spear";
        float fade = 1f - SmoothRange(.46f, ImpactTraceLife, age);
        float flash = 1f - SmoothRange(.025f, .18f, age);
        float reachTime = shield ? .22f : plunge ? .15f : .28f;
        Vector2 heading = CanvasDirection(impact.Forward);
        Vector2 center = Pixel(impact.Point);
        Vector2 cross = new(-heading.y, heading.x);
        float width = (shield ? .46f : spear ? .17f : plunge ? .31f : .38f) * CanvasDensity;
        ground.Disc(center, width * 1.22f, width * .74f, impact.Color.Soil, .68f * fade);
        ground.Bar(center - cross * width * .8f, center + cross * width * .85f, width * .67f,
            impact.Color.Dark, .93f * fade);
        if (flash > 0f)
            ground.Bar(center - cross * width * .64f, center + cross * width * .72f, 1.3f + flash * 1.7f,
                shield || spear ? colors.Light : impact.Color.Rim, flash);

        for (int i = 0; i < impact.Rays.Length; i++)
        {
            var ray = impact.Rays[i];
            if (ray.Reach <= .06f) continue;
            float delay = .009f * (i % 4);
            if (age < delay) continue;
            float progress = PixelMotion.EaseOut((age - delay) / reachTime);
            float reach = ray.Reach * CanvasDensity;
            Vector2 outward = CanvasDirection(ray.Direction);
            Vector2 side = new(-outward.y, outward.x);
            float offset = Grain(i + 95) - .5f;
            float stretch = reach * progress;
            Vector2 start = center + outward * stretch * .13f;
            Vector2 near = center + (outward * .30f + side * offset * .28f) * stretch;
            Vector2 fold = center + (outward * .63f - side * offset * .16f) * stretch;
            Vector2 end = center + outward * (reach * progress);
            if (i % 3 != 1 && progress > .19f)
            {
                float weight = i % 3 == 0 ? 2.5f : 1.65f;
                ground.Bar(start, near, weight, ray.Color.Dark, fade * .84f);
                ground.Bar(near, fold, weight * .74f, ray.Color.Dark, fade * .79f);
                ground.Bar(fold, end, weight * .42f, ray.Color.Dark, fade * .84f);
                GroundTriangle(near, fold, near + (fold - near) * .34f + side * weight * 1.8f, ray.Color.Soil, fade * .66f);
                ground.Bar(near + side * 1.35f, Vector2.Lerp(near, fold, .57f) + side, .86f, ray.Color.Rim, fade * .61f);
                if (i % 3 == 0 && progress > .52f)
                    ground.Bar(near, Vector2.Lerp(near, fold, .85f) + side * (3.1f + Mathf.Abs(offset) * 6f),
                        1.03f, ray.Color.Dark, fade * .69f);
            }

            float wave = 1f - SmoothRange(.07f, shield ? .32f : .39f, age - delay);
            if (wave > 0f)
            {
                // 迎力的一棱先亮，后面的地表逐块起伏，不画等厚的整圈。
                float lip = Mathf.Min(reach * .24f, 3.3f + Grain(i + 67) * 4f) * Mathf.Clamp01(progress * 2.3f);
                Vector2 frontA = end - side * lip;
                Vector2 frontB = end + side * (lip * .66f);
                GroundTriangle(frontA, frontB, end - outward * lip * 1.68f, ray.Color.Soil, wave * .91f);
                ground.Bar(frontA, frontB, 1.45f + (i % 3 == 0 ? 1.25f * wave : 0f),
                    i % 4 == 0 && (spear || shield) ? colors.Body : ray.Color.Rim, wave);
            }

            if (i % 3 == 2) continue;
            float chipAge = age - delay - .022f;
            float life = .33f + Grain(i + 42) * .20f;
            if (chipAge < 0f || chipAge >= life) continue;
            float jump = chipAge / life;
            float rise = 4f * jump * (1f - jump) * (plunge ? .77f : shield ? .33f : .47f);
            Vector2 place = impact.Point + ray.Direction * (ray.Reach * (.19f + .76f * PixelMotion.EaseOut(jump)));
            Vector2 lifted = Pixel(new Vector3(place.x, place.y, rise));
            float chip = 1.8f + Grain(i + 38) * 2.9f;
            DrawGroundChip(lifted, outward, chip, ray.Color, 1f - SmoothRange(.56f, 1f, jump));
            if (i % 2 == 0)
            {
                Vector2 dust = Pixel(place) - outward * chip;
                ground.Disc(dust, chip + jump * 4f, chip * .55f + jump * 2f, ray.Color.Dust,
                    (1f - jump) * .47f);
            }
        }
    }

    /// <summary>用低处锋面和实际行进取样。扫过空地也能卷尘，踏在空中或出收势便停止。</summary>
    private void TraceGround(in StrokeSample sample)
    {
        if (maneuver is not (KnightManeuver.Sweep or KnightManeuver.CloseSweep or KnightManeuver.Whirl) &&
            !(maneuver == KnightManeuver.CheckAdvance && weapon is "spear" or "sword") &&
            !(maneuver == KnightManeuver.Withdraw && weapon == "axe")) return;
        if (Source.position_height > .18f)
        {
            previousGroundSample = null;
            return;
        }
        var before = previousGroundSample;
        previousGroundSample = sample;
        if (before == null || sample.At - before.Value.At > .10f)
        {
            sweepRemainder = 0f;
            return;
        }
        Vector2 segment = sample.Tip - before.Value.Tip;
        float length = segment.magnitude;
        if (length <= .001f) return;
        Vector2 heading = segment / length;
        float markAt = SweepSpacing - sweepRemainder;
        sweepRemainder = Mathf.Repeat(length + sweepRemainder, SweepSpacing);
        float heightLimit = maneuver == KnightManeuver.Whirl ? 1.16f : .90f;
        for (int i = 0; i < 6 && markAt <= length; i++, markAt += SweepSpacing)
        {
            Vector3 point = Vector3.Lerp(before.Value.Tip, sample.Tip, markAt / length);
            if (point.z > heightLimit) continue;
            var tile = GroundCoverageV4.At(point);
            if (!GroundCoverageV4.OpenGround(tile) || !KnightTechniqueRuntimeService.IsStraightPathClear(foot, point)) continue;
            float strength = Mathf.Lerp(1f, .54f, Mathf.Clamp01(point.z / heightLimit));
            groundTraces ??= new List<GroundTrace>(32);
            if (groundTraces.Count >= 32) groundTraces.RemoveAt(0);
            groundTraces.Add(new GroundTrace(point, heading, sample.At, strength, GroundColorAt(tile)));
            if (PixelFxExport.Recording && reportedGroundStage != sample.Stage)
            {
                Report("KnightGroundSweep", point, sample.At, heading, strength: strength);
                reportedGroundStage = sample.Stage;
            }
        }
    }

    /// <summary>清掉过时的扫痕，只保留这一招最近经过的地块。</summary>
    private void TrimGroundTraces(float elapsed)
    {
        if (groundTraces == null) return;
        int count = 0;
        while (count < groundTraces.Count && elapsed - groundTraces[count].At >= SweepTraceLife) count++;
        if (count > 0) groundTraces.RemoveRange(0, count);
    }

    /// <summary>尘屑顺着锋面切向飞出，暗痕和尘尾留在实际扫过的位置。</summary>
    private void DrawGroundTraces(float elapsed)
    {
        if (groundTraces == null) return;
        foreach (var trace in groundTraces)
        {
            float age = elapsed - trace.At;
            Vector2 at = Pixel(trace.Point), along = CanvasDirection(trace.Along);
            Vector2 side = new(-along.y, along.x);
            float mark = (1f - SmoothRange(.18f, SweepTraceLife, age)) * trace.Strength;
            float dust = (1f - SmoothRange(.074f, .41f, age)) * trace.Strength;
            ground.Bar(at - along * 3.9f - side * 1.5f, at + along * 2.05f, 2.7f, trace.Color.Dark, mark * .65f);
            ground.Bar(at - along * 2.2f + side, at + along * 2.45f + side, 1.15f, trace.Color.Rim, mark * .65f);
            if (dust <= 0f) continue;
            int seed = Mathf.FloorToInt(trace.Point.x * 16) * 31 + Mathf.FloorToInt(trace.Point.y * 16);
            float scatter = Grain(seed);
            float drift = PixelMotion.EaseOut(age / .39f) * (3.5f + scatter * 7f);
            Vector2 plume = at + along * drift + side * ((scatter - .5f) * drift);
            ground.Disc(plume, 3.3f + drift * .41f, 1.75f + drift * .32f, trace.Color.Dust, dust * .63f);
            if (scatter > .41f)
                DrawGroundChip(plume - Vector2.down * (age * (54f - age * 137f)), along, 2.2f + scatter * 1.2f,
                    trace.Color, dust);
        }
    }

    /// <summary>在现有画层用一个暗实块和一面亮棱画碎屑。</summary>
    private void DrawGroundChip(Vector2 point, Vector2 direction, float size, GroundColor color, float fade)
    {
        Vector2 side = new(-direction.y, direction.x);
        Vector2 edge = point + direction * size;
        Vector2 corner = point + side * size * .67f;
        chipFace[0] = point - side * size * .68f;
        chipFace[1] = edge;
        chipFace[2] = corner;
        air.Poly(color.Dark, fade, chipFace);
        air.Bar(corner, edge, 1.35f, color.Rim, fade * .92f);
    }

    /// <summary>不另分配散开的地表三角形。</summary>
    private void GroundTriangle(Vector2 a, Vector2 b, Vector2 c, string color, float fade)
    {
        chipFace[0] = a;
        chipFace[1] = b;
        chipFace[2] = c;
        ground.Poly(color, fade, chipFace);
    }

    /// <summary>铺路崩出浅硬棱，草土用暗褐土块和黄尘。</summary>
    private static GroundColor GroundColorAt(WorldTile tile) => tile.top_type == TopTileLibrary.road ? Road : Turf;

    /// <summary>同一个落点的碎屑、裂隙和亮棱始终取同样的细节。</summary>
    private float Grain(int index) => PixelMotion.Noise((int)castId, index);

    /// <summary>世界秒数落在指定范围内时平滑推进。</summary>
    private static float SmoothRange(float from, float until, float at) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, until, at));
}
