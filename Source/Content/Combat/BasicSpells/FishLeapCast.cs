using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版浅水蹬出，短跃到点选的岸边，并把整身控制交还给原人物。</summary>
/// <param name="order">点选的脚点和任务许可。</param>
/// <param name="speed">主位指定的飞行速度倍率。</param>
/// <param name="appearance">本次水唇的巨相及增长时长。</param>
/// <param name="returning">本段是否沿岸滑回浅水。</param>
internal sealed partial class FishLeapCast(ActiveAbilityTarget order, float speed = 1f,
    SpellAppearance appearance = default, bool returning = false) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FishLeap", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new BasicSpellPattern("#9ce4eb")
        {
            MaxParts = 3,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = Windup,
            Results = [SpellResultKind.Arrived],
            CanTraversePart = CanTraversePart,
            Create = (input, aim, part, look, _) => Create(input, aim, part.Slot.Power, look, part.Slot.Index),
        },
    };

    /// <summary>基础法术登记、地块许可和实录使用的编号。</summary>
    internal const string AbilityId = "basic.fish_leap";

    /// <summary>基础法术入口一次支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>从实际脚点到点选干岸的最远距离，单位为地块。</summary>
    internal const float Range = 2.25f;

    /// <summary>泳姿收身、跃起和贴岸回正的世界秒数，以及离水的最高高度。</summary>
    internal const float Windup = .10f, Flight = .31f, Recovery = .17f, Peak = .66f;

    /// <summary>滑回浅水时贴地行进，入水后多留一拍稳定泳姿。</summary>
    internal const float ReturnTravel = .34f, ReturnRecovery = .24f;

    /// <summary>本次离水到压岸的时长，由脚点推进和人物动作共用。</summary>
    private readonly float flightTime = (returning ? ReturnTravel : Flight) / speed;

    /// <summary>与原版走路、下落和其他招式共用的站姿凭据。</summary>
    private BodyControlLease stance;
    private FishLeapDrawing drawing;

    /// <summary>实起点、点选终点、方向、最近一次实际脚点，以及上一块已经通过的地面的脚点。</summary>
    private Vector2 origin, destination, forward, foot, previousTileFoot;

    /// <summary>本次确认的世界时间、脚点高度、真正离水和真正压岸的时刻。</summary>
    private float time, height, launchedAt = -1f, landedAt = -1f;

    /// <summary>原人物及其脚点和高度仍归本次动作控制。</summary>
    private bool TracksPose => stance?.IsHeld == true && SourceAlive &&
        Source.current_position.Equals(foot) && Source.position_height == height;

    /// <summary>由共用入口用实际施术者复核点选条件；失败时退回本次支付。</summary>
    /// <param name="input">共用入口交付的实际施术者。</param>
    /// <param name="target">点选的脚点和任务许可。</param>
    internal static FishLeapCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f);

    /// <summary>沿用原术的浅水到干岸检查，以本次主位速度起跳。</summary>
    /// <param name="input">共用入口交付的实际施术者。</param>
    /// <param name="target">点选的干岸脚点和任务许可。</param>
    /// <param name="speed">实际跃起后的飞行速度倍率。</param>
    /// <param name="look">水唇的巨相资料。</param>
    /// <param name="index">从零开始的路线段号。原术从浅水起跳。</param>
    private static FishLeapCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float speed,
        SpellAppearance look = default, int index = 0) =>
        CanTraversePart(input.Source, input.Source.current_position, target, index)
            ? new FishLeapCast(target, speed, look, (index & 1) != 0)
            : null;

    /// <summary>沿用短跃的站姿控制，停下旧寻路，保留原版浅水泳姿。</summary>
    /// <param name="input">共用入口交付的本次施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = foot = previousTileFoot = Source.current_position;
        destination = order.Position;
        forward = (destination - origin).normalized;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward, controlsHeight: true);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source._jump_time = 0f;
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        PlaceFoot(origin, 0f);
        drawing = Own(new FishLeapDrawing(Root, origin, destination, returning, flightTime, unchecked((int)Id), appearance));
        Report(returning ? "鱼跃回水收身" : "鱼跃收身", foot, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>依次核对人物归属、当前岸线，再推进起跃和落岸。写脚点前先检查剩余路线。</summary>
    /// <param name="elapsed">从受理到现在经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance == null)
        {
            Cancel();
            return;
        }
        if (!TracksPose || !CanMove(Source) || order.WorldScope?.IsValid() == false)
        {
            Report("鱼跃中断", Source.current_position, elapsed, forward,
                kind: EffectEventKind.Interrupted, height: Source.position_height);
            Cancel();
            return;
        }

        drawing.Draw(foot, height, time, launchedAt, landedAt);
        if (elapsed <= time) return;
        time = elapsed;
        WorldTile current = TileAt(Map, foot);
        bool shoreChanged = landedAt >= 0f
            ? !MatchesFooting(current, returning)
            : launchedAt < 0f && !MatchesFooting(current, !returning) ||
              !MatchesFooting(TileAt(Map, destination), returning) ||
              !RouteIsOpen(Source, Map, foot, destination, order.WorldScope, towardsWater: returning);
        if (shoreChanged || !CanSupport(Source, current, foot))
        {
            StopAtSafeFoot(current);
            return;
        }

        if (landedAt >= 0f)
        {
            if (time - landedAt >= (returning ? ReturnRecovery : Recovery))
            {
                stance.Dispose();
                Report(returning ? "鱼跃回水稳身" : "鱼跃归还控制", foot, time, forward,
                    kind: EffectEventKind.Completed);
                Complete();
            }
            return;
        }

        if (launchedAt < 0f)
        {
            if (time < Windup) return;
            launchedAt = time;
            PlaceFoot(origin, returning ? 0f : .09f);
            Report(returning ? "鱼跃滑下岸沿" : "鱼跃出水", foot, time, forward,
                kind: EffectEventKind.Released, height: height);
            return;
        }

        float progress = Mathf.Clamp01((time - launchedAt) / flightTime);
        float travel = progress * (1.32f - .32f * progress);
        Vector2 next = progress < 1f ? Vector2.Lerp(origin, destination, travel) : destination;
        WorldTile nextTile = TileAt(Map, next);
        if (nextTile != current) previousTileFoot = foot;
        PlaceFoot(next, returning ? 0f : (1f - progress) * (.09f + (4f * Peak - .18f) * progress));
        if (returning && !IsShallow(current) && IsShallow(nextTile))
            Report("鱼跃脚入浅水", foot, time, forward, kind: EffectEventKind.Contact);
        if (progress < 1f) return;

        landedAt = time;
        Report(returning ? "鱼跃回到浅水" : "鱼跃落岸", foot, time, forward, kind: EffectEventKind.Contact);
        if (!returning)
        {
            if (appearance.Target > 1f)
                FishLeapBankWash.StartWash(Map, Root, foot, forward, Mathf.Min(12f, appearance.At(time, appearance.Seconds)));
            ReportResult(SpellResultKind.Arrived, Source.current_position, forward, Source.id,
                height: Source.position_height);
        }
    }

    /// <summary>原版整身按真实高度与浅水状态切换，从同一个入口更新脚点。</summary>
    /// <param name="point">已检查的地图脚点。</param>
    /// <param name="rise">实际离地高度。</param>
    private void PlaceFoot(Vector2 point, float rise)
    {
        Source.current_position = foot = point;
        Source.position_height = height = rise;
        WorldTile tile = TileAt(Map, point);
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>遇阻先在最近已经走通的脚点落下。脚下被封时，只往回走到上一处仍安全的脚点。</summary>
    /// <param name="current">现在实际脚下的格子。</param>
    private void StopAtSafeFoot(WorldTile current)
    {
        Report("鱼跃受阻", foot, time, forward, kind: EffectEventKind.Interrupted, height: height);
        WorldTile previous = TileAt(Map, previousTileFoot);
        if (!CanSupport(Source, current, foot) && previous != current &&
            CanSupport(Source, previous, previousTileFoot) &&
            RouteIsOpen(Source, Map, foot, previousTileFoot, order.WorldScope, current))
        {
            PlaceFoot(previousTileFoot, 0f);
            Report("鱼跃退回安全点", foot, time, -forward);
        }
        Cancel();
        Report("鱼跃归还控制", foot, time, forward);
    }

    /// <summary>只收回本次仍掌握的高度。外来的受力、飞行或已换世界时交回原入口。</summary>
    protected override void OnCancel()
    {
        if (Map == World.world && TracksPose && !Source.under_forces && !Source.isInAir() &&
            !ConstructedActorImpulse.Owns(Source))
            PlaceFoot(foot, 0f);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && TracksPose && FishLeapDrawing.PaintPose(renderer, forward, time, launchedAt, landedAt,
            flightTime, returning);
}
