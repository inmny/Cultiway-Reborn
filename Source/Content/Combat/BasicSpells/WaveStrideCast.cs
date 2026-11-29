using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>接管原版人物的脚点，贴着水面滑到点选的干岸。</summary>
/// <param name="order">点选的地图坐标和任务许可。</param>
/// <param name="appearance">浪墙的外观倍率与增长时长。</param>
internal sealed partial class WaveStrideCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaveStride", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        Ready = CanStart,
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new("#A1EEE4")
        {
            CanTraverse = (actor, from, aim) => CanTraverse(actor, from, aim),
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, _, look, _) => new WaveStrideCast(aim, look),
        },
    };

    /// <summary>登记和任务许可共用的法术编号。</summary>
    internal const string AbilityId = "basic.wave_stride";

    /// <summary>由基础法术入口支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>相对真实起脚点的距离范围，单位为地块。</summary>
    internal const float MinRange = 2f, Range = 2.6f;

    /// <summary>收身、滑行和压岸各阶段的世界秒数。</summary>
    private const float Windup = .085f, Travel = .38f, Recovery = .19f;

    /// <summary>当前一渡的目标、任务许可与浪墙外观。</summary>
    private readonly ActiveAbilityTarget waveOrder = order;
    private readonly SpellAppearance waveAppearance = appearance;

    /// <summary>本招暂时取得的站姿和高度控制。</summary>
    private BodyControlLease stance;

    /// <summary>点选路线、左右方向、最后一次确认的脚点和干岸。</summary>
    private Vector2 origin, destination, forward, side, foot, lastBank;

    /// <summary>最近推进的时点、高度，以及实际起脚、触水和压岸的时点。</summary>
    private float time, height, launchedAt = -1f, wetAt = -1f, landedAt = -1f;

    /// <summary>脚点经过浅水以后是否已到达干地。</summary>
    private bool leftWater;

    /// <summary>原人物、脚点和高度仍属于本次控制。</summary>
    private bool OwnsFoot => stance?.IsHeld == true && SourceAlive &&
        Source.current_position.Equals(foot) && Source.position_height == height;

    /// <summary>正式入口复核点选条件，失效时由支付入口退回灵力。</summary>
    /// <param name="input">共用入口交付的实际施术者。</param>
    /// <param name="target">点选的地图坐标和任务许可。</param>
    internal static WaveStrideCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanReach(input.Source, target) ? new WaveStrideCast(target) : null;

    /// <summary>取得站姿，停止旧寻路，用原版整身朝向新的行进方向。</summary>
    /// <param name="input">共用入口交付的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = foot = lastBank = Source.current_position;
        destination = waveOrder.Position;
        forward = (destination - origin).normalized;
        side = new Vector2(-forward.y, forward.x);
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward, controlsHeight: true);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source._jump_time = 0f;
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        PlaceFoot(origin, 0f);
        CreateDrawing();
        Report("踏浪收身", foot, time, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>核对控制，再推进收身、滑行和压岸。每段通过之后才写回脚点。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance == null)
        {
            Cancel();
            return;
        }
        if (!OwnsFoot || !CanGlide(Source) || waveOrder.WorldScope?.IsValid() == false)
        {
            Report("踏浪中断", Source.current_position, elapsed, forward,
                kind: EffectEventKind.Interrupted, height: Source.position_height);
            Cancel();
            return;
        }
        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;

        if (landedAt >= 0f)
        {
            if (time - landedAt < Recovery)
            {
                DrawWater();
                return;
            }
            stance.Dispose();
            Report("踏浪归还控制", foot, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        if (launchedAt < 0f)
        {
            if (time < Windup) return;
            if (!CrossingIsOpen(Source, Map, foot, destination, waveOrder.WorldScope))
            {
                StopAtBank();
                return;
            }
            launchedAt = time;
            Report("踏浪起脚", foot, time, forward, kind: EffectEventKind.Released);
            return;
        }

        Glide(previous);
        if (!Ended) DrawWater();
    }

    /// <summary>沿直线扫过当前小段，从确认触水的部分取浪头和尾屑的位置。</summary>
    /// <param name="previous">上一轮已确认的世界秒数。</param>
    private void Glide(float previous)
    {
        float progress = Mathf.Clamp01((time - launchedAt) / Travel);
        float distance = progress * progress * (3f - 2f * progress);
        Vector2 next = progress >= 1f ? destination : Vector2.Lerp(origin, destination, distance);
        if (!PathIsOpen(Source, Map, foot, next, waveOrder.WorldScope, out var water) ||
            water.Leave > water.Enter && leftWater ||
            progress >= 1f && (!Dry(TileAt(Map, next)) || wetAt < 0f && water.Leave <= water.Enter))
        {
            StopAtBank();
            return;
        }

        if (water.Leave > water.Enter)
        {
            Vector2 entry = Vector2.Lerp(foot, next, water.Enter);
            if (wetAt < 0f)
            {
                wetAt = Mathf.Lerp(previous, time, water.Enter);
                Report("踏浪触水", entry, wetAt, forward, kind: EffectEventKind.Contact);
            }
            ScatterWake(foot, next, water.Enter, water.Leave, previous);
            if (grandSurface != null) waterRoot = Vector2.Lerp(foot, next, (water.Enter + water.Leave) * .5f);
        }

        bool dry = Dry(TileAt(Map, next));
        float rise = dry ? 0f : .065f + .025f * Mathf.Sin(Mathf.PI * progress);
        PlaceFoot(next, rise);
        if (dry)
        {
            lastBank = foot;
            leftWater = wetAt >= 0f;
        }
        if (progress < 1f) return;

        landedAt = time;
        Report("踏浪压岸", foot, time, forward, kind: EffectEventKind.Contact);
        ReportResult(SpellResultKind.Arrived, Source.current_position, forward, Source.id,
            height: Source.position_height);
    }

    /// <summary>写回已通过检查的脚点。越水时以极低的高度保住原版全身，脚下仍是真实浅水格。</summary>
    /// <param name="point">真实到达的地图坐标。</param>
    /// <param name="rise">原版离地高度。</param>
    private void PlaceFoot(Vector2 point, float rise)
    {
        Source.current_position = foot = point;
        Source.position_height = height = rise;
        Source.setCurrentTile(TileAt(Map, point));
        Source.dirty_current_tile = true;
        Source.findCurrentTile(pCheckNeighbours: false);
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>有新障碍就止步。脚下仍是水时，只沿仍畅通的原路退回最后一个干岸脚点。</summary>
    private void StopAtBank()
    {
        Report("踏浪受阻", foot, time, forward, kind: EffectEventKind.Interrupted, height: height);
        if (!Dry(TileAt(Map, foot)) && Dry(TileAt(Map, lastBank)) &&
            PathIsOpen(Source, Map, foot, lastBank, waveOrder.WorldScope, out _))
        {
            PlaceFoot(lastBank, 0f);
            Report("踏浪退岸", foot, time, -forward);
        }
        Cancel();
        Report("踏浪归还控制", foot, time, forward);
    }

    /// <summary>撤掉仍属于本招的临时高度。外来的受力、飞行和位置交给它们原有的控制者。</summary>
    protected override void OnCancel()
    {
        if (Map != World.world || height <= 0f || !OwnsFoot || Source.under_forces ||
            Source.isInAir() || ConstructedActorImpulse.Owns(Source)) return;

        Source.position_height = 0f;
        Source.dirty_current_tile = true;
        Source.checkIsInLiquid();
        Source.updatePos();
    }
}
