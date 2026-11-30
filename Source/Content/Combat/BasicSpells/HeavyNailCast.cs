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

/// <summary>在一名近处敌人的脚前斜磕一次铁钉，回读实际扣掉的普通体力。</summary>
/// <param name="order">点选人物、攻击阵营和本次地块许可。</param>
/// <param name="target">已通过受理检查的原版人物。</param>
/// <param name="pinGait">实扣体力后是否再拖慢对方步子。</param>
/// <param name="appearance">本阵位的巨相尺寸和成形用时。</param>
internal sealed class HeavyNailCast(ActiveAbilityTarget order, Actor target, bool pinGait = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HeavyNail", "element_root/iron",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d7e2e5")
        {
            Release = ReleaseAt,
            Effect = ContactAt,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, request, part, look, _) => CanTarget(input.Source, request)
                ? new HeavyNailCast(request, (Actor)request.Object, part.Slot.Primary && part.Slot.Power >= 2f, look)
                : null,
        },
    };

    /// <summary>基础法术的编号、灵力代价和最远点选距离。</summary>
    internal const string AbilityId = "basic.heavy_nail";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>一次磕击最多扣掉的普通体力。</summary>
    internal const int MaxStaminaLoss = 8;

    /// <summary>踏步受拖累的持续秒数。</summary>
    private const float SlowTime = 1.4f;

    /// <summary>发力、触脚及两种收势所用的世界秒数。</summary>
    internal const float ReleaseAt = .13f, ContactAt = .24f;
    internal const float FinishAfter = .24f, EmptyAfter = .16f;

    /// <summary>巨钉多留出一拍举锤与碎铁落地的时间。</summary>
    private const float GrandTime = 2.15f;
    internal const float GrandFinishAfter = .62f;

    /// <summary>保留原人物和攻击阵营，避免对象复用时误扣另一个人的体力。</summary>
    private readonly ActorData targetData = target.data;
    private readonly long targetId = target.id;
    private Kingdom attackKingdom;

    /// <summary>绊足使用起手时的施术者境界。</summary>
    private float sourcePower;

    /// <summary>最近一次有效触点、施术者脚点、来向和铁钉尾部所在的一侧。</summary>
    private Vector3 point;
    private Vector3 origin;
    private Vector2 direction;
    private bool mirror;

    /// <summary>实际施放时间、最后一次成形时间、结算时点与是否已发力。</summary>
    private float time, poseAt, settledAt = -1f;
    private bool released;

    /// <summary>实际扣掉的体力及本次铁钉的画层。</summary>
    private int spent;
    private bool slowed;
    private HeavyNailDrawing drawing;
    private HeavyNailGrandDrawing grand;

    /// <summary>实扣后留给当前画法的收势时间。</summary>
    private float RecoveryTime => spent > 0 ? grand != null ? GrandFinishAfter : FinishAfter : EmptyAfter;

    /// <summary>结算已经完成时，铁钉可以自行收尽。</summary>
    protected override bool SurvivesSource => settledAt >= 0f;

    /// <summary>支付前拒绝零体力、非敌、超距和不在许可地块内的目标。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="request">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget request) =>
        CanReach(caster, request) && request.Object.a.getStamina() > 0;

    internal static bool CanReach(Actor caster, in ActiveAbilityTarget request) =>
        caster?.data != null && request.Object is Actor { data: not null } receiver &&
        IsInRange(caster, receiver) &&
        SkillTargetRelationResolver.IsHostile(caster, receiver, request.AttackKingdom) &&
        Allows(World.world, request, receiver.current_position);

    /// <summary>供基础法术登记使用，在建立施放时再次核对点选。</summary>
    /// <param name="input">共用入口交来的施术资料。</param>
    /// <param name="request">本次实际点选。</param>
    internal static HeavyNailCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new HeavyNailCast(request, (Actor)request.Object) : null;

    /// <summary>读取真实目标脚点，首帧也要先检查挡面。</summary>
    /// <param name="input">共用入口交来的攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        attackKingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        if (pinGait) sourcePower = Source.GetExtend().GetPowerLevel();
        point = origin = SpatialActorPose.Foot(Source);
        if (appearance.Target > 1f)
            grand = Own(new HeavyNailGrandDrawing(Root, unchecked((int)Id)));
        else
            drawing = Own(new HeavyNailDrawing(Root, unchecked((int)Id)));
        bool open = TrackContact(out string stopped);
        Note("沉钉成形", EffectEventKind.Preparing);
        if (!open) Stop(stopped);
        Draw();
    }

    /// <summary>跟踪可用触点，按真实结果结算一次，然后在该点收完。</summary>
    /// <param name="elapsed">自受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f)
        {
            if (!TrackContact(out string stopped))
                Stop(stopped);
            else if (target.getStamina() <= 0)
                Stop("沉钉体力已尽空收");
            else
            {
                poseAt = Mathf.Min(grand == null ? time : time / GrandTime, ContactAt);
                if (!released && poseAt >= ReleaseAt)
                {
                    released = true;
                    Note("沉钉斜磕", EffectEventKind.Released);
                }
                if (poseAt >= ContactAt) Settle();
            }
        }

        if (settledAt >= 0f && time - settledAt >= RecoveryTime)
        {
            Note("沉钉收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>检查原对象及脚位，遇阻时将触点截在第一处挡面上。</summary>
    /// <param name="stopped">不能继续时记入实录的原因。</param>
    private bool TrackContact(out string stopped)
    {
        stopped = "沉钉目标失效空收";
        if (order.WorldScope?.IsValid() == false || target.data != targetData || Map.units.get(targetId) != target ||
            !SkillTargetRelationResolver.IsHostile(Source, target, attackKingdom))
            return false;

        stopped = "沉钉超距空收";
        if (!IsInRange(Source, target)) return false;

        Vector3 foot = SpatialActorPose.Foot(target);
        origin = SpatialActorPose.Foot(Source);
        direction = ((Vector2)(foot - origin)).normalized;
        mirror = Mirrors(target, direction);
        Vector3 front = StrikeFoot(foot, mirror);
        stopped = "沉钉遇阻空收";
        if (TryBlock(origin, foot, out Vector3 blocked) || TryBlock(origin, front, out blocked))
        {
            point = blocked;
            return false;
        }
        point = front;
        return true;
    }

    internal static bool Mirrors(Actor actor, Vector2 direction) =>
        Mathf.Abs(direction.x) > .05f ? direction.x < 0f : !actor.flip;

    internal static Vector3 StrikeFoot(Vector3 foot, bool mirror) =>
        foot + new Vector3(mirror ? .23f : -.23f, -.19f, 0f);

    /// <summary>沿近身连线查原版墙格、许可边界和已有敌方屏障。</summary>
    /// <param name="from">施术者实际脚点。</param>
    /// <param name="to">目标脚点或脚前的磕击点。</param>
    /// <param name="touch">从施术者出发遇到的第一处挡面。</param>
    private bool TryBlock(Vector3 from, Vector3 to, out Vector3 touch) =>
        TryBlock(Map, order.WorldScope, attackKingdom, Source.id, from, to, out touch);

    internal static bool TryBlock(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long source,
        Vector3 from, Vector3 to, out Vector3 touch)
    {
        Vector3 low = Vector3.Min(from, to), high = Vector3.Max(from, to);
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        float halfHeight = (high.z - low.z) * .5f + .5f;
        float nearest = float.PositiveInfinity;
        touch = to;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                scope?.Allows(AbilityId, tile) != false)
                continue;

            Vector3 center = new(column + .5f, row + .5f, (high.z + low.z) * .5f);
            var wall = new AbilityCapsule(0, center, center, 0f, null, halfExtents: new Vector3(.5f, .5f, halfHeight));
            if (!AbilityPairSweep.RayEntry(ray, wall, out float distance, out Vector3 surface, out _) ||
                distance >= nearest) continue;
            nearest = distance;
            touch = surface;
        }

        if (ConstructedAbilityService.TryClipSweepRay(from, touch, kingdom, source, out float fraction))
        {
            touch = Vector3.Lerp(from, touch, fraction);
            return true;
        }
        return nearest < float.PositiveInfinity;
    }

    /// <summary>只调用一次原版扣体力，再将触点与前值、后值和实扣一同记给实录。</summary>
    private void Settle()
    {
        settledAt = time;
        int before = target.getStamina();
        Note("沉钉触脚", EffectEventKind.Contact);
        Note("沉钉扣除前", EffectEventKind.Active, before);
        spent = DrainStamina(target);
        Note("沉钉扣除后", EffectEventKind.WorldResult, target.getStamina());
        Note(spent > 0 ? "沉钉实际扣除" : "沉钉空收", EffectEventKind.WorldResult, spent);
        if (spent > 0)
        {
            if (grand != null) Note("沉钉巨楔着点", EffectEventKind.WorldResult, spent);
            // 只让确认磕中的前脚地表触点接后招。
            WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            if (point.z <= .05f && tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                order.WorldScope?.Allows(AbilityId, tile) != false)
                ReportResult(SpellResultKind.GroundContact, point, direction, targetId, spent, height: point.z);
        }

        if (!pinGait || spent == 0 || CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Slow, out _))
            return;
        var slow = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Slow, SlowTime, Source, sourcePower);
        slowed = !slow.IsNull;
        if (slowed)
            Note("沉钉绊足", EffectEventKind.WorldResult, CombatStatusEffects.GetStatusRemaining(target, StatusEffects.Slow));
    }

    internal static int DrainStamina(Actor actor)
    {
        int before = actor.getStamina();
        actor.spendStamina(Mathf.Min(MaxStaminaLoss, before));
        return Mathf.Max(0, before - actor.getStamina());
    }

    /// <summary>让铁钉在最后一个有效位置停手，并记录空收。</summary>
    /// <param name="phase">实录中的空收原因。</param>
    private void Stop(string phase)
    {
        settledAt = time;
        Note(phase, EffectEventKind.WorldResult);
    }

    /// <summary>把已经检查过的触点和实际结算结果交给画面。</summary>
    private void Draw()
    {
        float recovery = settledAt < 0f ? -1f : (time - settledAt) / RecoveryTime;
        if (grand != null)
        {
            float size = appearance.At(Mathf.Min(time, settledAt < 0f ? time : settledAt), appearance.Seconds);
            grand.Draw(point, origin, direction, poseAt, recovery, size, spent > 0);
        }
        else
            drawing.Draw(point, mirror, poseAt, recovery, spent > 0, slowed);
    }

    /// <summary>以两个人物的实际水平位置量点选距离。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">受术者。</param>
    private static bool IsInRange(Actor caster, Actor receiver) =>
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range;

    /// <summary>受理时核对原版地图和本次许可。</summary>
    /// <param name="map">本次使用的地图。</param>
    /// <param name="request">携带地块许可的点选。</param>
    /// <param name="at">目标的实际水平位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 at) =>
        map?.GetTile(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y)) is { } tile &&
        request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>在同一世界中止时保留最后有效位置，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && (drawing != null || grand != null) && Map == World.world)
            Note("沉钉中止", EffectEventKind.Interrupted);
    }

    /// <summary>记录实际位置、高度和已经读到的体力值。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="kind">本条事件的类别。</param>
    /// <param name="amount">实际体力、扣除量或减速时长。</param>
    private void Note(string phase, EffectEventKind kind, float amount = 0f) =>
        Report(phase, point, time, direction, targetId, kind: kind, strength: amount, height: point.z);
}
