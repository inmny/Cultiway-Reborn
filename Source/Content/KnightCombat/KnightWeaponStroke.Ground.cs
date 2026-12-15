using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using Ink = Cultiway.Content.Combat.SkillV4.SpellSourceRuntime.Ink;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>接触闪光退掉以后，翻土和裂痕再留一会。</summary>
    private const float ImpactLife = 1.18f;
    /// <summary>沿兵器路径每隔固定距离采一处，避免帧率决定碎屑密度。</summary>
    private const float SweepSpacing = .22f;

    /// <summary>每束裂痕或尘浪都有自己的方向和障碍限制。</summary>
    private readonly struct GroundRay(Vector2 direction, float reach, Ink color)
    {
        internal readonly Vector2 Direction = direction;
        internal readonly float Reach = reach;
        internal readonly Ink Color = color;
    }
    /// <summary>只在落点确认时采集地形，后续余势沿当时可达的范围展开。</summary>
    private sealed class GroundImpact(Vector2 point, Vector2 forward, double at, Ink color, GroundRay[] rays)
    {
        internal readonly Vector2 Point = point, Forward = forward;
        internal readonly double At = at;
        internal readonly Ink Color = color;
        internal readonly GroundRay[] Rays = rays;
    }
    /// <summary>从已经确认的一次兵器触地读取，不随人物移动。</summary>
    private GroundImpact impactSurface;
    /// <summary>上一次有效扫动和还没足够下一格取样的距离。</summary>
    private StrokeSample? previousGroundSample;
    private float sweepRemainder;
    /// <summary>录像每个作用段只标记首次有效低扫，关闭余势也能核对轨迹。</summary>
    private int reportedGroundStage = int.MinValue;
    /// <summary>裂口与浪头共用同一份顶点草稿，画布在提交时复制。</summary>
    private readonly Vector2[] groundFace = new Vector2[3];

    /// <summary>按落点、攻势和可达地块冻结冲击范围。盾只向前，斜坠的锤集中在印坑边上。</summary>
    private static float RadiusFor(string weapon, bool dive) => weapon switch
        {
            "shield" => KnightShieldImpact.Radius,
            "hammer" => dive ? KnightHammerImpact.DiveRadius : KnightHammerImpact.Radius,
            _ => dive ? KnightLancerTechniques.SkyfallRadius : KnightSpearChain.GroundRadius,
        };

    internal float GroundRadius => RadiusFor(weapon, maneuver == KnightManeuver.Skyfall);

    internal void CaptureGroundImpact(Vector2 point, Vector2 forward, double time, bool hasWorldFootprint = false)
    {
        if (impactSurface != null) return;
        bool shield = weapon == "shield";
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
                rays[index] = new GroundRay(outward, reach, SurfaceAftermath.Soil(false));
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
        // 共用落区由世界结算提交余势，构造动作和演武沿可达波面补足视觉触点。
        if (!hasWorldFootprint)
        {
            for (int i = 0; i < rays.Length; i++)
            {
                var ray = rays[i];
                if (ray.Reach <= .06f) continue;
                float distance = ray.Reach * Mathf.Lerp(.22f, .78f, Grain(i + 42));
                Disturb(point + ray.Direction * distance, ray.Direction, Mathf.Max(1f, radius - distance * .5f));
            }
        }
        impactSurface = new GroundImpact(point, forward, time, local ? SurfaceAftermath.Soil(false) : GroundColorAt(GroundCoverageV4.At(point)), rays);
    }

    /// <summary>兵器层保留触地闪光、破口与向外展开的波前。</summary>
    private void DrawGroundImpact(float age)
    {
        var impact = impactSurface;
        bool shield = weapon == "shield";
        bool plunge = maneuver == KnightManeuver.Skyfall;
        bool spear = weapon == "spear";
        bool marks = local || WorldInfluence.Allows(WorldImpact.Marks);
        float fade = marks ? 1f - SmoothRange(.46f, ImpactLife, age) : 0f;
        float flash = 1f - SmoothRange(.025f, .18f, age);
        float reachTime = shield ? .22f : plunge ? .15f : .28f;
        Vector2 heading = CanvasDirection(impact.Forward);
        Vector2 center = Pixel(impact.Point);
        Vector2 cross = new(-heading.y, heading.x);
        float width = (shield ? .46f : spear ? .17f : plunge ? .31f : .38f) * CanvasDensity;
        ground.Disc(center, width * 1.22f, width * .74f, impact.Color.Belly, .68f * fade);
        ground.Bar(center - cross * width * .8f, center + cross * width * .85f, width * .67f,
            impact.Color.Deep, .93f * fade);
        if (flash > 0f)
            ground.Bar(center - cross * width * .64f, center + cross * width * .72f, 1.3f + flash * 1.7f,
                shield || spear ? colors.Light : impact.Color.Ridge, flash);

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
            Vector2 end = center + outward * (reach * progress);
            if (fade > 0f && i % 3 != 1 && progress > .19f)
            {
                // 只在落点周围掀起错开的短裂口。波前可以抵达远处，裂口不跟着拉成放射线。
                float edge = Mathf.Min(reach * progress, CanvasDensity * (.28f + Grain(i + 95) * .54f));
                float bend = (Grain(i + 81) - .5f) * edge * .58f;
                Vector2 near = center + outward * edge * .19f;
                Vector2 fold = center + outward * edge * .62f + side * bend;
                Vector2 tip = center + outward * edge - side * bend * .24f;
                float weight = 1.1f + Grain(i + 27) * .84f;
                ground.Bar(near, fold, weight, ray.Color.Deep, fade * .72f);
                ground.Bar(fold, tip, weight * .6f, ray.Color.Deep, fade * .58f);
                GroundTriangle(near, fold, Vector2.Lerp(near, fold, .5f) + side * weight, ray.Color.Belly, fade * .65f);
                ground.Bar(fold + side, Vector2.Lerp(fold, tip, .68f) + side, .86f, ray.Color.Ridge, fade * .62f);
            }

            float wave = 1f - SmoothRange(.07f, shield ? .32f : .39f, age - delay);
            if (wave > 0f)
            {
                // 迎力的一棱先亮，后面的地表逐块起伏，不画等厚的整圈。
                float lip = Mathf.Min(reach * .24f, 3.3f + Grain(i + 67) * 4f) * Mathf.Clamp01(progress * 2.3f);
                Vector2 frontA = end - side * lip;
                Vector2 frontB = end + side * (lip * .66f);
                GroundTriangle(frontA, frontB, end - outward * lip * 1.68f, ray.Color.Belly, wave * .91f);
                ground.Bar(frontA, frontB, 1.45f + (i % 3 == 0 ? 1.25f * wave : 0f),
                    i % 4 == 0 && (spear || shield) ? colors.Body : ray.Color.Ridge, wave);
            }
        }
    }

    private void Disturb(Vector2 point, Vector2 direction, float power, bool dustOnly = false)
    {
        if (local) preview.Disturb(point, direction, power, dustOnly);
        else SurfaceAftermath.Disturb(point, direction, power, dustOnly);
    }

    /// <summary>用低处锋面和实际行进取样。扫过空地也能卷尘，踏在空中或出收势便停止。</summary>
    private void SweepSurface(in StrokeSample sample)
    {
        if (maneuver is not (KnightManeuver.Sweep or KnightManeuver.CloseSweep or KnightManeuver.Whirl or
            KnightManeuver.CheckAdvance or KnightManeuver.Withdraw)) return;
        if (Height > .18f)
        {
            previousGroundSample = null;
            return;
        }
        var before = previousGroundSample;
        previousGroundSample = sample;
        if (before == null || before.Value.Stage != sample.Stage || sample.At - before.Value.At > .10f)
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
            if (point.z > heightLimit || !ClearTo(point)) continue;
            float strength = Mathf.Lerp(1f, .54f, Mathf.Clamp01(point.z / heightLimit));
            Disturb(point, heading, strength);
            if (!local && PixelFxExport.Recording && reportedGroundStage != sample.Stage)
            {
                Report("KnightGroundSweep", point, sample.At, heading, strength: strength);
                reportedGroundStage = sample.Stage;
            }
        }
    }

    private bool ClearTo(Vector2 point)
    {
        if (!local) return KnightTechniqueRuntimeService.IsStraightPathClear(foot, point);
        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(foot, point) * 2f));
        for (int i = 1; i <= samples; i++)
            if (scene.Wall(Vector2Int.FloorToInt(Vector2.Lerp(foot, point, i / (float)samples)))) return false;
        return true;
    }

    /// <summary>不另分配散开的地表三角形。</summary>
    private void GroundTriangle(Vector2 a, Vector2 b, Vector2 c, string color, float fade)
    {
        groundFace[0] = a;
        groundFace[1] = b;
        groundFace[2] = c;
        ground.Poly(color, fade, groundFace);
    }

    /// <summary>道路裂口偏灰，草土露出暗褐土层。</summary>
    private static Ink GroundColorAt(WorldTile tile) => SurfaceAftermath.Soil(tile.top_type == TopTileLibrary.road);

    /// <summary>同一个落点的裂隙和亮棱始终取同样的细节。</summary>
    private float Grain(int index) => PixelMotion.Noise((int)castId, index);

    /// <summary>世界秒数落在指定范围内时平滑推进。</summary>
    private static float SmoothRange(float from, float until, float at) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, until, at));
}
