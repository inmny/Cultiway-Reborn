using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选敌人的原脚位横插木框，只在合拢时尝试束缚该敌人。</summary>
/// <param name="order">点选对象、敌我归属和本次施放的地块许可。</param>
/// <param name="widthScale">沿地图东西方向的拉长比例，南北方向按反比收窄。</param>
/// <param name="appearance">木笼枝冠的放大及生长速度。</param>
/// <param name="primary">是否为带宽冠的主位。</param>
internal sealed class BoughCageCast(ActiveAbilityTarget order, float widthScale, SpellAppearance appearance,
    bool primary) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BoughCage", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#c6955b")
        {
            Release = SlideAt,
            Effect = CloseAt,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, request, part, form, _) => Create(input, request, part.Slot.Scale, form, part.Slot.Primary)
        },
    };

    /// <summary>基础法术登记编号、灵力费用和选人距离。</summary>
    internal const string AbilityId = "basic.bough_cage";
    internal const float Cost = 4f, Range = 4f;

    /// <summary>原锁区在世界横向和纵向的半宽，提示与命中共用。</summary>
    internal const float HalfWidth = .68f, HalfDepth = .43f;

    /// <summary>开始插枝、完全合拢、束缚和撤枝的世界秒数。</summary>
    internal const float SlideAt = .12f, CloseAt = .32f, HoldFor = .90f, OpenFor = .22f;
    /// <summary>大木先解冠再沉根，收尾多留一拍显示拆榫。</summary>
    private float OpenDuration => grand == null ? OpenFor : .40f;

    /// <summary>受理时选中的人物及其原身份。</summary>
    private readonly Actor target = order.Object as Actor;
    private ActorData targetData;

    /// <summary>固定的原脚位、出手方向及受理时的战力。</summary>
    private Vector2 anchor, forward;
    private float sourcePower;

    /// <summary>现有状态入口返回的束缚，以及本地画面的阶段时刻。</summary>
    private Entity bound;
    private bool landed;
    private float time, closedAt = -1f, openedAt = -1f;

    /// <summary>原点的脚前、身后画层。</summary>
    private BoughCageDrawing drawing;

    /// <summary>启用巨相时，盘根和高冠另占两层。</summary>
    private BoughCageGrandDrawing grand;

    /// <summary>巨笼用真实束缚触点画收紧回响。</summary>
    private Vector2 hitFoot;

    /// <summary>木棱合拢后可在施术者离场时自行收尾。</summary>
    protected override bool SurvivesSource => closedAt >= 0f;

    /// <summary>只接收射程内、脚踩实地且在任务许可内的敌方人物。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">正式入口提供的点选对象和范围许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        World.world is { } map && source?.data != null && request.Object is Actor receiver &&
        IsGrounded(map, receiver) && SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        (request.WorldScope is not { } scope || scope.IsValid() &&
            scope.Allows(AbilityId, TileAt(map, receiver.current_position)));

    /// <summary>登记用的专属施放工厂，障碍留到合拢时检查。</summary>
    /// <param name="input">实际的施术者和选中位置。</param>
    /// <param name="request">点选对象和其他正式施放资料。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        Create(input, request, 1f, new SpellAppearance(1f, 0f), false);

    /// <summary>阵位仍按原规则选人，只有锁区的长短边比例变化。</summary>
    /// <param name="input">实际的施术者和选中位置。</param>
    /// <param name="request">点选对象和其他正式施放资料。</param>
    /// <param name="scale">木笼东西两端之间的拉长比例。</param>
    /// <param name="form">枝冠的画法参数。</param>
    /// <param name="primary">是否为带宽冠的主位。</param>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget request, float scale,
        SpellAppearance form, bool primary) =>
        CanTarget(input.Source, request) ? new BoughCageCast(request, scale, form, primary) : null;

    /// <summary>从受理时的真实脚位定下固定木框。</summary>
    /// <param name="input">本次已经受理的施放请求。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        targetData = target.data;
        anchor = SpatialActorPose.Foot(target);
        forward = (anchor - Source.current_position).normalized;
        sourcePower = Source.GetExtend().GetPowerLevel();
        drawing = Own(new BoughCageDrawing(Root, anchor, widthScale));
        if (appearance.Target > 1f)
            grand = Own(new BoughCageGrandDrawing(Root, anchor, widthScale, primary));
        Note("木笼锁位", EffectEventKind.Preparing, anchor);
    }

    /// <summary>先提示后横插，只在合拢当拍结算，随后按实际束缚退场。</summary>
    /// <param name="elapsed">本次施放经过的实际世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;
        if (previous < SlideAt && time >= SlideAt)
            Note("木笼横插", EffectEventKind.Released, anchor);
        if (closedAt < 0f && time >= CloseAt)
        {
            closedAt = time;
            Close();
        }

        if (closedAt >= 0f && openedAt < 0f && !Holding())
        {
            openedAt = time;
            if (landed) Note("木笼松开", EffectEventKind.Recovering, anchor);
        }

        if (openedAt >= 0f && time - openedAt >= OpenDuration)
        {
            Note("木笼收尽", EffectEventKind.Completed, anchor);
            Complete();
            return;
        }

        float slide = Mathf.InverseLerp(SlideAt, CloseAt, time);
        float closedAge = closedAt < 0f ? -1f : time - closedAt;
        float opening = openedAt < 0f ? -1f : (time - openedAt) / OpenDuration;
        drawing.Draw(Mathf.InverseLerp(0f, SlideAt, time), slide, closedAge, opening);
        grand?.Draw(Mathf.Min(7f, appearance.At(time - SlideAt, appearance.Seconds)), slide,
            closedAge, opening, landed, hitFoot - anchor);
    }

    /// <summary>只对原人物结算，核对脚点、原锁区和来路后才尝试已有束缚。</summary>
    private void Close()
    {
        Report("木笼合拢", anchor, time, forward);
        if (target.data != targetData || !CanTarget(Source, order) ||
            order.WorldScope?.Allows(AbilityId, TileAt(Map, anchor)) == false)
        {
            Miss("木笼目标失效");
            return;
        }

        Vector3 foot = SpatialActorPose.Foot(target);
        Vector2 offset = (Vector2)foot - anchor;
        if (Mathf.Abs(offset.x) > HalfWidth * widthScale || Mathf.Abs(offset.y) > HalfDepth / widthScale)
        {
            Miss("木笼锁区脱离");
            return;
        }

        Vector2 source = Source.current_position;
        if (IsBlocked(source, anchor) || (offset.sqrMagnitude > 0f && IsBlocked(source, foot)))
        {
            Miss("木笼隔墙");
            return;
        }

        Note("木笼触脚", EffectEventKind.Contact, foot);
        bound = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Bound, HoldFor, Source, sourcePower);
        if (!Holding())
        {
            Miss("木笼束缚未落上");
            return;
        }

        landed = true;
        hitFoot = foot;
        float duration = bound.GetComponent<AliveTimeLimit>().value;
        Note("木笼命中", EffectEventKind.WorldResult, foot, duration);
        ReportResult(SpellResultKind.GroundContact, foot, forward, targetData.id, duration, height: foot.z);
    }

    /// <summary>记录具体原因及统一的空合结果，二者均落在原锁区。</summary>
    /// <param name="reason">未能定身的原因。</param>
    private void Miss(string reason)
    {
        openedAt = time;
        Note(reason, reason == "木笼隔墙" ? EffectEventKind.Clash : EffectEventKind.WorldResult, anchor);
        Note("木笼空合", EffectEventKind.WorldResult, anchor);
    }

    /// <summary>只读取本次的实际束缚，到期、被驱散或人物离场后松开。</summary>
    private bool Holding() => target.data == targetData && Holding(target, bound);

    internal static bool Holding(Actor target, Entity bound)
    {
        if (bound.IsNull || bound.Tags.Has<TagRecycle>() || target?.data == null || !target.isAlive() ||
            bound.GetComponent<AliveTimer>().value >= bound.GetComponent<AliveTimeLimit>().value) return false;

        foreach (var relation in target.GetExtend().E.GetRelations<StatusRelation>())
            if (relation.status == bound) return true;
        return false;
    }

    /// <summary>用原版墙格的边界和共用屏障检查施术者到锁区的直线。</summary>
    /// <param name="from">施术者平面脚位。</param>
    /// <param name="to">原锁点或实际触脚点。</param>
    private bool IsBlocked(Vector2 from, Vector2 to) => IsBlocked(Map, Source, order, from, to);

    internal static bool IsBlocked(MapBox map, Actor caster, in ActiveAbilityTarget order, Vector2 from, Vector2 to)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        var before = new AbilityCapsule(0, from, from, 0f, null);
        var after = new AbilityCapsule(0, to, to, 0f, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false, mountains: false } &&
                tile.top_type is not ({ wall: true } or { block: true }) &&
                order.WorldScope?.Allows(AbilityId, tile) != false) continue;

            Vector3 center = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, center, center, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(before, after, cell, cell, out _, out _, out _)) return true;
        }

        return ConstructedAbilityService.TryClipSweepRay(from, to, order.AttackKingdom ?? caster.kingdom,
            caster.id, out _);
    }

    /// <summary>只选取站在实地上的人物，并避开已经回收的对象。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="actor">准备选取或接触的人物。</param>
    private static bool IsGrounded(MapBox map, Actor actor) =>
        actor.data != null && !actor.isRekt() && actor.isAlive() && actor.asset?.is_boat == false &&
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .001f &&
        !actor.isInsideSomething() && !actor.isAffectedByLiquid() &&
        TileAt(map, actor.current_position)?.Type is { ground: true, liquid: false, block: false, wall: false };

    /// <summary>取得实际脚位所在地图格。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="point">世界平面坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>共用入口回收画面时，记录当前世界内的施放中断。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Note("木笼中断", EffectEventKind.Interrupted, anchor);
    }

    /// <summary>记录锁区或实际脚位，命中时附上确认的束缚时长。</summary>
    /// <param name="phase">已经发生的阶段。</param>
    /// <param name="kind">供导出的事件类别。</param>
    /// <param name="point">实际世界位置。</param>
    /// <param name="duration">游戏确认的束缚秒数。</param>
    private void Note(string phase, EffectEventKind kind, Vector3 point, float duration = 0f) =>
        Report(phase, point, time, forward, targetData.id, kind: kind, strength: duration, height: point.z);
}
