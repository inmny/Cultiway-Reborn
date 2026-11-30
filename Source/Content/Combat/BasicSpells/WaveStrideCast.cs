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
    internal const float Windup = .085f, Travel = .38f, Recovery = .19f;

    /// <summary>当前一渡的目标、任务许可与浪墙外观。</summary>
    private readonly ActiveAbilityTarget waveOrder = order;
    private readonly SpellAppearance waveAppearance = appearance;

    /// <summary>本招暂时取得的站姿和高度控制。</summary>
    private BodyControlLease stance;

    /// <summary>两代共用的脚下水花和浪墙。</summary>
    private WaveStrideDrawing drawing;

    /// <summary>点选路线、左右方向、最后一次确认的脚点和干岸。</summary>
    private Vector2 origin, destination, forward, foot, lastBank;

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
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward, controlsHeight: true);
        if (stance == null) return;
        Own(stance);

        StopWalking(Source, forward);
        PlaceFoot(origin, 0f);
        drawing = Own(new WaveStrideDrawing(Root, Map, origin, destination, waveAppearance, waveOrder.WorldScope,
            AbilityId, unchecked((int)Id)));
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
            drawing.NoteWater(foot, next, water.Enter, water.Leave, previous, time);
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
        foot = point;
        height = rise;
        MoveFoot(Source, Map, point, rise);
    }

    /// <summary>停止旧寻路与跳步，按新路线转身。</summary>
    /// <param name="actor">已取得站姿控制的人物。</param>
    /// <param name="forward">行进方向。</param>
    internal static void StopWalking(Actor actor, Vector2 forward)
    {
        PathFinder.Instance.Cancel(actor);
        actor.stopMovement();
        actor._jump_time = 0f;
        if (actor.asset.can_flip && Mathf.Abs(forward.x) > .01f) actor.setFlip(forward.x > 0f);
    }

    /// <summary>把已经验证的脚点同步给原版人物、地块与渲染。</summary>
    /// <param name="actor">已取得站姿控制的人物。</param>
    /// <param name="map">本次施放所属的地图。</param>
    /// <param name="point">实际到达的坐标。</param>
    /// <param name="rise">踏浪暂时维持的离地高度。</param>
    internal static void MoveFoot(Actor actor, MapBox map, Vector2 point, float rise)
    {
        actor.current_position = point;
        actor.position_height = rise;
        actor.setCurrentTile(TileAt(map, point));
        actor.dirty_current_tile = true;
        actor.findCurrentTile(pCheckNeighbours: false);
        actor.move_jump_offset = Vector2.zero;
        actor.checkIsInLiquid();
        actor.updatePos();
    }

    /// <summary>沿用共用的原版整身画法。</summary>
    /// <param name="actor">原版正在绘制的人物。</param>
    /// <param name="renderer">原版整身画面。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && OwnsFoot && WaveStrideDrawing.PaintBody(renderer, forward, time / Windup,
            launchedAt < 0f ? -1f : (time - launchedAt) / Travel, landedAt < 0f ? -1f : (time - landedAt) / Recovery);

    /// <summary>画真实脚点下的水花，并保留原有的浪墙观测。</summary>
    private void DrawWater() => drawing.Draw(foot, time, landedAt, Recovery, ReportGrandWave);

    /// <summary>记录巨相浪墙长成时的实际宽高。</summary>
    /// <param name="point">浪墙的水中根点。</param>
    /// <param name="width">左右两翼的总宽。</param>
    /// <param name="peak">两翼中最高的一点。</param>
    private void ReportGrandWave(Vector2 point, float width, float peak) =>
        Report("踏浪巨相展幅", point, time, forward, kind: EffectEventKind.Active, strength: width, height: peak);

    /// <summary>有新障碍就止步。脚下仍是水时，只沿仍畅通的原路退回最后一个干岸脚点。</summary>
    private void StopAtBank()
    {
        Report("踏浪受阻", foot, time, forward, kind: EffectEventKind.Interrupted, height: height);
        if (CanReturnToBank(Source, Map, foot, lastBank, waveOrder.WorldScope))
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
        if (Map == World.world && height > 0f && OwnsFoot) ClearFootHeight(Source);
    }

    /// <summary>仅撤掉踏浪保留的高度。外力已接管时由外力处理。</summary>
    /// <param name="actor">仍在原脚点且保留本招高度的人物。</param>
    internal static void ClearFootHeight(Actor actor)
    {
        if (actor.under_forces || actor.isInAir() || ConstructedActorImpulse.Owns(actor)) return;

        actor.position_height = 0f;
        actor.dirty_current_tile = true;
        actor.checkIsInLiquid();
        actor.updatePos();
    }
}
