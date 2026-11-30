using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>往点选方向推出一道贴地折雷，只有前沿经过时会接触敌人。</summary>
/// <param name="order">本次施放的倍率、伤害归属和地块许可。</param>
/// <param name="reachScale">地面折雷行程与半宽的倍率。</param>
/// <param name="appearance">折雷竖脊的大小与生长时长。</param>
/// <param name="sharedTargets">启用整阵去重时，各拍共用的受击记录。</param>
internal sealed partial class CrawlingBoltCast(ActiveAbilityTarget order, float reachScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets sharedTargets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CrawlingBolt", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, target => new CrawlingBoltCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#79b8ff")
        {
            Release = ReleaseAt, Power = true, Scale = true, Once = true, VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.Damage, SpellResultKind.Arrived],
            Create = (_, aim, part, look, targets) => new CrawlingBoltCast(aim, part.Slot.Scale, look, targets),
        },
    };

    /// <summary>供基础法术登记的编号、灵力消耗和最大前缘距离。</summary>
    internal const string AbilityId = "basic.crawling_bolt";
    internal const float Cost = 6f, Range = 6f;

    /// <summary>出手时点、分段走完后的最晚余光寿命和单次基础雷伤。</summary>
    internal const float ReleaseAt = .09f, TrailLife = .19f, BaseDamage = 16f;

    /// <summary>贴地前沿最宽处的半径，单位为地块。</summary>
    internal const float HalfWidth = .22f;

    /// <summary>巨相允许一列折脊从雷头后方举起，再逐段倒回地面。</summary>
    private bool Grand => appearance.Target > 1f;
    private float TrailDuration => Grand ? CrawlingBoltDrawing.GrandTrailLife : TrailLife;
    private float FlashDuration => Grand ? CrawlingBoltDrawing.GrandFlashLife : CrawlingBoltDrawing.FlashLife;

    /// <summary>巨相将折线的纵深拉开，半宽独立由阵位大小决定。</summary>
    private float PathScale => reachScale * (Grand ? 1.65f : 1f);

    /// <summary>从脚下锁定的地面起点、推出方向和实际结束位置。</summary>
    private Vector2 origin, forward, stopPoint;

    /// <summary>固定的折线点和与之对应的当前推进段。</summary>
    private readonly CrawlingBoltPath path = new();
    private int segment;

    /// <summary>当前施放时钟、已停止扫掠的时点和本次世界时间起点。</summary>
    private float time, stopAt = -1f;
    private double startedAt;

    /// <summary>敌我范围、标准受击资料、未回执数以及退出状态。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private int pending;
    private bool released, stopped;

    /// <summary>已经推出的雷线自行走完和散尽。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定点选方向，同点点选时沿用人物面向。</summary>
    /// <param name="input">基础法术入口的方向和敌我资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        origin = Source.current_position;
        Vector2 aim = input.Target - origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        drawing = Own(new CrawlingBoltDrawing(Root, OpenAt, Seed, reachScale, appearance));
        Report("流雷起势", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>按实际时间切开跨过折点的帧，每段先查地块，再结算过了的敌人，最后画到已达位置。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (!released)
        {
            origin = Source.current_position;
            if (elapsed >= ReleaseAt) Release();
        }

        if (stopAt < 0f)
        {
            CaptureBodies();
            float from = Mathf.Max(time, ReleaseAt);
            while (released && stopAt < 0f && from < elapsed)
            {
                float knotAt = KnotTime(segment + 1);
                float to = Mathf.Min(elapsed, knotAt);
                Sweep(from, to, elapsed);
                from = to;
                if (stopAt >= 0f || to < knotAt) break;
                if (++segment == CrawlingBoltPath.Segments)
                {
                    EndSweep(to, path.End, "流雷力尽", EffectEventKind.Recovering);
                    ReportResult(SpellResultKind.Arrived, stopPoint, forward);
                }
            }
            RememberBodies();
        }

        time = elapsed;
        if (stopAt >= 0f && time >= stopAt + TrailDuration && pending == 0 &&
            (flashes.Count == 0 || time >= flashes[^1].At + FlashDuration))
        {
            Report("流雷散尽", stopPoint, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(path, origin, forward, time, stopAt, released, flashes);
    }

    /// <summary>离手时冻结这次路线。折点的小变化随施放编号固定，首尾沿瞄准方向。</summary>
    private void Release()
    {
        released = true;
        path.Set(origin, forward, Seed, reachScale, PathScale);
        Report("流雷推出", origin, ReleaseAt, forward, kind: EffectEventKind.Released, strength: HalfWidth * 2f * reachScale);
    }

    /// <summary>折点在本次施放中的时点。</summary>
    /// <param name="index">从起点开始的折点序号。</param>
    private float KnotTime(int index) => path.KnotTime(index);

    /// <summary>在同一折段内取真实前沿的位置和宽度，碰撞及画布共用。</summary>
    /// <param name="index">当前折段的起点序号。</param>
    /// <param name="at">本次施放的世界秒数。</param>
    private (Vector2 Point, float Width) Sample(int index, float at) => path.Sample(index, at);

    /// <summary>把贴地前沿交给已有连续扫掠。圆芯落在离地一个半径处，底缘贴着地面。</summary>
    /// <param name="point">前沿实际经过的地图位置。</param>
    /// <param name="width">前沿的半宽。</param>
    internal static AbilityCapsule Front(Vector2 point, float width)
    {
        Vector3 centre = new(point.x, point.y, width);
        return new AbilityCapsule(0, centre, centre, width, null);
    }

    /// <summary>钉住真实止步位置，此后只剩局部余光。</summary>
    /// <param name="at">止步时点。</param>
    /// <param name="point">地块触点或正常行程末端的中心。</param>
    /// <param name="phase">实录中的结束缘由。</param>
    /// <param name="kind">结束缘由对应的事件类型。</param>
    private void EndSweep(float at, Vector2 point, string phase, EffectEventKind kind)
    {
        stopAt = at;
        stopPoint = point;
        Report(phase, point, at, forward, kind: kind);
    }

    /// <summary>同世界取消时记录位置，退出后的受击回执不再刷新旧画布。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
        {
            Vector2 point = stopAt >= 0f ? stopPoint : released ? Sample(segment, time).Point : origin;
            Report("流雷中止", point, time, forward, kind: EffectEventKind.Interrupted);
        }
    }
}

