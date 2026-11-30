using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把短影带折向点选的敌人，仅在首次实际接触时交给原版迷乱。</summary>
internal sealed partial class DazeShadeCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DazeShade", "element_root/neg",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#d6aadf")
        {
            Release = PrepareTime,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, order, part, appearance, _) => Create(input, order, part.Slot.Scale, appearance),
        },
    };

    /// <summary>登记和实录共用的稳定编号。</summary>
    internal const string AbilityId = "basic.daze_shade";

    /// <summary>每次灵力消耗与点选距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>原版迷乱编号与覆盖本次新状态的世界秒数。</summary>
    internal const string ConfusedId = "confused";
    internal const float ConfusedTime = .90f;

    /// <summary>起影、最长行进和回折的世界秒数。</summary>
    internal const float PrepareTime = .14f, FlightLimit = .45f, FoldTime = .19f;

    /// <summary>影带前端的速度与接触半径。</summary>
    internal const float Speed = 10f, TipRadius = .065f;

    /// <summary>施放许可和点选时的原人物身份。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor receiver;
    private readonly ActorData receiverData;
    private readonly long receiverId;

    /// <summary>大折带离开直路的距离。</summary>
    private readonly float detour;
    /// <summary>出手时记下的折点，以及影带是否已经经过它。</summary>
    private Vector3 corner;
    private bool passedCorner;

    /// <summary>前一拍身体范围、实际前缘和朝向。</summary>
    private AbilityCapsule previousBody;
    private Vector3 tip;
    private Vector2 forward, launchSide;
    private float foldSide;

    /// <summary>当前、出手和折回的时点，以及影带展开程度。</summary>
    private float time, released = -1f, folding = -1f, spread;

    /// <summary>原版确实收下迷乱后，画出接触一侧的短反光。</summary>
    private bool applied;

    /// <summary>巨相的长成曲线和各片帷幕收回所需的时间。</summary>
    private readonly SpellAppearance appearance;
    private float RecoverTime => appearance.Target > 1f ? .88f : FoldTime;

    /// <summary>保存原点选，途中始终用同一个人物。</summary>
    /// <param name="order">正式入口的目标与许可。</param>
    /// <param name="receiver">已经检查过的敌人。</param>
    /// <param name="scale">大于一时按这个比例打开绕行折角。</param>
    /// <param name="appearance">只改变影带的画面和收影余势。</param>
    private DazeShadeCast(in ActiveAbilityTarget order, Actor receiver, float scale, SpellAppearance appearance)
    {
        this.order = order;
        this.receiver = receiver;
        receiverData = receiver.data;
        receiverId = receiverData.id;
        detour = Mathf.Max(0f, scale - 1f) * 1.28f;
        this.appearance = appearance;
    }

    /// <summary>支付前检查距离、敌我、接地和原版迷乱免疫。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">点选的人物及本次许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order)
    {
        if (order.Object is not Actor actor || !CanReach(source, actor, order) || actor.hasStatus(ConfusedId))
            return false;

        StatusAsset status = AssetManager.status.get(ConfusedId);
        if (status == null || actor.asset.allowed_status_tiers < status.tier ||
            (status.affects_mind && actor.hasTag("strong_mind"))) return false;
        if (status.opposite_status != null)
            foreach (string opposite in status.opposite_status)
                if (actor.hasStatus(opposite)) return false;
        return true;
    }

    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget order) =>
        World.world is { } map && source?.data != null && actor?.data != null &&
        SkillTargetRelationResolver.IsHostile(source, actor, order.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        WallSparkContact.IsGrounded(map, actor) && order.WorldScope?.IsValid() != false &&
        order.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(map, actor.current_position)) != false;

    internal static bool Confuse(Actor actor) => actor.addStatusEffect(ConfusedId, ConfusedTime, false) &&
        actor.hasStatus(ConfusedId);

    /// <summary>正式入口只为有效点选建立施放。</summary>
    /// <param name="input">施术者与共用施放资料。</param>
    /// <param name="order">原始点选。</param>
    internal static DazeShadeCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, 1f, default);

    /// <summary>为折角词条沿用同一套人物检查。</summary>
    /// <param name="input">施术者与共用施放资料。</param>
    /// <param name="order">原始点选。</param>
    /// <param name="scale">大于一时打开额外的绕行折角。</param>
    /// <param name="appearance">本阵位的长成曲线。</param>
    private static DazeShadeCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, float scale,
        SpellAppearance appearance) =>
        CanTarget(input.Source, order) ? new DazeShadeCast(order, (Actor)order.Object, scale, appearance) : null;

    /// <summary>在施术侧的脚边准备折影。</summary>
    /// <param name="input">目标重合时仍可用的初始朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        forward = input.Right ? Vector2.right : Vector2.left;
        Prepare();
        CreateDrawing();
        Note("晃影起折", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先重新检查原人物，再推进短影带，结束后从实际停点收回。</summary>
    /// <param name="elapsed">从受理起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float step = elapsed - time;
        time = elapsed;
        if (folding < 0f)
        {
            bool same = receiver.data == receiverData && Map.units.get(receiverId) == receiver;
            if (same && receiver.hasStatus(ConfusedId))
                Fold("晃影先迷乱", EffectEventKind.Recovering);
            else if (!same || !CanTarget(Source, order))
                Fold("晃影空收", EffectEventKind.Recovering);
            else if (released < 0f)
            {
                Prepare();
                if (time >= PrepareTime)
                {
                    released = time;
                    curtainRoot = SpatialActorPose.Foot(Source);
                    if (detour > 0f)
                        corner = Vector3.Lerp(tip, SpatialActorPose.Foot(receiver), .5f) +
                                 (Vector3)(launchSide * detour) + Vector3.forward * (tip.z * .5f);
                    Note("晃影送带", EffectEventKind.Released);
                }
            }
            else
                Travel(Mathf.Min(step, FlightLimit - (time - step - released)));
        }

        if (folding >= 0f && time - folding >= RecoverTime)
        {
            Note("晃影收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>出手前贴住自身一侧，并留住目标当拍的身体边界。</summary>
    private void Prepare()
    {
        Vector3 foot = SpatialActorPose.Foot(receiver);
        Vector3 origin = SpatialActorPose.Foot(Source);
        Vector2 gap = (Vector2)(foot - origin);
        if (gap.sqrMagnitude > .000001f) forward = gap.normalized;
        foldSide = forward.x < 0f ? -1f : 1f;
        launchSide = new Vector2(-forward.y, forward.x) * foldSide;
        float reach = Mathf.Min(.27f, gap.magnitude * .22f);
        tip = origin + (Vector3)(forward * reach + launchSide * reach * .32f) + Vector3.forward * .22f;
        previousBody = ActorHitBoundary.Create(foot, SpatialActorPose.Height(receiver), Vector3.zero);
    }

    /// <summary>影带先偏出，再折向真实体侧，同时扫过墙与移动中的目标。</summary>
    /// <param name="step">这段行进使用的世界秒数。</param>
    private void Travel(float step)
    {
        Vector3 foot = SpatialActorPose.Foot(receiver);
        float height = SpatialActorPose.Height(receiver);
        var body = ActorHitBoundary.Create(foot, height, Vector3.zero);
        float age = time - released;
        float turn = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .23f));
        bool seekingCorner = detour > 0f && !passedCorner;
        Vector3 aim = seekingCorner ? corner : foot + Vector3.forward * (height * .35f) +
            (Vector3)(launchSide * (detour > 0f ? 0f : .37f * turn));
        Vector3 next = Vector3.MoveTowards(tip, aim, Speed * step);
        Vector2 travel = (Vector2)(next - tip);
        if (travel.sqrMagnitude > .000001f) forward = travel.normalized;
        spread = Mathf.Clamp01(age / .19f);

        var from = new AbilityCapsule(0, tip, tip, TipRadius, null);
        var to = new AbilityCapsule(0, next, next, TipRadius, null);
        bool contact = AbilityPairSweep.Find(from, to, previousBody, body, out float hit, out Vector3 point, out _);
        float stop = FirstStop(from, to, out Vector3 boundary, out string reason);
        if (stop <= 1f && (!contact || stop <= hit + .00001f))
        {
            tip = boundary;
            Fold(reason, EffectEventKind.Clash);
        }
        else if (contact)
        {
            tip = point;
            Note("晃影触及", EffectEventKind.Contact);
            applied = Confuse(receiver);
            Fold(applied ? "晃影迷乱" : "晃影未生效", EffectEventKind.WorldResult);
            if (applied)
                ReportResult(SpellResultKind.Arrived, tip, forward, receiverId, ConfusedTime, height: tip.z);
        }
        else
        {
            tip = next;
            previousBody = body;
            if (seekingCorner && tip == corner)
            {
                passedCorner = true;
                Note("晃影转折", EffectEventKind.Active);
            }
            if (age >= FlightLimit) Fold("晃影空收", EffectEventKind.Recovering);
        }
    }

    /// <summary>取实际行进段内最先遇到的实墙、屏障或许可边界。</summary>
    /// <param name="from">前一拍已画出的影带头部。</param>
    /// <param name="to">这一拍预计抵达的位置。</param>
    /// <param name="point">实际挡面位置。</param>
    /// <param name="reason">实录使用的停止原因。</param>
    private float FirstStop(in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason) =>
        FirstStop(Map, Source, order, AbilityId, from, to, out point, out reason);

    internal static float FirstStop(MapBox map, Actor source, in ActiveAbilityTarget order, string ability,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason)
    {
        var wall = WallSparkContact.First(map, from.A, to.A, from.Radius, null,
            null, order.AttackKingdom ?? source.kingdom, source.id);
        float first = wall.Fraction;
        point = wall.Point;
        reason = "晃影受挡";
        if (order.WorldScope == null) return first;

        Bounds swept = AbilityContactIndex.Swept(from, to);
        for (int row = Mathf.CeilToInt(swept.min.y) - 1; row <= Mathf.FloorToInt(swept.max.y); row++)
        for (int column = Mathf.CeilToInt(swept.min.x) - 1; column <= Mathf.FloorToInt(swept.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile == null || order.WorldScope.Allows(ability, tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, from.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float fraction, out Vector3 surface, out _) ||
                fraction >= first) continue;
            first = fraction;
            point = surface;
            reason = "晃影失许";
        }
        return first;
    }

    /// <summary>钉住停点，开始一次回折。</summary>
    /// <param name="phase">实际发生的结果。</param>
    /// <param name="kind">实录事件类型。</param>
    private void Fold(string phase, EffectEventKind kind)
    {
        folding = time;
        Note(phase, kind);
    }

    /// <summary>按实际位置、朝向和对象记录每个阶段。</summary>
    /// <param name="phase">实录使用的名称。</param>
    /// <param name="kind">事件类型。</param>
    private void Note(string phase, EffectEventKind kind) =>
        Report(phase, tip, time, forward, receiverId, kind: kind,
            strength: kind == EffectEventKind.WorldResult && applied ? 1f : 0f, height: tip.z);
}
