using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂接管原人物的脚点与高度，沿检查过的地面路线完成一次短跳。</summary>
/// <param name="order">正式施放入口给出的点选位置和任务许可。</param>
/// <param name="appearance">落岩外形的大小和增长时间。</param>
internal sealed partial class StoneHopCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneHop", "element_root/earth",
        Cost, Range, 0f, target => new StoneHopCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new("#c7a58b")
        {
            Release = Windup,
            CanTraverse = (actor, from, aim) => CanTraverse(actor, from, aim),
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (_, aim, _, look, _) => new StoneHopCast(aim, look),
        },
    };

    /// <summary>正式编号，供地面许可及实录使用。</summary>
    internal const string AbilityId = "basic.stone_hop";

    /// <summary>由共用入口在受理时支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>从实际脚点量出的最短与最长距离，单位为地块。</summary>
    internal const float MinRange = 1f, Range = 2.8f;

    /// <summary>压身、受阻后垂直落下和落地回正所用的世界秒数。</summary>
    internal const float Windup = .11f, BlockedFall = .10f, Recovery = .23f;

    /// <summary>实际起点、点选终点、行进方向和最近写入的地面脚点。</summary>
    private Vector2 origin, destination, forward, position;

    /// <summary>本次取得的站姿与高度控制。</summary>
    private BodyControlLease stance;

    /// <summary>动作时间、原定飞行时长、最高点和最近写入的实际高度。</summary>
    private float time, flightTime, peak, height;

    /// <summary>实际起脚、受阻与着地的时点，负值表示尚未发生。</summary>
    private float launchedAt = -1f, blockedAt = -1f, landedAt = -1f;

    /// <summary>被拦下时的实际高度，用于在同一脚点收完下落。</summary>
    private float blockedHeight;

    /// <summary>站姿仍属于本次施放，且原人物的脚点与高度未被接管。</summary>
    private bool TracksPose => stance?.IsHeld == true && SourceAlive &&
        Source.current_position.Equals(position) && Source.position_height == height;

    /// <summary>取得站姿、停止旧寻路，锁住真实起点和要走的方向。</summary>
    /// <param name="input">共用施放入口交付的来源和瞄准资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        if (!CanReach(Source, order)) return;
        origin = position = Source.current_position;
        destination = order.Position;
        Vector2 offset = destination - origin;
        forward = offset.normalized;
        flightTime = TimeFor(offset.magnitude);
        peak = PeakFor(offset.magnitude);
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward, controlsHeight: true);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source._jump_time = 0f;
        Source.checkFlipAgainstTargetPosition(destination);
        PlaceFoot(origin, 0f);
        CreateDrawing();
        Report("跃岩压身", origin, time, forward, kind: EffectEventKind.Preparing);
    }

    internal static float TimeFor(float distance) => Mathf.Lerp(.28f, .36f, Mathf.InverseLerp(MinRange, Range, distance));
    internal static float PeakFor(float distance) => Mathf.Lerp(.45f, .8f, Mathf.InverseLerp(MinRange, Range, distance));

    /// <summary>先核对人物归属，再依次处理起脚、飞行与实际落地后的回正。</summary>
    /// <param name="elapsed">从本次施放受理起算的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!TracksPose || !CanHop(Source) || order.WorldScope?.IsValid() == false)
        {
            if (stance != null) Interrupt(elapsed);
            else Cancel();
            return;
        }

        DrawGround();
        if (elapsed <= time) return;
        time = elapsed;
        if (landedAt >= 0f)
        {
            if (time - landedAt >= Recovery)
            {
                stance.Dispose();
                Report("跃岩归还控制", position, time, forward, kind: EffectEventKind.Completed);
                Complete();
            }
            return;
        }

        if (launchedAt < 0f)
        {
            if (time < Windup) return;
            if (!RouteIsOpen(Source, Map, position, destination, order.WorldScope))
            {
                Interrupt(time);
                return;
            }
            launchedAt = time;
            Report("跃岩起脚", origin, time, forward, kind: EffectEventKind.Released);
            return;
        }

        if (blockedAt >= 0f)
        {
            float fall = Mathf.Clamp01((time - blockedAt) / BlockedFall);
            if (fall >= 1f) Land(position);
            else PlaceFoot(position, blockedHeight * (1f - fall * fall));
            return;
        }

        float progress = Mathf.Clamp01((time - launchedAt) / flightTime);
        Vector2 next = Vector2.Lerp(origin, destination, progress);
        if (!RouteIsOpen(Source, Map, position, next, order.WorldScope))
        {
            if (height <= 0f || !LandingAllowed(Source, Map, position, order.WorldScope))
            {
                Interrupt(time);
                return;
            }
            blockedAt = time;
            blockedHeight = height;
            Report("跃岩路线受阻", position, time, forward, kind: EffectEventKind.Interrupted, height: height);
            return;
        }

        if (progress >= 1f) Land(next);
        else PlaceFoot(next, 4f * peak * progress * (1f - progress));
    }

    /// <summary>落脚前回查这里仍可站立，写回真实脚点后才交付落地尘的时点。</summary>
    /// <param name="point">这次实际可到达的地面位置。</param>
    private void Land(Vector2 point)
    {
        if (!LandingAllowed(Source, Map, point, order.WorldScope))
        {
            Interrupt(time);
            return;
        }
        PlaceFoot(point, 0f);
        landedAt = time;
        Report("跃岩落地", position, time, forward, kind: EffectEventKind.Contact);
        if (blockedAt < 0f)
            ReportResult(SpellResultKind.Arrived, Source.current_position, forward, Source.id,
                height: Source.position_height);
    }

    /// <summary>写回原版实际人物。地图脚点与原版的离地高度各自更新。</summary>
    /// <param name="point">本次已经通过检查的地图位置。</param>
    /// <param name="rise">脚底距地面的实际高度。</param>
    private void PlaceFoot(Vector2 point, float rise)
    {
        Source.current_position = position = point;
        Source.position_height = height = rise;
        WorldTile tile = TileAt(Map, point);
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>中断只报告人物当时的真实位置，随即归还站姿和画层。</summary>
    /// <param name="elapsed">发现中断时的世界秒数。</param>
    private void Interrupt(float elapsed)
    {
        if (Map == World.world && SourceAlive)
            Report("跃岩中断", Source.current_position, elapsed, forward,
                kind: EffectEventKind.Interrupted, height: Source.position_height);
        Cancel();
    }

    /// <summary>退出时清掉仍属于本招的高度。外来的受力与飞行交给原控制者。</summary>
    protected override void OnCancel()
    {
        if (Map != World.world || height <= 0f || !TracksPose || Source.under_forces || Source.isInAir() ||
            ConstructedActorImpulse.Owns(Source)) return;
        Source.position_height = 0f;
        Source.checkIsInLiquid();
        Source.updatePos();
    }
}