internal sealed class CrawlingBoltPath
{
    private static readonly (float At, float Ahead, float Across, float Width)[] Knots =
    [
        (0f, 0f, 0f, 0f),
        (.042f, .68f, .05f, .15f),
        (.088f, 1.38f, -.26f, CrawlingBoltCast.HalfWidth),
        (.136f, 2.07f, .31f, .15f),
        (.174f, 2.64f, -.29f, CrawlingBoltCast.HalfWidth),
        (.216f, 3.35f, -.11f, .14f),
        (.252f, 4.08f, .30f, .20f),
        (.306f, 4.83f, -.27f, .15f),
        (.360f, CrawlingBoltCast.Range - CrawlingBoltCast.HalfWidth, 0f, CrawlingBoltCast.HalfWidth)
    ];

    private readonly Vector2[] points = new Vector2[Knots.Length];
    private float width;
    private float length;
    internal static int Segments => Knots.Length - 1;
    internal Vector2 Centre { get; private set; }
    internal Vector2 End => points[^1];
    internal float EndAt => KnotTime(Segments);

    internal void Set(Vector2 origin, Vector2 forward, int seed, float width, float length)
    {
        this.width = width;
        this.length = length;
        Centre = origin + forward * (CrawlingBoltCast.Range * .5f * length);
        Vector2 side = new(-forward.y, forward.x);
        float handedness = (seed & 1) == 0 ? 1f : -1f;
        for (int index = 0; index < points.Length; index++)
        {
            var knot = Knots[index];
            float bend = knot.Across * handedness * Mathf.Lerp(.84f, 1.12f, PixelMotion.Noise(seed, index));
            points[index] = origin + forward * (knot.Ahead * length) + side * (bend * width);
        }
    }

    internal float KnotTime(int index) => CrawlingBoltCast.ReleaseAt + Knots[index].At * length;

    internal (Vector2 Point, float Width) Sample(int index, float at)
    {
        float part = Mathf.InverseLerp(KnotTime(index), KnotTime(index + 1), at);
        return (Vector2.Lerp(points[index], points[index + 1], part),
            Mathf.Lerp(Knots[index].Width, Knots[index + 1].Width, part) * width);
    }
}
