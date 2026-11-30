using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从站稳的脚点抛出金索，钉地并拉紧后沿直线迈到点选处。</summary>
/// <param name="order">点选的地图坐标和任务许可。</param>
/// <param name="appearance">金索的外观倍率和展开时间。</param>
internal sealed class GrappleStepCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GrappleStep", "element_root/iron",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new("#dec47a")
        {
            Release = Windup,
            CanTraverse = (actor, from, aim) => CanTraverse(actor, from, aim),
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, aim, _, look, _) =>
                CanReach(input.Source, aim) ? new GrappleStepCast(aim, look) : null,
        },
    };

    /// <summary>基础法术登记、地面许可和事件记录共用的编号。</summary>
    internal const string AbilityId = "basic.grapple_step";

    /// <summary>受理时由基础法术入口支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>从真实脚点到点选坐标的最短和最长距离，单位为地块。</summary>
    internal const float MinRange = 1.2f, Range = 2.4f;

    /// <summary>容许地图坐标相减时的舍入误差，避免恰好在距离边界的点选被拒绝。</summary>
    private const float PointPrecision = .0001f;

    /// <summary>收身、出索、拉紧、掠行与收索各自所需的世界秒数。</summary>
    internal const float Windup = .07f, CastTime = .11f, TightenTime = .08f, StepTime = .26f, RecoverTime = .14f;

    /// <summary>真实起点、目标、方向，以及最近写回原人物的脚点。</summary>
    private Vector2 origin, destination, forward, foot;

    /// <summary>本次实际取得的站姿控制，离开施放时随画层一同释放。</summary>
    private BodyControlLease stance;

    /// <summary>观察当前动作的像素画层。</summary>
    private GrappleStepDrawing drawing;

    /// <summary>实际推进的世界秒数和各阶段开始的时点。负值表示阶段尚未发生。</summary>
    private float time, thrownAt = -1f, pinnedAt = -1f, pulledAt = -1f, landedAt = -1f;

    /// <summary>原人物仍由本次站姿控制，且仍留在本次最后写入的脚点。</summary>
    private bool HoldsFoot => stance?.IsHeld == true && SourceAlive && CanStand(Source) &&
        Source.current_position.Equals(foot);

    /// <summary>支付前检查站姿、点地距离及整段地面路线。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">玩家选定的坐标和任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        source != null && CanTraverse(source, source.current_position, target);

    /// <summary>以给定脚点为起点，检查钉索点是否也是实际可达的脚点。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="from">这一段实际或计划的起点。</param>
    /// <param name="target">作为钉索点和落脚点的坐标，以及任务许可。</param>
    internal static bool CanTraverse(Actor source, Vector2 from, in ActiveAbilityTarget target, string ability = AbilityId)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanStand(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        float distance = (end - from).magnitude;
        return distance >= MinRange - PointPrecision && distance <= Range + PointPrecision &&
            WindStepCast.GroundStepPathIsOpen(source, map, from, end, target.WorldScope, ability);
    }

    /// <summary>供登记调用的工厂。选点已失效时让支付入口撤销扣费。</summary>
    /// <param name="input">共用施放入口交付的原人物。</param>
    /// <param name="target">实际点选位置与任务许可。</param>
    internal static GrappleStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanReach(input.Source, target) ? new GrappleStepCast(target) : null;

    /// <summary>沿用地面步法的站稳条件，外来推动时把人物交还给原控制。</summary>
    /// <param name="actor">实际施术者。</param>
    private static bool CanStand(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    /// <summary>接管站姿和朝向，停止旧寻路，从真实脚边起势。</summary>
    /// <param name="input">共用施放入口交付的人物和点选资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = foot = Source.current_position;
        destination = order.Position;
        forward = (destination - origin).normalized;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        Source.move_jump_offset = Vector2.zero;
        Source.updatePos();

        drawing = Own(new GrappleStepDrawing(Root, origin, destination, forward, SpatialActorPose.Height(Source),
            appearance));
        Draw();
        Report("搭索收身", foot, time, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>核对脚点和控制，再依次推进抛出、钉入、拉紧、落脚及归还。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance == null)
        {
            Cancel();
            return;
        }
        if (!HoldsFoot || order.WorldScope?.IsValid() == false)
        {
            Interrupt("搭索中断", elapsed);
            return;
        }

        if (elapsed <= time) return;
        Draw();
        time = elapsed;
        if (landedAt >= 0f)
        {
            if (time - landedAt < RecoverTime) return;
            stance.Dispose();
            Report("搭索归还控制", foot, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (!WindStepCast.GroundStepPathIsOpen(Source, Map, foot, destination, order.WorldScope, AbilityId))
        {
            Interrupt("搭索路线受阻", time);
            return;
        }

        if (thrownAt < 0f)
        {
            if (time < Windup) return;
            thrownAt = time;
            Report("搭索出手", foot, time, forward, kind: EffectEventKind.Released);
            return;
        }
        if (pinnedAt < 0f)
        {
            if (time - thrownAt < CastTime) return;
            pinnedAt = time;
            Report("搭索钉入", destination, time, forward, kind: EffectEventKind.Contact);
            return;
        }
        if (pulledAt < 0f)
        {
            if (time - pinnedAt < TightenTime) return;
            pulledAt = time;
            Report("搭索拉紧", destination, time, forward, kind: EffectEventKind.Active);
            return;
        }

        float travel = Mathf.InverseLerp(pulledAt, pulledAt + StepTime, time);
        PlaceFoot(travel >= 1f ? destination : Vector2.Lerp(origin, destination, Mathf.SmoothStep(0f, 1f, travel)));
        if (travel < 1f) return;

        landedAt = time;
        Report("搭索落脚", foot, time, forward, kind: EffectEventKind.Marker);
        ReportResult(SpellResultKind.Arrived, Source.current_position, forward, Source.id,
            height: Source.position_height);
        Report("搭索松索", foot, time, forward, kind: EffectEventKind.Recovering);
    }

    /// <summary>将已检查过的真实脚点写入原人物和地图地块。</summary>
    /// <param name="point">这次移动到达的地图坐标。</param>
    private void PlaceFoot(Vector2 point)
    {
        foot = Source.current_position = point;
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>在真实脚点中断，立即归还本次控制并收走画层。</summary>
    /// <param name="phase">中断的原因。</param>
    /// <param name="elapsed">发现中断的世界秒数。</param>
    private void Interrupt(string phase, float elapsed)
    {
        Vector2 point = Source.current_position;
        stance.Dispose();
        Report(phase, point, elapsed, forward, kind: EffectEventKind.Interrupted);
        Cancel();
    }

    /// <summary>用原版的整张人物贴图表现收身、承受拉力、掠行和回正。</summary>
    /// <param name="actor">原版这次要绘制的人物。</param>
    /// <param name="renderer">人物的原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !HoldsFoot || renderer.sprite == null) return false;

        float load = Mathf.InverseLerp(0f, Windup, time) * (1f - Mathf.InverseLerp(Windup, Windup + .07f, time));
        float brace = pinnedAt < 0f ? 0f : pulledAt < 0f ? Mathf.InverseLerp(pinnedAt, pinnedAt + TightenTime, time) :
            1f - Mathf.InverseLerp(pulledAt, pulledAt + .07f, time);
        float drive = pulledAt < 0f || landedAt >= 0f ? 0f :
            Mathf.Sin(Mathf.PI * Mathf.InverseLerp(pulledAt, pulledAt + StepTime, time));
        float brake = landedAt < 0f ? 0f : 1f - Mathf.InverseLerp(landedAt, landedAt + RecoverTime, time);
        return PaintPose(renderer, forward, load, brace, drive, brake);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float load, float brace, float drive, float brake)
    {
        if (renderer.sprite == null) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .62f;
        Vector2 shift = forward * (shoulder * (.32f * drive + .11f * brake - .15f * load - .18f * brace));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * (.14f * load + .08f * brace + .12f * brake)),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    /// <summary>用原版本帧已画过的真实脚点和已确认的阶段画金索。</summary>
    private void Draw()
    {
        float windup = Mathf.InverseLerp(0f, Windup, time);
        float flight = thrownAt < 0f ? -1f : Mathf.InverseLerp(thrownAt, thrownAt + CastTime, time);
        float pinAge = pinnedAt < 0f ? -1f : time - pinnedAt;
        float tension = pulledAt >= 0f ? 1f : Mathf.InverseLerp(0f, TightenTime, pinAge);
        float recoil = landedAt < 0f ? -1f : Mathf.InverseLerp(landedAt, landedAt + RecoverTime, time);
        drawing.Draw(foot, windup, flight, pinAge, tension, recoil, time);
    }
}
