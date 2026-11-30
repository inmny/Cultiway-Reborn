using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点名一名真正离地的敌人，合拢风面后送出一次下压力。</summary>
/// <param name="order">点选对象、攻击阵营和地块许可。</param>
/// <param name="drawPower">将空中目标向施术者身前卷近的强度。</param>
/// <param name="appearance">风面外观的倍率和展开时间。</param>
internal sealed class DowndraftCast(ActiveAbilityTarget order, float drawPower = 0f, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Downdraft", "skills/purification_wave",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#a9bbc9")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Effect = Windup,
            Results = [SpellResultKind.GroundContact],
            Create = CreatePatternPart,
        },
    };

    /// <summary>登记编号、灵力消耗和水平点选距离。</summary>
    internal const string AbilityId = "basic.downdraft";
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>合拢、收风和观察实际落地的世界秒数。</summary>
    internal const float Windup = .24f, Fade = .20f, LandingWatch = .45f;

    /// <summary>厚云压扁后留出的收风时间。</summary>
    internal const float BankFade = .46f;

    /// <summary>目标无抗力时追加的向下及卷近速度。</summary>
    private const float DownSpeed = 5f, DrawSpeed = 3.6f;

    /// <summary>记住点名时的身份，避免对象池换人后碰到另一个单位。</summary>
    private readonly Actor target = (Actor)order.Object;
    private ActorData targetData;
    private long targetId;
    private Kingdom kingdom;

    /// <summary>画层、由体型决定的半宽，以及本次风面最后落笔的世界点。</summary>
    private DowndraftDrawing drawing;
    private float width;
    private Vector3 point;

    /// <summary>施放时钟、实际触点的时刻和命中后观察到的落地状态。</summary>
    private float time, resolvedAt = -1f;
    private bool struck, landed;

    /// <summary>卷近生效时，镜头和落地结果使用的朝向。</summary>
    private Vector2 drawDirection;

    /// <summary>结果已确定时，风面可自行收完。</summary>
    protected override bool SurvivesSource => resolvedAt >= 0f;

    /// <summary>支付前检查点选的敌意、脚高、范围和可受力条件。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">点选人物及本次许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && request.Object is Actor { data: not null } actor &&
        actor.position_height > 0f &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        SkillTargetRelationResolver.IsHostile(source, actor, request.AttackKingdom) &&
        Allows(World.world, request, actor.current_position) && CanReceiveForce(actor);

    /// <summary>供基础法术登记使用，拒绝无效点选。</summary>
    /// <param name="input">共用入口交付的施术者与攻击阵营。</param>
    /// <param name="request">本次实际点选。</param>
    internal static DowndraftCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new DowndraftCast(request) : null;

    /// <summary>额外灵力用于把空中敌人卷近。普通阵位沿用直压。</summary>
    /// <param name="input">本次施术者和攻击阵营。</param>
    /// <param name="aim">阵位实际点名的人物。</param>
    /// <param name="part">阵位的费用和主阵资料。</param>
    /// <param name="appearance">整阵使用的外观。</param>
    /// <param name="targets">整阵的人物记录。</param>
    private static DowndraftCast CreatePatternPart(PixelWorldCastInput input, ActiveAbilityTarget aim,
        SpellPatternPart part, SpellAppearance appearance, SpellPatternTargets targets) =>
        CanTarget(input.Source, aim)
            ? new DowndraftCast(aim, Mathf.Max(0f, part.Slot.Power - 1f), appearance)
            : null;

    /// <summary>取得原版脚点，在可达一侧露出第一批孔隙。</summary>
    /// <param name="input">共用入口交付的攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        targetData = target.data;
        targetId = target.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        width = Mathf.Clamp(SpatialActorPose.Height(target) * .62f, .63f, .90f);
        Vector3 foot = SpatialActorPose.Foot(target);
        Vector3 origin = AimOrigin();
        point = FirstWall(Map, origin, foot, out Vector3 wall) ? wall : foot;
        drawing = Own(new DowndraftDrawing(Root, appearance));
        Note("压云起势", point, EffectEventKind.Preparing);
        drawing.Gather(point, width, 0f);
    }

    /// <summary>一直读实际脚点。先裁到最早的阻挡，随后核对离地条件，最后才可送力。</summary>
    /// <param name="elapsed">起势以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt >= 0f)
        {
            Recover();
            return;
        }

        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (target.data != targetData || !SkillTargetRelationResolver.IsHostile(Source, target, kingdom))
        {
            Resolve(point, "压云目标失效空收", EffectEventKind.Recovering);
            return;
        }

        Vector3 foot = SpatialActorPose.Foot(target);
        Vector3 origin = AimOrigin();
        float distance = Vector2.Distance(origin, foot);
        Vector3 limit = distance > Range ? Vector3.Lerp(origin, foot, Range / distance) : foot;
        if (FirstWall(Map, origin, limit, out Vector3 wall))
            Resolve(wall, "压云遇墙空收", EffectEventKind.Clash);
        else if (distance > Range)
            Resolve(limit, "压云出界空收", EffectEventKind.Recovering);
        else if (!(foot.z > 0f))
            Resolve(foot, "压云提前落地空收", EffectEventKind.Recovering);
        else if (!Allows(Map, order, foot) || !CanReceiveForce(target))
            Resolve(foot, "压云目标失效空收", EffectEventKind.Recovering);
        else if (elapsed >= Windup)
            Strike(foot);
        else
        {
            point = foot;
            drawing.Gather(point, width, elapsed / Windup);
        }
    }

    /// <summary>把下压和可选的卷近交给同一条受地形阻挡的重力轨迹。</summary>
    /// <param name="foot">结算前采到的真实脚点及离地高度。</param>
    private void Strike(Vector3 foot)
    {
        float change = PressDown(Map, Source, target, order, foot, drawPower, out drawDirection);
        struck = change > 0f;
        Resolve(foot, struck ? "压云命中" : "压云受力未成空收",
            struck ? EffectEventKind.Contact : EffectEventKind.Recovering, struck ? change : null);
    }

    internal static float PressDown(MapBox map, Actor source, Actor target, in ActiveAbilityTarget request, Vector3 foot,
        float drawPower, out Vector2 drawDirection)
    {
        drawDirection = Vector2.zero;
        float push = DownSpeed * Mathf.Clamp01(target.GetExtend().ForceResponseScale(source));
        if (!(push > 0f)) return 0f;
        Vector3 before = ConstructedActorImpulse.Velocity(target);
        if (target.asset.update_z && !ConstructedActorImpulse.Owns(target))
            before.z -= target.stats["mass"] * SimGlobals.m.gravity;
        Vector3 velocity = before;
        velocity.z = Mathf.Min(0f, before.z) - push;
        if (drawPower > 0f)
        {
            Vector2 towardSource = (Vector2)source.current_position - (Vector2)foot;
            Vector2 groundBias = towardSource.normalized;
            float speed = Mathf.Min(DrawSpeed * drawPower * (push / DownSpeed), towardSource.magnitude / LandingWatch);
            Vector2 expectedEnd = (Vector2)foot + groundBias * (speed * LandingWatch);
            if (Allows(map, request, expectedEnd))
            {
                velocity.x += groundBias.x * speed;
                velocity.y += groundBias.y * speed;
                drawDirection = speed > 0f ? groundBias : Vector2.zero;
            }
        }
        ConstructedActorImpulse.BeginDirected(target, velocity, 0f, ConstructedAbilityService.BodyTerrain);
        ConstructedAbilityService.NotifyActorChanged(target);
        return before.z - ConstructedActorImpulse.Velocity(target).z;
    }

    /// <summary>把唯一的命中或空收位置同时交给事件和画面。</summary>
    /// <param name="at">足点、范围边缘或第一次遇到的墙面。</param>
    /// <param name="phase">录像中的实际结果。</param>
    /// <param name="kind">对应的事件类别。</param>
    /// <param name="strength">命中时增加的向下世界速度。</param>
    private void Resolve(Vector3 at, string phase, EffectEventKind kind, float? strength = null)
    {
        point = at;
        resolvedAt = time;
        Note(phase, point, kind, strength);
        drawing.Settle(point, width, struck, 0f, drawDirection);
    }

    /// <summary>风留在原触点收拢。命中后短暂观察同一人物实际落地。</summary>
    private void Recover()
    {
        float age = time - resolvedAt;
        bool sameTarget = target.data == targetData && target.isAlive();
        if (struck && !landed && sameTarget && !target.under_forces && target.position_height == 0f)
        {
            landed = true;
            Vector3 foot = SpatialActorPose.Foot(target);
            Note("压云落地", foot, EffectEventKind.WorldResult);
            float drawn = Vector2.Dot((Vector2)foot - (Vector2)point, drawDirection);
            if (drawn > .05f)
                Note("压云卷近落地", foot, EffectEventKind.WorldResult, drawn);
            if (ObservesResults && SourceAlive && Allows(Map, order, foot) &&
                SkillTargetRelationResolver.IsHostile(Source, target, kingdom))
            {
                Vector2 forward = (Vector2)foot - (Vector2)point;
                if (forward == Vector2.zero)
                    forward = (Vector2)foot - (Vector2)Source.current_position;
                ReportResult(SpellResultKind.GroundContact, foot, forward.normalized, targetId, 1f);
            }
        }
        float fade = appearance.Target >= 4f ? BankFade : Fade;
        if (age >= fade && (!struck || landed || !sameTarget || age >= LandingWatch))
        {
            Note("压云散尽", point, EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Settle(point, width, struck, Mathf.Clamp01(age / fade), drawDirection);
    }

    /// <summary>从施术者当前的身前高度检查实际墙面。</summary>
    private Vector3 AimOrigin() =>
        SpatialActorPose.Foot(Source) + Vector3.forward * (SpatialActorPose.Height(Source) * .55f);

    /// <summary>复用三维接触检查，找点名线段最先碰到的原版墙面。</summary>
    /// <param name="from">施术者的起点。</param>
    /// <param name="to">目标脚点或距离上限。</param>
    /// <param name="point">落在第一面墙上的实际接触点。</param>
    internal static bool FirstWall(MapBox map, Vector3 from, Vector3 to, out Vector3 point)
    {
        Vector3 low = Vector3.Min(from, to), high = Vector3.Max(from, to);
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        float nearest = float.PositiveInfinity;
        point = default;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (map.GetTile(column, row)?.Type is not { block: true, block_height: > 0f } material) continue;
            float half = material.block_height * .5f;
            Vector3 center = new(column + .5f, row + .5f, half);
            var wall = new AbilityCapsule(0, center, center, 0f, null, halfExtents: new Vector3(.5f, .5f, half));
            if (!AbilityPairSweep.RayEntry(ray, wall, out float distance, out Vector3 touch, out _) ||
                distance >= nearest) continue;
            nearest = distance;
            point = touch;
        }
        return nearest < float.PositiveInfinity;
    }

    /// <summary>可接续普通腾空受力，仍由原有运动维护已经受承托或被其他动作控制的人物。</summary>
    /// <param name="actor">当前点选对象。</param>
    internal static bool CanReceiveForce(Actor actor) =>
        actor.asset.can_be_moved_by_powers && !actor.isImmovable() &&
        actor.stats["mass"] * SimGlobals.m.gravity > 0f && !BodyControlState.ControlsHeight(actor.id) &&
        !ConstructedActorImpulse.TryBody(actor.id, out _) && !ConstructedActorImpulse.TryGetSurface(actor, out _) &&
        !ConstructedActorImpulse.TryRadialFoot(actor.id, World.world.getCurWorldTime(), out _);

    /// <summary>只允许在当前世界和本次授权的地块上结算。</summary>
    /// <param name="map">本次施放所属世界。</param>
    /// <param name="request">携带地块许可的点选。</param>
    /// <param name="point">需要核对的地面位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>外部中止时留下最后的世界点，画布随共用生命周期回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Note("压云中止", point, EffectEventKind.Interrupted);
    }

    /// <summary>把实际高度写进事件的三维世界点。</summary>
    /// <param name="phase">本次发生的阶段。</param>
    /// <param name="at">阶段对应的真实世界点。</param>
    /// <param name="kind">录像事件类别。</param>
    /// <param name="strength">命中时实际增加的向下世界速度。</param>
    private void Note(string phase, Vector3 at, EffectEventKind kind, float? strength = null) =>
        Report(phase, at, time, Vector2.zero, targetId, kind: kind, strength: strength, height: at.z);
}
